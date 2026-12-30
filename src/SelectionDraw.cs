using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace FloatFrame
{
    internal sealed partial class Selector
    {
        readonly List<Cell> cells=new List<Cell>();
        readonly List<int> dividers=new List<int>();
        Rectangle toolbar,palette,barScreen,pinBadge;
        bool barMoving,barHidden;
        Point? floating;
        Point barOffset;
        float barZoom;
        internal Rectangle Selected { get { return selection; } }
        internal Rectangle Toolbar { get { return toolbar; } }
        int B(double size) { return (int)Math.Round(size*barZoom); }
        bool OnBar(Point p) { return toolbar.Contains(p) || palette.Contains(p); }
        Color Accent { get { return mode==Mode.Video ? Art.Coral : Art.AccentDark; } }

        void Reflow() { ArrangeTools(false); }
        void ArrangeTools(bool dockPin)
        {
            cells.Clear(); dividers.Clear(); pinBadge=toolbar=palette=Rectangle.Empty;
            if (selection.Width<=0 || selection.Height<=0 || creating || dragging || drawing || barHidden) return;
            Rectangle box=Map(selection);
            barScreen=Monitor(new Point(box.X+box.Width/2,box.Y+box.Height/2));
            bool rec=mode==Mode.Video;
            barZoom=Math.Max(.5f,Math.Min(Zoom,(barScreen.Width-24)/(float)(rec?414:747)));
            int x=B(5);
            cells.Add(new Cell("grip","拖动工具栏  ·  Tab 隐藏或显示",new Rectangle(x,B(4),B(23),B(36))));
            x+=B(24);
            Action<int> separator=delegate(int gap) { dividers.Add(x+B(gap/2)); x+=B(gap); };
            Action<string,string,bool,bool> add=delegate(string id,string tip,bool active,bool disabled) {
                int cellWidth=B(rec?40:36);
                cells.Add(new Cell(id,tip,new Rectangle(x,B(4),cellWidth,B(36))) {Active=active,Disabled=disabled});
                x+=cellWidth;
            };
            if (rec) {
                video.Area=selection;
                add("screen","当前屏幕全屏  F",false,false);
                separator(10);
                add("sound",video.SystemSound?"系统声音 · 开":"系统声音 · 关",video.SystemSound,false);
                add("mic",video.Microphone?"麦克风 · 开":"麦克风 · 关",video.Microphone,false);
                add("cursor",video.Cursor?"录制鼠标指针 · 开":"录制鼠标指针 · 关",video.Cursor,false);
                add("clock",prefs.Countdown?"3 秒倒计时 · 开":"3 秒倒计时 · 关",prefs.Countdown,false);
            } else {
                var tools=new[]{"move","rect","ellipse","arrow","pen","marker","mosaic","text","number"};
                var tips=new[]{"移动选区  V","矩形  R","椭圆  E","箭头  A","画笔  B","荧光笔  H","马赛克  M","文字  T","序号  N"};
                for(int i=0;i<tools.Length;i++) add(tools[i],tips[i],tool==tools[i],false);
                separator(12);
                add("undo","撤销  Ctrl + Z",false,!ink.CanUndo);
                add("redo","重做  Ctrl + Y",false,!ink.CanRedo);
                separator(12);
                add("scan","离线提取文字  O",false,false);
                add("save","另存为 PNG  Ctrl + S",false,false);
                if (DefaultAction!=Use.Copy) add("copy","复制到剪贴板  Ctrl + C",false,false);
                if (DefaultAction==Use.Replace) add("pin","另外置顶一张  P",false,false);
            }
            separator(12);
            add("close","取消  Esc",false,false);
            x+=B(4);
            if (dockPin) {
                cells.Add(new Cell("pin","置顶为浮窗  P",new Rectangle(x,B(4),B(76),B(36)),"置顶") { Primary=true });
                x+=B(80);
            }
            string last=rec?"record":DefaultAction==Use.Replace?"check":"copy";
            string label=rec?"开始录制":last=="check"?"完成":"复制";
            int primary=B(rec?102:76);
            cells.Add(new Cell(last,label+"  Enter",new Rectangle(x,B(4),primary,B(36)),label){Primary=!dockPin,Active=dockPin});
            x+=primary+B(7);
            var width=x;
            int height=B(44);
            bool colors=tool!="move" && !rec;
            int space=height+(colors?B(42):0);
            int margin=B(6);
            int left=Native.Clamp(box.Right-width,barScreen.Left+margin,barScreen.Right-width-margin);
            int top=box.Bottom+margin;
            bool reverse=false;
            if (floating.HasValue) {
                left=Native.Clamp(floating.Value.X,barScreen.Left+margin,barScreen.Right-width-margin);
                top=floating.Value.Y; reverse=top+space>barScreen.Bottom-margin;
            } else if (top+space>barScreen.Bottom-margin) {
                if (box.Top-space-margin>=barScreen.Top+margin) { top=box.Top-height-margin; reverse=true; }
                else if (top+height<=barScreen.Bottom-margin) reverse=true;
                else if (box.Top-height-margin>=barScreen.Top+margin) { top=box.Top-height-margin; reverse=false; }
                else { top=Math.Min(barScreen.Bottom,box.Bottom)-height-margin; reverse=true; }
            }
            top=Native.Clamp(top,barScreen.Top+margin+(reverse?space-height:0),barScreen.Bottom-margin-(reverse?height:space));
            toolbar=new Rectangle(left,top,width,height);
            for(int i=0;i<cells.Count;i++) cells[i].Rect.Offset(left,top);
            int paletteWidth=B(tool=="mosaic"?126:355);
            if (colors) palette=new Rectangle(left,top+(reverse?-B(42):height+B(5)),paletteWidth,B(37));
            if (mode==Mode.Snip && !dockPin) {
                pinBadge=Selection.PinSpot(barScreen,box,toolbar,palette,new Size(B(102),B(41)),B(11));
                if (pinBadge.IsEmpty) { ArrangeTools(true); return; }
                cells.Add(new Cell("pin","将这张图置顶为浮窗  P",pinBadge,"置顶"));
            }
            if (!colors) return;
            int px=left+B(6);
            if(tool!="mosaic") {
                for(int i=0;i<shades.Length;i++) {
                    cells.Add(new Cell("color"+i,"",new Rectangle(px,palette.Top+B(2),B(28),B(33))){Active=inkColor==i});
                    px+=B(28);
                }
                px+=B(7);
            }
            cells.Add(new Cell("thinner","减小粗细",new Rectangle(px,palette.Top+B(2),B(33),B(33))));
            cells.Add(new Cell("weight","滚轮调节粗细",new Rectangle(px+B(33),palette.Top+B(2),B(44),B(33))));
            cells.Add(new Cell("thicker","增大粗细",new Rectangle(px+B(77),palette.Top+B(2),B(33),B(33))));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            if (mode==Mode.Edit) g.Clear(Color.FromArgb(25,27,40));
            if (view.Size==source.Size) g.DrawImageUnscaled(source,view.Location);
            else {
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.DrawImage(source,view,new Rectangle(Point.Empty,source.Size),GraphicsUnit.Pixel);
            }
            g.SmoothingMode=SmoothingMode.AntiAlias;
            bool ready=selection.Width>0 && selection.Height>0;
            Rectangle crop=ready?Map(selection):creating ? Rectangle.Empty:Map(snap);
            if (!crop.IsEmpty) {
                using(var mask=new SolidBrush(Color.FromArgb(mode==Mode.Edit?165:116,10,14,29))) {
                    var saved=g.Save();
                    g.ExcludeClip(crop);
                    g.FillRectangle(mask,ClientRectangle);
                    g.Restore(saved);
                }
                if (ready) {
                    var saved=g.Save();
                    g.SetClip(crop,CombineMode.Intersect);
                    g.TranslateTransform(view.Left,view.Top);
                    g.ScaleTransform((float)view.Width/source.Width,(float)view.Height/source.Height);
                    ink.Draw(g);
                    g.Restore(saved);
                }
                DrawFrame(g,crop,ready && !drawing && !creating && !barHidden);
                if (!barHidden && !drawing && (ready || snap.Width>0)) DrawSize(g,crop,ready?selection:snap);
            } else {
                using(var b=new SolidBrush(Color.FromArgb(90,12,16,31))) g.FillRectangle(b,ClientRectangle);
            }
            if (!ready && !creating && !dragging) {
                var mon=Monitor(mouse);
                string title=mode==Mode.Video?"框选录屏范围":pinOnRelease?"松手即置顶，按住 Shift 可标注":"拖动框选";
                string help=title+"    ·    单击窗口    ·    F 全屏"+(mode==Mode.Video?"":"    ·    C 取色")+"    ·    Esc 取消";
                Cue(g,help,mon,mon.Top+D(24));
            }
            if (prefs.Magnifier && mode!=Mode.Edit && (!ready || creating) && view.Contains(mouse)) Lens(g);
            if(!toolbar.IsEmpty) DrawTools(g);
            if (writing!=null) Cue(g,"Enter 确认文字    ·    Shift + Enter 换行    ·    Esc 放弃",barScreen,barScreen.Top+D(23));
            if (message.Length!=0) Cue(g,message,barScreen,barScreen.Top+D(24),true);
        }

        void DrawFrame(Graphics g,Rectangle r,bool grips)
        {
            var old=g.SmoothingMode; g.SmoothingMode=SmoothingMode.None;
            Color color=mode==Mode.Video?Art.Coral:Art.AccentDark;
            using(var shadow=new Pen(Color.FromArgb(200,255,255,255),Math.Max(2,D(2.5))))
            using(var pen=new Pen(color,Math.Max(1,D(1.5)))) {
                g.DrawRectangle(shadow,r); g.DrawRectangle(pen,r);
            }
            g.SmoothingMode=SmoothingMode.AntiAlias;
            if (!grips) { g.SmoothingMode=old; return; }
            int d=Math.Max(7,D(9));
            foreach(int x in new[]{r.Left,r.Left+r.Width/2,r.Right})
            foreach(int y in new[]{r.Top,r.Top+r.Height/2,r.Bottom}) {
                if (x!=r.Left && x!=r.Right && (y!=r.Top && y!=r.Bottom || r.Width<D(40))) continue;
                if(y!=r.Top && y!=r.Bottom && r.Height<D(40)) continue;
                var shadowDot=new RectangleF(x-d/2f,y-d/2f+1f,d,d);
                using(var sb=new SolidBrush(Color.FromArgb(70,0,0,0))) g.FillEllipse(sb,shadowDot);
                var dot=new RectangleF(x-d/2f,y-d/2f,d,d);
                using(var wb=new SolidBrush(Color.White)) g.FillEllipse(wb,dot);
                using(var rp=new Pen(color,Math.Max(1.2f,Zoom*1.4f))) g.DrawEllipse(rp,dot);
            }
            g.SmoothingMode=old;
        }
        void DrawSize(Graphics g,Rectangle r,Rectangle pixels)
        {
            string label=pixels.Width+" × "+pixels.Height;
            if(mode==Mode.Video && !toolbar.IsEmpty && selection.Width>=64 && selection.Height>=64) {
                if (video.Output!=selection.Size) label+="   →   "+video.Output.Width+" × "+video.Output.Height;
                label+="   ·   "+video.Fps+" fps   ·   "+(video.HasAudio ?
                    (video.SystemSound&&video.Microphone?"系统 + 麦克风":video.SystemSound?"系统声音":"麦克风"):"静音");
            }
            int w=Art.Measure(label,13*Zoom,true)+D(21),h=D(28);
            var mon=Monitor(r.Location);
            int y=r.Top-h-D(10);
            if (y<mon.Top+D(3)) y=r.Top+D(10);
            var box=Native.InBounds(mon,new Rectangle(Math.Max(r.X,mon.X+D(4)),y,w,h));
            if(box.IntersectsWith(toolbar) || box.IntersectsWith(palette) || box.IntersectsWith(pinBadge)) box.Y=r.Top+D(10);
            Art.Panel(g,box,D(14),Art.Glass);
            var rim=(RectangleF)box; rim.Inflate(-0.5f,-0.5f);
            Art.Edge(g,rim,D(14)-0.5f,Art.HudBorder,1f);
            Art.Text(g,label,box,Color.White,12.5f*Zoom,true);
        }
        void Cue(Graphics g,string label,Rectangle mon,int y,bool alert=false)
        {
            int width=Math.Min(mon.Width-D(10),Art.Measure(label,14*Zoom)+D(40));
            var r=new Rectangle(mon.X+(mon.Width-width)/2,y,width,D(40));
            Art.Background(g,r,Zoom);
            Art.Text(g,label,r,alert?Art.Coral:Color.White,14*Zoom);
        }
        Rectangle LensBox(Point p)
        {
            var mon=Monitor(p);
            int width=D(160),height=D(132),x=p.X+D(23),y=p.Y+D(23);
            if(x+width>mon.Right) x=p.X-width-D(22);
            if(y+height>mon.Bottom) y=p.Y-height-D(22);
            var r=Native.InBounds(mon,new Rectangle(x,y,width,height));
            r.Inflate(D(10),D(10)); return r;
        }
        Color Pixel()
        {
            var p=ImagePoint(mouse);
            return source.GetPixel(Math.Min(source.Width-1,p.X),Math.Min(source.Height-1,p.Y));
        }
        string PixelCode() { Color c=Pixel(); return "#"+c.R.ToString("X2")+c.G.ToString("X2")+c.B.ToString("X2"); }
        void Lens(Graphics g)
        {
            var box=LensBox(mouse); box.Inflate(-D(10),-D(10));
            Art.Background(g,box,Zoom);
            var lens=new Rectangle(box.Left+D(6),box.Top+D(6),box.Width-D(12),box.Height-D(42));
            var before=g.Save();
            using(var p=Art.Round(lens,D(7))) g.SetClip(p,CombineMode.Intersect);
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(source,lens,mouse.X-8,mouse.Y-5,17,11,GraphicsUnit.Pixel);
            int cx=lens.X+lens.Width/2,cy=lens.Y+lens.Height/2,s=D(4);
            using(var pen=new Pen(Color.FromArgb(125,255,255,255),Zoom)) {
                g.DrawLine(pen,cx,lens.Y,cx,lens.Bottom); g.DrawLine(pen,lens.X,cy,lens.Right,cy);
            }
            g.DrawRectangle(Pens.Black,cx-s-1,cy-s-1,s*2+2,s*2+2);
            g.DrawRectangle(Pens.White,cx-s,cy-s,s*2,s*2);
            g.Restore(before);
            var sample=new Rectangle(box.Left+D(13),lens.Bottom+D(10),D(16),D(16));
            Art.Panel(g,sample,D(4),Pixel());
            Art.Edge(g,sample,D(4),Color.FromArgb(125,255,255,255),1);
            Art.Text(g,PixelCode(),new Rectangle(sample.Right+D(8),lens.Bottom,D(93),D(35)),Color.White,14*Zoom,true,false,true);
            if(mode!=Mode.Video) Art.Text(g,"C",new Rectangle(box.Right-D(34),lens.Bottom,D(24),D(35)),Art.Dim,12*Zoom,true,true,true);
        }
        void DrawTools(Graphics g)
        {
            Art.Background(g,toolbar,barZoom);
            if (!palette.IsEmpty) Art.Background(g,palette,barZoom);
            using(var line=new Pen(Color.FromArgb(46,255,255,255),1))
                foreach(int dx in dividers) g.DrawLine(line,toolbar.X+dx,toolbar.Top+B(12),toolbar.X+dx,toolbar.Bottom-B(12));
            foreach(var c in cells) {
                var r=c.Rect;
                if (c.Id=="pin" && !pinBadge.IsEmpty) {
                    Art.PinAction(g,r,hover=="pin",true,barZoom,true);
                } else if (c.Id=="grip") {
                    Art.Icon(g,"grip",Art.Center(r,B(17)),hover=="grip"?Color.White:Art.Dim);
                } else if (c.Id.StartsWith("color")) {
                    var color=shades[int.Parse(c.Id.Substring(5))];
                    var disk=Art.Center(r,B(16));
                    using(var b=new SolidBrush(color)) g.FillEllipse(b,disk);
                    // Stronger subtle ring on dark swatches (#1C1C1E) so they read clearly on dark glass
                    int ringAlpha=color.GetBrightness()<0.25f?122:68;
                    using(var subtle=new Pen(Color.FromArgb(ringAlpha,255,255,255),1f)) g.DrawEllipse(subtle,disk);
                    if (hover==c.Id || c.Active) {
                        disk.Inflate(B(3),B(3));
                        using(var p=new Pen(c.Active?Color.White:Art.Dim,1.6f*barZoom)) g.DrawEllipse(p,disk);
                    }
                } else if(c.Id=="weight") {
                    Art.Text(g,weight+" px",r,Color.White,12.5f*barZoom,true,true,true);
                } else {
                    c.Paint(g,c.Id==hover,barZoom,mode==Mode.Video?Art.Coral:Art.AccentLight);
                    if (mode==Mode.Video && (c.Id=="mic" || c.Id=="sound" || c.Id=="clock" || c.Id=="cursor")) {
                        if (c.Active) {
                            var dot=new Rectangle(r.Right-B(9),r.Top+B(5),B(5.5),B(5.5));
                            Color dotColor=(c.Id=="mic" || c.Id=="sound")?Art.Mint:Art.AccentDark;
                            using(var b=new SolidBrush(dotColor)) g.FillEllipse(b,dot);
                        } else if (c.Id=="mic" || c.Id=="sound") {
                            using(var p=new Pen(Art.Coral,1.9f*barZoom){StartCap=LineCap.Round,EndCap=LineCap.Round})
                                g.DrawLine(p,r.Left+B(10),r.Top+B(9),r.Right-B(10),r.Bottom-B(9));
                        }
                    }
                }
            }
            if (!tipReady) return;
            var active=cells.FirstOrDefault(c=>c.Id==hover);
            if(active==null || active.Tip.Length==0) return;
            int w=Art.Measure(active.Tip,12*barZoom)+B(22),h=B(28);
            int x=active.Rect.Left+active.Rect.Width/2-w/2;
            int y=active.Rect.Top-h-B(12);
            if(y<barScreen.Top+B(3)) y=active.Rect.Bottom+B(12);
            var tip=Native.InBounds(barScreen,new Rectangle(x,y,w,h));
            Art.Panel(g,tip,B(8),Color.FromArgb(245,24,24,26));
            var tipRim=(RectangleF)tip; tipRim.Inflate(-0.5f,-0.5f);
            Art.Edge(g,tipRim,B(8)-0.5f,Art.HudBorder,1f);
            Art.Text(g,active.Tip,tip,Color.White,12*barZoom);
        }
    }
}
