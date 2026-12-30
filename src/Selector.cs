using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

namespace FloatFrame
{
    internal sealed class CaptureResult
    {
        internal Use Action;
        internal Bitmap Image;
        internal string Text;
        internal Rectangle Region;
        internal RecordingOptions Video;
    }

    internal sealed partial class Selector : FloatForm
    {
        readonly Bitmap source;
        readonly Ink ink;
        readonly Mode mode;
        readonly bool pinOnRelease;
        readonly Prefs prefs;
        readonly List<Rectangle> windows;
        readonly Rectangle desktop;
        readonly Rectangle view;
        readonly Rectangle sourceBounds;
        readonly RecordingOptions video;
        readonly Timer hoverTimer=new Timer { Interval=420 };
        Point mouse,begin;
        Rectangle selection,anchor,snap;
        bool creating,dragging,drawing,mouseOnButton;
        int grip;
        string tool="move",hover="",message="";
        bool tipReady;
        int inkColor, weight=3;
        TextBox writing;
        // Apple System Colors (Red #FF3B30 kept first to satisfy Live.cs pixel checks)
        readonly Color[] shades={Color.FromArgb(255,59,48),Color.FromArgb(255,149,0),Color.FromArgb(255,204,0),Color.FromArgb(52,199,89),
            Color.FromArgb(0,122,255),Color.FromArgb(88,86,214),Color.White,Color.FromArgb(28,28,30)};
        internal CaptureResult Result { get; private set; }

