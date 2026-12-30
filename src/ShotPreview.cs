using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FloatFrame
{
    // A short-lived, nonactivating surface. The preview owns only a thumbnail.
    // Its pin action reuses the full-resolution history entry, not the clipboard.
    internal sealed class ShotPreview : FloatForm
    {
        readonly Timer lifetime=new Timer { Interval=5000 };
        readonly Bitmap thumb;
        readonly Rectangle photo,close;
        internal readonly Rectangle PinButton;
        internal readonly Entry Origin;
        readonly string status,dimensions;
        readonly Action pin,open;
        int hover,pressed;
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get { var p=base.CreateParams; p.ExStyle|=0x08000000; p.ClassStyle|=0x20000; return p; }
        }
        internal ShotPreview(Entry entry,string title,Point at,Action pinAction,Action openAction)
        {
            Origin=entry; status=title; dimensions=entry.Info;
            pin=pinAction; open=openAction;
            Zoom=Native.ScaleAt(at);
            var work=Screen.FromPoint(at).WorkingArea;
            Zoom=Math.Min(Zoom,Math.Max(.64f,(work.Width-12)/370f));
            Size=new Size(D(338),D(82));
            Location=Native.InBounds(work,new Rectangle(work.Right-Width-D(18),work.Bottom-Height-D(18),Width,Height)).Location;
            Rounded(14);
            Text="浮帧 · 截图预览";
            photo=new Rectangle(D(12),D(12),D(82),D(58));
            PinButton=new Rectangle(D(216),D(22),D(78),D(38));
            close=new Rectangle(D(302),D(27),D(28),D(28));
            thumb=new Bitmap(photo.Width,photo.Height);
            using(var g=Graphics.FromImage(thumb)) {
                g.Clear(Art.CardThumbBg);
                var source=entry.Image;
                double ratio=(source.Width/(double)source.Height)/(photo.Width/(double)photo.Height);
                bool cover=ratio>=0.55 && ratio<=1.85;
                double scale=cover
                    ? Math.Max(photo.Width/(double)source.Width,photo.Height/(double)source.Height)
                    : Math.Min(photo.Width/(double)source.Width,photo.Height/(double)source.Height);
                int w=Math.Max(1,(int)Math.Round(source.Width*scale));
                int h=Math.Max(1,(int)Math.Round(source.Height*scale));
                int dx=(thumb.Width-w)/2;
                int dy=cover?0:(thumb.Height-h)/2;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                using(var wrap=new System.Drawing.Imaging.ImageAttributes()) {
                    wrap.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(source,new Rectangle(dx,dy,w,h),0,0,source.Width,source.Height,GraphicsUnit.Pixel,wrap);
                }
            }
            lifetime.Tick+=delegate { lifetime.Stop(); Close(); };
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.Exclude(Handle); }
        protected override void OnShown(EventArgs e) { base.OnShown(e); lifetime.Start(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); lifetime.Stop(); }
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover=0; Invalidate();
            if (!IsDisposed && !Disposing && Visible) lifetime.Start();
        }
        int Target(Point point)
        {
            if (PinButton.Contains(point)) return 1;
            if (close.Contains(point)) return 2;
            if (photo.Contains(point)) return 1;
            return open!=null && point.X>=photo.Right && point.X<PinButton.X && ClientRectangle.Contains(point) ? 3:0;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int hit=Target(e.Location);
            if(hit==hover) return;
            hover=hit; Cursor=hover==0?Cursors.Default:Cursors.Hand; Invalidate();
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button==MouseButtons.Right) { Close(); return; }
            pressed=e.Button==MouseButtons.Left?Target(e.Location):0;
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int selected=pressed; pressed=0;
            if (selected==0 || e.Button!=MouseButtons.Left || selected!=Target(e.Location)) return;
            Close();
            if (selected==1) pin();
            else if (selected==3 && open!=null) open();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(Art.CardBg);
            var before=g.Save();
            using(var clip=Art.Round(photo,D(8))) g.SetClip(clip,CombineMode.Intersect);
            g.DrawImageUnscaled(thumb,photo.Location);
            g.Restore(before);
            Art.Edge(g,photo,D(8),Art.CardBorder,1f);
            Art.Text(g,status,new Rectangle(D(107),D(17),D(104),D(24)),Art.CardText,13.5f*Zoom,true,false);
            Art.Text(g,open==null?dimensions:"查看文件",new Rectangle(D(107),D(42),D(104),D(20)),
                hover==3?Art.AccentLight:Art.CardSubText,12f*Zoom,false,false);
            // Draw slightly slimmer centered pill inside full PinButton hit-test area
            var pillRect=new Rectangle(PinButton.X+D(2),PinButton.Y+D(3),PinButton.Width-D(4),PinButton.Height-D(6));
            Art.PinAction(g,pillRect,hover==1,false,Zoom,false);
            if(hover==2) using(var b=new SolidBrush(Art.CardHover)) g.FillEllipse(b,close);
            Art.Icon(g,"close",Art.Center(close,D(14)),Art.CardSubText);
            var outer=new RectangleF(0.8f,0.8f,Width-1.6f,Height-1.6f);
            Art.Edge(g,outer,D(14)-0.8f,Art.CardBorder,1f);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) { lifetime.Dispose(); if(thumb!=null) thumb.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
