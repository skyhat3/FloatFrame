using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;

namespace FloatFrame
{
    internal sealed class RecordingOptions
    {
        public Rectangle Area;
        public string Directory;
        public int Fps=24;
        public int MaxEdge=1920;
        public bool Cursor=true, SystemSound=false, Microphone=false;
        public bool HasAudio { get { return SystemSound || Microphone; } }
        public Size Output {
            get {
                int w=Area.Width,h=Area.Height;
                double factor=Math.Min(1,Math.Min((double)MaxEdge/Math.Max(w,h),(MaxEdge*9.0/16)/Math.Min(w,h)));
                return new Size(Math.Max(64,(int)Math.Floor(w*factor/2)*2),Math.Max(64,(int)Math.Floor(h*factor/2)*2));
            }
        }
    }

    internal enum RecorderState { Starting, Running, Paused, Saving, Done, Error }
    internal sealed class Recorder
    {
        readonly RecordingOptions config;
        readonly AutoResetEvent signal=new AutoResetEvent(false);
        readonly object control=new object();
        volatile bool stop,hold;
        volatile RecorderState state;
        Thread worker;
        long current,epoch;
        internal string FinalPath,TempPath;
        internal string Failure;
        internal Bitmap Preview;
        internal int Frames;
        internal Recorder(RecordingOptions options) { config=options; }
        internal RecorderState State { get { return state; } }
        internal TimeSpan Duration {
            get {
                lock(control) {
                    return TimeSpan.FromTicks(Math.Max(0,current+(epoch==0?0:AudioTimeline.Now-epoch)));
                }
            }
        }
        internal static string Display(TimeSpan t)
        {
            return t.TotalHours<1 ? t.ToString(@"mm\:ss") : ((int)t.TotalHours).ToString("00")+":"+t.ToString(@"mm\:ss");
        }
        internal void Start()
        {
            if (worker!=null) throw new InvalidOperationException("录制已开始。");
            worker=new Thread(Run) { IsBackground=false,Name="FloatFrame.MP4" };
            worker.SetApartmentState(ApartmentState.MTA);
            worker.Start();
        }
        internal void TogglePause()
        {
            lock(control) {
                if (stop || (state!=RecorderState.Paused && state!=RecorderState.Running)) return;
                hold=!hold; signal.Set();
            }
        }
        internal void Stop()
        {
            lock(control) {
                if (stop || state==RecorderState.Done || state==RecorderState.Error) return;
                stop=true; signal.Set();
            }
        }
        internal bool Wait(int milliseconds) { return worker==null || worker.Join(milliseconds); }
        void Run()
        {
            try {
                Directory.CreateDirectory(config.Directory);
                if(config.Area.Width<64 || config.Area.Height<64) throw new InvalidOperationException("录制范围至少为 64 × 64 像素。");
                TempPath=Path.Combine(config.Directory,"浮帧_录制中_"+Guid.NewGuid().ToString("N")+".mp4");
                string path=Path.Combine(config.Directory,"录屏_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
                using(var input=new DesktopFrames(config.Area,config.Output))
                using(var system=config.SystemSound?new SoundSource(true):null)
                using(var mic=config.Microphone?new SoundSource(false):null)
                using(var writer=new Mp4(TempPath,config.Output,config.Fps,config.HasAudio)) {
                    if (!stop) Record(input,system,mic,writer);
                    state=RecorderState.Saving;
                }
                if (Frames>0) {
                    string final=path+".mp4";
                    for (int suffix=1;File.Exists(final);suffix++) final=path+"_"+suffix+".mp4";
                    File.Move(TempPath,final);
                    FinalPath=final;
                } else if (File.Exists(TempPath)) File.Delete(TempPath);
            } catch(Exception ex) {
                Failure=ex is COMException || ex is DllNotFoundException ?
                    "录制失败，请尝试降低分辨率或关闭声音，并检查 Windows 媒体功能。 ("+ex.HResult.ToString("X8")+")" : ex.Message;
                if (Frames==0 && TempPath!=null) { try { if(File.Exists(TempPath)) File.Delete(TempPath); } catch(IOException){} catch(UnauthorizedAccessException){} }
#if CHECKS
                Console.WriteLine(ex);
#endif
            } finally {
                lock(control) {
                    epoch=0;
                    state=Failure==null?RecorderState.Done:RecorderState.Error;
                    signal.Dispose();
                }
            }
        }
        void Record(DesktopFrames input,SoundSource system,SoundSource mic,Mp4 writer)
        {
            var track=config.HasAudio?new AudioTimeline():null;
            long interval=10000000L/config.Fps;
            long slot=0,lastEnd=0;
            bool active=false;
            while(true) {
                if (stop || hold) {
                    if (active) {
                        lock(control) {
                            current+=AudioTimeline.Now-epoch; epoch=0;
                            current=Math.Max(current,lastEnd);
                        }
                        if (track!=null) {
                            Drain(system,mic,track);
                            if (system!=null) system.Pause();
                            if (mic!=null) mic.Pause();
                            track.Write(current,writer.Sound);
                            track.ResetTail();
                        }
                        active=false;
                    }
                    if (stop) break;
                    state=RecorderState.Paused;
                    signal.WaitOne();
                    continue;
                }
                if (!active) {
                    long start=AudioTimeline.Now;
                    if (system!=null) system.Begin(start,track.Written);
                    if (mic!=null) mic.Begin(start,track.Written);
                    lock(control) { epoch=start; }
                    slot=Math.Max(slot,current*config.Fps/10000000L);
                    active=true;
                    state=RecorderState.Running;
                }
                long elapsed=Duration.Ticks;
                if (track!=null) {
                    Drain(system,mic,track);
                    track.Write(elapsed-1000000,writer.Sound);
                }
                long next=slot*10000000L/config.Fps;
                if (elapsed<next) {
                    int delay=(int)Math.Min(20,Math.Max(1,(next-elapsed)/10000));
                    signal.WaitOne(delay);
                    continue;
                }
                // Keep presentation timestamps on a real-time grid even if frames are dropped.
                if (Frames>0 && elapsed-next>=interval) slot=elapsed*config.Fps/10000000L;
                long stamp=slot*10000000L/config.Fps;
                lastEnd=(slot+1)*10000000L/config.Fps;
                input.Read(config.Cursor);
                writer.Frame(input.Pixels,stamp,lastEnd-stamp);
                if (Frames++==0) Preview=Thumbnail(input);
                slot++;
            }
        }
        static void Drain(SoundSource system,SoundSource mic,AudioTimeline track)
        {
            if (system!=null) system.Drain(track,mic==null ? 1f:0.7f);
            if (mic!=null) mic.Drain(track,system==null ? 1f:0.85f);
        }
        static Bitmap Thumbnail(DesktopFrames input)
        {
            int w=input.Output.Width,h=input.Output.Height;
            double scale=Math.Min(1,400.0/Math.Max(w,h));
            using(var view=new Bitmap(w,h,w*4,PixelFormat.Format32bppRgb,input.Pixels)) {
                var thumb=new Bitmap(Math.Max(1,(int)(w*scale)),Math.Max(1,(int)(h*scale)));
                using (var g=Graphics.FromImage(thumb)) {
                    g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                    g.DrawImage(view,0,0,thumb.Width,thumb.Height);
                }
                thumb.RotateFlip(RotateFlipType.RotateNoneFlipY);
                return thumb;
            }
        }
    }
}
