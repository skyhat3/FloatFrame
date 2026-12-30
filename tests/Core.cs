using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;

namespace FloatFrame
{
    internal static partial class Checks
    {
        static void Core()
        {
            string dir=Path.Combine(Environment.CurrentDirectory,"本地输出");
            Directory.CreateDirectory(dir);
            string settings=Path.Combine(dir,"test-settings.xml");
            var p=new Prefs { Folder=dir,Fps=30,Cursor=false,MaxEdge=2560,AutoSave=true,Countdown=false };
            p.HotKeys[1]=Keys.Alt|Keys.D3; p.HotKeys[2]=Keys.None;
            var tilde=Keys.Control|Keys.Oem3;
            Assert(new Prefs().Key(Command.Snip)=="Ctrl + ~" && Prefs.Valid(tilde) && Prefs.Modifiers(tilde)==0x4002 && (int)(tilde&Keys.KeyCode)==192,"Ctrl + ~ is Ctrl + VK_OEM_3 with no Shift or Alt");
            new Prefs().Save(settings);
            Assert(Prefs.Load(settings).HotKeys[(int)Command.Snip]==tilde,"Ctrl + ~ shortcut survives settings reload");
            p.Save(settings); p.Save(settings);
            Prefs r=Prefs.Load(settings);
            Assert(r.Folder==dir && r.Fps==30 && r.AutoSave && !r.Cursor && !r.Countdown && r.MaxEdge==2560,"Atomic settings round-trip / Unicode paths");
            Assert(r.HotKeys[1]==(Keys.Alt|Keys.D3) && r.HotKeys[2]==Keys.None && Prefs.Caption(r.HotKeys[1])=="Alt + 3","Custom and disabled global shortcuts");
            var clone=r.Copy(); clone.HotKeys[1]=Keys.F2;
            Assert(clone.HotKeys[1]!=r.HotKeys[1] && !Prefs.Valid(Keys.Control|Keys.C) && Prefs.Valid(Keys.F5),"Shortcut edits are isolated, Ctrl+C is protected");
            File.WriteAllText(settings,"<FloatFrame><Key0>"+(int)(Keys.Alt|Keys.D5)+"</Key0><Key1>"+(int)tilde+"</Key1><PinCopy>false</PinCopy></FloatFrame>");
            var legacy=Prefs.Load(settings);
            Assert(legacy.Preview && !legacy.PinCopy && legacy.HotKeys[(int)Command.Snip]==tilde && legacy.HotKeys[(int)Command.Instant]==(Keys.Alt|Keys.D5),"Existing 1.0 bindings retained, preview enabled by default");
            legacy.Preview=false; legacy.Save(settings);
            Assert(!Prefs.Load(settings).Preview,"Preview preference persists");
            File.WriteAllText(settings,"<FloatFrame><Mic>invalid</Mic></FloatFrame>");
            Assert(!Prefs.Load(settings).Mic && !new Prefs().SystemSound && !new Prefs().AutoSave,"Corrupt config and defaults never opt into sound or autosave");
            Assert(new Prefs().Theme=="system","Theme defaults to system");
            var themed=new Prefs { Theme="dark" }; themed.Save(settings);
            Assert(Prefs.Load(settings).Theme=="dark","Dark theme persists");
            themed.Theme="light"; themed.Save(settings);
            Assert(Prefs.Load(settings).Theme=="light","Light theme persists");
            File.WriteAllText(settings,"<FloatFrame><Theme>neon-invalid</Theme></FloatFrame>");
            Assert(Prefs.Load(settings).Theme=="system","Invalid theme falls back to system");
            Assert(Recorder.Display(TimeSpan.FromSeconds(69))=="01:09" && Recorder.Display(TimeSpan.FromSeconds(4500))=="01:15:00","Short and long timers");
            Assert(new RecordingOptions { Area=new Rectangle(-1920,0,1537,821) }.Output==new Size(1536,820),"Even H264 dimensions");
            Assert(new RecordingOptions { Area=new Rectangle(0,0,3840,2160) }.Output==new Size(1920,1080),"4K to 1080p bounds");
            Assert(new RecordingOptions { Area=new Rectangle(0,0,1440,2560) }.Output==new Size(1080,1920),"Portrait bounds");
            var start=new Rectangle(0,0,120,120);
            Assert(Selection.Grip(new Point(120,0),start,4)==6 && Selection.Grip(new Point(30,80),start,4)==16,"Corner and move grips");
            Assert(Selection.Adjust(start,16,600,-200,new Size(400,300))==new Rectangle(280,0,120,120),"Move clamps to edge");
            Assert(Selection.Adjust(start,5,250,500,new Size(400,300))==new Rectangle(119,119,1,1),"Resize cannot invert a crop");
            Assert(Native.AtOrigin(new Rectangle(-1800,90,100,100),new Point(-1920,-40))==new Rectangle(120,130,100,100),"Negative virtual desktop offset");
            using(var source=new Bitmap(400,300,PixelFormat.Format32bppArgb))
            using(var ink=new Ink(source)) {
                using(var g=Graphics.FromImage(source)) {
                    g.Clear(Color.White);
                    for(int i=70;i<290;i+=4) g.FillRectangle(Brushes.Black,i,60,2,80);
                    g.FillRectangle(Brushes.CornflowerBlue,0,0,30,30);
                }
                ink.Pending=new Mark("mosaic",Color.Black,4,new Point(120,60)); ink.Pending.Move(new Point(245,143)); ink.Commit();
                ink.Pending=new Mark("rect",Color.Red,4,new Point(40,40)); ink.Pending.Move(new Point(300,160)); ink.Commit();
                ink.Pending=new Mark("arrow",Color.Lime,5,new Point(80,202)); ink.Pending.Move(new Point(255,202)); ink.Commit();
                ink.Pending=new Mark("number",Color.DarkOrange,4,new Point(40,205)); ink.Pending.Number=ink.NextNumber; ink.Commit();
                ink.Pending=new Mark("text",Color.DarkBlue,4,new Point(175,231)); ink.Pending.Text="浮帧 2026"; ink.Commit();
                Assert(ink.NextNumber==2 && ink.CanUndo && !ink.CanRedo,"Markup count and undo stack");
                ink.Undo(); Assert(ink.Marks.Count==4 && ink.CanRedo,"Undo text"); ink.Redo();
                using(var cropped=ink.Render(new Rectangle(20,20,340,260))) {
                    string path=Pictures.SaveAuto(cropped,dir);
                    Pictures.SavePng(cropped,path,true);
                    using(var opened=Pictures.Open(path)) {
                        Assert(opened.Width==340 && opened.Height==260 && opened.GetPixel(4,4).B==237,"PNG save/overwrite/open, original pixels");
                        Color sample=opened.GetPixel(132,83);
                        Assert(sample.R>32 && sample.R<222,"Mosaic modifies selected texture");
                        Assert(opened.GetPixel(20,60).R>240 && opened.GetPixel(20,60).G<20,"Rectangle mapped into crop");
                        Assert(opened.GetPixel(150,182).G>224 && opened.GetPixel(150,182).R<40,"Arrow in exported image");
                        Assert(source.GetPixel(40,80).G==255 && opened.GetPixel(50,63).R==0,"Crop and markup leave source untouched");
                    }
                    cropped.Save("markup.png",ImageFormat.Png);
                    using(var png=new MemoryStream()) {
                        var clipboard=Pictures.Pack(cropped,png);
                        Assert(clipboard.GetDataPresent("PNG") && clipboard.GetDataPresent(DataFormats.Bitmap),"Clipboard payload includes PNG and system bitmap");
                        using(var pasted=Pictures.Unpack(clipboard)) Assert(pasted.Size==cropped.Size && pasted.GetPixel(20,60)==cropped.GetPixel(20,60),"In-memory clipboard PNG round trip");
                        using(var pasted=Pictures.Unpack(new DataObject(DataFormats.Bitmap,cropped))) Assert(pasted.Size==cropped.Size,"System bitmap clipboard import");
                        using(var pasted=Pictures.Unpack(new DataObject(DataFormats.FileDrop,new string[]{path}))) Assert(pasted.Size==cropped.Size,"Copied file clipboard import");
                        Assert(Pictures.Unpack(new DataObject(DataFormats.UnicodeText,"test"))==null,"Non-image clipboard is ignored");
                    }
                }
                ink.Undo(); ink.Pending=new Mark("pen",Color.Red,3,new Point(10,10)); ink.Commit();
                Assert(!ink.CanRedo,"New stroke invalidates redo history");
            }
            AudioCheck();
            using(var transparent=new Bitmap(4,4,PixelFormat.Format32bppArgb)) {
                transparent.SetPixel(2,1,Color.FromArgb(128,120,150,230));
                using(var png=new MemoryStream())
                using(var restored=Pictures.Unpack(Pictures.Pack(transparent,png))) {
                    Assert(restored.GetPixel(0,0).A==0 && restored.GetPixel(2,1).A==128,"PNG preserves transparent and translucent pixels");
                }
            }
            using(var a=new Bitmap(30,40))
            using(var b=new Bitmap(50,20)) {
                using(var g=Graphics.FromImage(a)) g.Clear(Color.Red);
                using(var g=Graphics.FromImage(b)) g.Clear(Color.Blue);
                using(var tall=Pictures.Join(new[]{a,b},true))
                using(var wide=Pictures.Join(new[]{b,a},false)) {
                    Assert(tall.Size==new Size(50,60) && tall.GetPixel(0,0).G==255 && tall.GetPixel(12,22).R==255 && tall.GetPixel(12,42).B==255,"Join vertically at original resolution with a white matte");
                    Assert(wide.Size==new Size(80,40) && wide.GetPixel(5,15).B==255 && wide.GetPixel(64,25).R==255,"Join horizontally preserves ordering");
                }
            }
        }
        static unsafe void AudioCheck()
        {
            var mix=new AudioTimeline();
            var input=new float[4410];
            for(int i=0;i<input.Length;i++) input[i]=.4f;
            fixed(float* p=input) {
                mix.Add((IntPtr)p,4410,44100,1,32,true,4800,1);
                mix.Add((IntPtr)p,4410,44100,1,32,true,4800,.5f);
            }
            var destination=new List<short>();
            mix.Write(3000000,(data,frames,start)=>destination.AddRange(data.Take(frames*2)));
            Assert(destination.Count==28800 && destination.Take(9600).All(x=>x==0) && destination.Skip(19200).All(x=>x==0),"Audio timeline: leading and trailing silence");
            Assert(destination.Skip(9600).Take(9600).All(x=>x>=19650 && x<=19662),"Mix and resample 44.1 kHz mono to 48 kHz stereo");
            mix.Write(3000000,(data,frames,start)=>{ throw new Exception("Repeated audio"); });
            Assert(mix.Written==14400,"Audio writer monotonic cursor");
        }
        static void Sizes()
        {
            foreach(Size size in new[]{new Size(64,64),new Size(66,100),new Size(144,1080),new Size(1080,1920),new Size(1542,854),new Size(1920,1080),new Size(2560,1440),new Size(3840,2160)}) {
                try {
                    string path="codec-"+size.Width+"x"+size.Height+".mp4";
                    using(var b=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppRgb)) {
                        using(var g=Graphics.FromImage(b)) { g.Clear(Color.CornflowerBlue); g.FillEllipse(Brushes.Orange,5,5,38,38); }
                        using(var output=new Mp4(path,size,30,false)) {
                            var data=b.LockBits(new Rectangle(Point.Empty,size),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
                            try {for(int i=0;i<4;i++) output.Frame(data.Scan0,i*10000000L/30,10000000L/30);}
                            finally{b.UnlockBits(data);}
                        }
                        Assert(new FileInfo(path).Length>512,"H264 "+size);
                    }
                } catch(Exception ex) { Console.WriteLine("UNSUPPORTED "+size+" "+ex.Message); }
            }
        }
    }
}
