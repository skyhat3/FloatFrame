using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;

namespace FloatFrame
{
    internal sealed class Pin : FloatForm
    {
        internal Entry Picture { get; private set; }
        internal bool PassThrough { get; private set; }
        internal double Magnification { get; private set; }
        internal double Alpha { get; private set; }
        internal Action<Pin,string> Requested;
        readonly Timer watch=new Timer { Interval=100 };
        PinShelf shelf;
        ContextMenuStrip menu;
        bool moving,over,collapsed;
        double remembered;
        Point origin,mouseStart;
        int missing,idle;
        Point last;
        internal Pin(Entry entry,Point location,bool centered)
        {
            Picture=entry;
            Alpha=1;
            Text="浮帧 · 贴图 "+entry.Info;
            Zoom=Native.ScaleAt(location);
            var area=Screen.FromPoint(location).WorkingArea;
            double max=Math.Min(area.Width*.8/entry.Image.Width,area.Height*.8/entry.Image.Height);
            Magnification=Math.Min(1,max);
            if (!centered && entry.Image.Width<area.Width*.93 && entry.Image.Height<area.Height*.93) Magnification=1;
            Size size=Scaled(Magnification);
            Point pos=centered?new Point(location.X-size.Width/2,location.Y-size.Height/2):new Point(location.X-1,location.Y-1);
            Bounds=Native.InBounds(area,new Rectangle(pos,size));
            Cursor=Cursors.SizeAll;
            watch.Tick+=Watch;
            menu=new ContextMenuStrip { ShowImageMargin=true, Font=Art.Font(13*Zoom), Renderer=new AppleMenuRenderer(), Padding=new Padding(2,4,2,4) };
            menu.Opening+=delegate { FillMenu(); };
            ContextMenuStrip=menu;
        }
        protected override CreateParams CreateParams
        {
            get { var p=base.CreateParams; p.ClassStyle|=0x20000; return p; }
        }
        internal void Replace(Entry entry)
        {
            Picture=entry;
            Text="浮帧 · 贴图 "+entry.Info;
            collapsed=false;
            SetZoom(Magnification,Center());
            Invalidate();
        }
        internal void DismissShelf()
        {
            watch.Stop(); over=false;
            if(shelf!=null) shelf.Hide();
            Invalidate();
        }
        void Watch(object sender,EventArgs args)
        {
            if (!Visible || PassThrough || IsDisposed) { DismissShelf(); return; }
            var p=Native.Mouse;
            if (menu.Visible || moving) { missing=idle=0; return; }
            if (shelf!=null && shelf.Visible && shelf.Bounds.Contains(p)) { missing=idle=0; return; }
            if (Bounds.Contains(p)) {
                missing=0;
                if (last==p) idle++; else idle=0;
                if (idle>22) { if(shelf!=null && shelf.Visible) shelf.Hide(); }
                else if(!moving) ShowShelf();
                last=p;
            } else if (++missing>3) DismissShelf();
        }
        internal void ShowShelf()
        {
            if(moving || !Visible || PassThrough || menu.Visible) return;
            if(shelf==null || shelf.IsDisposed) shelf=new PinShelf(this);
            shelf.Arrange();
            if(!shelf.Visible) shelf.Show(this);
            if(!watch.Enabled) watch.Start();
            if (!over) { over=true; Invalidate(); }
        }
        void AddMenu(string label,string id,bool check=false)
        {
            var option=new ToolStripMenuItem(label) { Checked=check, Padding=new Padding(D(3),D(4),D(3),D(4)) };
            option.Click+=delegate { Act(id); };
            menu.Items.Add(option);
        }
        void FillMenu()
        {
            while(menu.Items.Count>0) menu.Items[0].Dispose();
            AddMenu("复制图片      Ctrl + C","copy");
            AddMenu("另存为 PNG      Ctrl + S","save");
            AddMenu("裁剪与标注      E","pen");
            AddMenu("提取文字      O","scan");
            if (Application.OpenForms.OfType<Pin>().Count()>1) {
                var merge=new ToolStripMenuItem("拼接全部贴图");
                merge.DropDownItems.Add("从上到下拼接并复制",null,delegate { Act("joinv"); });
                merge.DropDownItems.Add("从左到右拼接并复制",null,delegate { Act("joinh"); });
                menu.Items.Add(merge);
            }
            menu.Items.Add(new ToolStripSeparator());
            AddMenu("恢复原始大小      1","reset");
            AddMenu(collapsed?"展开贴图      双击":"缩成小图      双击","mini");
            AddMenu("旋转 90°      R","rotate");
            AddMenu("半透明      T","alpha",Alpha<.95);
            AddMenu("鼠标穿透（主面板可恢复）","through");
            menu.Items.Add(new ToolStripSeparator());
            AddMenu("打开浮帧","home");
            AddMenu("关闭贴图      Esc","close");
        }
        internal void Act(string id)
        {
            switch(id) {
                case "more": menu.Show(Native.Mouse); return;
                case "close": Close(); return;
                case "alpha": SetAlpha(Alpha>=.94?.55:1); return;
                case "reset": collapsed=false; SetZoom(1,Center()); return;
                case "mini":
                    if (!collapsed) {
                        remembered=Magnification;
                        double mini=Math.Min(D(150)/(double)Picture.Image.Width,D(102)/(double)Picture.Image.Height);
                        SetZoom(Math.Min(Magnification*.5,mini),Center());
                    } else SetZoom(remembered,Center());
                    collapsed=!collapsed; return;
                case "through": SetPassThrough(true); break;
            }
            DismissShelf();
            if (Requested!=null) Requested(this,id);
        }
        internal void SetPassThrough(bool value)
        {
            PassThrough=value;
            if(value) DismissShelf();
            Opacity=value ? Math.Min(.67,Alpha):Alpha;
            var style=Native.GetWindowLongPtr(Handle,-20).ToInt64();
            const long transparent=0x20L,layer=0x80000L;
            style=value ? style | transparent | layer:style & ~transparent;
            Native.SetWindowLongPtr(Handle,-20,new IntPtr(style));
            Invalidate();
        }
        internal void SetAlpha(double value)
        {
            Alpha=Math.Round(Math.Max(.2,Math.Min(1,value)),2);
            if(!PassThrough) Opacity=Alpha;
            if (shelf!=null) shelf.Invalidate();
        }
        Size Scaled(double level)
        {
            return new Size(Math.Max(1,(int)Math.Round(Picture.Image.Width*level))+2,
                            Math.Max(1,(int)Math.Round(Picture.Image.Height*level))+2);
        }
        Point Center() { return new Point(Left+Width/2,Top+Height/2); }
        internal void SetZoom(double requested,Point anchor)
        {
            var area=Screen.FromPoint(anchor).WorkingArea;
            double min=Math.Min(1,40.0/Math.Max(Picture.Image.Width,Picture.Image.Height));
            double max=Math.Min(12,Math.Min(16000.0/Picture.Image.Width,16000.0/Picture.Image.Height));
            double scale=Math.Max(min,Math.Min(max,requested));
            var size=Scaled(scale);
            var x=anchor.X-(int)Math.Round((anchor.X-Left)*(double)size.Width/Math.Max(1,Width));
            var y=anchor.Y-(int)Math.Round((anchor.Y-Top)*(double)size.Height/Math.Max(1,Height));
            x=Native.Clamp(x,area.Left-Math.Max(0,size.Width-area.Width),area.Right-Math.Min(size.Width,area.Width));
            y=Native.Clamp(y,area.Top-Math.Max(0,size.Height-area.Height),area.Bottom-Math.Min(size.Height,area.Height));
            Magnification=scale;
            Bounds=new Rectangle(x,y,size.Width,size.Height);
            if (shelf!=null) { shelf.Arrange(); shelf.Invalidate(); }
            Invalidate();
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if ((ModifierKeys & Keys.Control)!=0) SetAlpha(Alpha+(e.Delta>0?.05:-.05));
            else {
                collapsed=false;
                double next=Magnification*Math.Pow(1.12,e.Delta/120.0);
                if((Magnification<1 && next>=1)||(Magnification>1 && next<=1)) next=1;
                SetZoom(next,PointToScreen(e.Location));
            }
            idle=0; ShowShelf();
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); idle=0; ShowShelf(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button==MouseButtons.Middle) { Close(); return; }
            if (e.Button!=MouseButtons.Left) return;
            if (e.Clicks>=2) { moving=false; Act("mini"); return; }
            Focus(); moving=true; Capture=true;
            mouseStart=Native.Mouse; origin=Location;
            if(shelf!=null) shelf.Hide();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if(!moving) {
                if (!over || shelf==null || !shelf.Visible) { idle=0; ShowShelf(); }
                return;
            }
            Point p=Native.Mouse;
            int x=origin.X+p.X-mouseStart.X,y=origin.Y+p.Y-mouseStart.Y;
            var area=Screen.FromPoint(p).WorkingArea;
            if ((ModifierKeys&Keys.Shift)==0) {
                if (Math.Abs(x-area.Left)<D(10)) x=area.Left;
                if (Math.Abs(y-area.Top)<D(10)) y=area.Top;
                if (Math.Abs(x+Width-area.Right)<D(10)) x=area.Right-Width;
                if (Math.Abs(y+Height-area.Bottom)<D(10)) y=area.Bottom-Height;
            }
            Location=new Point(x,y);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if(e.Button==MouseButtons.Left && moving) { moving=false; Capture=false; ShowShelf(); }
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e); if(!Capture) moving=false;
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
        {
            switch(keyData) {
                case Keys.Escape: case Keys.Delete: Close(); return true;
                case Keys.Control|Keys.C: Act("copy"); return true;
                case Keys.Control|Keys.S: Act("save"); return true;
                case Keys.R: Act("rotate"); return true;
                case Keys.O: Act("scan"); return true;
                case Keys.E: Act("pen"); return true;
                case Keys.T: Act("alpha"); return true;
                case Keys.D1: case Keys.NumPad1: Act("reset"); return true;
                case Keys.Space: Act("mini"); return true;
                case Keys.Add: case Keys.Oemplus: SetZoom(Magnification*1.12,Center()); return true;
                case Keys.Subtract: case Keys.OemMinus: SetZoom(Magnification/1.12,Center()); return true;
            }
            return base.ProcessCmdKey(ref msg,keyData);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics; g.Clear(Color.White);
            var target=new Rectangle(1,1,Math.Max(1,ClientSize.Width-2),Math.Max(1,ClientSize.Height-2));
            var image=Picture.Image;
            if (target.Size==image.Size) g.DrawImageUnscaled(image,1,1);
            else {
                g.InterpolationMode=Magnification>=3?InterpolationMode.NearestNeighbor:InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                using(var wrap=new ImageAttributes()) {
                    wrap.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(image,target,0,0,image.Width,image.Height,GraphicsUnit.Pixel,wrap);
                }
            }
            g.PixelOffsetMode=PixelOffsetMode.Default;
            Color frame=over?Art.AccentLight:Color.FromArgb(46,0,0,0);
            using(var p=new Pen(frame,1)) g.DrawRectangle(p,0,0,Width-1,Height-1);
        }
        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible && watch!=null) DismissShelf();
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) {
                watch.Dispose();
                if(shelf!=null) { shelf.Dispose(); shelf=null; }
                if(menu!=null){ menu.Dispose(); menu=null; }
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class PinShelf : FloatForm
    {
        readonly Pin pin;
        readonly List<Cell> buttons=new List<Cell>();
        readonly ToolTip hint=new ToolTip { InitialDelay=350, ReshowDelay=100 };
        string hover="";
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get { var p=base.CreateParams; p.ExStyle|=0x08000000; return p; }
        }
        internal PinShelf(Pin owner)
        {
            pin=owner; Zoom=pin.Zoom;
            var icons=new[]{"pen","copy","save","scan","more","close"};
            var tips=new[]{"裁剪与标注  E","复制  Ctrl + C","另存为  Ctrl + S","提取文字  O","更多操作","关闭贴图  Esc"};
            int x=D(66);
            for(int i=0;i<icons.Length;i++) {
                buttons.Add(new Cell(icons[i],tips[i],new Rectangle(x,D(4),D(32),D(32))));
                x+=D(33);
            }
            Size=new Size(x+D(5),D(40)); Rounded(12);
        }
        internal void Arrange()
        {
            if (IsDisposed) return;
            var fit=Screen.FromControl(pin).WorkingArea;
            int x=pin.Left+(pin.Width-Width)/2,y=pin.Top-Height-D(7);
            if (y<fit.Top) y=pin.Bottom+D(7);
            if(y+Height>fit.Bottom) y=pin.Top+D(6);
            var pos=Native.InBounds(fit,new Rectangle(x,y,Width,Height)).Location;
            if (Location!=pos) Location=pos;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var cell=buttons.FirstOrDefault(b=>b.Rect.Contains(e.Location));
            string next=cell==null?"scale":cell.Id;
            if(next==hover) return;
            hint.SetToolTip(this,cell==null?"滚轮缩放 · Ctrl + 滚轮调节透明度 · 单击恢复原尺寸":cell.Tip);
            Cursor=Cursors.Hand; hover=next; Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover=""; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if(e.Button!=MouseButtons.Left) return;
            var cell=buttons.FirstOrDefault(b=>b.Rect.Contains(e.Location));
            if (cell!=null) pin.Act(cell.Id);
            else if (e.X<D(64)) pin.Act("reset");
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            Art.CapsuleSurface(g,Width,Height,D(12),Art.HudSolid);
            string text=(pin.Alpha<.99?"α "+Math.Round(pin.Alpha*100):Math.Round(pin.Magnification*100).ToString())+"%";
            Art.Text(g,text,new Rectangle(0,0,D(62),Height),Color.White,D(12.5),true,true,true);
            using(var p=new Pen(Color.FromArgb(46,255,255,255))) g.DrawLine(p,D(62),D(11),D(62),D(29));
            foreach(var c in buttons) c.Paint(g,hover==c.Id,Zoom,Art.AccentLight);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) hint.Dispose();
            base.Dispose(disposing);
        }
    }
}
