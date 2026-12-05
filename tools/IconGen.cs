// Generates app.ico (multiple sizes) and a 256px PNG preview.
// Style: black rounded square, white switch arrows, two nodes (white / pink).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static class IconGen
{
    static readonly Color Bg = Color.FromArgb(10, 10, 10);
    static readonly Color Pink = Color.FromArgb(224, 53, 138);

    static int Main(string[] args)
    {
        if (args.Length < 1) { Console.Error.WriteLine("Usage: IconGen <out.ico> [preview.png]"); return 1; }
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
        var images = new List<byte[]>();
        foreach (var s in sizes)
        {
            using (var bmp = Render(s))
            {
                if (s >= 128)
                {
                    using (var ms = new MemoryStream())
                    {
                        bmp.Save(ms, ImageFormat.Png);
                        images.Add(ms.ToArray());
                    }
                }
                else images.Add(ToDib(bmp));
                if (s == 256 && args.Length > 1) bmp.Save(args[1], ImageFormat.Png);
            }
        }

        using (var fs = File.Create(args[0]))
        using (var w = new BinaryWriter(fs))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                byte dim = (byte)(sizes[i] >= 256 ? 0 : sizes[i]);
                w.Write(dim); w.Write(dim); w.Write((byte)0); w.Write((byte)0);
                w.Write((short)1); w.Write((short)32);
                w.Write(images[i].Length); w.Write(offset);
                offset += images[i].Length;
            }
            foreach (var img in images) w.Write(img);
        }
        return 0;
    }

    // Classic ICO entry: BITMAPINFOHEADER + BGRA (bottom-up) + empty AND mask
    static byte[] ToDib(Bitmap bmp)
    {
        int n = bmp.Width;
        int maskStride = ((n + 31) / 32) * 4;
        using (var ms = new MemoryStream())
        using (var w = new BinaryWriter(ms))
        {
            w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32);
            w.Write(0); w.Write(n * n * 4 + maskStride * n); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            for (int y = n - 1; y >= 0; y--)
                for (int x = 0; x < n; x++)
                {
                    var c = bmp.GetPixel(x, y);
                    w.Write(c.B); w.Write(c.G); w.Write(c.R); w.Write(c.A);
                }
            w.Write(new byte[maskStride * n]);
            return ms.ToArray();
        }
    }

    static Bitmap Render(int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            float k = size / 64f;
            g.ScaleTransform(k, k);

            using (var path = RoundRect(0.5f, 0.5f, 63f, 63f, 14f))
            {
                using (var b = new SolidBrush(Bg)) g.FillPath(b, path);
                if (size >= 48)
                    using (var p = new Pen(Color.FromArgb(36, 255, 255, 255), 1.2f)) g.DrawPath(p, path);
            }

            float cx = 32, cy = 32, r = 17;
            float stroke = size <= 20 ? 6.4f : size <= 32 ? 5.6f : 4.8f;
            using (var pen = new Pen(Color.White, stroke))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                ArcArrow(g, pen, cx, cy, r, 208, 124, size <= 20 ? 8.5f : 7.5f);
                ArcArrow(g, pen, cx, cy, r, 28, 124, size <= 20 ? 8.5f : 7.5f);
            }

            float nr = size <= 20 ? 7.6f : 6.6f;
            using (var white = new SolidBrush(Color.White)) g.FillEllipse(white, cx - r - nr, cy - nr, 2 * nr, 2 * nr);
            using (var pink = new SolidBrush(Pink)) g.FillEllipse(pink, cx + r - nr, cy - nr, 2 * nr, 2 * nr);
        }
        return bmp;
    }

    static void ArcArrow(Graphics g, Pen pen, float cx, float cy, float r, float start, float sweep, float len)
    {
        g.DrawArc(pen, cx - r, cy - r, 2 * r, 2 * r, start, sweep);
        double end = (start + sweep) * Math.PI / 180.0;
        var tip = new PointF((float)(cx + r * Math.Cos(end)), (float)(cy + r * Math.Sin(end)));
        // Backwards direction along the tangent (arc runs clockwise)
        double bx = Math.Sin(end), by = -Math.Cos(end);
        foreach (var sign in new[] { -1, 1 })
        {
            double a = sign * 48 * Math.PI / 180.0;
            double dx = bx * Math.Cos(a) - by * Math.Sin(a);
            double dy = bx * Math.Sin(a) + by * Math.Cos(a);
            g.DrawLine(pen, tip, new PointF((float)(tip.X + dx * len), (float)(tip.Y + dy * len)));
        }
    }

    static GraphicsPath RoundRect(float x, float y, float w, float h, float rad)
    {
        var p = new GraphicsPath();
        float d = rad * 2;
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
