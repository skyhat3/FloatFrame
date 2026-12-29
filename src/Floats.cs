using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FloatFrame
{
    internal sealed class CountDown : FloatForm
    {
        readonly Timer timer=new Timer { Interval=40 };
        readonly Stopwatch watch=new Stopwatch();
        readonly string label;
        readonly int seconds;
        internal bool Completed;
        internal CountDown(int duration,string message,Point center)
        {
            label=message; seconds=duration;
            Zoom=Native.ScaleAt(center);
            var area=Screen.FromPoint(center).WorkingArea;
            Width=D(235); Height=D(60); Rounded(16);
            Location=new Point(area.Left+(area.Width-Width)/2,area.Top+D(32));
            timer.Tick+=delegate {
                if(watch.Elapsed.TotalSeconds>=seconds) { timer.Stop(); Completed=true; Close(); }
                else Invalidate();
            };
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e); watch.Start(); timer.Start(); Activate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias; g.Clear(Art.Ink);
            double remaining=Math.Max(0,seconds-watch.Elapsed.TotalSeconds);
            using(var p=new Pen(Color.FromArgb(141,134,255),D(3)){StartCap=LineCap.Round,EndCap=LineCap.Round})
                g.DrawArc(p,D(12),D(12),D(36),D(36),-90,(float)(remaining*360/seconds));
            Art.Text(g,Math.Max(1,(int)Math.Ceiling(remaining)).ToString(),new Rectangle(0,0,D(60),Height),Color.White,D(19),true,true,true);
            Art.Text(g,label,new Rectangle(D(64),0,D(126),Height),Color.White,D(15),true,false);
            Art.Icon(g,"close",new Rectangle(D(202),D(21),D(18),D(18)),Art.Dim);
        }
        protected override void OnMouseDown(MouseEventArgs e) { if(e.X>Width-D(50) || e.Button==MouseButtons.Right) Close(); else StartDrag(); }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData) { if(keyData==Keys.Escape) { Close(); return true; } return base.ProcessCmdKey(ref msg,keyData); }
        protected override void Dispose(bool disposing) { if(disposing) timer.Dispose(); base.Dispose(disposing); }
    }

    // A hollow, click-through rim lives outside the chosen pixels. The center is
    // not part of the window, so the user's desktop remains fully interactive.
    internal sealed class RecordRim : FloatForm
    {
        readonly int thickness;
        bool paused;
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get {
                var p=base.CreateParams;
                p.ExStyle|=0x08000000|0x20|0x80000;
                return p;
            }
        }
        internal RecordRim(Rectangle area)
        {
            var middle=new Point(area.X+area.Width/2,area.Y+area.Height/2);
            Zoom=Native.ScaleAt(middle);
            thickness=Math.Max(2,D(2));
            var frame=area; frame.Inflate(thickness,thickness);
            Bounds=frame;
            var shape=new Region(ClientRectangle);
            shape.Exclude(new Rectangle(thickness,thickness,area.Width,area.Height));
            Region=shape;
            Opacity=.86;
            Text="浮帧 · 录制区域";
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e); Native.Exclude(Handle);
        }
        internal void Paused(bool hold)
        {
            if (paused==hold) return;
            paused=hold; Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(paused?Color.FromArgb(249,173,54):Color.FromArgb(245,78,103));
        }
    }

    internal sealed class RecordBar : FloatForm
    {
        readonly Recorder recorder;
        readonly Rectangle pause,stop;
        readonly ToolTip tooltip=new ToolTip { InitialDelay=250,ReshowDelay=90 };
        readonly string pauseKey,stopKey;
        readonly bool systemAudio,microphone;
        string hover="";
        bool stopping;
        internal bool Excluded;
        protected override bool ShowWithoutActivation { get { return true; } }
        internal RecordBar(Recorder capture, RecordingOptions config,Prefs prefs)
        {
            recorder=capture; systemAudio=config.SystemSound; microphone=config.Microphone;
            pauseKey=prefs.Key(Command.Pause); stopKey=prefs.Key(Command.Record);
            var rect=config.Area;
            var p=new Point(rect.Left+rect.Width/2,rect.Top+rect.Height/2);
            var area=Screen.FromPoint(p).WorkingArea;
            Zoom=Native.ScaleAt(p);
            int extra=systemAudio && microphone ? 22:0;
            Size=new Size(D(256+extra),D(52)); Rounded(14);
            int y=rect.Top-Height-D(10);
            if (y<area.Top) y=rect.Bottom+D(10);
            if (y+Height>area.Bottom) y=area.Top+D(16);
            var pos=new Rectangle(p.X-Width/2,y,Width,Height);
            Location=Native.InBounds(area,pos).Location;
            pause=new Rectangle(D(157+extra),D(6),D(40),D(40));
            stop=new Rectangle(D(206+extra),D(6),D(40),D(40));
            Text="浮帧 · 录屏控制";
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Excluded=Native.Exclude(Handle); }
        internal void Finish() { if(stopping) return; stopping=true; recorder.Stop(); Invalidate(); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            string value=pause.Contains(e.Location)?"pause":stop.Contains(e.Location)?"stop":e.X>=D(131)&&e.X<pause.X?"audio":"move";
            if(value==hover) return;
            hover=value;
            Cursor=hover=="move" || hover=="audio"?Cursors.SizeAll:Cursors.Hand;
            string sound=microphone ? (systemAudio?"系统声音 + 麦克风":"麦克风") : (systemAudio?"系统声音":"静音录制");
            tooltip.SetToolTip(this,hover=="pause"?"暂停或继续  "+pauseKey:hover=="stop"?"停止并保存  "+stopKey:
                hover=="audio"?sound:Excluded?"拖动控制条":"拖动控制条 · 当前系统可能将其录入画面");
            Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e) { hover=""; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if(e.Button!=MouseButtons.Left) return;
            if(pause.Contains(e.Location)) recorder.TogglePause();
            else if(stop.Contains(e.Location)) Finish();
            else StartDrag();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics; g.Clear(Art.Ink); g.SmoothingMode=SmoothingMode.AntiAlias;
            var s=recorder.State; bool paused=s==RecorderState.Paused;
            var t=recorder.Duration;
            Art.Icon(g,"grip",new Rectangle(D(7),D(16),D(20),D(20)),Art.Dim);
            Color signal=paused ? Color.FromArgb(255,201,104):Art.Coral;
            if(paused || t.Milliseconds<660)
                using(var b=new SolidBrush(signal)) g.FillEllipse(b,D(33),D(21),D(10),D(10));
            string text=stopping || s==RecorderState.Saving ? "保存中…":s==RecorderState.Starting?"准备中…":Recorder.Display(t);
            Art.Text(g,text,new Rectangle(D(47),0,D(85),Height),paused?signal:Color.White,D(t.TotalHours>=1?15:18),true,true,true);
            if(systemAudio || !microphone) Art.Icon(g,systemAudio?"sound":"mute",new Rectangle(D(133),D(17),D(18),D(18)),systemAudio?Art.Mint:Art.Dim);
            if(microphone) Art.Icon(g,"mic",new Rectangle(D(systemAudio?155:133),D(17),D(18),D(18)),Art.Mint);
            Art.Panel(g,pause,D(11),hover=="pause"?Color.FromArgb(85,88,112):Color.FromArgb(57,60,81));
            Art.Icon(g,paused?"play":"pause",Art.Center(pause,D(21)),Color.White);
            Art.Panel(g,stop,D(11),hover=="stop"?Color.FromArgb(255,111,122):Color.FromArgb(237,72,91));
            Art.Icon(g,"stop",Art.Center(stop,D(20)),Color.White);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
        {
            if(keyData==Keys.Space) { recorder.TogglePause(); return true; }
            return base.ProcessCmdKey(ref msg,keyData);
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason==CloseReason.UserClosing && recorder.State!=RecorderState.Done && recorder.State!=RecorderState.Error) {
                e.Cancel=true; Finish();
            }
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing) { if (disposing) tooltip.Dispose(); base.Dispose(disposing); }
    }

    internal sealed class Toast : FloatForm
    {
        readonly Timer timer=new Timer();
        readonly string message,detail;
        readonly Action action;
        readonly bool failure;
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get { var p=base.CreateParams; p.ExStyle|=0x08000000; return p; }
        }
        internal Toast(string title,string sub,bool alert,Action click)
        {
            message=title; detail=sub; action=click; failure=alert;
            var area=Screen.FromPoint(Native.Mouse).WorkingArea;
            int length=Art.Measure(message,D(14),true);
            if (!string.IsNullOrWhiteSpace(sub)) length=Math.Max(length,Art.Measure(sub,D(12)));
            Width=Math.Min(area.Width-D(10),Native.Clamp(length+D(82),D(182),D(560)));
            Height=D(string.IsNullOrWhiteSpace(sub)?49:67);
            Location=new Point(area.X+(area.Width-Width)/2,area.Bottom-Height-D(34));
            Rounded(13);
            Cursor=Cursors.Hand;
            timer.Interval=alert?5800:action==null?1800:4200;
            timer.Tick+=delegate { Close(); };
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); Native.Exclude(Handle); timer.Start(); }
        protected override void OnMouseEnter(EventArgs e) { timer.Stop(); }
        protected override void OnMouseLeave(EventArgs e) { timer.Start(); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool run=action!=null && e.Button==MouseButtons.Left && e.X<Width-D(30);
            Close(); if(run) action();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics; g.Clear(Art.Ink); g.SmoothingMode=SmoothingMode.AntiAlias;
            int cy=Height/2;
            Color c=failure?Art.Coral:Art.Mint;
            using(var b=new SolidBrush(Color.FromArgb(40,c))) g.FillEllipse(b,D(12),cy-D(13),D(26),D(26));
            Art.Icon(g,failure?"close":"check",new Rectangle(D(17),cy-D(8),D(16),D(16)),c);
            bool two=!string.IsNullOrWhiteSpace(detail);
            Art.Text(g,message,new Rectangle(D(48),two?D(9):0,Width-D(78),two?D(24):Height),Color.White,D(14),true,false);
            if(two) Art.Text(g,detail,new Rectangle(D(48),D(34),Width-D(78),D(22)),Art.Dim,D(12),false,false);
            Art.Icon(g,"close",new Rectangle(Width-D(27),cy-D(7),D(14),D(14)),Art.Dim);
        }
        protected override void Dispose(bool disposing) { if(disposing) timer.Dispose(); base.Dispose(disposing); }
    }
}
