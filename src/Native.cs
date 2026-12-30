using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FloatFrame
{
    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)] internal struct Rect
        {
            public int Left, Top, Right, Bottom;
            public Rectangle Bounds { get { return Rectangle.FromLTRB(Left, Top, Right, Bottom); } }
        }
        [StructLayout(LayoutKind.Sequential)] struct CursorInfo
        {
            public int Size, Flags;
            public IntPtr Cursor;
            public Point Location;
        }
        [StructLayout(LayoutKind.Sequential)] struct IconInfo
        {
            public int IsIcon, HotX, HotY;
            public IntPtr Mask, Color;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct BitmapInfo
        {
            public int Size, Width, Height;
            public short Planes, BitCount;
            public int Compression, SizeImage, XPelsPerMeter, YPelsPerMeter, ClrUsed, ClrImportant;
        }

        [DllImport("user32.dll", SetLastError=true)] internal static extern bool SetWindowPos(IntPtr h, IntPtr z, int x,int y,int cx,int cy, uint flags);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h,out Rect rect);
        [DllImport("user32.dll")] static extern IntPtr GetTopWindow(IntPtr parent);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] internal static extern bool SetWindowDisplayAffinity(IntPtr hwnd,uint affinity);
        [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] internal static extern IntPtr GetWindowLongPtr(IntPtr h,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] internal static extern IntPtr SetWindowLongPtr(IntPtr h,int index,IntPtr value);
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr h,int id);
        [DllImport("user32.dll")] internal static extern bool ReleaseCapture();
        [DllImport("user32.dll")] internal static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp);
        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Point p);
        [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CursorInfo info);
        [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h,out IconInfo info);
        [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr h,int x,int y,IntPtr icon,int cx,int cy,int step,IntPtr brush,int flags);
        [DllImport("user32.dll")] internal static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] internal static extern int ReleaseDC(IntPtr h,IntPtr dc);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p, int fallback);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type,out uint dpiX,out uint dpiY);
        [DllImport("dwmapi.dll")] internal static extern int DwmFlush();
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr, out Rect value,int size);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr, out int value,int size);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attr, ref int value,int size);
        [DllImport("gdi32.dll",SetLastError=true)] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll",SetLastError=true)] internal static extern IntPtr CreateDIBSection(IntPtr dc,ref BitmapInfo info,int usage,out IntPtr bits,IntPtr section,int offset);
        [DllImport("gdi32.dll",SetLastError=true)] internal static extern bool BitBlt(IntPtr dest,int x,int y,int width,int height,IntPtr src,int sx,int sy,uint rop);
        [DllImport("gdi32.dll",SetLastError=true)] internal static extern bool StretchBlt(IntPtr dest,int x,int y,int width,int height,IntPtr src,int sx,int sy,int sw,int sh,uint rop);
        [DllImport("gdi32.dll")] internal static extern int SetStretchBltMode(IntPtr h,int mode);
        [DllImport("gdi32.dll")] internal static extern bool GdiFlush();
        [DllImport("kernel32.dll",EntryPoint="RtlMoveMemory")] internal static extern void Copy(IntPtr dest, IntPtr src, int size);

        internal const uint ScreenCopy = 0x40cc0020u;
        internal static Point Mouse { get { Point p; GetCursorPos(out p); return p; } }
        internal static Rectangle Desktop
        {
            get {
                Rectangle b = Screen.PrimaryScreen.Bounds;
                foreach (var s in Screen.AllScreens) b = Rectangle.Union(b, s.Bounds);
                return b;
            }
        }
        internal static float ScaleAt(Point p)
        {
            uint x,y;
            try { if (GetDpiForMonitor(MonitorFromPoint(p,2),0,out x,out y) == 0 && x != 0) return x/96f; }
            catch (EntryPointNotFoundException) {}
            return 1;
        }
        internal static bool Exclude(IntPtr handle)
        {
            return Environment.OSVersion.Version.Build >= 19041 && SetWindowDisplayAffinity(handle,0x11);
        }
        internal static void TryRoundCorners(IntPtr hwnd,bool small=false)
        {
            try {
                if (Environment.OSVersion.Version.Build >= 22000) {
                    int pref = small ? 3 : 2;
                    DwmSetWindowAttribute(hwnd,33,ref pref,4);
                }
            } catch {}
        }
        internal static int Clamp(int n,int min,int max) { return Math.Max(min,Math.Min(max,n)); }
        internal static Rectangle InBounds(Rectangle area,Rectangle fit)
        {
            return new Rectangle(Clamp(fit.X,area.X,area.Right-fit.Width),Clamp(fit.Y,area.Y,area.Bottom-fit.Height),fit.Width,fit.Height);
        }
        internal static Rectangle AtOrigin(Rectangle r, Point origin) { r.Offset(-origin.X,-origin.Y); return r; }
        internal static List<Rectangle> Windows(Rectangle desktop)
        {
            var list = new List<Rectangle>();
            var seen = new HashSet<IntPtr>();
            for (IntPtr h=GetTopWindow(IntPtr.Zero); h!=IntPtr.Zero && seen.Add(h) && seen.Count<2048; h=GetWindow(h,2))
            {
                if (!IsWindowVisible(h) || IsIconic(h)) continue;
                int hidden;
                if (DwmGetWindowAttribute(h,14,out hidden,4)==0 && hidden!=0) continue;
                if ((GetWindowLongPtr(h,-20).ToInt64() & 0x20)!=0) continue;
                Rect r;
                if (DwmGetWindowAttribute(h,9,out r,16)!=0 && !GetWindowRect(h,out r)) continue;
                var b=Rectangle.Intersect(r.Bounds,desktop);
                if (b.Width < 20 || b.Height<20 || b == desktop) continue;
                list.Add(AtOrigin(b,desktop.Location));
            }
            return list;
        }
        internal static Bitmap Capture(Rectangle area)
        {
            if (area.Width<1 || area.Height<1 || (long)area.Width*area.Height>110000000)
                throw new InvalidOperationException("显示区域过大或不可用，请检查显示器设置。");
            Bitmap image = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppRgb);
            try {
                using (Graphics g=Graphics.FromImage(image))
                {
                    var dc = g.GetHdc();
                    var source = GetDC(IntPtr.Zero);
                    try {
                        if (source==IntPtr.Zero || !BitBlt(dc,0,0,area.Width,area.Height,source,area.X,area.Y,ScreenCopy))
                            throw new Win32Exception(Marshal.GetLastWin32Error(),"暂时无法读取桌面，请解锁屏幕后再试。");
                    } finally {
                        if(source!=IntPtr.Zero) ReleaseDC(IntPtr.Zero,source);
                        g.ReleaseHdc(dc);
                    }
                }
                return image;
            } catch { image.Dispose(); throw; }
        }
        internal static void DrawPointer(IntPtr dc, Rectangle area, Size target)
        {
            CursorInfo c = new CursorInfo { Size=Marshal.SizeOf(typeof(CursorInfo)) };
            if (!GetCursorInfo(ref c) || c.Flags!=1 || c.Cursor==IntPtr.Zero) return;
            IconInfo icon;
            if (!GetIconInfo(c.Cursor,out icon)) return;
            try {
                double sx = (double)target.Width/area.Width, sy = (double)target.Height/area.Height;
                int x=(int)Math.Round((c.Location.X-area.Left-icon.HotX)*sx);
                int y=(int)Math.Round((c.Location.Y-area.Top-icon.HotY)*sy);
                Size size=SystemInformation.CursorSize;
                DrawIconEx(dc,x,y,c.Cursor,sx==1?0:(int)(size.Width*sx),sy==1?0:(int)(size.Height*sy),0,IntPtr.Zero,3);
            } finally {
                if (icon.Mask!=IntPtr.Zero) DeleteObject(icon.Mask);
                if (icon.Color!=IntPtr.Zero) DeleteObject(icon.Color);
            }
        }
    }

    // A reusable, bottom-up 32-bit DIB: native RGB32 layout for the Windows video converter.
    internal sealed class DesktopFrames : IDisposable
    {
        IntPtr screen, dc, dib, old;
        internal IntPtr Pixels;
        internal readonly Rectangle Area;
        internal readonly Size Output;
        internal DesktopFrames(Rectangle area,Size output)
        {
            Area=area; Output=output;
            try {
                screen=Native.GetDC(IntPtr.Zero);
                dc=Native.CreateCompatibleDC(screen);
                Native.BitmapInfo info=new Native.BitmapInfo { Size=40, Width=output.Width, Height=output.Height, Planes=1,BitCount=32 };
                dib=Native.CreateDIBSection(screen,ref info,0,out Pixels,IntPtr.Zero,0);
                if (screen==IntPtr.Zero || dc==IntPtr.Zero || dib==IntPtr.Zero || Pixels==IntPtr.Zero)
                    throw new InvalidOperationException("无法创建画面缓冲区，请尝试缩小录制范围。");
                old=Native.SelectObject(dc,dib);
                Native.SetStretchBltMode(dc,4);
            } catch { Dispose(); throw; }
        }
        internal void Read(bool cursor)
        {
            bool copied = Output==Area.Size
                ? Native.BitBlt(dc,0,0,Output.Width,Output.Height,screen,Area.X,Area.Y,Native.ScreenCopy)
                : Native.StretchBlt(dc,0,0,Output.Width,Output.Height,screen,Area.X,Area.Y,Area.Width,Area.Height,Native.ScreenCopy);
            if (!copied) throw new Win32Exception(Marshal.GetLastWin32Error(),"屏幕读取中断，请检查显示器连接。");
            if (cursor) Native.DrawPointer(dc,Area,Output);
            Native.GdiFlush();
        }
        public void Dispose()
        {
            if (old!=IntPtr.Zero) Native.SelectObject(dc,old);
            if (dib!=IntPtr.Zero) Native.DeleteObject(dib);
            if (dc!=IntPtr.Zero) Native.DeleteDC(dc);
            if (screen!=IntPtr.Zero) Native.ReleaseDC(IntPtr.Zero,screen);
            old=dib=dc=screen=Pixels=IntPtr.Zero;
        }
    }
}
