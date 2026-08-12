using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

internal static class IconGen
{
    private static byte[] RenderPng(int size)
    {
        using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                float s = size;
                float pad = s * 0.045f;
                var rect = new RectangleF(pad, pad, s - pad * 2f, s - pad * 2f);
                float radius = rect.Width * 0.24f;

                using (var path = RoundRect(rect, radius))
                {
                    using (var brush = new LinearGradientBrush(
                        rect,
                        Color.FromArgb(116, 148, 255),
                        Color.FromArgb(150, 96, 255),
                        LinearGradientMode.ForwardDiagonal))
                    {
                        g.FillPath(brush, path);
                    }

                    using (var pen = new Pen(Color.FromArgb(110, 255, 255, 255), Math.Max(1f, s * 0.016f)))
                    {
                        g.DrawPath(pen, path);
                    }

                    float glowR = rect.Width * 0.62f;
                    using (var gp = new GraphicsPath())
                    {
                        gp.AddEllipse(rect.X + rect.Width * 0.19f, rect.Y + rect.Height * 0.10f,
                            glowR, glowR);
                        using (var glow = new PathGradientBrush(gp))
                        {
                            glow.CenterColor = Color.FromArgb(90, 255, 255, 255);
                            glow.SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) };
                            g.FillPath(glow, gp);
                        }
                    }

                    float penWidth = Math.Max(2f, s * 0.115f);
                    using (var pen = new Pen(Color.White, penWidth))
                    {
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        pen.LineJoin = LineJoin.Round;
                        float x1 = rect.X + rect.Width * 0.26f;
                        float y1 = rect.Y + rect.Height * 0.55f;
                        float x2 = rect.X + rect.Width * 0.46f;
                        float y2 = rect.Y + rect.Height * 0.74f;
                        float x3 = rect.X + rect.Width * 0.76f;
                        float y3 = rect.Y + rect.Height * 0.30f;
                        var pts = new[] { new PointF(x1, y1), new PointF(x2, y2), new PointF(x3, y3) };
                        g.DrawLines(pen, pts);
                    }
                }
            }

            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                return ms.ToArray();
            }
        }
    }

    private static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2f;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void Main(string[] args)
    {
        int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
        var images = new List<byte[]>();
        foreach (int size in sizes)
        {
            images.Add(RenderPng(size));
        }

        string outPath = args.Length > 0 ? args[0] : "unlocker.ico";
        using (var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write))
        using (var bw = new BinaryWriter(fs))
        {
            bw.Write((short)0);
            bw.Write((short)1);
            bw.Write((short)images.Count);

            int offset = 6 + images.Count * 16;
            foreach (int size in sizes)
            {
                byte[] data = images[Array.IndexOf(sizes, size)];
                bw.Write((byte)(size >= 256 ? 0 : size));
                bw.Write((byte)(size >= 256 ? 0 : size));
                bw.Write((byte)0);
                bw.Write((byte)0);
                bw.Write((short)1);
                bw.Write((short)32);
                bw.Write(data.Length);
                bw.Write(offset);
                offset += data.Length;
            }

            foreach (byte[] data in images)
            {
                bw.Write(data);
            }
        }

        Console.WriteLine("written " + outPath + " (" + sizes.Length + " sizes)");
    }
}
