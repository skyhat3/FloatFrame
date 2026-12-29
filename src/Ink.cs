using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Collections.Generic;

namespace FloatFrame
{
    internal sealed class Mark
    {
        internal string Tool,Text;
        internal Color Color;
        internal int Weight,Number,TextPixels;
        internal Point Start,End;
        internal List<Point> Trail=new List<Point>();
        internal Mark(string tool,Color color,int weight,Point p) {
            Tool=tool; Color=color; Weight=weight; Start=End=p; Trail.Add(p);
        }
        internal void Move(Point p) {
            if ((Tool=="pen" || Tool=="marker") && End!=p) Trail.Add(p);
            End=p;
        }
        internal bool IsValid {
            get { return Tool=="text"?!string.IsNullOrWhiteSpace(Text):
                  Tool=="number"||Tool=="pen"||Tool=="marker"||Math.Abs(End.X-Start.X)+Math.Abs(End.Y-Start.Y)>2; }
        }
    }

    // All geometry is kept in original image pixels, including in a zoomed-out pin editor.
    internal sealed class Ink : IDisposable
    {
        internal readonly Bitmap Source;
        internal readonly List<Mark> Marks=new List<Mark>();
        readonly Stack<Mark> redone=new Stack<Mark>();
        readonly Dictionary<int,Bitmap> mosaics=new Dictionary<int,Bitmap>();
        internal Mark Pending;
        internal Ink(Bitmap image) { Source=image; }
        internal bool CanUndo { get { return Marks.Count>0; } }
        internal bool CanRedo { get { return redone.Count>0; } }
        internal int NextNumber { get { return Marks.Count(x=>x.Tool=="number")+1; } }
        internal void Commit()
        {
            if (Pending!=null && Pending.IsValid) { Marks.Add(Pending); redone.Clear(); }
            Pending=null;
        }
        internal void Undo() { if (CanUndo) { redone.Push(Marks[Marks.Count-1]); Marks.RemoveAt(Marks.Count-1); } }
        internal void Redo() { if (CanRedo) Marks.Add(redone.Pop()); }
        internal void Clear() { Pending=null; Marks.Clear(); redone.Clear(); }
        internal static Rectangle Box(Point p,Point q) { return Rectangle.FromLTRB(Math.Min(p.X,q.X),Math.Min(p.Y,q.Y),Math.Max(p.X,q.X),Math.Max(p.Y,q.Y)); }

