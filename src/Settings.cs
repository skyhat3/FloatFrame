using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Linq;
using System.Windows.Interop;
using WF=System.Windows.Forms;
using Keys=System.Windows.Forms.Keys;

namespace FloatFrame
{
    internal sealed partial class Dashboard
    {
        Prefs draft;
        internal StartupLink Startup=new StartupLink();
        bool relocate;
        void StartupHint()
        {
            bool on=Tick("AutoStart");
            bool moved=on && Startup.Moved && !relocate;
            Visible("Relocate",moved);
            var label=Label("StartupHint");
            label.Text=Startup.Error ?? (moved?"启动项指向其他位置。":
                !on && Startup.Enabled?"保存后移除浮帧的启动项。":
                on && Startup.Moved?"保存后将改用当前程序。":
                "登录 Windows 后仅显示托盘图标，不弹出主窗口。");
            label.ToolTip=moved?Startup.Target:label.Text;
            label.Foreground=Startup.Error!=null?Res("DangerText"):moved?Res("WarningText"):Res("LabelSecondary");
        }
        internal void CommitSettings(Action save)
        {
            Startup.Commit(Tick("AutoStart"),relocate,save);
        }
        int keyIndex=-1;
        readonly Button[] keyButtons=new Button[Prefs.Names.Length];
        const string KeyInstructions="点击右侧按键，再按新组合。~ 指数字 1 左侧的键，不用按 Shift。Backspace 清除，Esc 取消。";
        void BindSettings()
        {
            Bind("GeneralTab",()=>Tab(0)); Bind("MovieTab",()=>Tab(1)); Bind("KeysTab",()=>Tab(2));
            Bind("ThemeSystem",()=>PickTheme("system"));
            Bind("ThemeLight",()=>PickTheme("light"));
            Bind("ThemeDark",()=>PickTheme("dark"));
            Bind("Browse",delegate {
                using(var dlg=new WF.FolderBrowserDialog { SelectedPath=draft.Folder,Description="选择浮帧的截图和录屏保存位置" }) {
                    if(dlg.ShowDialog(new HandleOwner(Window))==WF.DialogResult.OK) {
                        draft.Folder=dlg.SelectedPath; Label("FolderPath").Text=draft.Folder; Label("FolderPath").ToolTip=draft.Folder;
                    }
                }
            });
            Bind("Reset",()=>{ CancelListen(); draft=new Prefs(); ApplyTheme(draft.Theme); Fill(true); });
            var start=Find<CheckBox>("AutoStart");
            start.Checked+=delegate { StartupHint(); };
            start.Unchecked+=delegate { StartupHint(); };
            Bind("Relocate",()=>{ relocate=true; StartupHint(); });
            Bind("Discard",()=>Page("Home"));
            Bind("FrameRate",()=>Menu(Btn("FrameRate"),new[]{"15 fps · 节省空间","24 fps · 日常使用","30 fps · 流畅"},i=>{
                draft.Fps=new[]{15,24,30}[i]; Labels();
            }));
            Bind("Quality",()=>Menu(Btn("Quality"),new[]{"720p · 1280 × 720","1080p · 1920 × 1080","1440p · 2560 × 1440","2160p · 3840 × 2160"},i=>{
                draft.MaxEdge=new[]{1280,1920,2560,3840}[i]; Labels();
            }));
            Bind("SavePrefs",delegate {
                CancelListen();
                draft.AutoSave=Tick("AutoSave"); draft.PinCopy=Tick("PinCopy"); draft.Magnifier=Tick("Magnifier");
                draft.Preview=Tick("PreviewToggle");
                draft.MinimizeOnClose=Tick("TrayClose"); draft.Cursor=Tick("RecCursor"); draft.Countdown=Tick("RecCountdown");
                draft.SystemSound=Tick("RecSound"); draft.Mic=Tick("RecMic");
                if (draft.HotKeys.Where(k=>k!=Keys.None).GroupBy(k=>k).Any(g=>g.Count()>1)) {
                    Tab(2); KeyTip("快捷键不能重复，请为不同功能使用不同的组合。",true); return;
                }
                if (Save(draft)) Page("Home");
            });
            int[] keyOrder=new[]{1,0,2,5,3,4};
            var keyRows=Find<StackPanel>("KeyRows");
            for (int pos=0;pos<keyOrder.Length;pos++) {
                int index=keyOrder[pos];
                if (pos>0) {
                    var sep=new Border { Style=(Style)Window.FindResource("InsetDivider") };
                    keyRows.Children.Add(sep);
                }
                var grid=new Grid { Height=44, Margin=new Thickness(13,0,10,0) };
                var label=new TextBlock { Text=Prefs.Names[index], FontSize=13, VerticalAlignment=VerticalAlignment.Center };
                label.SetResourceReference(TextBlock.ForegroundProperty,"LabelPrimary");
                var button=new Button { Width=188, Height=28, HorizontalAlignment=HorizontalAlignment.Right,
                    Style=(Style)Window.FindResource("Option"),
                    FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI"),
                    FontSize=12, FontWeight=FontWeights.SemiBold };
                keyButtons[index]=button;
                button.Click+=delegate { Listen(index); };
                grid.Children.Add(label); grid.Children.Add(button);
                keyRows.Children.Add(grid);
            }
        }
        sealed class HandleOwner : WF.IWin32Window
        {
            readonly Window host;
            internal HandleOwner(Window window) { host=window; }
            public IntPtr Handle { get { return new WindowInteropHelper(host).Handle; } }
        }
        bool Tick(string id) { return Find<CheckBox>(id).IsChecked==true; }
        void Labels()
        {
            Btn("FrameRate").Content=draft.Fps+" fps     ▾";
            Btn("Quality").Content=(draft.MaxEdge*9/16)+"p     ▾";
        }
        void PickTheme(string mode)
        {
            draft.Theme=Theme.Normalize(mode);
            ApplyTheme(draft.Theme);
            UpdateThemeButtons();
        }
        void UpdateThemeButtons()
        {
            if (draft==null) return;
            string currentMode=Theme.Normalize(draft.Theme);
            string[] ids={"ThemeSystem","ThemeLight","ThemeDark"};
            string[] vals={"system","light","dark"};
            for (int i=0;i<ids.Length;i++) {
                var b=Btn(ids[i]);
                bool sel=currentMode==vals[i];
                StyleSeg(b,sel);
            }
        }
        void StyleSeg(Button b,bool selected)
        {
            if (selected) {
                b.Background=Res("SegmentThumb");
                b.BorderBrush=Res("SegmentThumbBorder");
                b.Foreground=Res("LabelPrimary");
                b.FontWeight=FontWeights.SemiBold;
                b.Effect=(System.Windows.Media.Effects.Effect)Window.FindResource("SegmentShadow");
            } else {
                b.Background=Brushes.Transparent;
                b.BorderBrush=Brushes.Transparent;
                b.Foreground=Res("LabelSecondary");
                b.FontWeight=FontWeights.Medium;
                b.Effect=null;
            }
        }
        void Fill(bool reset=false)
        {
            relocate=false;
            var start=Find<CheckBox>("AutoStart");
            start.IsEnabled=Startup.Error==null;
            start.IsChecked=!reset && Startup.Enabled;
            StartupHint();
            UpdateThemeButtons();
            Label("FolderPath").Text=draft.Folder; Label("FolderPath").ToolTip=draft.Folder;
            Find<CheckBox>("AutoSave").IsChecked=draft.AutoSave;
            Find<CheckBox>("PinCopy").IsChecked=draft.PinCopy;
            Find<CheckBox>("PreviewToggle").IsChecked=draft.Preview;
            Find<CheckBox>("Magnifier").IsChecked=draft.Magnifier;
            Find<CheckBox>("TrayClose").IsChecked=draft.MinimizeOnClose;
            Find<CheckBox>("RecCursor").IsChecked=draft.Cursor;
            Find<CheckBox>("RecCountdown").IsChecked=draft.Countdown;
            Find<CheckBox>("RecSound").IsChecked=draft.SystemSound;
            Find<CheckBox>("RecMic").IsChecked=draft.Mic;
            Labels(); UpdateKeys();
        }
        internal void Configure(int tab)
        {
            draft=current.Copy(); Startup.Refresh();
            Page("Preferences"); Fill(); Tab(tab);
        }
        internal void Tab(int tab)
        {
            CancelListen();
            activeTab=tab;
            string[] tabs={"GeneralTab","MovieTab","KeysTab"};
            string[] panels={"General","Movie","KeysPanel"};
            for(int i=0;i<tabs.Length;i++) {
                StyleSeg(Btn(tabs[i]),tab==i);
                Visible(panels[i],tab==i);
            }
        }
        void UpdateKeys()
        {
            if (draft==null || conflicts==null) return;
            for(int i=0;i<keyButtons.Length;i++) {
                if (keyButtons[i]==null) continue;
                bool clash=conflicts[i] && current.HotKeys[i]==draft.HotKeys[i];
                keyButtons[i].Content=keyIndex==i?"按下新组合…":Prefs.Caption(draft.HotKeys[i])+(clash?" · 冲突":"");
                keyButtons[i].Background=keyIndex==i?Res("Accent"):clash?Res("DangerSoft"):Res("SurfaceInput");
                keyButtons[i].BorderBrush=keyIndex==i?Res("Accent"):clash?Res("DangerText"):Res("SurfaceCardBorder");
                keyButtons[i].Foreground=keyIndex==i?Brushes.White:clash?Res("DangerText"):Res("LabelPrimary");
            }
            KeyTip(KeyInstructions,false);
        }
        void KeyTip(string value,bool warning)
        {
            Label("KeyTip").Text=value;
            Label("KeyTip").Foreground=warning?Res("DangerText"):Res("LabelSecondary");
        }
        void Listen(int index)
        {
            if (keyIndex==index) { CancelListen(); return; }
            if(keyIndex<0) Listening(true);
            keyIndex=index; UpdateKeys();
        }
        void CancelListen()
        {
            if(keyIndex<0) return;
            keyIndex=-1;
            Listening(false); UpdateKeys();
        }
        void HandleShortcut(Key key)
        {
            if(key==Key.Escape) { CancelListen(); return; }
            if(key==Key.LeftAlt || key==Key.RightAlt || key==Key.LeftShift || key==Key.RightShift ||
                key==Key.LeftCtrl || key==Key.RightCtrl || key==Key.LWin || key==Key.RWin) return;
            Keys k=(Keys)KeyInterop.VirtualKeyFromKey(key);
            if((Keyboard.Modifiers&ModifierKeys.Control)!=0) k|=Keys.Control;
            if((Keyboard.Modifiers&ModifierKeys.Alt)!=0) k|=Keys.Alt;
            if((Keyboard.Modifiers&ModifierKeys.Shift)!=0) k|=Keys.Shift;
            if(key==Key.Back || key==Key.Delete) k=Keys.None;
            if (!Prefs.Valid(k)) { KeyTip("请用 Ctrl 或 Alt 搭配字母、数字、~，或选择 F1 – F11，避开常用编辑快捷键。",true); return; }
            if(k!=Keys.None) {
                for (int i=0;i<keyButtons.Length;i++) if(i!=keyIndex && draft.HotKeys[i]==k) {
                    KeyTip("这个组合已用于「"+Prefs.Names[i]+"」，请换一组。",true); return;
                }
            }
            draft.HotKeys[keyIndex]=k;
            CancelListen();
        }
        void BuildHelp()
        {
            string[] titles={"截图置顶","浮窗操作","标注与取色","屏幕录制","开机自动启动","文件与隐私"};
            string[] tips={
                "框选后，点图片旁的「置顶」或按 P，就能悬浮在桌面。先复制也没关系：预览和最近捕获中都能置顶。",
                "拖动移动，滚轮缩放，Ctrl + 滚轮调透明度。双击收成小图。右键可拼接多张图或开启鼠标穿透，在主面板恢复交互。",
                "F 全屏，框选前按 C 取色。选好后按 Enter 复制，O 识字，Ctrl + S 保存。Tab 隐藏工具栏，Esc 取消。",
                "框选后选择音源，点击开始。用悬浮条暂停或停止，再次按录屏快捷键也可结束。录制时请勿切换显示器。",
                "在设置 → 常规中开启并保存。登录 Windows 后只在托盘运行。若未启动，请检查系统的启动应用设置。移动程序后可在此更新位置，卸载前请先关闭此选项。",
                "录屏自动保存，截图默认只留在本次会话。退出前请保存需要的图片。剪贴板内容由系统管理。"
            };
            var stack=Find<StackPanel>("GuideBody");
            var cardStyle=(Style)Window.FindResource("GroupCard");
            for(int i=0;i<titles.Length;i++) {
                var card=new Border { Style=cardStyle, Padding=new Thickness(14,11,14,11), Margin=new Thickness(0,0,0,9) };
                var inner=new StackPanel();
                var title=new TextBlock { Text=titles[i], FontSize=13, FontWeight=FontWeights.SemiBold };
                title.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
                var text=new TextBlock { Text=tips[i], TextWrapping=TextWrapping.Wrap, FontSize=12.5, LineHeight=19.5, Margin=new Thickness(0,4,0,0) };
                text.SetResourceReference(TextBlock.ForegroundProperty,"LabelSecondary");
                inner.Children.Add(title); inner.Children.Add(text);
                card.Child=inner;
                stack.Children.Add(card);
            }
        }
    }
}
