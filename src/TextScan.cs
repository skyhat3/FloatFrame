using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using Windows.Storage.Streams;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace FloatFrame
{
    internal static class TextScan
    {
        // Input ownership stays with the caller. No files, network or cloud services.
        internal static async Task<string> Read(Bitmap picture)
        {
            var languages=OcrEngine.AvailableRecognizerLanguages;
            var zh=languages.FirstOrDefault(x=>x.LanguageTag.StartsWith("zh",StringComparison.OrdinalIgnoreCase));
            var engine=zh==null ? OcrEngine.TryCreateFromUserProfileLanguages() : OcrEngine.TryCreateFromLanguage(zh);
            if (engine==null && languages.Count!=0) engine=OcrEngine.TryCreateFromLanguage(languages[0]);
            if (engine==null) throw new InvalidOperationException("未找到文字识别语言。请在 Windows 语言选项中安装中文或英文的「光学字符识别」。");
            int longest=Math.Max(picture.Width,picture.Height);
            double scale=Math.Min(longest<1500 ? 2.0:1.0,Math.Min(3600,OcrEngine.MaxImageDimension)/(double)longest);
            int w=Math.Max(1,(int)(picture.Width*scale)),h=Math.Max(1,(int)(picture.Height*scale));
            byte[] pixels=new byte[w*h*4];
            using (var bmp=new Bitmap(w,h,PixelFormat.Format32bppRgb))
            {
                using (var g=Graphics.FromImage(bmp)) {
                    g.Clear(Color.White);
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.DrawImage(picture,0,0,w,h);
                }
                var data=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
                try { Marshal.Copy(data.Scan0,pixels,0,pixels.Length); }
                finally { bmp.UnlockBits(data); }
            }
            IBuffer buffer;
            using (var writer=new DataWriter()) { writer.WriteBytes(pixels); buffer=writer.DetachBuffer(); }
            using (var source=SoftwareBitmap.CreateCopyFromBuffer(buffer,BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Ignore))
            {
                var wait=new TaskCompletionSource<OcrResult>(TaskCreationOptions.RunContinuationsAsynchronously);
                var op=engine.RecognizeAsync(source);
                op.Completed=(job,state)=>{
                    try { wait.TrySetResult(job.GetResults()); } catch(Exception ex) { wait.TrySetException(ex); }
                };
                var result=await wait.Task;
                return string.Join(Environment.NewLine,result.Lines.Select(l=>
                    Regex.Replace(l.Text,@"(?<=[\u3000-\u9fff\uff00-\uffef]) +(?=[\u3000-\u9fff\uff00-\uffef])",""))).Trim();
            }
        }
    }
}
