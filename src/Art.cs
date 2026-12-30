using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace FloatFrame
{
    // Shared Apple Sequoia HIG palette + Lucide-proportioned vector icons for floating HUDs.
    internal static class Art
    {
        // Core Apple semantic palette
        internal static readonly Color AccentLight = Color.FromArgb(0, 122, 255);    // #007AFF
        internal static readonly Color AccentDark = Color.FromArgb(10, 132, 255);    // #0A84FF
        internal static readonly Color AccentHover = Color.FromArgb(26, 136, 255);   // #1A88FF
        internal static readonly Color Violet = AccentLight;                         // alias for accent usage
        internal static readonly Color Ink = Color.FromArgb(28, 28, 30);             // #1C1C1E Apple Carbon
        internal static readonly Color HudSolid = Color.FromArgb(30, 30, 32);        // #1E1E20
        internal static readonly Color HudElevated = Color.FromArgb(46, 46, 49);     // #2E2E31
        internal static readonly Color HudHover = Color.FromArgb(64, 64, 68);        // #404044
        internal static readonly Color Glass = Color.FromArgb(242, 28, 28, 30);      // Frosted Carbon Glass
        internal static readonly Color HudBorder = Color.FromArgb(52, 255, 255, 255);
        internal static readonly Color HudInnerTop = Color.FromArgb(28, 255, 255, 255);
        internal static readonly Color Dim = Color.FromArgb(152, 152, 157);          // #98989D
        internal static readonly Color Coral = Color.FromArgb(255, 69, 58);          // #FF453A Apple Red
        internal static readonly Color Mint = Color.FromArgb(48, 209, 88);           // #30D158 Apple Green
        internal static readonly Color Amber = Color.FromArgb(255, 159, 10);         // #FF9F0A Apple Orange

        // Theme-aware card colors (for ShotPreview etc.)
        internal static Color CardBg { get { return Theme.IsDark ? Color.FromArgb(36, 36, 38) : Color.FromArgb(252, 252, 253); } }
        internal static Color CardBorder { get { return Theme.IsDark ? Color.FromArgb(54, 255, 255, 255) : Color.FromArgb(34, 0, 0, 0); } }
        internal static Color CardText { get { return Theme.IsDark ? Color.FromArgb(245, 245, 247) : Color.FromArgb(29, 29, 31); } }
        internal static Color CardSubText { get { return Theme.IsDark ? Color.FromArgb(161, 161, 166) : Color.FromArgb(110, 110, 115); } }
        internal static Color CardHover { get { return Theme.IsDark ? Color.FromArgb(54, 54, 58) : Color.FromArgb(238, 238, 242); } }
        internal static Color CardThumbBg { get { return Theme.IsDark ? Color.FromArgb(28, 28, 30) : Color.FromArgb(240, 240, 244); } }

        internal static GraphicsPath Round(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(Math.Min(r.Width, r.Height), radius * 2);
            if (d <= 1) { p.AddRectangle(r); return p; }
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        internal static void Panel(Graphics g, RectangleF r, float radius, Color fill)
        {
            using (var b = new SolidBrush(fill))
            using (var p = Round(r, radius)) g.FillPath(b, p);
        }

        internal static void Edge(Graphics g, RectangleF r, float radius, Color stroke, float width)
        {
            using (var pen = new Pen(stroke, width))
            using (var p = Round(r, radius)) g.DrawPath(pen, p);
        }

        internal static void Shadow(Graphics g, Rectangle rect, float radius, float scale)
        {
            for (int i = 6; i >= 1; i--) {
                var r = (RectangleF)rect;
                r.Inflate(i * scale * 0.9f, i * scale * 0.9f);
                r.Offset(0, scale * 2.2f);
                Panel(g, r, radius + i * scale * 0.9f, Color.FromArgb(7 + (6 - i) * 3, 0, 0, 0));
            }
        }

        internal static void Background(Graphics g, Rectangle rect, float scale)
        {
            float rad = 12 * scale;
            Shadow(g, rect, rad, scale);
            Panel(g, rect, rad, Glass);
            // Soft outer frosted border + delicate top inner highlight
            var rim = (RectangleF)rect;
            rim.Inflate(-0.5f, -0.5f);
            Edge(g, rim, Math.Max(1, rad - 0.5f), HudBorder, 1f);
            if (rect.Width > 24 && rect.Height > 12) {
                var topLine = new RectangleF(rect.Left + rad * 0.8f, rect.Top + 1f, rect.Width - rad * 1.6f, 1f);
                using (var b = new SolidBrush(HudInnerTop)) g.FillRectangle(b, topLine);
            }
        }

        internal static void CapsuleSurface(Graphics g, int width, int height, float radius, Color fill)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(fill);
            var rim = new RectangleF(0.8f, 0.8f, width - 1.6f, height - 1.6f);
            Edge(g, rim, Math.Max(1f, radius - 0.8f), HudBorder, 1f);
        }

        internal static Font Font(float px, bool bold = false, bool latin = false)
        {
            string family = latin ? "Segoe UI" : "Microsoft YaHei UI";
            return new Font(family, Math.Max(7f, px), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        }

        // Anti-aliased grayscale GDI+ text rendering (eliminates ClearType RGB subpixel fringing)
        internal static void Text(Graphics g, string str, Rectangle box, Color color, float px, bool bold = false, bool center = true, bool latin = false)
        {
            if (string.IsNullOrEmpty(str)) return;
            var oldHint = g.TextRenderingHint;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using (var f = Font(px, bold, latin))
            using (var brush = new SolidBrush(color))
            using (var fmt = new StringFormat(StringFormatFlags.NoWrap)) {
                fmt.LineAlignment = StringAlignment.Center;
                fmt.Alignment = center ? StringAlignment.Center : StringAlignment.Near;
                fmt.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(str, f, brush, new RectangleF(box.X, box.Y, box.Width, box.Height), fmt);
            }
            g.TextRenderingHint = oldHint;
        }

        static readonly object measureLock = new object();
        static Bitmap measureBmp;
        internal static int Measure(string text, float px, bool bold = false)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            lock (measureLock) {
                if (measureBmp == null) measureBmp = new Bitmap(1, 1);
                using (var g = Graphics.FromImage(measureBmp))
                using (var font = Font(px, bold))
                using (var fmt = new StringFormat(StringFormatFlags.NoWrap)) {
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    var sz = g.MeasureString(text, font, new PointF(0, 0), fmt);
                    return (int)Math.Ceiling(sz.Width) + 2;
                }
            }
        }

        static void Line(Graphics g, Pen p, params float[] points)
        {
            PointF[] path = new PointF[points.Length / 2];
            for (int i = 0; i < path.Length; i++) path[i] = new PointF(points[i * 2], points[i * 2 + 1]);
            g.DrawLines(p, path);
        }

        // Open-source Lucide-proportioned 24x24 icons (uniform rounded stroke weight, SF Symbols aesthetic)
        internal static void Icon(Graphics g, string name, RectangleF rect, Color color)
        {
            var saved = g.Save();
            float size = Math.Min(rect.Width, rect.Height);
            g.TranslateTransform(rect.Left + (rect.Width - size) / 2f, rect.Top + (rect.Height - size) / 2f);
            g.ScaleTransform(size / 24f, size / 24f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = new Pen(color, 1.8f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var b = new SolidBrush(color)) {
                switch (name) {
                    case "rect":
                        Edge(g, new RectangleF(3, 4.5f, 18, 15), 2.5f, color, 1.85f);
                        break;
                    case "ellipse":
                        g.DrawEllipse(p, 3, 4, 18, 16);
                        break;
                    case "arrow":
                        Line(g, p, 5, 19, 19, 5);
                        Line(g, p, 9, 5, 19, 5, 19, 15);
                        break;
                    case "pen":
                        Line(g, p, 17, 3, 21, 7, 8.5f, 19.5f, 3.5f, 20.5f, 4.5f, 15.5f, 17, 3);
                        Line(g, p, 14.5f, 5.5f, 18.5f, 9.5f);
                        break;
                    case "marker":
                        Line(g, p, 9, 11, 15, 5, 19, 9, 13, 15, 9, 11);
                        Line(g, p, 9, 11, 4, 16, 6, 18, 8, 18, 13, 15);
                        Line(g, p, 11, 20.5f, 20.5f, 20.5f);
                        break;
                    case "text":
                        // Clean sans-serif T (matches SF Symbols / Lucide)
                        Line(g, p, 5, 5.5f, 19, 5.5f);
                        Line(g, p, 12, 5.5f, 12, 19);
                        Line(g, p, 9, 19, 15, 19);
                        break;
                    case "number":
                        g.DrawEllipse(p, 2.5f, 2.5f, 19, 19);
                        Line(g, p, 9.5f, 10, 12, 7.5f, 12, 16.5f);
                        Line(g, p, 9.5f, 16.5f, 14.5f, 16.5f);
                        break;
                    case "mosaic":
                        for (int y = 0; y < 3; y++) {
                            for (int x = 0; x < 3; x++) {
                                Color tile = (y + x) % 2 == 0 ? color : Color.FromArgb(84, color);
                                Panel(g, new RectangleF(3.5f + x * 6f, 3.5f + y * 6f, 4.8f, 4.8f), 1.1f, tile);
                            }
                        }
                        break;
                    case "undo":
                        Line(g, p, 8.5f, 5, 3.5f, 10, 8.5f, 15);
                        Line(g, p, 4, 10, 15, 10);
                        g.DrawArc(p, 10.5f, 10, 10, 10, 270, 180);
                        break;
                    case "redo":
                        Line(g, p, 15.5f, 5, 20.5f, 10, 15.5f, 15);
                        Line(g, p, 20, 10, 9, 10);
                        g.DrawArc(p, 3.5f, 10, 10, 10, 270, -180);
                        break;
                    case "save":
                        Line(g, p, 12, 3.5f, 12, 15);
                        Line(g, p, 7.5f, 10.5f, 12, 15, 16.5f, 10.5f);
                        Line(g, p, 4, 15.5f, 4, 18.5f, 6, 20.5f, 18, 20.5f, 20, 18.5f, 20, 15.5f);
                        break;
                    case "copy":
                        Edge(g, new RectangleF(8.5f, 8.5f, 12, 12), 2.5f, color, 1.8f);
                        g.DrawArc(p, 3.5f, 3.5f, 4, 4, 180, 90);
                        Line(g, p, 5.5f, 3.5f, 13.5f, 3.5f);
                        Line(g, p, 3.5f, 5.5f, 3.5f, 13.5f);
                        break;
                    case "pin":
                        // Lucide pin silhouette tilted at 45 degrees
                        Line(g, p, 14.5f, 3, 21, 9.5f);
                        Line(g, p, 15.5f, 4, 10, 9.5f, 6.5f, 9, 4.5f, 11, 13, 19.5f, 15, 17.5f, 14.5f, 14, 20, 8.5f);
                        Line(g, p, 8.5f, 15.5f, 3, 21);
                        break;
                    case "scan":
                        Line(g, p, 3.5f, 8, 3.5f, 5.5f, 5.5f, 3.5f, 8, 3.5f);
                        Line(g, p, 16, 3.5f, 18.5f, 3.5f, 20.5f, 5.5f, 20.5f, 8);
                        Line(g, p, 3.5f, 16, 3.5f, 18.5f, 5.5f, 20.5f, 8, 20.5f);
                        Line(g, p, 16, 20.5f, 18.5f, 20.5f, 20.5f, 18.5f, 20.5f, 16);
                        Line(g, p, 8.5f, 9.5f, 15.5f, 9.5f);
                        Line(g, p, 12, 9.5f, 12, 15.5f);
                        break;
                    case "check":
                        Line(g, p, 4.5f, 12.5f, 9.5f, 17.5f, 19.5f, 6.5f);
                        break;
                    case "close":
                        Line(g, p, 6, 6, 18, 18);
                        Line(g, p, 18, 6, 6, 18);
                        break;
                    case "move":
                        Line(g, p, 12, 3.5f, 12, 20.5f);
                        Line(g, p, 3.5f, 12, 20.5f, 12);
                        Line(g, p, 9, 6.5f, 12, 3.5f, 15, 6.5f);
                        Line(g, p, 9, 17.5f, 12, 20.5f, 15, 17.5f);
                        Line(g, p, 6.5f, 9, 3.5f, 12, 6.5f, 15);
                        Line(g, p, 17.5f, 9, 20.5f, 12, 17.5f, 15);
                        break;
                    case "mic":
                    case "micOff":
                        Edge(g, new RectangleF(9, 2.5f, 6, 12), 3, color, 1.8f);
                        g.DrawArc(p, 5.5f, 5, 13, 12.5f, 0, 180);
                        Line(g, p, 12, 17.5f, 12, 21);
                        Line(g, p, 9, 21, 15, 21);
                        if (name == "micOff") Line(g, p, 3.5f, 3.5f, 20.5f, 20.5f);
                        break;
                    case "sound":
                    case "mute":
                        Line(g, p, 3.5f, 9, 7.5f, 9, 12, 5, 12, 19, 7.5f, 15, 3.5f, 15, 3.5f, 9);
                        if (name == "mute") {
                            Line(g, p, 16, 9.5f, 20.5f, 14.5f);
                            Line(g, p, 20.5f, 9.5f, 16, 14.5f);
                        } else {
                            g.DrawArc(p, 11, 8, 6, 8, -50, 100);
                            g.DrawArc(p, 10.5f, 4.5f, 10, 15, -52, 104);
                        }
                        break;
                    case "cursor":
                        Line(g, p, 5, 3.5f, 19, 12.5f, 12.5f, 14, 10.5f, 20.5f, 5, 3.5f);
                        break;
                    case "screen":
                        Edge(g, new RectangleF(2.5f, 4, 19, 13), 2.5f, color, 1.8f);
                        Line(g, p, 12, 17, 12, 20.5f);
                        Line(g, p, 8, 20.5f, 16, 20.5f);
                        break;
                    case "pause":
                        Panel(g, new RectangleF(6, 5, 4.2f, 14), 1.6f, color);
                        Panel(g, new RectangleF(13.8f, 5, 4.2f, 14), 1.6f, color);
                        break;
                    case "play":
                        g.FillPolygon(b, new[] { new PointF(7, 4.5f), new PointF(19.5f, 12), new PointF(7, 19.5f) });
                        break;
                    case "stop":
                        Panel(g, new RectangleF(5.5f, 5.5f, 13, 13), 3f, color);
                        break;
                    case "record":
                        g.FillEllipse(b, 5.5f, 5.5f, 13, 13);
                        break;
                    case "more":
                        for (int i = 0; i < 3; i++) g.FillEllipse(b, 4f + i * 6.5f, 10.3f, 3.4f, 3.4f);
                        break;
                    case "grip":
                        for (int i = 0; i < 6; i++) g.FillEllipse(b, 7.5f + i % 2 * 6f, 4.5f + i / 2 * 6f, 2.8f, 2.8f);
                        break;
                    case "folder":
                        Line(g, p, 3, 6, 3, 19, 21, 19, 21, 8, 12, 8, 9.5f, 5, 3, 5, 3, 6);
                        break;
                    case "clock":
                        g.DrawEllipse(p, 3, 3, 18, 18);
                        Line(g, p, 12, 7, 12, 12, 15.5f, 14);
                        break;
                    case "thinner":
                    case "minus":
                        Line(g, p, 5.5f, 12, 18.5f, 12);
                        break;
                    case "thicker":
                    case "plus":
                        Line(g, p, 5.5f, 12, 18.5f, 12);
                        Line(g, p, 12, 5.5f, 12, 18.5f);
                        break;
                }
            }
            g.Restore(saved);
        }

        internal static Rectangle Center(Rectangle cell, int size)
        {
            return new Rectangle(cell.Left + (cell.Width - size) / 2, cell.Top + (cell.Height - size) / 2, size, size);
        }

        internal static void PinAction(Graphics g, Rectangle r, bool hover, bool showKey, float zoom, bool shadow)
        {
            float radius = Math.Min(r.Height / 2f, 10f * zoom);
            if (shadow) Shadow(g, r, radius, zoom);
            Panel(g, r, radius, hover ? AccentHover : AccentLight);
            var rim = (RectangleF)r;
            rim.Inflate(-0.5f, -0.5f);
            Edge(g, rim, Math.Max(1, radius - 0.5f), Color.FromArgb(62, 255, 255, 255), Math.Max(1f, zoom * 0.8f));
            int glyph = (int)Math.Round(16 * zoom);
            int left = r.Left + (int)Math.Round((showKey ? 12 : 13) * zoom);
            Icon(g, "pin", new Rectangle(left, r.Top + (r.Height - glyph) / 2, glyph, glyph), Color.White);
            int tx = left + glyph + (int)Math.Round(5 * zoom);
            Text(g, "置顶", new Rectangle(tx, r.Top, (int)Math.Ceiling(36 * zoom), r.Height), Color.White, 13 * zoom, true, false);
            if (showKey) {
                int key = (int)Math.Round(19 * zoom);
                var cap = new Rectangle(r.Right - key - (int)Math.Round(10 * zoom), r.Top + (r.Height - key) / 2, key, key);
                Panel(g, cap, 5 * zoom, Color.FromArgb(52, 255, 255, 255));
                Text(g, "P", cap, Color.White, 11 * zoom, true, true, true);
            }
        }
    }

    internal class FloatForm : Form
    {
        internal float Zoom;
        internal int D(double x) { return (int)Math.Round(x * Zoom); }
        internal FloatForm()
        {
            AutoScaleMode = AutoScaleMode.None;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            Zoom = Native.ScaleAt(Native.Mouse);
            Text = "浮帧";
        }
        protected override CreateParams CreateParams {
            get { var p = base.CreateParams; p.ExStyle |= 0x80; return p; }
        }
        internal void Rounded(int radius)
        {
            using (var p = Art.Round(new RectangleF(0, 0, Width, Height), D(radius))) {
                var old = Region;
                Region = new Region(p);
                if (old != null) old.Dispose();
            }
        }
        internal void StartDrag()
        {
            Native.ReleaseCapture();
            Native.SendMessage(Handle, 0x00A1, (IntPtr)2, IntPtr.Zero);
        }
        protected override void OnPaintBackground(PaintEventArgs e) {}
    }

    internal class Cell
    {
        internal string Id, Tip, Label;
        internal Rectangle Rect;
        internal bool Active, Disabled, Primary;
        internal Cell(string id, string tip, Rectangle rect, string label = null) { Id = id; Tip = tip; Rect = rect; Label = label; }
        internal void Paint(Graphics g, bool hover, float s, Color accent)
        {
            // Active tools get tinted Apple Blue pill instead of loud solid block
            bool isClose = Id == "close";
            Color fg = Disabled ? Color.FromArgb(100, 100, 106)
                : Primary ? Color.White
                : Active ? Color.FromArgb(110, 180, 255)
                : (hover && isClose) ? Art.Coral
                : Color.FromArgb(242, 242, 247);
            var r = Rect;
            r.Inflate(-1, -1);
            if (Primary) {
                Art.Panel(g, r, 8 * s, hover ? ControlPaint.Light(accent, 0.14f) : accent);
            } else if (Active) {
                Art.Panel(g, r, 7 * s, Color.FromArgb(58, 10, 132, 255));
                Art.Edge(g, r, 7 * s, Color.FromArgb(72, 10, 132, 255), 1f);
            } else if (hover && !Disabled) {
                Art.Panel(g, r, 7 * s, isClose ? Color.FromArgb(46, 255, 69, 58) : Color.FromArgb(62, 62, 66));
            }
            if (!string.IsNullOrEmpty(Label)) {
                var glyph = new Rectangle(r.X + (int)(8 * s), r.Y, r.Height * 2 / 3, r.Height);
                Art.Icon(g, Id, Art.Center(glyph, (int)(16 * s)), fg);
                var text = r; text.X = glyph.Right + (int)(2 * s); text.Width = r.Right - text.X;
                Art.Text(g, Label, text, fg, 12.5f * s, true, false);
            } else {
                Art.Icon(g, Id, Art.Center(r, (int)(18 * s)), fg);
            }
        }
    }
}
