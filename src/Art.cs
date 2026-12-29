using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FloatFrame
{
    // Shared lightweight vector drawing for selection, pin tools and recording HUD.
    internal static class Art
    {
        internal static readonly Color Violet=Color.FromArgb(93,82,232);
        internal static readonly Color Ink=Color.FromArgb(32,34,49);
        internal static readonly Color Dim=Color.FromArgb(185,189,211);
        internal static readonly Color Coral=Color.FromArgb(255,96,105);
        internal static readonly Color Mint=Color.FromArgb(72,225,180);
        internal static readonly Color Glass=Color.FromArgb(249,30,32,49);
        internal static GraphicsPath Round(RectangleF r,float radius)
        {
            GraphicsPath p=new GraphicsPath();
            float d=Math.Min(Math.Min(r.Width,r.Height),radius*2);
            if (d<=1) { p.AddRectangle(r); return p; }
            p.AddArc(r.Left,r.Top,d,d,180,90);
            p.AddArc(r.Right-d,r.Top,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            p.CloseFigure(); return p;
        }
        internal static void Panel(Graphics g,RectangleF r,float radius,Color fill)
        {
            using(var b=new SolidBrush(fill))
            using(var p=Round(r,radius)) g.FillPath(b,p);
        }
        internal static void Edge(Graphics g,RectangleF r,float radius,Color stroke,float width)
        {
            using(var pen=new Pen(stroke,width))
            using(var p=Round(r,radius)) g.DrawPath(pen,p);
        }
        internal static void Shadow(Graphics g, Rectangle rect,float radius,float scale)
        {
            for(int i=5;i>=1;i--) {
                var r=(RectangleF)rect; r.Inflate(i*scale,i*scale); r.Offset(0,scale*2);
                Panel(g,r,radius+i*scale,Color.FromArgb(10+(5-i)*3,12,16,34));
            }
        }
        internal static void Background(Graphics g,Rectangle rect,float scale)
        {
            Shadow(g,rect,12*scale,scale);
            Panel(g,rect,12*scale,Glass);
            Edge(g,rect,12*scale,Color.FromArgb(64,255,255,255),1);
        }
        internal static Font Font(float px,bool bold=false,bool latin=false)
        {
            return new Font(latin?"Segoe UI":"Microsoft YaHei UI",Math.Max(7,px),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        }
        internal static void Text(Graphics g,string str,Rectangle box,Color color,float px,bool bold=false,bool center=true,bool latin=false)
        {
            using (var f=Font(px,bold,latin))
                TextRenderer.DrawText(g,str,f,box,color,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|
                    TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|
                    (center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
        }
        internal static int Measure(string text,float px,bool bold=false)
        {
            using(var font=Font(px,bold))
                return TextRenderer.MeasureText(text,font,Size.Empty,TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width;
        }
        static void Line(Graphics g,Pen p,params float[] points)
        {
            PointF[] path=new PointF[points.Length/2];
            for (int i=0;i<path.Length;i++) path[i]=new PointF(points[i*2],points[i*2+1]);
            g.DrawLines(p,path);
        }
        internal static void Icon(Graphics g,string name,RectangleF rect,Color color)
        {
            var saved=g.Save();
            float size=Math.Min(rect.Width,rect.Height);
            g.TranslateTransform(rect.Left+(rect.Width-size)/2,rect.Top+(rect.Height-size)/2);
            g.ScaleTransform(size/24,size/24);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=new Pen(color,1.85f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round})
            using(var b=new SolidBrush(color)) {
                switch(name) {
                    case "rect": Edge(g,new RectangleF(3,5,18,14),2,color,1.9f); break;
                    case "ellipse": g.DrawEllipse(p,3,4,18,16); break;
                    case "arrow": Line(g,p,4,20,20,4); Line(g,p,8,4,20,4,20,16); break;
                    case "pen": Line(g,p,4,16,16,4,20,8,8,20,3,21,4,16); Line(g,p,13,7,17,11); break;
                    case "marker": Line(g,p,5,13,16,2,22,8,11,19,5,13); Line(g,p,7,15,3,19,5,21,9,17); Line(g,p,12,22,21,22); break;
                    case "text": Line(g,p,4,8,4,4,20,4,20,8); Line(g,p,12,4,12,20); Line(g,p,8,20,16,20); break;
                    case "number": g.DrawEllipse(p,2.5f,2.5f,19,19); Line(g,p,9,10,12,7,12,17); Line(g,p,9,17,15,17); break;
                    case "mosaic":
                        for(int y=0;y<3;y++) for(int x=0;x<3;x++)
                            using(var mb=new SolidBrush((y+x)%2==0 ? color : Color.FromArgb(94,color))) g.FillRectangle(mb,3+x*6.3f,3+y*6.3f,5.2f,5.2f);
                        break;
                    case "undo": Line(g,p,9,4,3,10,9,16); Line(g,p,3,10,15,10); g.DrawArc(p,10,10,11,11,270,170); break;
                    case "redo": Line(g,p,15,4,21,10,15,16); Line(g,p,21,10,9,10); g.DrawArc(p,3,10,11,11,270,-170); break;
                    case "save": Line(g,p,12,3,12,15); Line(g,p,7,10,12,15,17,10); Line(g,p,3,14,3,20,21,20,21,14); break;
                    case "copy": Edge(g,new RectangleF(8,8,13,13),2,color,1.85f); Line(g,p,4,16,3,16,3,3,16,3,16,4); break;
                    case "pin":
                        Line(g,p,14,3,21,10); Line(g,p,15,4,8,9,5,9,3,11,13,21,15,19,15,16,20,9);
                        Line(g,p,8,16,3,21); break;
                    case "scan":
                        Line(g,p,3,8,3,4,8,4); Line(g,p,16,4,21,4,21,8);
                        Line(g,p,3,16,3,20,8,20); Line(g,p,16,20,21,20,21,16);
                        Line(g,p,8,9,16,9); Line(g,p,12,9,12,16); break;
                    case "check": Line(g,p,3,12,9,18,21,5); break;
                    case "close": Line(g,p,5,5,19,19); Line(g,p,5,19,19,5); break;
                    case "move":
                        Line(g,p,12,3,12,21); Line(g,p,3,12,21,12); Line(g,p,9,6,12,3,15,6);
                        Line(g,p,9,18,12,21,15,18); Line(g,p,6,9,3,12,6,15); Line(g,p,18,9,21,12,18,15); break;
                    case "mic":
                    case "micOff":
                        Edge(g,new RectangleF(9,2,6,13),3,color,1.8f);
                        g.DrawArc(p,5,4,14,14,0,180); Line(g,p,12,18,12,22); Line(g,p,9,22,15,22);
                        if(name=="micOff") Line(g,p,3,3,21,21); break;
                    case "sound":
                    case "mute":
                        Line(g,p,3,9,7,9,12,5,12,19,7,15,3,15,3,9);
                        if(name=="mute") { Line(g,p,16,10,21,15); Line(g,p,21,10,16,15); }
                        else { g.DrawArc(p,10,7,7,10,-50,100); g.DrawArc(p,10,3,11,18,-51,102); } break;
                    case "cursor": Line(g,p,4,3,20,13,13,14,10,21,4,3); break;
                    case "screen": Edge(g,new RectangleF(2,4,20,14),2,color,1.8f); Line(g,p,12,18,12,21); Line(g,p,8,21,16,21); break;
                    case "pause": Panel(g,new RectangleF(5,4,5,16),1.3f,color); Panel(g,new RectangleF(14,4,5,16),1.3f,color); break;
                    case "play": g.FillPolygon(b,new[]{new PointF(6,3),new PointF(21,12),new PointF(6,21)}); break;
                    case "stop": Panel(g,new RectangleF(4,4,16,16),3,color); break;
                    case "record": g.FillEllipse(b,5,5,14,14); break;
                    case "more": for(int i=0;i<3;i++) g.FillEllipse(b,3.2f+i*7.1f,10.1f,3.8f,3.8f); break;
                    case "grip": for(int i=0;i<6;i++) g.FillEllipse(b,7+i%2*7,4+i/2*7,3,3); break;
                    case "folder": Line(g,p,3,6,3,20,21,20,21,8,12,8,9,5,3,5,3,6); Line(g,p,3,11,21,11); break;
                    case "clock": g.DrawEllipse(p,3,3,18,18); Line(g,p,12,7,12,12,16,14); break;
                    case "thinner": case "minus": Line(g,p,5,12,19,12); break;
                    case "thicker": case "plus": Line(g,p,5,12,19,12); Line(g,p,12,5,12,19); break;
                }
            }
            g.Restore(saved);
        }
        internal static Rectangle Center(Rectangle cell,int size)
        {
            return new Rectangle(cell.Left+(cell.Width-size)/2,cell.Top+(cell.Height-size)/2,size,size);
        }
        internal static void PinAction(Graphics g,Rectangle r,bool hover,bool showKey,float zoom,bool shadow)
        {
            int radius=(int)Math.Round(11*zoom);
            if(shadow) Shadow(g,r,radius,zoom);
            Panel(g,r,radius,hover?Color.FromArgb(74,59,210):Color.FromArgb(93,79,231));
            Edge(g,r,radius,Color.FromArgb(95,255,255,255),Math.Max(1,zoom));
            int glyph=(int)Math.Round(19*zoom);
            int left=r.Left+(int)Math.Round((showKey?11:12)*zoom);
            Icon(g,"pin",new Rectangle(left,r.Top+(r.Height-glyph)/2,glyph,glyph),Color.White);
            int tx=left+glyph+(int)Math.Round(5*zoom);
            Text(g,"置顶",new Rectangle(tx,r.Top,(int)Math.Ceiling(36*zoom),r.Height),Color.White,14*zoom,true,false);
            if(showKey) {
                int key=(int)Math.Round(19*zoom);
                var cap=new Rectangle(r.Right-key-(int)Math.Round(10*zoom),r.Top+(r.Height-key)/2,key,key);
                Panel(g,cap,5*zoom,Color.FromArgb(46,255,255,255));
                Text(g,"P",cap,Color.White,12*zoom,true,true,true);
            }
        }
    }

    internal class FloatForm : Form
    {
        internal float Zoom;
        internal int D(double x) { return (int)Math.Round(x*Zoom); }
        internal FloatForm()
        {
            AutoScaleMode=AutoScaleMode.None;
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;
            TopMost=true;
            KeyPreview=true;
            Zoom=Native.ScaleAt(Native.Mouse);
            Text="浮帧";
        }
        protected override CreateParams CreateParams {
            get { var p=base.CreateParams; p.ExStyle|=0x80; return p; }
        }
        internal void Rounded(int radius)
        {
            using(var p=Art.Round(new RectangleF(0,0,Width,Height),D(radius))) {
                var old=Region;
                Region=new Region(p);
                if(old!=null) old.Dispose();
            }
        }
        internal void StartDrag()
        {
            Native.ReleaseCapture();
            Native.SendMessage(Handle,0x00A1,(IntPtr)2,IntPtr.Zero);
        }
        protected override void OnPaintBackground(PaintEventArgs e) {}
    }

    internal class Cell
    {
        internal string Id,Tip,Label;
        internal Rectangle Rect;
        internal bool Active,Disabled,Primary;
        internal Cell(string id,string tip,Rectangle rect,string label=null) { Id=id; Tip=tip; Rect=rect; Label=label; }
        internal void Paint(Graphics g,bool hover,float s,Color accent)
        {
            Color fg=Disabled ? Color.FromArgb(110,116,141) : Active ? Color.FromArgb(200,200,255):Color.White;
            var r=Rect; r.Inflate(-1,-1);
            if (Primary) Art.Panel(g,r,8*s,hover?ControlPaint.Light(accent,.16f):accent);
            else if (Active || (hover && !Disabled)) Art.Panel(g,r,7*s,Active?Color.FromArgb(68,65,118):Color.FromArgb(62,65,86));
            if (!string.IsNullOrEmpty(Label)) {
                var glyph=new Rectangle(r.X+(int)(8*s),r.Y,r.Height*2/3,r.Height);
                Art.Icon(g,Id,Art.Center(glyph,(int)(19*s)),fg);
                var text=r; text.X=glyph.Right+(int)(2*s); text.Width=r.Right-text.X;
                Art.Text(g,Label,text,fg,13*s,true,false);
            } else Art.Icon(g,Id,Art.Center(r,(int)(20*s)),fg);
        }
    }
}
