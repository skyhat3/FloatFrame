using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using System.Windows.Forms.Integration;
using Wpf=System.Windows;

namespace FloatFrame
{
    internal sealed partial class Selector
    {
        internal void MouseAt(int msg,int x,int y) {
            Native.SendMessage(Handle,msg,new IntPtr(msg==0x202?0:1),new IntPtr((x&65535)|(y<<16)));
        }
        internal void DragBox(Rectangle box) {
            MouseAt(0x200,box.Left,box.Top);
            MouseAt(0x201,box.Left,box.Top);
            MouseAt(0x200,box.Left+box.Width/2,box.Top+box.Height/2);
            MouseAt(0x200,box.Right,box.Bottom);
            MouseAt(0x202,box.Right,box.Bottom);
        }
        internal void ClickIcon(string id) {
            var rect=cells.First(c=>c.Id==id).Rect;
            int x=rect.X+rect.Width/2,y=rect.Y+rect.Height/2;
            MouseAt(0x201,x,y);
            if(!IsDisposed) MouseAt(0x202,x,y);
        }
        internal void Aim(Point where) { mouse=where; ChangeHover(""); Invalidate(); }
        internal void RenderForCheck(string file) {
            using(var b=new Bitmap(Width,Height))
            using(var g=Graphics.FromImage(b)) {
                OnPaint(new PaintEventArgs(g,new Rectangle(Point.Empty,b.Size)));
                b.Save(file,ImageFormat.Png);
            }
        }
        internal Rectangle ButtonAt(string id) { return cells.First(c=>c.Id==id).Rect; }
        internal void SetTool(string id) { ActionFor(id); }
        internal void SetCrop(Rectangle rect) { selection=rect; Reflow(); }
        internal bool CheckToolBounds() {
            bool good=mode!=Mode.Snip || (cells.Count(c=>c.Id=="pin")==1 && (pinBadge.IsEmpty ?
                toolbar.Contains(ButtonAt("pin")) : !pinBadge.IntersectsWith(Map(selection)) && !pinBadge.IntersectsWith(toolbar) &&
                (palette.IsEmpty || !pinBadge.IntersectsWith(palette))));
            return good && cells.All(c=>barScreen.Contains(c.Rect)) && !toolbar.IsEmpty && barScreen.Contains(toolbar) &&
                   (palette.IsEmpty || barScreen.Contains(palette));
        }
        internal void Key(Keys key) { var m=new Message(); ProcessCmdKey(ref m,key); }
    }

