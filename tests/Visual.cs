using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;

namespace FloatFrame
{
    internal static partial class Checks
    {
        static void Render(Dashboard ui,string file)
        {
            var visual=(FrameworkElement)ui.Window.Content;
            int w=(int)Math.Ceiling(ui.Window.Width),h=(int)Math.Ceiling(ui.Window.Height);
            visual.Measure(new Size(w,h)); visual.Arrange(new Rect(0,0,w,h)); visual.UpdateLayout();
            var image=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            image.Render(visual);
            var enc=new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(image));
            using(var stream=File.Create(file)) enc.Save(stream);
            Assert(new FileInfo(file).Length>10000,"Rendered "+file);
        }
        static void RenderForm(System.Windows.Forms.Form form,string file)
        {
            var handle=form.Handle;
            if (handle==IntPtr.Zero) throw new Exception("No handle for "+file);
            using(var bmp=new System.Drawing.Bitmap(form.Width,form.Height)) {
                form.DrawToBitmap(bmp,new System.Drawing.Rectangle(0,0,form.Width,form.Height));
                bmp.Save(file,System.Drawing.Imaging.ImageFormat.Png);
            }
            Assert(new FileInfo(file).Length>1500,"Rendered "+file);
        }
        static void Visual()
        {
            var prefs=new Prefs { Folder=@"D:\Pictures\浮帧", Theme="light" };
            var ui=new Dashboard(prefs,null);
            ui.Startup=new StartupLink(Path.Combine(Environment.CurrentDirectory,"sample-startup"),typeof(Checks).Assembly.Location);
            ui.Run=s=>Console.WriteLine("Operation "+s);
            ui.Listening=b=>{};
            ui.Save=p=>true;
            Assert(ui.Window.Height==262 && ui.Find<Grid>("History").Visibility==Visibility.Collapsed && ui.Window.FindName("Quick")==null,"Compact two-action window has no empty gallery or separate quick button");
            string dispatch=null;
            ui.Run=s=>dispatch=s;
            ui.Btn("Snip").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(dispatch=="snip" && ui.Label("SnipKey").Text=="Ctrl + ~","Main action starts unified screenshot mode");
            Render(ui,"home.png");
            ui.Configure(0); Render(ui,"general.png");
            var toggle=ui.Find<CheckBox>("AutoStart");
            Assert(toggle.IsEnabled && toggle.IsChecked==false && toggle.ActualHeight>=25,"Startup is off by default and reachable");
            toggle.IsChecked=true;
            Render(ui,"startup.png");
            var tip=ui.Label("StartupHint");
            Assert(tip.TranslatePoint(new Point(0,tip.ActualHeight),ui.Btn("SavePrefs")).Y < -8,"Startup explanation clears footer");
            ui.Btn("Discard").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ui.Configure(0);
            Assert(toggle.IsChecked==false && !File.Exists(ui.Startup.FileName),"Discard never creates a link");
            ui.Configure(1); Render(ui,"recording.png");
            ui.Configure(2); Render(ui,"shortcuts.png");
            ui.Btn("Help").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Render(ui,"guide.png");
            ui.Btn("Back").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (File.Exists("text-input.png")) {
                using(var pic=Board.Snapshot())
                using(var ticket=pic.Clone(Board.Ticket,pic.PixelFormat))
                using(var scene=pic.Clone(new System.Drawing.Rectangle(481,115,429,320),pic.PixelFormat)) {
                    var previewEntry=new Entry(scene);
                    ui.SetRecent(new[]{previewEntry,new Entry(pic,"test.mp4","00:02"),new Entry(ticket),new Entry(pic)});
                    ui.State(3,false,false,false);
                    Render(ui,"history.png");
                    Assert(ui.Window.Height==416 && ui.Find<Grid>("History").Visibility==Visibility.Visible,"History expands when populated");
                    var grid=ui.Find<System.Windows.Controls.Primitives.UniformGrid>("Recent");
                    var info=(Grid)((Grid)grid.Children[0]).Children[1];
                    string recent=null;
                    ui.Item=(e,action)=>recent=action;
                    var pin=(Button)info.Children[1];
                    pin.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert(recent=="pin","Per-image pin action dispatches directly");
                    ui.Btn("Fold").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Render(ui,"folded.png");
                    Assert(ui.Window.Height==309 && grid.Visibility==Visibility.Collapsed,"Recent gallery collapses to one line");
                    ui.Btn("Fold").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert(ui.Window.Height==416 && grid.Visibility==Visibility.Visible,"Recent gallery can be expanded");
                    ui.SetRecent(new Entry[0]);
                    Assert(ui.Window.Height==262 && ui.Find<Grid>("History").Visibility==Visibility.Collapsed,"Clearing history restores compact height");
                    // Offline floating surface samples
                    Theme.SetMode("light");
                    using(var card=new ShotPreview(previewEntry,"截图已复制",new System.Drawing.Point(100,100),()=>{},null))
                        RenderForm(card,"preview-sample-light.png");
                    Theme.SetMode("dark");
                    using(var card=new ShotPreview(previewEntry,"截图已复制",new System.Drawing.Point(100,100),()=>{},null))
                        RenderForm(card,"preview-sample-dark.png");
                    using(var toast=new Toast("已置顶贴图","滚轮缩放 · Ctrl + 滚轮调透明度",false,null))
                        RenderForm(toast,"toast-sample.png");
                    Theme.SetMode("light");
                }
            }
            // Live Dark Theme switching & Discard revert
            ui.Configure(0);
            ui.Btn("ThemeDark").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(Theme.IsDark,"Clicking Dark previews dark theme");
            Render(ui,"general-dark.png");
            ui.Btn("Discard").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!Theme.IsDark,"Discard reverts previewed theme");
            ui.Configure(0);
            ui.Save=p=>{ ui.Refresh(p,new bool[p.HotKeys.Length]); return true; };
            ui.Btn("ThemeDark").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ui.Btn("SavePrefs").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(Theme.IsDark,"Saving dark theme keeps dark active");
            Render(ui,"home-dark.png");
            ui.Configure(2);
            Render(ui,"shortcuts-dark.png");
            ui.Closing=true;
            ui.Window.Close();
        }
    }
}
