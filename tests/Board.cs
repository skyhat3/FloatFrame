using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace FloatFrame
{
    // All live tests use this locally drawn, non-personal test window.
    internal sealed class Board : Form
    {
        internal static readonly Rectangle Ticket=new Rectangle(50,115,405,320);
        readonly Timer clock=new Timer { Interval=34 };
        internal int Tick;
        internal Board()
        {
            Text="浮帧 · 测试画板";
            StartPosition=FormStartPosition.Manual;
            FormBorderStyle=FormBorderStyle.None;
            AutoScaleMode=AutoScaleMode.None;
            DoubleBuffered=true; ShowInTaskbar=false; TopMost=true;
            var work=Screen.PrimaryScreen.WorkingArea;
            Bounds=new Rectangle(work.Left+(work.Width-960)/2,work.Top+(work.Height-540)/2,960,540);
            clock.Tick+=delegate { Tick++; Invalidate(new Rectangle(45,461,880,44)); };
        }
        internal void Animate() { clock.Start(); }
        internal void Freeze() { clock.Stop(); }
        static Color C(string hex) { return ColorTranslator.FromHtml(hex); }
        static void Label(Graphics g,string text,int x,int y,int w,int h,int size,string color,bool bold=false,bool latin=false)
        {
            Art.Text(g,text,new Rectangle(x,y,w,h),C(color),size,bold,false,latin);
        }
        internal static void Draw(Graphics g,int tick)
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(C("#EBEFF8"));
            using(var sky=new LinearGradientBrush(new Point(0,0),new Point(960,530),C("#E8EEFC"),C("#F6F1EA")))
                g.FillRectangle(sky,0,0,960,540);
            Art.Panel(g,new Rectangle(51,46,39,39),12,C("#403CA3"));
            Art.Icon(g,"pin",new Rectangle(59,54,23,23),Color.White);
            Label(g,"旅行手账",104,44,176,42,23,"#272C4B",true);
            Label(g,"浮帧  /  示例画面",765,46,160,40,16,"#656B83");
            Art.Panel(g,Ticket,22,Color.White);
            Label(g,"周末散步计划",81,143,315,48,26,"#1D233F",true);
            Label(g,"周六    ·    3 个目的地",82,189,315,27,15,"#778198");
            var times=new[]{"09:30","14:00","17:30"};
            var names=new[]{"街角咖啡馆","沿江公园","山顶观景台"};
            var colors=new[]{"#FA9659","#5F69DD","#27A697"};
            for(int i=0;i<3;i++) {
                int top=236+i*58;
                if(i<2) using(var line=new Pen(C("#F0F1F5"))) g.DrawLine(line,81,top+51,424,top+51);
                using(var dot=new SolidBrush(C(colors[i]))) g.FillEllipse(dot,83,top+19,10,10);
                Label(g,times[i],107,top,93,47,20,"#323857",true,true);
                Label(g,names[i],206,top,180,47,19,"#3E435D");
            }
            var scene=new Rectangle(481,115,429,320);
            var state=g.Save();
            using(var clip=Art.Round(scene,22)) g.SetClip(clip,CombineMode.Intersect);
            using(var sky=new LinearGradientBrush(new Point(500,115),new Point(510,412),C("#76A6D9"),C("#FFE7BF")))
                g.FillRectangle(sky,scene);
            using(var sun=new SolidBrush(C("#FFF4BD"))) g.FillEllipse(sun,754,151,112,112);
            using(var hill=new SolidBrush(C("#7796AD"))) g.FillPolygon(hill,new[]{new Point(470,342),new Point(546,289),new Point(646,193),new Point(730,280),new Point(767,245),new Point(922,337),new Point(922,439),new Point(470,439)});
            using(var slope=new SolidBrush(C("#FFF6E3"))) g.FillPolygon(slope,new[]{new Point(603,234),new Point(646,193),new Point(689,238),new Point(659,226),new Point(648,235),new Point(634,222)});
            using(var hill=new SolidBrush(C("#426882"))) g.FillPolygon(hill,new[]{new Point(472,248),new Point(547,282),new Point(632,311),new Point(678,334),new Point(743,309),new Point(831,262),new Point(928,201),new Point(928,444),new Point(473,444)});
            using(var hill=new SolidBrush(C("#233F5E"))) g.FillPolygon(hill,new[]{new Point(470,388),new Point(549,323),new Point(710,382),new Point(743,366),new Point(801,340),new Point(926,305),new Point(926,443),new Point(470,443)});
            Label(g,"MOUNTAIN   WALK",513,358,380,50,23,"#FAFAFC",true,true);
            g.Restore(state);
            Art.Panel(g,new Rectangle(50,477,860,8),4,C("#D7DCEC"));
            int position=(tick*11)%850;
            Art.Panel(g,new Rectangle(50,477,Math.Max(8,position),8),4,C("#6657EF"));
            using(var ball=new SolidBrush(C("#685BE4"))) g.FillEllipse(ball,45+position,471,20,20);
        }
        internal static Bitmap Snapshot()
        {
            var b=new Bitmap(960,540,PixelFormat.Format32bppRgb);
            using(var g=Graphics.FromImage(b)) Draw(g,30);
            return b;
        }
        protected override void OnPaint(PaintEventArgs e) { Draw(e.Graphics,Tick); }
        protected override void Dispose(bool disposing) { if(disposing) clock.Dispose(); base.Dispose(disposing); }
    }
}