    internal static partial class Checks
    {
        static void EditorVisuals()
        {
            var screen=new Rectangle(0,0,960,540);
            using(var sel=new Selector(Board.Snapshot(),screen,Mode.Snip,new Prefs())) {
                sel.Aim(new Point(602,287));
                sel.RenderForCheck("lens.png");
                sel.SetCrop(new Rectangle(46,112,868,329));
                sel.SetTool("arrow");
                sel.RenderForCheck("selection.png");
                Assert(sel.CheckToolBounds(),"Editor tools and palette stay on screen");
                sel.SetCrop(new Rectangle(1,1,70,62)); Assert(sel.CheckToolBounds(),"Tiny top-left selection");
                sel.SetCrop(new Rectangle(928,480,32,60)); Assert(sel.CheckToolBounds(),"Tiny bottom-right selection");
                sel.SetTool("move");
                sel.SetCrop(Board.Ticket);
                sel.RenderForCheck("pin-side.png");
                Assert(sel.ButtonAt("pin").Left>Board.Ticket.Right,"Dedicated pin control outside right edge");
                var atRight=new Rectangle(701,43,250,232);
                sel.SetCrop(atRight); Assert(sel.ButtonAt("pin").Right<atRight.Left,"Dedicated pin control switches to left edge");
                sel.SetCrop(screen); Assert(sel.Toolbar.Contains(sel.ButtonAt("pin")),"Fullscreen pin control docks in the toolbar");
                sel.RenderForCheck("pin-fullscreen.png");
                sel.Key(Keys.Tab); Assert(sel.Toolbar.IsEmpty,"Hidden toolbar hides pin control");
                sel.Key(Keys.Tab); Assert(sel.CheckToolBounds(),"Show restores a single reachable pin button");
                Random rng=new Random(4123);
                for(int i=0;i<250;i++) {
                    sel.Zoom=new[]{1f,1.25f,1.5f,2f}[i%4];
                    int x=rng.Next(955),y=rng.Next(535);
                    sel.SetCrop(new Rectangle(x,y,rng.Next(1,961-x),rng.Next(1,541-y)));
                    if(i%3==0) sel.SetTool("rect");
                    if(!sel.CheckToolBounds()) throw new Exception("Unreachable button: "+sel.Selected+" at "+sel.Zoom);
                }
                Assert(true,"250 additional crops: one visible pin control, no side badge overlap");
            }
            using(var sel=new Selector(Board.Snapshot(),screen,Mode.Video,new Prefs())) {
                sel.SetCrop(new Rectangle(47,112,866,327));
                sel.RenderForCheck("video-area.png"); Assert(sel.CheckToolBounds(),"Recorder tools stay visible");
            }
            using(var sel=new Selector(Board.Snapshot(),screen,Mode.Edit,new Prefs())) {
                sel.SetTool("pen"); sel.RenderForCheck("pin-editor.png");
                Assert(sel.CheckToolBounds(),"Pin editor toolbar and scaled source");
            }
            foreach(Mode m in new[]{Mode.Snip,Mode.Edit,Mode.Video}) {
                int passed=0;
                using(var sel=new Selector(Board.Snapshot(),screen,m,new Prefs())) {
                    if(m!=Mode.Video) sel.SetTool("rect");
                    foreach(float scale in new[]{1f,1.25f,1.5f,1.75f,2f,2.5f}) {
                        sel.Zoom=scale;
                        foreach (Rectangle spot in new[]{new Rectangle(0,0,960,540),new Rectangle(0,0,240,80),new Rectangle(880,470,80,70),new Rectangle(312,165,230,152)}) {
                            sel.SetCrop(spot);
                            if(sel.CheckToolBounds()) passed++;
                        }
                    }
                }
                Assert(passed==24,"Toolbar layout "+m+" across 24 scale / position cases");
            }
        }
        static void Live()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            var app=new Wpf.Application {ShutdownMode=Wpf.ShutdownMode.OnExplicitShutdown};
            WindowsFormsHost.EnableWindowsFormsInterop();
            string path=Path.Combine(Environment.CurrentDirectory,"test-live.xml");
            var prefs=new Prefs { Folder=Path.Combine(Environment.CurrentDirectory,"live"),Countdown=false,
                AutoSave=false,PinCopy=false,SystemSound=false,Mic=false,Cursor=false };
            for (int i=0;i<prefs.HotKeys.Length;i++) prefs.HotKeys[i]=Keys.None;
            prefs.HotKeys[0]=Keys.Control|Keys.Alt|Keys.Shift|Keys.F8;
            prefs.HotKeys[1]=Keys.Control|Keys.Oem3;
            prefs.Save(path);
            Exception failure=null;
            using (var desk=new Desk(app,path,Desk.CheckArea,Desk.InMemoryClipboard)) {
                var limit=new DispatcherTimer { Interval=TimeSpan.FromSeconds(25) };
                limit.Tick+=delegate { limit.Stop(); failure=new TimeoutException("GUI test deadline"); desk.Dispose(); app.Shutdown(); };
                app.DispatcherUnhandledException+=delegate(object s,DispatcherUnhandledExceptionEventArgs e) {
                    e.Handled=true; failure=e.Exception; Console.WriteLine("Dispatcher error: "+failure); desk.Dispose(); app.Shutdown();
                };
                app.Startup+=async delegate {
                    limit.Start();
                    try { await desk.LiveSuite(); }
                    catch(Exception ex) { failure=ex; }
                    finally { limit.Stop(); desk.Dispose(); app.Shutdown(); }
                };
                app.Run();
            }
            if(failure!=null) throw new Exception("Live test failed",failure);
        }
    }

    internal sealed partial class Desk
    {
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp);
        static void Assert(bool ok,string msg) { Checks.Assert(ok,msg); }
        static async Task Until(Func<bool> test,string label,int timeout=3500)
        {
            var wait=Stopwatch.StartNew();
            while(!test() && wait.ElapsedMilliseconds<timeout) await Task.Delay(22);
            Assert(test(),label);
        }
        static void VisibleBoard(Board window)
        {
            var b=window.Bounds;
            if (b.Width!=960 || b.Height!=540) throw new Exception("Unexpected test size "+b);
            foreach(int row in new[]{10,120,265,365,525})
                foreach(int col in new[]{10,210,360,540,790,950})
                    if(WindowFromPoint(new Point(b.X+col,b.Y+row))!=window.Handle)
                        throw new Exception("Test board is not unobstructed; refusing to capture other windows.");
        }
        internal static Rectangle CheckArea()
        {
            var board=Application.OpenForms.OfType<Board>().Single();
            VisibleBoard(board); return board.Bounds;
        }
        static int writes;
        static Color copiedPixel;
        internal static void InMemoryClipboard(Bitmap shot)
        {
            using(var png=new MemoryStream())
            using(var copy=Pictures.Unpack(Pictures.Pack(shot,png))) {
                copiedPixel=copy.GetPixel(10,10);
                writes++;
            }
        }
        void ClickPreview()
        {
            var button=preview.PinButton;
            var h=preview.Handle;
            var point=new IntPtr(button.Left+button.Width/2+((button.Top+button.Height/2)<<16));
            Native.SendMessage(h,0x0201,(IntPtr)1,point);
            Native.SendMessage(h,0x0202,IntPtr.Zero,point);
        }
        static void SnapshotBoard(Board window,string name)
        {
            Native.DwmFlush();
            using(var image=Native.Capture(window.Bounds)) image.Save(name,ImageFormat.Png);
        }
        internal async Task LiveSuite()
        {
            Start(true);
            await Task.Delay(320);
            Assert(!home.Window.IsVisible && tray.Visible && registered[1] && selector==null && recorder==null,"Tray login registers hotkeys without a dashboard or automatic capture");
            CommandFor("home");
            await Task.Delay(160);
            Assert(home.Window.IsVisible && home.Window.IsLoaded && tray.Visible,"Real WPF dashboard and tray started");
            Console.WriteLine("DPI "+Native.ScaleAt(Native.Mouse)+" desktop "+Native.Desktop);
            Assert(!failed[0] && registered[0] && !failed[1] && registered[1],"Global hotkeys registered, including Ctrl + ~");
            FillTray(); FillTray(); Assert(trayMenu.Items.Count>=10,"Tray menu rebuild");
            Assert(trayMenu.Items.Cast<ToolStripItem>().Count(x=>x.Text=="截图")==1 &&
                !trayMenu.Items.Cast<ToolStripItem>().Any(x=>x.Text=="快速贴图"),"Tray has a single screenshot entry");
            home.Configure(2);
            home.Btn("Back").RaiseEvent(new Wpf.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            home.Hide(); await Task.Delay(120);
            Assert(!home.Window.IsVisible,"Hide instead of exit");
            using(var test=new Board()) {
                test.Show(); test.Activate();
                await Task.Delay(240);
                Native.DwmFlush();
                VisibleBoard(test);
                var region=test.Bounds;
                var bitmap=Native.Capture(region);
                var head=bitmap.GetPixel(810,194); var foot=bitmap.GetPixel(810,390);
                Console.WriteLine("Board pixels: "+head+" "+foot);
                Assert(head.B>170 && head.R>240 && head.G>225 && foot.R<70 && foot.B>80,"Actual desktop capture: sun above mountains, correct orientation and colors");
                bitmap.Save("board.png",ImageFormat.Png);
                Prepare();
                ShowSelector(bitmap,region,Mode.Snip,false,null,new List<Rectangle>(),true);
                await Task.Delay(150);
                Assert(selector.Bounds==region,"Selector uses physical desktop pixels");
                selector.DragBox(Board.Ticket);
                await Until(()=>pins.Count==1,"Mouse-up directly pins screenshot");
                Assert(history.Count==1 && pins[0].Picture.Image.Size==Board.Ticket.Size && pins[0].TopMost,"Correct crop and topmost flag");
                Assert((Native.GetWindowLongPtr(pins[0].Handle,-20).ToInt64()&8)!=0,"Native WS_EX_TOPMOST style");
                var pin=pins[0]; Dismiss();
                Assert(pin.Left==region.Left+Board.Ticket.Left-1 && pin.Top==region.Top+Board.Ticket.Top-1,"Placed at original pixels");
                var center=new Point(region.Left+600,region.Top+210);
                pin.SetZoom(.78,center);
                Assert(Math.Abs(pin.Width-(Board.Ticket.Width*.78+2))<2,"Pin zoom");
                pin.SetAlpha(.55); Assert(Math.Abs(pin.Opacity-.55)<.01,"Pin opacity");
                pin.SetAlpha(1);
                pin.Act("mini"); int mini=pin.Width; pin.Act("mini");
                Assert(mini<pin.Width && Math.Abs(pin.Magnification-.78)<.01,"Double-click miniature and restore");
                pin.Act("through");
                Assert(Locked && (Native.GetWindowLongPtr(pin.Handle,-20).ToInt64()&0x20)!=0,"Click-through enabled");
                TogglePins();
                Assert(!Locked && (Native.GetWindowLongPtr(pin.Handle,-20).ToInt64()&0x20)==0,"Main control restores mouse input");
                Dismiss();
                pin.Act("rotate"); Assert(pin.Picture.Image.Size==new Size(320,405),"Rotate on a separate image");
                pin.Act("rotate");pin.Act("rotate");pin.Act("rotate");
                pin.SetZoom(.68,center);
                pin.Location=new Point(region.Left+559,region.Top+141);
                pin.ShowShelf();
                await Task.Delay(110);
                SnapshotBoard(test,"pin-on-desktop.png");
                var other=new Entry(Board.Snapshot());
                Add(other); Place(other,center,true);
                Assert(pins.Count==2 && home.Btn("JoinMenu").Visibility==Wpf.Visibility.Visible,"Multiple pins expose the join menu");
                pins[1].Close();
                var newrow=history.First(); history.Remove(newrow); Release(newrow); home.SetRecent(history);
                TogglePins(); Assert(!pin.Visible,"Hide all pins");
                TogglePins(); Assert(pin.Visible,"Show pins again");
                pin.Close();
                Assert(pins.Count==0 && history.Count==5,"Closing a pin keeps bounded history");
                await Task.Delay(90);
                VisibleBoard(test);
                PostMessage(keyWindow,0x0312,(IntPtr)701,(IntPtr)((192<<16)|2));
                await Until(()=>selector!=null && selector.Visible,"Ctrl + ~ WM_HOTKEY dispatch from hidden main window opens snip");
                await Task.Delay(120);
                selector.DragBox(new Rectangle(46,112,868,329));
                Assert(selector.CheckToolBounds(),"Live toolbar positioning");
                selector.Key(Keys.Tab); Assert(selector.Toolbar.IsEmpty,"Tab hides editing controls");
                selector.Key(Keys.Tab); Assert(!selector.Toolbar.IsEmpty,"Tab brings back editing controls");
                selector.ClickIcon("arrow");
                selector.DragBox(new Rectangle(387,184,-95,65));
                selector.ClickIcon("rect"); selector.DragBox(new Rectangle(192,289,116,55));
                selector.ClickIcon("undo"); selector.ClickIcon("redo");
                selector.ClickIcon("number"); selector.DragBox(new Rectangle(370,314,0,0));
                selector.Aim(new Point(760,190)); selector.Refresh();
                await Task.Delay(80);
                SnapshotBoard(test,"markup-live.png");
                PostMessage(selector.Handle,0x0100,(IntPtr)Keys.P,IntPtr.Zero);
                await Until(()=>pins.Count==1,"P after capture pins the annotated result");
                Assert(pins[0].Picture.Image.GetPixel(192-46,311-112).R>220 && pins[0].Picture.Image.GetPixel(192-46,311-112).G<120,"Live rectangle exported with correct offset");
                pins[0].Picture.Image.Save("marked-pin.png",ImageFormat.Png);
                pins[0].Close();
                await Task.Delay(100);
                VisibleBoard(test);
                Prepare();
                ShowSelector(Native.Capture(region),region,Mode.Snip,false,null,null);
                await Task.Delay(80);
                selector.DragBox(new Rectangle(150,112,330,224));
                var originalPos=selector.Toolbar.Location;
                var grip=selector.ButtonAt("grip");
                selector.DragBox(new Rectangle(grip.X+10,grip.Y+6,48,-92));
                Assert(selector.Toolbar.X==originalPos.X+48 && selector.Toolbar.Y==originalPos.Y-92,"Toolbar can be dragged away from target");
                var target=selector;
                PostMessage(target.Handle,0x0100,(IntPtr)Keys.Escape,IntPtr.Zero);
                PostMessage(target.Handle,0x0101,(IntPtr)Keys.Escape,IntPtr.Zero);
                await Until(()=>selector==null && !pending,"Real Esc key dispatch exits selection");
                Assert(pins.Count==0 && history.Count==6,"Cancelled capture has no side effects");
                await Task.Delay(90); VisibleBoard(test);
                home.Btn("Snip").RaiseEvent(new Wpf.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                await Until(()=>selector!=null && selector.Visible,"Unified home screenshot button opens selector");
                selector.DragBox(Board.Ticket);
                await Task.Delay(70);
                Assert(pins.Count==0 && selector!=null && selector.ButtonAt("pin").Left>Board.Ticket.Right,"Mouse release waits for explicit pin by image");
                selector.Aim(new Point(780,105)); selector.Refresh();
                await Task.Delay(80);
                SnapshotBoard(test,"side-live.png");
                selector.ClickIcon("pin");
                await Until(()=>pins.Count==1 && !pending,"Side pin click creates exactly one floating window");
                Assert(pins[0].Picture.Image.Size==Board.Ticket.Size && (Native.GetWindowLongPtr(pins[0].Handle,-20).ToInt64()&8)!=0,"Side action uses original crop at native resolution and actual topmost style");
                pins[0].Close(); Dismiss();
                await Task.Delay(90); VisibleBoard(test);
                Prepare(); ShowSelector(Native.Capture(region),region,Mode.Snip,false,null,null);
                await Task.Delay(90);
                selector.DragBox(new Rectangle(481,115,429,320));
                int beforeHistory=history.Count; int priorWrites=writes;
                selector.Key(Keys.Enter);
                await Until(()=>preview!=null && preview.Visible && selector==null,"Enter copies and presents a nonactivating screenshot preview");
                var captured=history[0];
                Assert(writes==priorWrites+1 && captured==preview.Origin && captured.Image.GetPixel(10,10)==copiedPixel,"Preview and memory clipboard use the same captured frame");
                Assert((Native.GetWindowLongPtr(preview.Handle,-20).ToInt64()&0x08000000)!=0,"Preview does not steal focus");
                using(var b=new Bitmap(preview.Width,preview.Height)) {
                    preview.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
                    b.Save("preview-live.png",ImageFormat.Png);
                }
                ClickPreview();
                await Until(()=>preview==null && pins.Count==1,"Preview pin button creates a topmost window");
                Assert(history.Count==beforeHistory+1 && pins[0].Picture==captured && captured.Image.Size==new Size(429,320) && writes==priorWrites+1,"No second crop, thumbnail downsampling, history duplication or clipboard rewrite");
                Assert(pins[0].Left==region.Left+480 && pins[0].Top==region.Top+114,"Preview pin returns to original screen location");
                pins[0].Close(); Dismiss();
                cfg.Preview=false;
                Copy(captured,true);
                Assert(preview==null && writes==priorWrites+2,"Preview can be disabled without breaking copy");
                cfg.Preview=true; Dismiss();
                string pngFile=Path.Combine(Environment.CurrentDirectory,"preview-saved.png");
                Pictures.SavePng(captured.Image,pngFile,true);
                Offer(captured,new Rectangle(region.Location,captured.Image.Size),"截图已保存",pngFile);
                ClickPreview();
                Assert(pins.Count==1 && pins[0].Picture==captured,"Pin from saved screenshot preview");
                pins[0].Close(); Dismiss();
                Offer(captured,region,"截图已复制");
                Prepare();
                Assert(preview==null,"Subsequent capture dismisses old preview first");
                Cancel(false,null);
                await Task.Delay(90); VisibleBoard(test);
                Prepare();
                ShowSelector(Native.Capture(region),region,Mode.Snip,false,null,null);
                await Task.Delay(100);
                selector.Key(Keys.F);
                Assert(selector.Selected.Size==region.Size && selector.Toolbar.Contains(selector.ButtonAt("pin")),"F moves pin control into the toolbar at fullscreen");
                selector.ClickIcon("pin");
                await Until(()=>pins.Count==1 && !pending,"Fullscreen docked pin works");
                Assert(pins[0].Picture.Image.Size==region.Size && pins[0].TopMost,"Fullscreen pin keeps the whole original and stays above other windows");
                pins[0].Close(); Dismiss();
                await Task.Delay(80);
                VisibleBoard(test);
                Prepare(); ShowSelector(Native.Capture(region),region,Mode.Snip,false,null,null);
                await Task.Delay(80);
                selector.DragBox(new Rectangle(198,120,580,304));
                selector.ClickIcon("text");
                selector.DragBox(new Rectangle(218,140,0,0));
                var input=selector.Controls.OfType<TextBox>().Single();
                input.Text="文字标注\r\nFLOAT";
                selector.Key(Keys.Enter);
                selector.ClickIcon("pin");
                await Until(()=>pins.Count==1,"Text entry commits, toolbar pin button works");
                int redCount=0;
                var result=pins[0].Picture.Image;
                for(int x=15;x<152;x++) for(int y=20;y<90;y++) {
                    var c=result.GetPixel(x,y); if(c.R>215 && c.B<152 && c.G<152) redCount++;
                }
                Assert(redCount>80,"Text pixels flattened into captured bitmap");
                var toEdit=pins[0];
                toEdit.Hide(); Prepare();
                ShowSelector((Bitmap)result.Clone(),region,Mode.Edit,false,toEdit,null);
                await Task.Delay(90);
                selector.DragBox(new Rectangle(300,205,215,100));
                selector.ClickIcon("check");
                await Until(()=>!pending && toEdit.Visible,"Pin editor applies to the original floating window");
                Assert(toEdit.Picture.Image.Size==new Size(215,100),"Re-crop preserves original pixel scale");
                toEdit.Close(); Dismiss(); await Task.Delay(100);
                CommandFor("delay3");
                await Until(()=>countdown!=null,"Delay countdown shown");
                countdown.Close();
                await Until(()=>countdown==null && !pending && selector==null,"Cancel delayed screenshot without capturing");
                await Task.Delay(70);
                VisibleBoard(test);
                Prepare();
                ShowSelector(Native.Capture(region),region,Mode.Video,false,null,null);
                await Task.Delay(100);
                selector.DragBox(new Rectangle(0,0,960,540));
                Assert(selector.Selected==new Rectangle(0,0,960,540),"Selected test recording region");
                selector.ClickIcon("record");
                await Until(()=>recorder!=null && recorder.State==RecorderState.Running,"Actual H264 recording started");
                Assert(!cfg.Mic && !cfg.SystemSound && bar.Visible,"Silent opt-in controls, HUD visible");
                Assert(rim!=null && rim.Visible && !rim.Region.IsVisible(30,30) && rim.Region.IsVisible(1,1),"Recording outline is hollow");
                VisibleBoard(test);
                test.Animate();
                var capture=recorder;
                using(var b=new Bitmap(bar.Width,bar.Height)) {
                    bar.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
                    b.Save("hud-live.png",ImageFormat.Png);
                }
                Console.WriteLine("HUD capture excluded: "+bar.Excluded);
                if(bar.Excluded) bar.Location=new Point(region.X+350,region.Y+26);
                await Task.Delay(1050);
                CommandFor("pause");
                await Until(()=>capture.State==RecorderState.Paused,"Pause recording");
                using(var b=new Bitmap(bar.Width,bar.Height)) {
                    bar.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
                    b.Save("hud-paused.png",ImageFormat.Png);
                }
                var frozen=capture.Duration;
                await Task.Delay(490);
                Assert(capture.Duration==frozen,"Time excludes paused interval");
                CommandFor("pause");
                await Until(()=>capture.State==RecorderState.Running,"Resume recording");
                await Task.Delay(1040);
                CommandFor("record");
                await Until(()=>recorder==null,"Global stop workflow finalized",6000);
                test.Freeze();
                Assert(capture.State==RecorderState.Done && !string.IsNullOrEmpty(capture.FinalPath) && File.Exists(capture.FinalPath),"MP4 committed to configured directory");
                Assert(history[0].IsMovie && !File.Exists(capture.TempPath) && rim==null && bar==null,"Video in recent captures; HUD, rim and temp path released");
                Console.WriteLine("Recorded "+capture.FinalPath+" frames="+capture.Frames+" time="+capture.Duration.TotalSeconds);
                Assert(capture.Frames>=14 && capture.Duration.TotalSeconds>=1.8 && capture.Duration.TotalSeconds<3.6,"Motion frames and active timing");
                File.Copy(capture.FinalPath,"live-recording.mp4",true);
                history[0].Image.Save("record-preview.png",ImageFormat.Png);
                Dismiss(); test.Close();
            }
            home.Show();
            await Task.Delay(180);
            Assert(home.Window.IsVisible && !pending,"Dashboard can reopen after capture");
            Console.WriteLine("Live suite done.");
        }
    }
}
