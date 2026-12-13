using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ShortcutLauncher
{
    /// <summary>
    /// Loads the embedded Shortcut Launcher icon for the system tray, taskbar, and header.
    /// </summary>
    public static class AppIcon
    {
        private const string EmbeddedResourceName = "ShortcutLauncher.app_icon.png";

        public static Icon CreateTrayIcon()
        {
            using (Bitmap bmp = LoadIconBitmap(64))
            {
                IntPtr hIcon = bmp.GetHicon();
                Icon temp = Icon.FromHandle(hIcon);
                return (Icon)temp.Clone();
            }
        }

        public static ImageSource CreateWpfIcon()
        {
            byte[] embedded = ReadEmbeddedPngBytes();
            if (embedded != null)
            {
                using (MemoryStream ms = new MemoryStream(embedded))
                {
                    BitmapImage img = new BitmapImage();
                    img.BeginInit();
                    img.CacheOption = BitmapCacheOption.OnLoad;
                    img.StreamSource = ms;
                    img.EndInit();
                    img.Freeze();
                    return img;
                }
            }

            using (Bitmap bmp = DrawFallbackBitmap(64))
            using (MemoryStream ms = new MemoryStream())
            {
                bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                ms.Position = 0;
                BitmapImage img = new BitmapImage();
                img.BeginInit();
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.StreamSource = ms;
                img.EndInit();
                img.Freeze();
                return img;
            }
        }

        private static byte[] ReadEmbeddedPngBytes()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream(EmbeddedResourceName))
                {
                    if (s == null) return null;
                    byte[] buffer = new byte[s.Length];
                    int read = 0;
                    while (read < buffer.Length)
                    {
                        int n = s.Read(buffer, read, buffer.Length - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    return buffer;
                }
            }
            catch
            {
                return null;
            }
        }

        private static Bitmap LoadIconBitmap(int size)
        {
            byte[] embedded = ReadEmbeddedPngBytes();
            if (embedded != null)
            {
                try
                {
                    using (MemoryStream ms = new MemoryStream(embedded))
                    using (Image src = Image.FromStream(ms))
                    {
                        Bitmap resized = new Bitmap(size, size);
                        using (Graphics g = Graphics.FromImage(resized))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.SmoothingMode = SmoothingMode.AntiAlias;
                            g.DrawImage(src, 0, 0, size, size);
                        }
                        return resized;
                    }
                }
                catch { }
            }
            return DrawFallbackBitmap(size);
        }

        private static Bitmap DrawFallbackBitmap(int size)
        {
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);

                using (GraphicsPath bg = RoundedRect(new RectangleF(2, 2, size - 4, size - 4), size * 0.22f))
                using (SolidBrush bgBrush = new SolidBrush(System.Drawing.Color.FromArgb(248, 250, 252)))
                {
                    g.FillPath(bgBrush, bg);
                }

                float stroke = Math.Max(2f, size * 0.08f);
                using (System.Drawing.Pen pen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(0, 62, 156), stroke))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawRectangle(pen, size * 0.18f, size * 0.22f, size * 0.56f, size * 0.56f);
                }
            }
            return bmp;
        }

        private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            float d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
