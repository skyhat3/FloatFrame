using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;

namespace FloatFrame
{
    internal static partial class Checks
    {
        static int count;
        internal static void Assert(bool valid,string message)
        {
            if (!valid) throw new Exception("FAIL: "+message);
            count++;
            Console.WriteLine("PASS: "+message);
        }

        [STAThread] static int Main(string[] args)
        {
            Environment.CurrentDirectory=AppDomain.CurrentDomain.BaseDirectory;
            try {
                Console.WriteLine("Starting "+DateTime.Now.ToString("s")+" | OS "+Environment.OSVersion+" | "+Environment.Version);
                if (args.Length==0 || Array.IndexOf(args,"media")>=0) MediaCheck();
                if (Array.IndexOf(args,"visual")>=0) Visual();
                if (Array.IndexOf(args,"startup")>=0) StartupTests();
                if (Array.IndexOf(args,"core")>=0) Core();
                if (Array.IndexOf(args,"sizes")>=0) Sizes();
                if (Array.IndexOf(args,"editors")>=0) EditorVisuals();
                if (Array.IndexOf(args,"live")>=0) Live();
                if (Array.IndexOf(args,"release")>=0) Smoke();
                Console.WriteLine("Completed: "+count+" assertions");
                return 0;
            } catch (Exception ex) { Console.WriteLine(ex); return 1; }
        }
        static void MediaCheck()
        {
            using(var b=new Bitmap(640,360,PixelFormat.Format32bppRgb)) {
                using(var output=new Mp4("synthetic.mp4",b.Size,24,true)) {
                    var sound=new short[4000];
                    for (int i=0;i<48;i++) {
                        using (var g=Graphics.FromImage(b))
                        using (var font=new Font("Microsoft YaHei UI",26,FontStyle.Bold)) {
                            g.Clear(Color.White);
                            g.FillRectangle(Brushes.DodgerBlue,0,0,640,54);
                            g.FillRectangle(Brushes.OrangeRed,0,310,640,50);
                            g.FillEllipse(Brushes.SeaGreen,20+i*10,64,38,38);
                            g.DrawString("浮帧  截图测试  2026",font,Brushes.Black,40,148);
                        }
                        b.RotateFlip(RotateFlipType.RotateNoneFlipY);
                        var data=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
                        try { output.Frame(data.Scan0,i*10000000L/24,10000000L/24); } finally { b.UnlockBits(data); }
                        b.RotateFlip(RotateFlipType.RotateNoneFlipY);
                        for(int f=0;f<2000;f++) sound[2*f]=sound[f*2+1]=(short)(Math.Sin((2000*i+f)*Math.PI/60)*5000);
                        output.Sound(sound,2000,i*2000);
                    }
                }
                Assert(new FileInfo("synthetic.mp4").Length>2000,"H264/AAC file created");
                b.Save("text-input.png",ImageFormat.Png);
                string text=Task.Run(()=>TextScan.Read(b)).GetAwaiter().GetResult();
                Console.WriteLine("OCR: "+text);
                Assert(text.Contains("2026"),"Windows offline recognition");
            }
        }
    }
}