        internal Selector(Bitmap picture,Rectangle physical,Mode type,Prefs options,List<Rectangle> targets=null,bool instant=false)
        {
            source=picture; desktop=physical; mode=type; prefs=options.Copy();
            pinOnRelease=instant && type==Mode.Snip;
            windows=targets??new List<Rectangle>();
            ink=new Ink(source);
            Zoom=Native.ScaleAt(Native.Mouse);
            sourceBounds=new Rectangle(Point.Empty,source.Size);
            mouse=Native.Mouse; mouse.Offset(-desktop.X,-desktop.Y);
            if (mode==Mode.Edit) {
                double fit=Math.Min(1,Math.Min((physical.Width-D(70))/(double)source.Width,(physical.Height-D(180))/(double)source.Height));
                Size size=new Size(Math.Max(1,(int)(source.Width*fit)),Math.Max(1,(int)(source.Height*fit)));
                view=new Rectangle((desktop.Width-size.Width)/2,(desktop.Height-size.Height)/2-D(14),size.Width,size.Height);
                selection=sourceBounds;
            } else view=new Rectangle(Point.Empty,desktop.Size);
            if (mode==Mode.Video)
                video=new RecordingOptions { Cursor=prefs.Cursor,SystemSound=prefs.SystemSound, Microphone=prefs.Mic,
                        MaxEdge=prefs.MaxEdge,Fps=prefs.Fps,Directory=prefs.Folder };
            Text=mode==Mode.Video?"浮帧 · 选择录制区域":mode==Mode.Edit?"浮帧 · 编辑贴图":"浮帧 · 截图";
            Cursor=Cursors.Cross;
            BackColor=Art.Ink;
            Bounds=desktop;
            hoverTimer.Tick+=delegate { hoverTimer.Stop(); tipReady=true; Invalidate(); };
            snap=TargetAt(mouse);
            Reflow();
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.SetWindowPos(Handle,(IntPtr)(-1),desktop.X,desktop.Y,desktop.Width,desktop.Height,0x40);
            Native.SetForegroundWindow(Handle); Activate(); Focus();
            mouse=PointToClient(Native.Mouse); snap=TargetAt(mouse);
            Invalidate();
        }
        protected override void WndProc(ref Message m)
        {
            const int WM_DISPLAYCHANGE=0x007E, WM_GETMINMAXINFO=0x0024;
            base.WndProc(ref m);
            if (m.Msg==WM_GETMINMAXINFO && m.LParam!=IntPtr.Zero && desktop.Width>0) {
                System.Runtime.InteropServices.Marshal.WriteInt32(m.LParam,32,Math.Max(32767,desktop.Width));
                System.Runtime.InteropServices.Marshal.WriteInt32(m.LParam,36,Math.Max(32767,desktop.Height));
            }
            if (m.Msg==WM_DISPLAYCHANGE && Visible && !IsDisposed) BeginInvoke(new Action(Close));
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) {
                hoverTimer.Dispose(); ink.Dispose(); source.Dispose();
                if (writing!=null) writing.Dispose();
            }
            base.Dispose(disposing);
        }
        Point ImagePoint(Point p)
        {
            int x=(int)Math.Round((p.X-view.X)*(double)source.Width/view.Width);
            int y=(int)Math.Round((p.Y-view.Y)*(double)source.Height/view.Height);
            return new Point(Native.Clamp(x,0,source.Width),Native.Clamp(y,0,source.Height));
        }
        Point DisplayPoint(Point p)
        {
            return new Point(view.X+(int)Math.Round(p.X*view.Width/(double)source.Width),
                view.Y+(int)Math.Round(p.Y*view.Height/(double)source.Height));
        }
        Rectangle Map(Rectangle r)
        {
            if (r.IsEmpty) return Rectangle.Empty;
            return Ink.Box(DisplayPoint(r.Location), DisplayPoint(new Point(r.Right,r.Bottom)));
        }
        Rectangle Monitor(Point client)
        {
            var p=client; p.Offset(desktop.Location);
            var visible=Rectangle.Intersect(Screen.FromPoint(p).Bounds,desktop);
            if(visible.Width<1 || visible.Height<1) return new Rectangle(Point.Empty,desktop.Size);
            return Native.AtOrigin(visible,desktop.Location);
        }
        Rectangle TargetAt(Point p)
        {
            if (mode==Mode.Edit || !selection.IsEmpty) return Rectangle.Empty;
            return windows.FirstOrDefault(b=>b.Contains(p));
        }
        void ResetCrop()
        {
            EndText(false);
            drawing=creating=dragging=barMoving=barHidden=false; floating=null; ink.Clear();
            selection=mode==Mode.Edit ? sourceBounds:Rectangle.Empty;
            snap=TargetAt(mouse); tool="move"; Cursor=Cursors.Cross;
            message=""; Reflow(); Invalidate();
        }
        void Full()
        {
            if(mode==Mode.Edit) selection=sourceBounds;
            else selection=Monitor(mouse);
            if (pinOnRelease && (ModifierKeys&Keys.Shift)==0) { Finish(Use.Pin); return; }
            snap=Rectangle.Empty;
            Reflow(); Invalidate();
        }
        void ActionFor(string id)
        {
            message="";
            switch (id) {
                case "close": Close(); return;
                case "undo": ink.Undo(); break;
                case "redo": ink.Redo(); break;
                case "copy": Finish(Use.Copy); return;
                case "save": Finish(Use.Save); return;
                case "pin": Finish(Use.Pin); return;
                case "scan": Finish(Use.Text); return;
                case "check": Finish(Use.Replace); return;
                case "record": Finish(Use.Record); return;
                case "screen": Full(); return;
                case "sound": video.SystemSound=!video.SystemSound; break;
                case "mic": video.Microphone=!video.Microphone; break;
                case "cursor": video.Cursor=!video.Cursor; break;
                case "clock": prefs.Countdown=!prefs.Countdown; break;
                case "thinner": weight=Math.Max(1,weight-1); break;
                case "thicker": weight=Math.Min(12,weight+1); break;
                default:
                    if (id.StartsWith("color")) inkColor=int.Parse(id.Substring(5));
                    else if (id=="weight") weight=weight>=8 ? 1:weight+1;
                    else {
                        if (tool!=id && id=="marker") inkColor=2;
                        else if (tool=="marker" && inkColor==2) inkColor=0;
                        tool=tool==id?"move":id;
                    }
                    break;
            }
            Reflow(); UpdateHover(); Invalidate();
        }
        Use DefaultAction { get { return mode==Mode.Edit ? Use.Replace:mode==Mode.Video ? Use.Record:Use.Copy; } }
        internal bool Countdown { get { return prefs.Countdown; } }
        void Finish(Use action)
        {
            EndText(true);
            if (Result!=null || (action!=Use.Color && (selection.Width<1 || selection.Height<1))) return;
            if (action==Use.Record && (selection.Width<64 || selection.Height<64)) {
                message="范围太小，请至少选择 64 × 64 像素"; Invalidate(); return;
            }
            var result=new CaptureResult { Action=action };
            var world=Map(selection); world.Offset(desktop.Location);
            result.Region=world;
            if (action==Use.Record) { video.Area=world; result.Video=video; }
            else if (action==Use.Color) result.Text=PixelCode();
            else result.Image=ink.Render(selection);
            Result=result; Close();
        }
        void ChangeHover(string value)
        {
            if (hover==value) return;
            hover=value; hoverTimer.Stop(); tipReady=false;
            if(hover.Length!=0) hoverTimer.Start();
        }
        void UpdateHover()
        {
            if (dragging || creating || drawing) return;
            Cell hit=cells.FirstOrDefault(c=>c.Rect.Contains(mouse));
            ChangeHover(hit==null?"":hit.Id);
            if (hit!=null || OnBar(mouse)) { Cursor=hit==null || hit.Disabled ? Cursors.Default:hit.Id=="grip"?Cursors.SizeAll:Cursors.Hand; return; }
            int part=selection.IsEmpty?0:Selection.Grip(mouse,Map(selection),D(5));
            switch(part) {
                case 1: case 2: Cursor=Cursors.SizeWE; return;
                case 4: case 8: Cursor=Cursors.SizeNS; return;
                case 5: case 10: Cursor=Cursors.SizeNWSE; return;
                case 9: case 6: Cursor=Cursors.SizeNESW; return;
                case 16:
                    if(tool=="move") { Cursor=Cursors.SizeAll; return; }
                    if(tool=="text") { Cursor=Cursors.IBeam; return; }
                    break;
            }
            Cursor=Cursors.Cross;
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); mouse=e.Location;
            if(e.Button==MouseButtons.Right) {
                if (writing!=null) EndText(false);
                else if (drawing || creating || dragging) ResetCrop();
                else if (selection.IsEmpty || mode==Mode.Edit) Close();
                else ResetCrop();
                return;
            }
            if (e.Button!=MouseButtons.Left) return;
            EndText(true); Focus(); message="";
            var hit=cells.FirstOrDefault(c=>c.Rect.Contains(mouse));
            if(hit!=null || OnBar(mouse)) {
                if(hit!=null && hit.Id=="grip") {
                    barMoving=true; mouseOnButton=false; Capture=true; ChangeHover("");
                    barOffset=new Point(mouse.X-toolbar.Left,mouse.Y-toolbar.Top);
                    return;
                }
                mouseOnButton=true; ChangeHover("");
                if (hit!=null && !hit.Disabled) ActionFor(hit.Id);
                return;
            }
            mouseOnButton=false;
            begin=ImagePoint(mouse);
            anchor=selection;
            grip=selection.IsEmpty ? 0:Selection.Grip(mouse,Map(selection),D(5));
            if(mode==Mode.Edit && grip==16 && tool=="move" && selection==sourceBounds && !ink.CanUndo && e.Clicks==1) grip=0;
            if (grip==16 && e.Clicks>=2 && tool=="move") { Finish(DefaultAction); return; }
            if (grip==16 && tool!="move") {
                int scaledWeight=Math.Max(1,(int)Math.Round(weight*Zoom*source.Width/view.Width));
                ink.Pending=new Mark(tool,shades[inkColor],scaledWeight,begin);
                if (tool=="text") { StartText(); return; }
                if (tool=="number") { ink.Pending.Number=ink.NextNumber; ink.Commit(); Reflow(); Invalidate(); return; }
                drawing=true;
            } else if (grip!=0) dragging=true;
            else {
                if (mode==Mode.Edit && !view.Contains(mouse)) return;
                if (ink.CanUndo) return;
                floating=null; barHidden=false;
                selection=Rectangle.Empty;
                snap=TargetAt(mouse);
                creating=true;
            }
            Capture=true; ChangeHover(""); Reflow(); Invalidate();
        }
        void Advance(Point p)
        {
            Point q=ImagePoint(p);
            if (creating) selection=Ink.Box(begin,q);
            if (dragging) selection=Selection.Adjust(anchor,grip,q.X-begin.X,q.Y-begin.Y,source.Size);
            if (drawing && ink.Pending!=null) {
                q.X=Native.Clamp(q.X,selection.X,selection.Right-1);
                q.Y=Native.Clamp(q.Y,selection.Y,selection.Bottom-1);
                ink.Pending.Move(q);
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e.Location==mouse && !selection.IsEmpty) return;
            Point prior=mouse; mouse=e.Location;
            if (barMoving) {
                floating=new Point(mouse.X-barOffset.X,mouse.Y-barOffset.Y);
                Reflow(); Invalidate(); return;
            }
            if (creating || dragging || drawing) { Advance(mouse); Invalidate(); return; }
            string oldHover=hover;
            UpdateHover();
            if (selection.IsEmpty) {
                var before=snap; snap=TargetAt(mouse);
                if (snap!=before || Monitor(mouse)!=Monitor(prior)) Invalidate();
                else if (prefs.Magnifier) { Invalidate(LensBox(prior)); Invalidate(LensBox(mouse)); }
            } else if (oldHover!=hover) Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button!=MouseButtons.Left) return;
            if (barMoving) {
                barMoving=false; Capture=false; mouse=e.Location;
                floating=toolbar.Location; UpdateHover(); Invalidate(); return;
            }
            if (mouseOnButton) { mouseOnButton=false; return; }
            mouse=e.Location;
            Advance(mouse);
            Capture=false;
            if (creating) {
                if (selection.Width<3 && selection.Height<3 && mode!=Mode.Edit) selection=snap.IsEmpty?Monitor(mouse):snap;
                else if(selection.Width<1 || selection.Height<1) selection=anchor;
                if (selection.Width>0 && selection.Height>0 && pinOnRelease && (ModifierKeys&Keys.Shift)==0) {
                    creating=false; Finish(Use.Pin); return;
                }
                if (selection.Width<1 || selection.Height<1) selection=Rectangle.Empty;
                if (selection!=anchor) ink.Clear();
            }
            if (drawing) ink.Commit();
            creating=drawing=dragging=false; snap=TargetAt(mouse); Reflow(); UpdateHover(); Invalidate();
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (tool!="move" && !drawing && writing==null) ActionFor(e.Delta>0?"thicker":"thinner");
        }
        void StartText()
        {
            var r=Map(selection);
            ink.Pending.TextPixels=Math.Max(7,(int)Math.Round((13+4*weight)*Zoom*source.Width/view.Width));
            int w=Math.Max(D(95),Math.Min(r.Right-mouse.X,D(390)));
            int h=D(60+weight*4);
            var box=Native.InBounds(Monitor(mouse),new Rectangle(mouse.X,mouse.Y,w,h));
            writing=new TextBox { Multiline=true, BorderStyle=BorderStyle.FixedSingle, BackColor=Art.Ink,
                ForeColor=shades[inkColor], Font=Art.Font((13+4*weight)*Zoom,true), Bounds=box,
                MaxLength=2000, ScrollBars=ScrollBars.Vertical, AcceptsReturn=true };
            if (inkColor==7) writing.BackColor=Color.White;
            Controls.Add(writing); writing.BringToFront(); writing.Focus();
            Invalidate();
        }
        void EndText(bool commit)
        {
            if (writing==null) return;
            var input=writing; writing=null;
            if (ink.Pending!=null && commit) {
                var lines=new List<string>();
                string value=input.Text;
                int start=0;
                for(int i=1;start<value.Length;i++) {
                    int end=input.GetFirstCharIndexFromLine(i);
                    if (end<=start) end=value.Length;
                    lines.Add(value.Substring(start,end-start).TrimEnd('\r','\n'));
                    start=end;
                }
                ink.Pending.Text=string.Join(Environment.NewLine,lines);
                ink.Commit();
            } else ink.Pending=null;
            Controls.Remove(input); input.Dispose(); Focus(); Reflow(); Invalidate();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
        {
            if (writing!=null) {
                if (keyData==Keys.Escape) { EndText(false); return true; }
                if (keyData==Keys.Enter || keyData==(Keys.Control|Keys.Enter)) { EndText(true); return true; }
                return base.ProcessCmdKey(ref msg,keyData);
            }
            if (keyData==Keys.Escape) { Close(); return true; }
            if (creating || dragging || drawing || barMoving) return true;
            if (keyData==Keys.Tab && !selection.IsEmpty) { barHidden=!barHidden; Reflow(); UpdateHover(); Invalidate(); return true; }
            if (keyData==Keys.F || (keyData==Keys.Space && selection.IsEmpty)) { Full(); return true; }
            if (selection.IsEmpty) {
                if(keyData==Keys.C && mode!=Mode.Video) { Finish(Use.Color); return true; }
                if(keyData==Keys.Enter) {
                    selection=snap.IsEmpty ? Monitor(mouse) : snap;
                    if (mode==Mode.Video) { Reflow(); Invalidate(); } else Finish(DefaultAction);
                    return true;
                }
                return base.ProcessCmdKey(ref msg,keyData);
            }
            int step=(keyData&Keys.Shift)!=0?10:1;
            Keys key=keyData&Keys.KeyCode;
            if(key==Keys.Down || key==Keys.Up || key==Keys.Left || key==Keys.Right) {
                selection=Selection.Adjust(selection,16,key==Keys.Left?-step:key==Keys.Right?step:0,
                    key==Keys.Up?-step:key==Keys.Down?step:0,source.Size);
                Reflow(); Invalidate(); return true;
            }
            if (keyData==Keys.Enter) { Finish(DefaultAction); return true; }
            if (keyData==Keys.Back) { ResetCrop(); return true; }
            if (mode!=Mode.Video) {
                switch(keyData) {
                    case Keys.Control|Keys.C: case Keys.C: Finish(Use.Copy); return true;
                    case Keys.Control|Keys.S: case Keys.S: Finish(Use.Save); return true;
                    case Keys.Control|Keys.Z: ActionFor("undo"); return true;
                    case Keys.Control|Keys.Y: ActionFor("redo"); return true;
                    case Keys.P: Finish(Use.Pin); return true;
                    case Keys.O: Finish(Use.Text); return true;
                    case Keys.V: ActionFor("move"); return true;
                    case Keys.R: ActionFor("rect"); return true;
                    case Keys.E: ActionFor("ellipse"); return true;
                    case Keys.A: ActionFor("arrow"); return true;
                    case Keys.B: ActionFor("pen"); return true;
                    case Keys.H: ActionFor("marker"); return true;
                    case Keys.M: ActionFor("mosaic"); return true;
                    case Keys.T: ActionFor("text"); return true;
                    case Keys.N: ActionFor("number"); return true;
                }
            }
            return base.ProcessCmdKey(ref msg,keyData);
        }
    }
}
