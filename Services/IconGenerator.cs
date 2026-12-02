using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace StandUpBuddy.Services
{
    public static class IconGenerator
    {
        public static Bitmap RenderIconBitmap(int size = 128)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Color.Transparent);

                float pad = size * 0.06f;
                float rectSize = size - pad * 2;
                float radius = size * 0.24f;

                using (var bgPath = CreateRoundedRect(pad, pad, rectSize, rectSize, radius))
                using (var bgBrush = new LinearGradientBrush(
                    new PointF(0, 0),
                    new PointF(size, size),
                    Color.FromArgb(255, 255, 118, 92),
                    Color.FromArgb(255, 245, 166, 35)))
                {
                    g.FillPath(bgBrush, bgPath);
                }

                // Subtle white inner ring
                float ringPad = size * 0.16f;
                float ringSize = size - ringPad * 2;
                using (var ringPen = new Pen(Color.FromArgb(140, 255, 255, 255), size * 0.055f))
                {
                    g.DrawEllipse(ringPen, ringPad, ringPad, ringSize, ringSize);
                }

                // Cute standing buddy silhouette (head + raised joyful arms + torso/legs)
                using (var whiteBrush = new SolidBrush(Color.White))
                using (var whitePen = new Pen(Color.White, size * 0.085f))
                {
                    whitePen.StartCap = LineCap.Round;
                    whitePen.EndCap = LineCap.Round;
                    whitePen.LineJoin = LineJoin.Round;

                    float cx = size * 0.50f;
                    float headR = size * 0.105f;
                    float headY = size * 0.30f;
                    g.FillEllipse(whiteBrush, cx - headR, headY - headR, headR * 2, headR * 2);

                    // Raised V-arms
                    g.DrawLine(whitePen, cx - size * 0.16f, size * 0.38f, cx, size * 0.48f);
                    g.DrawLine(whitePen, cx + size * 0.16f, size * 0.38f, cx, size * 0.48f);

                    // Body
                    g.DrawLine(whitePen, cx, size * 0.44f, cx, size * 0.63f);

                    // Legs
                    g.DrawLine(whitePen, cx, size * 0.63f, cx - size * 0.11f, size * 0.78f);
                    g.DrawLine(whitePen, cx, size * 0.63f, cx + size * 0.11f, size * 0.78f);
                }
            }
            return bmp;
        }

        public static Icon CreateTrayIcon()
        {
            using var bmp = RenderIconBitmap(64);
            IntPtr hIcon = bmp.GetHicon();
            try
            {
                using var tempIcon = Icon.FromHandle(hIcon);
                return (Icon)tempIcon.Clone();
            }
            finally
            {
                DestroyIconNative(hIcon);
            }
        }

        public static void SaveIconToFile(string icoPath)
        {
            string? dir = Path.GetDirectoryName(icoPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            using var bmp = RenderIconBitmap(128);
            using var pngMs = new MemoryStream();
            bmp.Save(pngMs, ImageFormat.Png);
            byte[] pngBytes = pngMs.ToArray();

            using var fs = new FileStream(icoPath, FileMode.Create, FileAccess.Write, FileShare.Read);
            using var bw = new BinaryWriter(fs);

            // ICO header (6 bytes)
            bw.Write((ushort)0); // Reserved
            bw.Write((ushort)1); // Type = ICO
            bw.Write((ushort)1); // Count = 1 image

            // ICONDIRENTRY (16 bytes)
            bw.Write((byte)128); // Width
            bw.Write((byte)128); // Height
            bw.Write((byte)0);   // ColorCount
            bw.Write((byte)0);   // Reserved
            bw.Write((ushort)1); // Planes
            bw.Write((ushort)32);// BitCount
            bw.Write((uint)pngBytes.Length); // BytesInRes
            bw.Write((uint)22);  // ImageOffset (6 + 16)

            bw.Write(pngBytes);
        }

        private static GraphicsPath CreateRoundedRect(float x, float y, float w, float h, float r)
        {
            float d = r * 2;
            var path = new GraphicsPath();
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "DestroyIcon", SetLastError = true)]
        private static extern bool DestroyIconNative(IntPtr hIcon);
    }
}
