using System;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Forms.Integration;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Linq;
using System.IO;
using System.Diagnostics;
using Microsoft.Win32;
using WF=System.Windows.Forms;
using Keys=System.Windows.Forms.Keys;
using Icon=System.Drawing.Icon;

[assembly:AssemblyTitle("浮帧")]
[assembly:AssemblyDescription("浮帧 · 桌面贴图、截图标注与录屏")]
[assembly:AssemblyProduct("FloatFrame")]
[assembly:AssemblyVersion("1.2.0.0")]
[assembly:AssemblyFileVersion("1.2.0.0")]

namespace FloatFrame
{
    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            bool atLogin=args.Length==1 && args[0]==StartupLink.Argument;
            bool created;
            using(var single=new Mutex(true,@"Local\FloatFrame.Desktop.01",out created))
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\FloatFrame.Show.01"))
            {
                if(!created) { if(!atLogin) signal.Set(); return 0; }
                try {
                    WF.Application.EnableVisualStyles();
                    WF.Application.SetCompatibleTextRenderingDefault(false);
                    WF.Application.SetUnhandledExceptionMode(WF.UnhandledExceptionMode.CatchException);
                    var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                    WindowsFormsHost.EnableWindowsFormsInterop();
                    using (var desk=new Desk(app)) {
                        app.DispatcherUnhandledException+=delegate(object sender,DispatcherUnhandledExceptionEventArgs e) {
                            e.Handled=true; desk.Recover(e.Exception);
                        };
                        WF.Application.ThreadException+=delegate(object sender,ThreadExceptionEventArgs e) { desk.Recover(e.Exception); };
                        app.SessionEnding+=delegate { desk.EndSession(); };
                        var raise=ThreadPool.RegisterWaitForSingleObject(signal,(s,t)=>desk.Post(()=>desk.CommandFor("home")),null,Timeout.Infinite,false);
                        try { desk.Start(atLogin); app.Run(); }
                        finally { raise.Unregister(null); }
                    }
                    return 0;
                } catch(Exception ex) {
                    MessageBox.Show("浮帧启动失败。\n"+ex.GetBaseException().Message,"浮帧",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return 1;
                } finally { single.ReleaseMutex(); }
            }
        }
    }

    internal sealed partial class Desk : IDisposable
    {
        readonly Application app;
        readonly Dispatcher dispatcher;
        readonly Dashboard home;
        readonly Icon icon;
        readonly WF.NotifyIcon tray;
        readonly WF.ContextMenuStrip trayMenu;
        readonly IntPtr keyWindow;
        readonly HwndSource hwnd;
        readonly DispatcherTimer monitor=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(100) };
        readonly string prefsFile;
        readonly Func<System.Drawing.Rectangle> screenBounds;
        readonly Action<System.Drawing.Bitmap> copyPicture;
        readonly bool[] registered=new bool[Prefs.Names.Length];
        readonly bool[] failed=new bool[Prefs.Names.Length];
        Prefs cfg;
        bool disposed,exiting,exitWhenDone,suspendKeys,hideHint;
        Toast toast;
        ShotPreview preview;
        internal Desk(Application application,string config=null,Func<System.Drawing.Rectangle> captureBounds=null,Action<System.Drawing.Bitmap> imageSink=null)
        {
            app=application; dispatcher=app.Dispatcher;
            prefsFile=config??Prefs.ConfigFile;
            screenBounds=captureBounds??(()=>Native.Desktop);
            copyPicture=imageSink??Pictures.Copy;
            cfg=Prefs.Load(prefsFile);
            icon=Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location)??System.Drawing.SystemIcons.Application;
            home=new Dashboard(cfg,icon);
            app.MainWindow=home.Window;
            home.Run=CommandFor; home.Photos=Import; home.Item=OnItem;
            home.Save=SavePrefs; home.Listening=SetListening;
            keyWindow=new WindowInteropHelper(home.Window).EnsureHandle();
            hwnd=HwndSource.FromHwnd(keyWindow);
            hwnd.AddHook(Hook);
            trayMenu=new WF.ContextMenuStrip { ShowImageMargin=true, Font=Art.Font(13), Renderer=new AppleMenuRenderer(), Padding=new WF.Padding(2,4,2,4) };
            trayMenu.Opening+=delegate { FillTray(); };
            tray=new WF.NotifyIcon { Text="浮帧 · 截图与录屏", Icon=icon,ContextMenuStrip=trayMenu };
            tray.MouseClick+=delegate(object sender,WF.MouseEventArgs e) { if(e.Button==WF.MouseButtons.Left) Post(()=>CommandFor("home")); };
            monitor.Tick+=delegate { Observe(); };
        }
        internal void Start(bool atLogin=false)
        {
            SetKeys(cfg);
            tray.Visible=true;
            FillTray();
            if(!atLogin) {
                home.Show();
                if(failed.Any(x=>x)) ConflictMessage();
            }
            SystemEvents.SessionSwitch+=SessionChange;
            SystemEvents.DisplaySettingsChanged+=DisplayChange;
            SystemEvents.PowerModeChanged+=PowerChange;
            SystemEvents.UserPreferenceChanged+=ThemeChange;
        }
        void ThemeChange(object sender,UserPreferenceChangedEventArgs e)
        {
            if (e.Category==UserPreferenceCategory.General && cfg.Theme=="system")
                Post(()=>home.ApplyTheme("system"));
        }
        void SessionChange(object sender,SessionSwitchEventArgs e)
        {
            if(e.Reason==SessionSwitchReason.SessionLock || e.Reason==SessionSwitchReason.RemoteDisconnect ||
               e.Reason==SessionSwitchReason.ConsoleDisconnect) Post(StopOnChange);
        }
        void PowerChange(object sender,PowerModeChangedEventArgs e) { if(e.Mode==PowerModes.Suspend) Post(StopOnChange); }
        void DisplayChange(object sender,EventArgs e) { Post(StopOnChange); }
        void StopOnChange()
        {
            captureVersion++;
            pending=false;
            Dismiss();
            if (recorder!=null) StopVideo();
            if(countdown!=null) countdown.Close();
            if(selector!=null) selector.Close();
        }
        internal void Post(Action callback)
        {
            if(disposed || dispatcher.HasShutdownStarted) return;
            dispatcher.BeginInvoke(new Action(()=>{ if(!disposed) Guard(callback); }));
        }
        internal void Recover(Exception ex)
        {
            if(disposed) return;
            try {
                if (selector!=null && !selector.IsDisposed) selector.Close();
                Notice("未完成操作",ex.GetBaseException().Message,true,()=>home.Show());
            } catch { Debug.WriteLine(ex); }
        }
        void Guard(Action callback) { try { callback(); } catch(Exception ex) { Recover(ex); } }
        void Later(int delay,Action action)
        {
            int version=captureVersion;
            var clock=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(delay) };
            clock.Tick+=delegate { clock.Stop(); if(!disposed && !exiting && version==captureVersion) Guard(action); };
            clock.Start();
        }
        void Dismiss()
        {
            if (toast!=null && !toast.IsDisposed) toast.Close();
            toast=null;
            var old=preview; preview=null;
            if (old!=null && !old.IsDisposed) old.Close();
        }
        void Notice(string title,string detail=null,bool alert=false,Action click=null)
        {
            if(disposed || exiting) return;
            Dismiss();
            toast=new Toast(title,detail,alert,click==null?null:new Action(()=>Guard(click)));
            toast.Show();
        }
        void ConflictMessage()
        {
            var list=Prefs.Names.Where((n,i)=>failed[i]);
            Notice("以下快捷键已被占用",string.Join("、",list)+" · 点击修改",true,delegate {home.Show();home.Configure(2);});
        }
        bool SavePrefs(Prefs draft)
        {
            bool[] prior=(bool[])failed.Clone();
            SetKeys(draft);
            if(failed.Where((f,i)=>f && (!prior[i] || draft.HotKeys[i]!=cfg.HotKeys[i])).Any()) {
                string names=string.Join("、",Prefs.Names.Where((n,i)=>failed[i]));
                SetKeys(cfg);
                home.Tab(2); Notice("快捷键被占用，请重新设置",names,true); return false;
            }
            try { home.CommitSettings(()=>draft.Save(prefsFile)); }
            catch(Exception ex) { SetKeys(cfg); home.Tab(0); Notice("无法保存设置",ex.Message,true); return false; }
            cfg=draft.Copy(); home.Refresh(cfg,failed); home.ApplyTheme(cfg.Theme); RefreshState();
            Notice("设置已保存");
            return true;
        }
        void ClearKeys()
        {
            for(int i=0;i<registered.Length;i++) {
                if(registered[i]) Native.UnregisterHotKey(keyWindow,700+i);
                registered[i]=false;
            }
        }
        void SetListening(bool listening)
        {
            suspendKeys=listening;
            if (listening) ClearKeys(); else SetKeys(cfg);
        }
        void SetKeys(Prefs settings)
        {
            ClearKeys();
            if (suspendKeys || exiting) return;
            for(int i=0;i<registered.Length;i++) {
                Keys k=settings.HotKeys[i]; failed[i]=false;
                if(k==Keys.None) continue;
                registered[i]=Native.RegisterHotKey(keyWindow,700+i,Prefs.Modifiers(k),(uint)(k&Keys.KeyCode));
                failed[i]=!registered[i];
            }
            home.Refresh(settings,failed);
        }
        IntPtr Hook(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled)
        {
            if(msg==0x0312 && !suspendKeys && !exiting) {
                int index=w.ToInt32()-700;
                if (index>=0 && index<registered.Length && registered[index]) {
                    handled=true;
                    string id=new[]{"instant","snip","record","paste","toggle","pause"}[index];
                    Post(()=>CommandFor(id));
                }
            }
            return IntPtr.Zero;
        }
        void TrayItem(string label,string id,int key=-1,bool enabled=true)
        {
            var item=new WF.ToolStripMenuItem(label) {Enabled=enabled,Padding=new WF.Padding(5,4,5,4)};
            if(key>=0 && cfg.HotKeys[key]!=Keys.None && !failed[key]) item.ShortcutKeyDisplayString=cfg.Key((Command)key);
            item.Click+=delegate { Post(()=>CommandFor(id)); };
            trayMenu.Items.Add(item);
        }
        void FillTray()
        {
            while(trayMenu.Items.Count!=0) trayMenu.Items[0].Dispose();
            bool idle=recorder==null;
            TrayItem("打开浮帧","home");
            trayMenu.Items.Add(new WF.ToolStripSeparator());
            TrayItem("截图","snip",1,idle);
            TrayItem(idle?"屏幕录制":"停止并保存录屏","record",2);
            if(!idle) TrayItem(recorder.State==RecorderState.Paused?"继续录制":"暂停录制","pause",5);
            trayMenu.Items.Add(new WF.ToolStripSeparator());
            TrayItem("剪贴板贴图","paste",3);
            TrayItem(Locked?"恢复贴图交互":hidden?"显示所有贴图":"隐藏所有贴图","toggle",4,pins.Count!=0);
            if(pins.Count!=0) TrayItem("关闭所有贴图 ("+pins.Count+")","clearpins");
            TrayItem("打开保存目录","folder");
            TrayItem("设置与快捷键","prefs");
            trayMenu.Items.Add(new WF.ToolStripSeparator());
            TrayItem("退出浮帧","exit");
        }
        internal void CommandFor(string id)
        {
            if (exiting || disposed) return;
            if (id=="exit") { Quit(); return; }
            if (id=="pause") { if(recorder!=null) recorder.TogglePause(); return; }
            if (id=="record" && recorder!=null) { StopVideo(); return; }
            if (selector!=null) { selector.Activate(); return; }
            if (pending) {
                if (countdown!=null && id=="record") countdown.Close();
                return;
            }
            switch(id) {
                case "home": home.Show(); break;
                case "prefs": home.Show(); home.Configure(0); break;
                case "hide": home.Hide(); break;
                case "close":
                    if(!cfg.MinimizeOnClose) { Quit(); return; }
                    home.Hide();
                    if(!hideHint && recorder==null) {
                        hideHint=true;
                        Notice("浮帧已收起到系统托盘","点击托盘图标重新打开，右键可以退出",false,home.Show);
                    }
                    break;
                case "instant": Capture(Mode.Snip,instant:true); break;
                case "snip": Capture(Mode.Snip); break;
                case "fullcopy": Capture(Mode.Snip,0,true); break;
                case "fullpin": Capture(Mode.Snip,0,true,true); break;
                case "delay3": Capture(Mode.Snip,3); break;
                case "delay5": Capture(Mode.Snip,5); break;
                case "delay10": Capture(Mode.Snip,10); break;
                case "fullvideo": Capture(Mode.Video,0,true); break;
                case "record": Capture(Mode.Video); break;
                case "paste": Paste(); break;
                case "toggle": TogglePins(); break;
                case "joinv": case "joinh": Guard(()=>JoinPins(id=="joinv")); break;
                case "clearpins":
                    if (MessageBox.Show("关闭所有置顶贴图？最近捕获的记录会保留。","浮帧",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
                        foreach(var p in pins.ToArray()) p.Close();
                    break;
                case "folder": Guard(()=>Pictures.Reveal(cfg.Folder)); break;
                case "clear": ClearRecent(); break;
                case "words":
                    string words=home.Find<System.Windows.Controls.TextBox>("Words").Text;
                    if(!string.IsNullOrWhiteSpace(words)) Guard(()=>{ Pictures.CopyText(words); Notice("文字已复制"); });
                    break;
            }
        }
        internal void EndSession()
        {
            if (recorder!=null) { recorder.Stop(); recorder.Wait(6000); }
        }
        void Quit()
        {
            if(recorder!=null) {
                if (MessageBox.Show("是否停止录屏、保存视频并退出浮帧？","浮帧",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
                exitWhenDone=true; StopVideo(); return;
            }
            if (pins.Count>0 && MessageBox.Show("退出会关闭全部贴图，并清空未保存的记录。确定退出？","浮帧",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            Shutdown();
        }
        void Shutdown()
        {
            Dispose();
            app.Shutdown();
        }
        public void Dispose()
        {
            if(disposed) return;
            exiting=true; disposed=true;
            SystemEvents.SessionSwitch-=SessionChange;
            SystemEvents.DisplaySettingsChanged-=DisplayChange;
            SystemEvents.PowerModeChanged-=PowerChange;
            SystemEvents.UserPreferenceChanged-=ThemeChange;
            ClearKeys();
            if(!hwnd.IsDisposed) hwnd.RemoveHook(Hook);
            monitor.Stop();
            EndSession();
            Dismiss();
            if(countdown!=null) countdown.Close();
            if(selector!=null) selector.Close();
            if(bar!=null) bar.Dispose();
            if(rim!=null) rim.Dispose();
            tray.Visible=false; tray.Dispose(); trayMenu.Dispose();
            foreach(var pin in pins.ToArray()) pin.Close();
            foreach(var row in history) row.Image.Dispose();
            history.Clear();
            home.Closing=true; home.Window.Close(); icon.Dispose();
        }
    }
}
