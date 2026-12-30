using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Linq;
using System.Diagnostics;

namespace FloatFrame
{
    internal enum Mode { Snip, Video, Edit }
    internal enum Use { Copy, Pin, Save, Text, Replace, Color, Record }
    // Numeric slots persist in settings.xml; do not reorder when changing the UI.
    internal enum Command { Instant, Snip, Record, Paste, Toggle, Pause }
    internal sealed class Prefs
    {
        public string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"浮帧");
        public bool AutoSave=false, PinCopy=true, Cursor=true, SystemSound=false, Mic=false;
        public bool Countdown=true, Magnifier=true, MinimizeOnClose=true, Preview=true;
        public string Theme="system";
        public int Fps=24, MaxEdge=1920;
        public Keys[] HotKeys={Keys.Control|Keys.Alt|Keys.Q,Keys.Control|Keys.Oem3,
            Keys.Control|Keys.Alt|Keys.R,Keys.Control|Keys.Alt|Keys.V,Keys.Control|Keys.Alt|Keys.H,Keys.Control|Keys.Alt|Keys.P};
        public static readonly string[] Names={"截图后直接置顶","截图","开始 / 停止录屏","剪贴板贴图","显示 / 隐藏贴图","暂停 / 继续录屏"};
        public static string ConfigFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FloatFrame","settings.xml"); } }
        public Prefs Copy() { var copy=(Prefs)MemberwiseClone(); copy.HotKeys=(Keys[])HotKeys.Clone(); return copy; }
        public static string Caption(Keys key)
        {
            if(key==Keys.None) return "未设置";
            var k=key & Keys.KeyCode;
            return ((key & Keys.Control)!=0?"Ctrl + ":"")+((key & Keys.Alt)!=0?"Alt + ":"")+
                ((key & Keys.Shift)!=0?"Shift + ":"")+(k==Keys.Oem3?"~":k>=Keys.D0 && k<=Keys.D9 ? ((int)k-(int)Keys.D0).ToString():k.ToString());
        }
        public static uint Modifiers(Keys key)
        {
            uint m=0x4000u; // MOD_NOREPEAT
            if ((key&Keys.Alt)!=0) m|=1;
            if ((key&Keys.Control)!=0) m|=2;
            if ((key&Keys.Shift)!=0) m|=4;
            return m;
        }
        public string Key(Command command) { return Caption(HotKeys[(int)command]); }
        public static bool Valid(Keys key)
        {
            var k=key&Keys.KeyCode;
            if (key==Keys.None) return true;
            if ((key&Keys.Modifiers)==Keys.Alt && k==Keys.F4) return false;
            if ((key&Keys.Modifiers)==Keys.Control && (k==Keys.C||k==Keys.V||k==Keys.X||k==Keys.S||k==Keys.A||k==Keys.Z||k==Keys.Y)) return false;
            return k>=Keys.F1 && k<=Keys.F11 ||
                (((key&(Keys.Alt|Keys.Control))!=0) && ((k>=Keys.A && k<=Keys.Z) || (k>=Keys.D0 && k<=Keys.D9) || k==Keys.Oem3));
        }
        public static Prefs Load(string path)
        {
            var defaults=new Prefs();
            try {
                if (!File.Exists(path)) return defaults;
                var cfg=defaults.Copy();
                XElement root;
                using(var xr=XmlReader.Create(path,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null, MaxCharactersInDocument=65536 }))
                    root=XElement.Load(xr);
                string folder=(string)root.Element("Folder");
                if (!string.IsNullOrWhiteSpace(folder) && Path.IsPathRooted(folder)) cfg.Folder=folder;
                cfg.AutoSave=(bool?)root.Element("AutoSave")??false;
                cfg.PinCopy=(bool?)root.Element("PinCopy")??true;
                cfg.Preview=(bool?)root.Element("Preview")??true;
                cfg.Cursor=(bool?)root.Element("Cursor")??true;
                cfg.SystemSound=(bool?)root.Element("SystemSound")??false;
                cfg.Mic=(bool?)root.Element("Mic")??false;
                cfg.Countdown=(bool?)root.Element("Countdown")??true;
                cfg.Magnifier=(bool?)root.Element("Magnifier")??true;
                cfg.MinimizeOnClose=(bool?)root.Element("MinimizeOnClose")??true;
                cfg.Theme=FloatFrame.Theme.Normalize((string)root.Element("Theme"));
                int fps=(int?)root.Element("Fps")??24, edge=(int?)root.Element("MaxEdge")??1920;
                if(new[]{15,24,30}.Contains(fps)) cfg.Fps=fps;
                if(new[]{1280,1920,2560,3840}.Contains(edge)) cfg.MaxEdge=edge;
                for(int i=0;i<cfg.HotKeys.Length;i++) {
                    var k=(Keys)((int?)root.Element("Key"+i)??(int)cfg.HotKeys[i]);
                    if (Valid(k)) cfg.HotKeys[i]=k;
                }
                return cfg;
            } catch (Exception) { return defaults; }
        }
        public void Save(string path)
        {
            var root=new XElement("FloatFrame",new XElement("Folder",Folder),
                new XElement("AutoSave",AutoSave),new XElement("PinCopy",PinCopy),new XElement("Preview",Preview),
                new XElement("Cursor",Cursor),new XElement("SystemSound",SystemSound),
                new XElement("Mic",Mic),new XElement("Countdown",Countdown),
                new XElement("Magnifier",Magnifier),new XElement("MinimizeOnClose",MinimizeOnClose),
                new XElement("Theme",FloatFrame.Theme.Normalize(Theme)),
                new XElement("Fps",Fps),new XElement("MaxEdge",MaxEdge));
            for(int i=0;i<HotKeys.Length;i++) root.Add(new XElement("Key"+i,(int)HotKeys[i]));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                root.Save(temp);
                if (File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
            } finally { if(File.Exists(temp)) File.Delete(temp); }
        }
    }

    internal sealed class Entry
    {
        internal readonly Bitmap Image;
        internal readonly DateTime Time;
        internal readonly string Video;
        internal readonly string Duration;
        internal string Saved;
        internal bool IsMovie { get { return Video!=null; } }
        internal Entry(Bitmap image,string video=null,string duration=null)
        {
            Image=image; Time=DateTime.Now; Video=video; Duration=duration;
        }
        internal long Bytes { get { return (long)Image.Width*Image.Height*4; } }
        internal string Info { get { return IsMovie?Duration : Image.Width+" × "+Image.Height; } }
    }

    internal static class Pictures
    {
        internal static readonly string[] Types={".png",".jpg",".jpeg",".bmp",".gif",".tif",".tiff"};
        internal static bool IsPicture(string f)
        {
            try { return Types.Contains(Path.GetExtension(f).ToLowerInvariant()); } catch(ArgumentException) { return false; }
        }
        static Bitmap CloneSafe(Image image)
        {
            if ((long)image.Width*image.Height>64000000 || image.Width>32766 || image.Height>32766)
                throw new InvalidOperationException("图片太大，请使用不超过 6400 万像素的图片。");
            return new Bitmap(image);
        }
        internal static Bitmap Open(string path)
        {
            if(!IsPicture(path)) throw new InvalidOperationException("请使用 PNG、JPG、BMP、GIF 或 TIFF 图片。");
            using(var file=File.OpenRead(path))
            using(var image=Image.FromStream(file)) {
                if (image.PropertyIdList.Contains(274)) {
                    int orientation=image.GetPropertyItem(274).Value[0];
                    var flips=new[]{RotateFlipType.RotateNoneFlipNone,RotateFlipType.RotateNoneFlipNone,RotateFlipType.RotateNoneFlipX,
                        RotateFlipType.Rotate180FlipNone,RotateFlipType.Rotate180FlipX,RotateFlipType.Rotate90FlipX,
                        RotateFlipType.Rotate90FlipNone,RotateFlipType.Rotate270FlipX,RotateFlipType.Rotate270FlipNone};
                    if(orientation>=2 && orientation<=8) image.RotateFlip(flips[orientation]);
                }
                return CloneSafe(image);
            }
        }
        // Compose original pixels, independent of the zoom and opacity of the
        // floating windows. Uneven edges get a white matte, never a resample.
        internal static Bitmap Join(IList<Bitmap> images,bool vertical)
        {
            if (images.Count<2) throw new InvalidOperationException("请先贴出至少两张图片。");
            long width=vertical?images.Max(img=>img.Width):images.Sum(img=>(long)img.Width);
            long height=vertical?images.Sum(img=>(long)img.Height):images.Max(img=>img.Height);
            if (width>32760 || height>32760 || width*height>48000000)
                throw new InvalidOperationException("拼接后的图片过大，请减少贴图数量或先裁剪。");
            var page=new Bitmap((int)width,(int)height,PixelFormat.Format32bppRgb);
            try {
                using(var g=Graphics.FromImage(page)) {
                    g.Clear(Color.White);
                    int offset=0;
                    foreach (var image in images) {
                        int x=vertical?(page.Width-image.Width)/2:offset;
                        int y=vertical?offset:(page.Height-image.Height)/2;
                        g.DrawImageUnscaled(image,x,y);
                        offset+=vertical?image.Height:image.Width;
                    }
                }
                return page;
            } catch { page.Dispose(); throw; }
        }
        internal static Bitmap Paste()
        {
            return Unpack(Clipboard.GetDataObject());
        }
        internal static Bitmap Unpack(IDataObject data)
        {
            if(data==null) return null;
            if(data.GetDataPresent("PNG")) {
                try {
                    var stream=data.GetData("PNG") as Stream;
                    if(stream!=null && stream.CanRead) {
                        if(stream.CanSeek) stream.Position=0;
                        using(var picture=Image.FromStream(stream)) return CloneSafe(picture);
                    }
                } catch (ArgumentException) {} catch(IOException) {}
            }
            if (data.GetDataPresent(DataFormats.Bitmap,true)) {
                var image=data.GetData(DataFormats.Bitmap,true) as Image;
                if (image!=null) return CloneSafe(image);
            }
            if(data.GetDataPresent(DataFormats.FileDrop)) {
                var names=data.GetData(DataFormats.FileDrop) as string[];
                if (names!=null) foreach(string path in names) if(IsPicture(path)) return Open(path);
            }
            return null;
        }
        internal static DataObject Pack(Bitmap image,MemoryStream png)
        {
            var data=new DataObject();
            image.Save(png,ImageFormat.Png); png.Position=0;
            data.SetData("PNG",false,png);
            data.SetData(DataFormats.Bitmap,true,image);
            return data;
        }
        internal static void Copy(Bitmap image)
        {
            using(var png=new MemoryStream()) Clipboard.SetDataObject(Pack(image,png),true,6,35);
        }
        internal static void CopyText(string value)
        {
            Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText,value),true,6,35);
        }
        static string Name { get { return "截图_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"); } }
        internal static void SavePng(Bitmap picture,string path,bool overwrite)
        {
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) picture.Save(file,ImageFormat.Png);
                if (overwrite && File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
            } finally { if(File.Exists(temp)) File.Delete(temp); }
        }
        internal static string SaveAuto(Bitmap picture,string folder)
        {
            Directory.CreateDirectory(folder);
            string stem=Path.Combine(folder,Name),path=stem+".png";
            for(int i=1;File.Exists(path);i++) path=stem+"_"+i+".png";
            SavePng(picture,path,false); return path;
        }
        internal static string ChoosePath(string folder)
        {
            using(var picker=new SaveFileDialog { Title="浮帧 · 保存截图", FileName=Name+".png",Filter="PNG 图片|*.png",
                DefaultExt="png",InitialDirectory=Directory.Exists(folder)?folder:Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                RestoreDirectory=true, AddExtension=true, OverwritePrompt=true }) {
                if(picker.ShowDialog()!=DialogResult.OK) return null;
                if (!Path.GetExtension(picker.FileName).Equals(".png",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("请选择 .png 格式保存。");
                return picker.FileName;
            }
        }
        internal static void Reveal(string folder,string file=null)
        {
            if (!string.IsNullOrEmpty(file) && File.Exists(file)) Process.Start("explorer.exe","/select,\""+file+"\"");
            else { Directory.CreateDirectory(folder); Process.Start(new ProcessStartInfo(folder){ UseShellExecute=true }); }
        }
    }
}