        internal void Draw(Graphics g)
        {
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            foreach(var path in Marks) Paint(g,path);
            if (Pending!=null) Paint(g,Pending);
            g.Restore(state);
        }
        void Paint(Graphics g,Mark m)
        {
            var a=m.Start; var b=m.End;
            var r=Box(a,b);
            float w=m.Weight;
            Color color=m.Tool=="marker"?Color.FromArgb(108,m.Color):m.Color;
            if(m.Tool=="marker") w*=6;
            using(var pen=new Pen(color,w){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
            using(var brush=new SolidBrush(color)) {
                switch(m.Tool) {
                    case "rect": if(r.Width>0 && r.Height>0) g.DrawRectangle(pen,r); break;
                    case "ellipse": if(r.Width>0 && r.Height>0) g.DrawEllipse(pen,r); break;
                    case "pen":
                    case "marker":
                        if (m.Trail.Count>1) g.DrawLines(pen,m.Trail.ToArray());
                        else g.FillEllipse(brush,a.X-w/2,a.Y-w/2,w,w);
                        break;
                    case "arrow":
                        float x=b.X-a.X,y=b.Y-a.Y;
                        float len=(float)Math.Sqrt(x*x+y*y);
                        if(len<1) return;
                        x/=len; y/=len;
                        float head=Math.Min(len*.72f,Math.Max(12,w*5)),spread=head*.44f;
                        float tx=b.X-x*head,ty=b.Y-y*head;
                        g.DrawLine(pen,a.X,a.Y,b.X-x*head*.68f,b.Y-y*head*.68f);
                        g.FillPolygon(brush,new[]{new PointF(b.X,b.Y),new PointF(tx-y*spread,ty+x*spread),
                            new PointF(tx+x*head*.21f,ty+y*head*.21f),new PointF(tx+y*spread,ty-x*spread)});
                        break;
                    case "text":
                        if (string.IsNullOrEmpty(m.Text)) break;
                        using(var font=Art.Font(m.TextPixels>0?m.TextPixels:13+4*w,true))
                        using(var shadow=new SolidBrush(Color.FromArgb(85,10,10,24))) {
                            g.DrawString(m.Text,font,shadow,a.X+1,a.Y+1,StringFormat.GenericTypographic);
                            g.DrawString(m.Text,font,brush,a.X,a.Y,StringFormat.GenericTypographic);
                        }
                        break;
                    case "number":
                        float radius=10+w*1.4f;
                        g.FillEllipse(brush,a.X-radius,a.Y-radius,2*radius,2*radius);
                        using(var border=new Pen(Color.White,1.4f)) g.DrawEllipse(border,a.X-radius,a.Y-radius,2*radius,2*radius);
                        using(var font=Art.Font(radius*(m.Number>9?1:1.18f),true,true))
                        using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                            g.DrawString(m.Number.ToString(),font,m.Color.GetBrightness()>.7?Brushes.Black:Brushes.White,a.X,a.Y,format);
                        break;
                    case "mosaic":
                        if (r.Width<=0 || r.Height<=0) break;
                        int block=Math.Max(7,m.Weight*4);
                        Bitmap tiny;
                        if (!mosaics.TryGetValue(block,out tiny)) {
                            tiny=new Bitmap(Math.Max(1,Source.Width/block),Math.Max(1,Source.Height/block),PixelFormat.Format32bppArgb);
                            using(var small=Graphics.FromImage(tiny)) {
                                small.InterpolationMode=InterpolationMode.HighQualityBilinear;
                                small.PixelOffsetMode=PixelOffsetMode.Half;
                                using(var edge=new ImageAttributes()) {
                                    edge.SetWrapMode(WrapMode.TileFlipXY);
                                    small.DrawImage(Source,new Rectangle(Point.Empty,tiny.Size),0,0,Source.Width,Source.Height,GraphicsUnit.Pixel,edge);
                                }
                            }
                            mosaics[block]=tiny;
                        }
                        var before=g.Save();
                        g.SetClip(r,CombineMode.Intersect);
                        g.InterpolationMode=InterpolationMode.NearestNeighbor;
                        g.PixelOffsetMode=PixelOffsetMode.Half;
                        g.DrawImage(tiny,0,0,Source.Width,Source.Height);
                        g.Restore(before);
                        break;
                }
            }
        }
        internal Bitmap Render(Rectangle selection)
        {
            Rectangle cut=Rectangle.Intersect(new Rectangle(Point.Empty,Source.Size),selection);
            if(cut.Width<1 || cut.Height<1) throw new ArgumentOutOfRangeException("selection");
            var output=new Bitmap(cut.Width,cut.Height,PixelFormat.Format32bppArgb);
            using(var g=Graphics.FromImage(output)) {
                g.DrawImage(Source,new Rectangle(Point.Empty,cut.Size),cut,GraphicsUnit.Pixel);
                g.TranslateTransform(-cut.Left,-cut.Top);
                Draw(g);
            }
            return output;
        }
        public void Dispose() { foreach(var pic in mosaics.Values) pic.Dispose(); mosaics.Clear(); }
    }

    internal static class Selection
    {
        // Prefer the edge nearest a typical bottom-right drag. Keep the button
        // clear of resize handles and annotations; an empty result docks it.
        internal static Rectangle PinSpot(Rectangle monitor,Rectangle crop,Rectangle tools,Rectangle palette,Size size,int gap)
        {
            var safe=monitor; safe.Inflate(-Math.Max(3,gap/2),-Math.Max(3,gap/2));
            if (safe.Width<size.Width || safe.Height<size.Height) return Rectangle.Empty;
            tools.Inflate(3,3);
            if (!palette.IsEmpty) palette.Inflate(3,3);
            int w=size.Width,h=size.Height;
            int low=crop.Height>=h?crop.Bottom-h:crop.Top+(crop.Height-h)/2;
            var candidates=new List<Rectangle>();
            foreach (int x in new[]{crop.Right+gap,crop.Left-gap-w})
            foreach (int y in new[]{low,crop.Top,crop.Top+(crop.Height-h)/2})
                candidates.Add(new Rectangle(x,Native.Clamp(y,safe.Top,safe.Bottom-h),w,h));
            int right=Native.Clamp(crop.Right-w,safe.Left,safe.Right-w);
            candidates.Add(new Rectangle(right,crop.Bottom+gap,w,h));
            candidates.Add(new Rectangle(right,crop.Top-gap-h,w,h));
            foreach (var candidate in candidates)
                if (safe.Contains(candidate) && !candidate.IntersectsWith(crop) &&
                    !candidate.IntersectsWith(tools) && (palette.IsEmpty || !candidate.IntersectsWith(palette))) return candidate;
            return Rectangle.Empty;
        }
        // Hit test in view coordinates; move/resize in source coordinates.
        internal static int Grip(Point p,Rectangle r,int slop)
        {
            var large=r; large.Inflate(slop,slop);
            if(!large.Contains(p)) return 0;
            int sides=0;
            if(Math.Abs(p.X-r.Left)<=slop) sides|=1;
            else if(Math.Abs(p.X-r.Right)<=slop) sides|=2;
            if(Math.Abs(p.Y-r.Top)<=slop) sides|=4;
            else if(Math.Abs(p.Y-r.Bottom)<=slop) sides|=8;
            return sides!=0 ? sides : (r.Contains(p) ? 16:0);
        }
        internal static Rectangle Adjust(Rectangle r,int grip,int x,int y,Size bounds)
        {
            if(grip==16) {
                r.X=Native.Clamp(r.X+x,0,bounds.Width-r.Width);
                r.Y=Native.Clamp(r.Y+y,0,bounds.Height-r.Height);
                return r;
            }
            int l=r.Left,t=r.Top,h=r.Right,b=r.Bottom;
            if ((grip&1)!=0) l=Native.Clamp(l+x,0,h-1);
            if ((grip&2)!=0) h=Native.Clamp(h+x,l+1,bounds.Width);
            if ((grip&4)!=0) t=Native.Clamp(t+y,0,b-1);
            if ((grip&8)!=0) b=Native.Clamp(b+y,t+1,bounds.Height);
            return Rectangle.FromLTRB(l,t,h,b);
        }
    }
}
