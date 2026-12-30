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
            Width=D(236); Height=D(52); Rounded(26);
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
            var g=e.Graphics;
            Art.CapsuleSurface(g,Width,Height,D(26),Art.HudSolid);
            double remaining=Math.Max(0,seconds-watch.Elapsed.TotalSeconds);
            using(var track=new Pen(Color.FromArgb(42,255,255,255),D(2.5)))
                g.DrawEllipse(track,D(10),D(10),D(32),D(32));
            using(var p=new Pen(Art.AccentDark,D(2.8)){StartCap=LineCap.Round,EndCap=LineCap.Round})
                g.DrawArc(p,D(10),D(10),D(32),D(32),-90,(float)(remaining*360/seconds));
            Art.Text(g,Math.Max(1,(int)Math.Ceiling(remaining)).ToString(),new Rectangle(D(10),D(10),D(32),D(32)),Color.White,D(16),true,true,true);
            Art.Text(g,label,new Rectangle(D(54),0,D(138),Height),Color.White,D(14),true,false);
            Art.Icon(g,"close",new Rectangle(D(198),D(18),D(16),D(16)),Art.Dim);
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
            e.Graphics.Clear(paused?Art.Amber:Art.Coral);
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
            int extra=systemAudio && microphone ? 24:0;
            Size=new Size(D(258+extra),D(48)); Rounded(24);
            int y=rect.Top-Height-D(10);
            if (y<area.Top) y=rect.Bottom+D(10);
            if (y+Height>area.Bottom) y=area.Top+D(16);
            var pos=new Rectangle(p.X-Width/2,y,Width,Height);
            Location=Native.InBounds(area,pos).Location;
            pause=new Rectangle(D(174+extra),D(7),D(34),D(34));
            stop=new Rectangle(D(215+extra),D(7),D(34),D(34));
            Text="浮帧 · 录屏控制";
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Excluded=Native.Exclude(Handle); }
        internal void Finish() { if(stopping) return; stopping=true; recorder.Stop(); Invalidate(); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            string value=pause.Contains(e.Location)?"pause":stop.Contains(e.Location)?"stop":e.X>=D(138)&&e.X<pause.X?"audio":"move";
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
            var g=e.Graphics;
            Art.CapsuleSurface(g,Width,Height,D(24),Art.HudSolid);
            var s=recorder.State; bool paused=s==RecorderState.Paused;
            var t=recorder.Duration;
            Art.Icon(g,"grip",new Rectangle(D(12),D(15),D(18),D(18)),Color.FromArgb(120,120,126));
            Color signal=paused ? Art.Amber : Art.Coral;
            if(paused || t.Milliseconds<660) {
                using(var halo=new SolidBrush(Color.FromArgb(56,signal))) g.FillEllipse(halo,D(34),D(16),D(16),D(16));
                using(var b=new SolidBrush(signal)) g.FillEllipse(b,D(37),D(19),D(10),D(10));
            } else {
                using(var dim=new SolidBrush(Color.FromArgb(62,signal))) g.FillEllipse(dim,D(37),D(19),D(10),D(10));
            }
            string text=stopping || s==RecorderState.Saving ? "保存中…":s==RecorderState.Starting?"准备中…":Recorder.Display(t);
            Art.Text(g,text,new Rectangle(D(53),0,D(84),Height),paused?signal:Color.White,D(t.TotalHours>=1?14:16.5),true,true,true);
            using(var sep=new Pen(Color.FromArgb(40,255,255,255))) g.DrawLine(sep,D(138),D(13),D(138),D(35));
            if(systemAudio || !microphone) Art.Icon(g,systemAudio?"sound":"mute",new Rectangle(D(146),D(16),D(16),D(16)),systemAudio?Art.Mint:Art.Dim);
            if(microphone) Art.Icon(g,"mic",new Rectangle(D(systemAudio?168:146),D(16),D(16),D(16)),Art.Mint);
            // Circular Apple Dynamic-Island buttons with comfortable vertical padding
            using(var pb=new SolidBrush(hover=="pause"?Art.HudHover:Art.HudElevated)) g.FillEllipse(pb,pause);
            Art.Icon(g,paused?"play":"pause",Art.Center(pause,D(16)),Color.White);
            using(var sb=new SolidBrush(hover=="stop"?Color.FromArgb(255,96,86):Art.Coral)) g.FillEllipse(sb,stop);
            Art.Icon(g,"stop",Art.Center(stop,D(15)),Color.White);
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
            Height=D(string.IsNullOrWhiteSpace(sub)?48:64);
            Location=new Point(area.X+(area.Width-Width)/2,area.Bottom-Height-D(34));
            Rounded(16);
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
            var g=e.Graphics;
            Art.CapsuleSurface(g,Width,Height,D(16),Art.HudSolid);
            int cy=Height/2;
            Color c=failure?Art.Coral:Art.Mint;
            using(var b=new SolidBrush(Color.FromArgb(44,c))) g.FillEllipse(b,D(12),cy-D(13),D(26),D(26));
            Art.Icon(g,failure?"close":"check",new Rectangle(D(17),cy-D(8),D(16),D(16)),c);
            bool two=!string.IsNullOrWhiteSpace(detail);
            Art.Text(g,message,new Rectangle(D(48),two?D(9):0,Width-D(78),two?D(23):Height),Color.White,D(13.5),false,false);
            if(two) Art.Text(g,detail,new Rectangle(D(48),D(33),Width-D(78),D(20)),Art.Dim,D(12),false,false);
            Art.Icon(g,"close",new Rectangle(Width-D(27),cy-D(7),D(14),D(14)),Art.Dim);
        }
        protected override void Dispose(bool disposing) { if(disposing) timer.Dispose(); base.Dispose(disposing); }
    }
}
