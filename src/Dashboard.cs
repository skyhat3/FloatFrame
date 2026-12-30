using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using WF=System.Windows.Forms;
using Drawing=System.Drawing;
using Keys=System.Windows.Forms.Keys;
using WImage=System.Windows.Controls.Image;
using WPath=System.Windows.Shapes.Path;

namespace FloatFrame
{
    internal sealed partial class Dashboard
    {
        internal readonly Window Window;
        internal Action<string> Run;
        internal Action<Entry,string> Item;
        internal Action<string[]> Photos;
        internal Func<Prefs,bool> Save;
        internal Action<bool> Listening;
        internal bool Closing;
        Prefs current;
        bool[] conflicts;
        List<Entry> gallery=new List<Entry>();
        int page,activeTab;
        bool folded,isRecording;
        readonly string[] pages={"Home","Preferences","Guide","ReaderPage"};
        readonly Dictionary<Entry,ImageSource> thumbs=new Dictionary<Entry,ImageSource>();
        internal T Find<T>(string name) where T:class { return (T)Window.FindName(name); }
        internal Button Btn(string name) { return Find<Button>(name); }
        internal TextBlock Label(string name) { return Find<TextBlock>(name); }
        internal static Brush Color(string hex)
        {
            var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex); b.Freeze(); return b;
        }
        Brush Res(string key) { return (Brush)Window.FindResource(key); }
        void Bind(string button,Action action) { Btn(button).Click+=delegate { action(); }; }
        void Visible(string name,bool show) { Find<FrameworkElement>(name).Visibility=show?Visibility.Visible:Visibility.Collapsed; }
        bool On(string name) { return Find<FrameworkElement>(name).Visibility==Visibility.Visible; }
        internal Dashboard(Prefs options,Drawing.Icon logo)
        {
            Theme.SetMode(options.Theme);
            using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("Home.xaml"))
                Window=(Window)XamlReader.Load(source);
            Theme.Apply(Window);
            if (logo!=null) Window.Icon=Imaging.CreateBitmapSourceFromHIcon(logo.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            Find<Grid>("TitleBar").MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(e.LeftButton==MouseButtonState.Pressed) Window.DragMove();
            };
            Window.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e) {
                if (!Closing) {
                    e.Cancel=true;
                    Window.Dispatcher.BeginInvoke(new Action(()=>Run("close")));
                }
            };
            Window.Activated+=delegate { if (!Closing) Window.Topmost=true; };
            Window.Deactivated+=delegate { if(keyIndex>=0) CancelListen(); if(!Closing) Window.Topmost=false; };
            Window.PreviewKeyDown+=KeyDown;
            Window.DragEnter+=DragOver; Window.DragOver+=DragOver;
            Window.DragLeave+=delegate { Visible("DropHint",false); };
            Window.Drop+=Drop;
            Bind("Minimize",()=>Window.WindowState=WindowState.Minimized);
            Bind("Hide",()=>Run("close"));
            Bind("Back",()=>Page("Home"));
            Bind("Help",()=>Page(On("Guide")?"Home":"Guide"));
            Bind("Settings",()=>Configure(0));
            Bind("Snip",()=>Run("snip"));
            Bind("Record",()=>Run("record"));
            Bind("Paste",()=>Run("paste"));
            Bind("Toggle",()=>Run("toggle"));
            Bind("JoinMenu",()=>Menu(Btn("JoinMenu"),new[]{"从上到下拼接并复制","从左到右拼接并复制","-","关闭所有贴图"},
                i=>Run(new[]{"joinv","joinh","","clearpins"}[i])));
            Bind("Folder",()=>Run("folder"));
            Bind("ExitApp",()=>Run("exit"));
            Bind("CopyWords",()=>Run("words"));
            Bind("SnipMenu",()=>Menu(Btn("SnipMenu"),new[]{"全屏截图并复制","全屏截图并置顶","-","延时 3 秒截图","延时 5 秒截图","延时 10 秒截图"},
                i=>Run(new[]{"fullcopy","fullpin","","delay3","delay5","delay10"}[i])));
            Bind("RecMenu",()=>Menu(Btn("RecMenu"),new[]{"录制当前整个屏幕","框选录制区域","-","录屏设置…"},
                i=>{ if(i==3) Configure(1); else Run(i==0?"fullvideo":"record"); }));
            Bind("Clear",()=>Run("clear"));
            Bind("Fold",()=>{folded=!folded; Populate();});
            Bind("Prev",()=>{ page=Math.Max(0,page-1); Populate(); });
            Bind("Next",()=>{ page++; Populate(); });
            BindSettings();
            Refresh(options,new bool[options.HotKeys.Length]);
            Populate(); State(0,false,false,false); BuildHelp();
        }
        // The launcher only grows when there is something to show. Keep its
        // title bar in place unless the larger page would leave the work area.
        void FitPanel()
        {
            bool launcher=On("Home");
            double height=launcher?262+(gallery.Count==0?0:folded?47:154):586;
            const double width=508;
            double ww=SystemParameters.WorkArea.Width, wh=SystemParameters.WorkArea.Height;
            var handle=new WindowInteropHelper(Window).Handle;
            var source=PresentationSource.FromVisual(Window);
            double dpi=source!=null && source.CompositionTarget!=null ? source.CompositionTarget.TransformToDevice.M11:1;
            var desktop=Drawing.Rectangle.Empty;
            if(handle!=IntPtr.Zero && Window.IsLoaded && Window.WindowState==WindowState.Normal) {
                desktop=WF.Screen.FromHandle(handle).WorkingArea;
                ww=desktop.Width/dpi; wh=desktop.Height/dpi;
            }
            double factor=Math.Min(1,Math.Min(wh/height,ww/width));
            var body=(FrameworkElement)Window.Content;
            body.Width=width; body.Height=height;
            body.LayoutTransform=factor<1?(Transform)new ScaleTransform(factor,factor):Transform.Identity;
            Window.Width=width*factor; Window.Height=height*factor;
            if(!desktop.IsEmpty && Window.IsVisible) {
                Native.Rect r;
                if(Native.GetWindowRect(handle,out r)) {
                    var desired=new Drawing.Rectangle(r.Left,r.Top,(int)Math.Ceiling(Window.Width*dpi),(int)Math.Ceiling(Window.Height*dpi));
                    var fit=Native.InBounds(desktop,desired);
                    if(fit.Location!=desired.Location) Native.SetWindowPos(handle,IntPtr.Zero,fit.X,fit.Y,0,0,0x15);
                }
            }
        }
        internal void ApplyTheme(string mode)
        {
            Theme.SetMode(mode);
            Theme.Apply(Window);
            if (current!=null && conflicts!=null) Refresh(current,conflicts);
            ApplyRecordVisual(isRecording);
            if (On("Preferences")) { Tab(activeTab); UpdateThemeButtons(); UpdateKeys(); StartupHint(); }
            if (gallery.Count>0) Populate();
        }
        void ApplyRecordVisual(bool recording)
        {
            isRecording=recording;
            var rec=Btn("Record");
            var title=Label("RecTitle");
            var badge=Find<Border>("RecIconBadge");
            var outer=Find<System.Windows.Shapes.Ellipse>("RecOuterRing");
            var inner=Find<System.Windows.Shapes.Ellipse>("RecInnerDot");
            var pill=Find<Border>("RecKeyPill");
            var key=Label("RecKey");
            var divider=Find<Border>("RecMenuDivider");
            var chevron=Find<WPath>("RecMenuChevron");
            if (recording) {
                rec.Background=Res("RecordGradient");
                rec.BorderBrush=Res("AccentCardBorder");
                title.Foreground=Brushes.White;
                badge.Background=Color("#2BFFFFFF");
                outer.Stroke=Brushes.White;
                inner.Fill=Brushes.White;
                pill.Background=Res("KeycapOnAccentBg");
                key.Foreground=Brushes.White;
                divider.Background=Color("#26FFFFFF");
                chevron.Stroke=Brushes.White;
            } else {
                rec.Background=Res("SurfaceCard");
                rec.BorderBrush=Res("SurfaceCardBorder");
                title.Foreground=Res("LabelPrimary");
                badge.Background=Res("RecordSoft");
                outer.Stroke=Res("RecordAccent");
                inner.Fill=Res("RecordAccent");
                pill.Background=Res("KeycapBg");
                bool clash=conflicts!=null && conflicts[(int)Command.Record];
                key.Foreground=clash?Res("DangerText"):Res("LabelSecondary");
                divider.Background=Res("Separator");
                chevron.Stroke=Res("IconMutedBrush");
            }
        }
        void Page(string id)
        {
            CancelListen();
            if (id!="Preferences" && current!=null && Theme.Mode!=Theme.Normalize(current.Theme))
                ApplyTheme(current.Theme);
            foreach(string name in pages) Visible(name,name==id);
            Visible("Mark",id=="Home"); Visible("BackGroup",id!="Home");
            Visible("Settings",id!="Preferences");
            Label("PageTitle").Text=id=="Preferences"?"设置":id=="Guide"?"使用指南":"提取文字";
            if(id!="ReaderPage") Find<TextBox>("Words").Clear();
            FitPanel();
            Keyboard.ClearFocus();
        }
        internal void Show()
        {
            if (Window.WindowState==WindowState.Minimized) Window.WindowState=WindowState.Normal;
            if(!Window.IsVisible) Window.Show();
            if (!WF.Screen.AllScreens.Any(s=>{
                Native.Rect r; Native.GetWindowRect(new WindowInteropHelper(Window).Handle,out r);
                return Drawing.Rectangle.Intersect(s.WorkingArea,r.Bounds).Width>=100 && Drawing.Rectangle.Intersect(s.WorkingArea,r.Bounds).Height>=60;
            })) {
                Window.Left=Math.Max(0,(SystemParameters.WorkArea.Width-Window.Width)/2);
                Window.Top=Math.Max(0,(SystemParameters.WorkArea.Height-Window.Height)/2);
            }
            FitPanel(); Window.Activate();
            Native.SetForegroundWindow(new WindowInteropHelper(Window).Handle);
        }
        internal void Hide()
        {
            if (!Window.IsVisible) return;
            Page("Home"); Window.Hide();
        }
        internal void Read(string words)
        {
            Page("ReaderPage"); Find<TextBox>("Words").Text=words; Show();
            Find<TextBox>("Words").Focus();
        }
        internal void Refresh(Prefs cfg,bool[] failed)
        {
            current=cfg; conflicts=failed;
            foreach(var command in new[]{Command.Snip,Command.Record}) {
                int i=(int)command;
                var block=Label(command==Command.Snip?"SnipKey":"RecKey");
                block.Text=failed[i]?"快捷键冲突":cfg.Key((Command)i);
                block.ToolTip=failed[i]?"请在设置中更换 "+cfg.Key((Command)i):null;
                if (command==Command.Snip)
                    block.Foreground=failed[i]?Color("#FFE5E5"):Res("KeycapOnAccentFg");
                else
                    block.Foreground=isRecording?Brushes.White:failed[i]?Res("DangerText"):Res("LabelSecondary");
                if(block.Text.Length>15) block.Text=block.Text.Replace(" + ","+");
                block.FontSize=block.Text.Length>15?10.5:11.5;
            }
            Btn("Paste").ToolTip="剪贴板贴图    "+cfg.Key(Command.Paste);
            Btn("Toggle").ToolTip="显示或隐藏所有贴图    "+cfg.Key(Command.Toggle);
            Btn("Hide").ToolTip=cfg.MinimizeOnClose?"收起至系统托盘":"退出浮帧";
            Btn("Snip").ToolTip=(cfg.HotKeys[(int)Command.Snip]==(Keys.Control|Keys.Oem3)?"Ctrl + ~（数字 1 左侧，无需 Shift）\n":"")+"框选后按 P 置顶，Enter 复制，Ctrl + S 保存";
            Btn("Folder").ToolTip=cfg.Folder;
            Btn("Settings").ToolTip=failed.Any(x=>x)?"快捷键冲突，点击修改":"设置与快捷键";
        }
        internal void State(int pins,bool hidden,bool locked,bool recording)
        {
            Label("PinLabel").Text=locked?"恢复交互":(hidden?"显示贴图":"隐藏贴图")+(pins==0?"":" · "+pins);
            Visible("JoinMenu",pins>=2);
            Btn("Toggle").IsEnabled=pins>0;
            Btn("Toggle").Margin=new Thickness(3,0,pins>=2?26:3,0);
            Label("RecTitle").Text=recording?"停止录制":"录屏";
            ApplyRecordVisual(recording);
            Btn("RecMenu").IsEnabled=!recording;
            Btn("Record").ToolTip=recording?"停止并保存 MP4":"选择录制范围，可按需打开系统声音和麦克风";
        }
        internal void SetRecent(IEnumerable<Entry> entries)
        {
            gallery=entries.ToList();
            foreach(var key in thumbs.Keys.Where(x=>!gallery.Contains(x)).ToList()) thumbs.Remove(key);
            page=0; Populate();
        }
        internal static ImageSource Thumb(Drawing.Bitmap original)
        {
            using(var stream=new MemoryStream()) {
                double reduction=Math.Min(1,410.0/Math.Max(original.Width,original.Height));
                int w=Math.Max(1,(int)Math.Round(original.Width*reduction)),h=Math.Max(1,(int)Math.Round(original.Height*reduction));
                using(var scaled=new Drawing.Bitmap(w,h)) {
                    using(var g=Drawing.Graphics.FromImage(scaled)) {
                        g.InterpolationMode=Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                        g.DrawImage(original,0,0,w,h);
                    }
                    scaled.Save(stream,Drawing.Imaging.ImageFormat.Png);
                }
                stream.Position=0;
                var b=new BitmapImage();
                b.BeginInit(); b.CacheOption=BitmapCacheOption.OnLoad; b.StreamSource=stream; b.EndInit(); b.Freeze();
                return b;
            }
        }
        void Populate()
        {
            int count=gallery.Count;
            var grid=Find<UniformGrid>("Recent");
            grid.Children.Clear();
            Visible("History",count>0); Visible("Recent",count>0 && !folded); Visible("Clear",count>0 && !folded);
            Find<WPath>("FoldChevron").RenderTransform=new RotateTransform(folded?-90:0);
            Visible("Prev",count>3 && !folded); Visible("Next",count>3 && !folded);
            Label("HistoryCount").Text=count==0?"":count.ToString();
            Btn("Prev").IsEnabled=page>0; Btn("Next").IsEnabled=(page+1)*3<count;
            if(!folded) foreach(var entry in gallery.Skip(page*3).Take(3)) grid.Children.Add(Preview(entry));
            FitPanel();
        }
        FrameworkElement Preview(Entry row)
        {
            ImageSource image;
            if (!thumbs.TryGetValue(row,out image)) { image=Thumb(row.Image); thumbs.Add(row,image); }
            var outer=new Grid { Margin=new Thickness(5,0,5,0) };
            outer.RowDefinitions.Add(new RowDefinition { Height=new GridLength(1,GridUnitType.Star) });
            outer.RowDefinitions.Add(new RowDefinition { Height=new GridLength(28) });
            var target=new Button { HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,
                ToolTip=row.IsMovie?"播放录屏  ·  "+row.Info:"单击贴到桌面  ·  右键更多操作\n"+row.Info };
            var layer=new Grid();
            var frame=new Border { Background=new ImageBrush(image){ Stretch=Stretch.UniformToFill, AlignmentY=AlignmentY.Top },
                BorderThickness=new Thickness(1), CornerRadius=new CornerRadius(9) };
            frame.SetResourceReference(Border.BorderBrushProperty,"ThumbFrameBorder");
            layer.Children.Add(frame);
            if(row.IsMovie) {
                var play=new Border { Background=Color("#C41C1C1E"),CornerRadius=new CornerRadius(13),Height=26,Width=26 };
                play.Child=new WPath { Fill=Brushes.White,Data=Geometry.Parse("M0,0 L0,10 8,5 Z"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2,0,0,0) };
                layer.Children.Add(play);
            }
            var veil=new Border { CornerRadius=new CornerRadius(9),Visibility=Visibility.Hidden,
                Child=new TextBlock { Foreground=Brushes.White,Text=row.IsMovie?"播放":"置顶",VerticalAlignment=VerticalAlignment.Center,
                    HorizontalAlignment=HorizontalAlignment.Center, FontSize=12.5, FontWeight=FontWeights.SemiBold }};
            veil.SetResourceReference(Border.BackgroundProperty,"ThumbVeil");
            layer.Children.Add(veil); target.Content=layer;
            target.MouseEnter+=delegate { veil.Visibility=Visibility.Visible; if(row.IsMovie) layer.Children[1].Visibility=Visibility.Hidden; };
            target.MouseLeave+=delegate { veil.Visibility=Visibility.Hidden; if(row.IsMovie) layer.Children[1].Visibility=Visibility.Visible; };
            target.Click+=delegate { Item(row,row.IsMovie?"play":"pin"); };
            target.PreviewMouseRightButtonUp+=delegate(object sender,MouseButtonEventArgs e) { e.Handled=true; ItemMenu(target,row); };
            outer.Children.Add(target);
            var info=new Grid();
            var caption=new TextBlock { FontSize=11.5, VerticalAlignment=VerticalAlignment.Center,
                Text=row.IsMovie?"录屏 "+row.Duration:row.Time.ToString("HH:mm:ss"),Margin=new Thickness(2,0,row.IsMovie?24:77,0),TextTrimming=TextTrimming.CharacterEllipsis };
            caption.SetResourceReference(TextBlock.ForegroundProperty,"LabelSecondary");
            info.Children.Add(caption);
            if(!row.IsMovie) {
                var title=new StackPanel { Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center };
                var pinIcon=new WPath { Data=Geometry.Parse("M7.5,1 L12,5.5 M8,1.5 L4,5 2.5,5 1.5,6.2 6.8,11.5 8,10.5 8,9 11.5,5 M4.2,8.8 L1,12"),
                    StrokeThickness=1.35,StrokeLineJoin=PenLineJoin.Round,
                    StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Margin=new Thickness(0,1,3.5,0),VerticalAlignment=VerticalAlignment.Center };
                pinIcon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"Accent");
                var pinText=new TextBlock { Text="置顶",FontSize=11.5,FontWeight=FontWeights.Medium };
                pinText.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
                title.Children.Add(pinIcon);
                title.Children.Add(pinText);
                var pin=new Button { Content=title,Width=50,Height=22,Margin=new Thickness(0,0,26,0),
                    HorizontalAlignment=HorizontalAlignment.Right,ToolTip="置顶为浮窗",Tag="PinRecent" };
                System.Windows.Automation.AutomationProperties.SetName(pin,"置顶");
                pin.Click+=delegate { Item(row,"pin"); };
                info.Children.Add(pin);
            }
            var more=new Button { Content="···",Width=26, Height=22,FontWeight=FontWeights.Bold,FontSize=14,HorizontalAlignment=HorizontalAlignment.Right,ToolTip="更多操作" };
            more.SetResourceReference(Control.ForegroundProperty,"LabelSecondary");
            more.Click+=delegate {ItemMenu(more,row);};
            info.Children.Add(more); Grid.SetRow(info,1); outer.Children.Add(info);
            return outer;
        }
        void ItemMenu(FrameworkElement element,Entry row)
        {
            if(row.IsMovie) Menu(element,new[]{"播放录屏","打开所在位置","-","从记录移除"},i=>Item(row,new[]{"play","reveal","","remove"}[i]));
            else {
                var items=new List<string>{"置顶为浮窗","复制图片","裁剪与标注","提取文字","另存为 PNG…"};
                var ids=new List<string>{"pin","copy","pen","scan","save"};
                if(!string.IsNullOrEmpty(row.Saved)) { items.Add("打开所在位置"); ids.Add("reveal"); }
                items.Add("-"); items.Add("从记录移除"); ids.Add(""); ids.Add("remove");
                Menu(element,items.ToArray(),i=>Item(row,ids[i]));
            }
        }
        internal void Menu(FrameworkElement target,string[] titles,Action<int> pick)
        {
            var popup=new ContextMenu {
                PlacementTarget=target,
                Placement=PlacementMode.Bottom,
                Style=(Style)Window.FindResource("AppleContextMenu")
            };
            var itemStyle=(Style)Window.FindResource("AppleMenuItem");
            var sepStyle=(Style)Window.FindResource("AppleMenuSeparator");
            for (int i=0;i<titles.Length;i++) {
                if (titles[i]=="-") { popup.Items.Add(new Separator { Style=sepStyle }); continue; }
                int index=i;
                var item=new MenuItem { Header=titles[i], Style=itemStyle };
                item.Click+=delegate { pick(index); };
                popup.Items.Add(item);
            }
            popup.IsOpen=true;
        }
        void DragOver(object sender,DragEventArgs e)
        {
            bool ok=e.Data.GetDataPresent(DataFormats.FileDrop) && ((string[])e.Data.GetData(DataFormats.FileDrop)).Any(Pictures.IsPicture);
            Visible("DropHint",ok);
            e.Effects=ok?DragDropEffects.Copy:DragDropEffects.None; e.Handled=true;
        }
        void Drop(object sender,DragEventArgs e)
        {
            Visible("DropHint",false);
            if(e.Data.GetDataPresent(DataFormats.FileDrop)) {
                var paths=((string[])e.Data.GetData(DataFormats.FileDrop)).Where(Pictures.IsPicture).Take(12).ToArray();
                if(paths.Length>0) Photos(paths);
            }
            e.Handled=true;
        }
        void KeyDown(object sender,KeyEventArgs e)
        {
            var key=e.Key==Key.System?e.SystemKey:e.Key;
            if (keyIndex>=0) { e.Handled=true; HandleShortcut(key); return; }
            if (key==Key.Escape) { if(On("Home")) Run("hide"); else Page("Home"); e.Handled=true; }
            else if (key==Key.V && Keyboard.Modifiers==ModifierKeys.Control && On("Home")) { Run("paste"); e.Handled=true; }
        }
    }
}
