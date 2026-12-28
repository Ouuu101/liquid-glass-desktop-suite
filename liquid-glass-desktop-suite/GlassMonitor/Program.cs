using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace GlassMonitor
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Win32Native.SetProcessDPIAware();

            // Optional CLI flag to render a 2x2 visual verification sheet of all 4 modes
            if (args != null && args.Length >= 2 && args[0] == "--render-preview")
            {
                RenderPreviewSheet(args[1]);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            WidgetConfig config = WidgetConfig.Load();
            using (var form = new GlassWidgetForm(config))
            {
                Application.Run(form);
            }
        }

        private static void RenderPreviewSheet(string outputPath)
        {
            const float scale = 2.0f;
            int cardW = (int)(GlassRenderer.BaseWidth * scale);
            int cardH = (int)(GlassRenderer.BaseHeight * scale);
            int pad = 44;
            int totalW = cardW * 2 + pad * 3;
            int totalH = cardH * 2 + pad * 3 + 36;

            var renderer = new GlassRenderer();
            using (var canvas = new Bitmap(totalW, totalH, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(canvas))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                // Paint a vivid macOS-style wallpaper background so Clear vs Frosted is obvious
                using (var bg = new LinearGradientBrush(
                    new Rectangle(0, 0, totalW, totalH),
                    Color.FromArgb(255, 18, 30, 62),
                    Color.FromArgb(255, 68, 24, 92),
                    35f))
                {
                    g.FillRectangle(bg, 0, 0, totalW, totalH);
                }

                // Soft glowing color ribbons on wallpaper
                DrawGlowBlob(g, totalW * 0.22f, totalH * 0.30f, 320f, Color.FromArgb(145, 0, 195, 255));
                DrawGlowBlob(g, totalW * 0.78f, totalH * 0.28f, 340f, Color.FromArgb(135, 255, 130, 190));
                DrawGlowBlob(g, totalW * 0.30f, totalH * 0.78f, 340f, Color.FromArgb(120, 70, 230, 185));
                DrawGlowBlob(g, totalW * 0.76f, totalH * 0.75f, 340f, Color.FromArgb(145, 255, 175, 85));

                var cases = new[]
                {
                    new { X = pad, Y = pad, Frosted = true, Dark = true, Hover = 0f, Title = "磨砂玻璃 · 深色 (Frosted Dark)" },
                    new { X = pad * 2 + cardW, Y = pad, Frosted = true, Dark = false, Hover = 0f, Title = "磨砂玻璃 · 浅色 (Frosted Light)" },
                    new { X = pad, Y = pad * 2 + cardH + 24, Frosted = false, Dark = true, Hover = 1f, Title = "清透玻璃 · 深色 + 悬停控制 (Clear Dark)" },
                    new { X = pad * 2 + cardW, Y = pad * 2 + cardH + 24, Frosted = false, Dark = false, Hover = 0f, Title = "清透玻璃 · 浅色 (Clear Light)" }
                };

                using (var titleFont = new Font("Segoe UI", 12f, FontStyle.Bold))
                using (var titleBrush = new SolidBrush(Color.FromArgb(230, 255, 255, 255)))
                {
                    foreach (var c in cases)
                    {
                        g.DrawString(c.Title, titleFont, titleBrush, c.X + 4, c.Y - 26);

                        // Simulate Windows Acrylic frosted backdrop under Frosted cards
                        if (c.Frosted)
                        {
                            RectangleF cardR = new RectangleF(c.X, c.Y, cardW, cardH);
                            using (GraphicsPath p = GlassRenderer.CreateRoundedRect(cardR, GlassRenderer.BaseCornerRadius * scale))
                            using (var br = new SolidBrush(c.Dark ? Color.FromArgb(165, 28, 30, 38) : Color.FromArgb(185, 238, 243, 250)))
                            {
                                g.FillPath(br, p);
                            }
                        }

                        using (var cardBmp = new Bitmap(cardW, cardH, PixelFormat.Format32bppPArgb))
                        using (var cg = Graphics.FromImage(cardBmp))
                        {
                            renderer.Render(cg, cardW, cardH, scale, c.Frosted, c.Dark, 42f, 68f, 74f, 58f, 54f, float.NaN, c.Hover, -1);
                            g.DrawImage(cardBmp, c.X, c.Y);
                        }
                    }
                }

                string dir = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                canvas.Save(outputPath, ImageFormat.Png);
            }
        }

        private static void DrawGlowBlob(Graphics g, float cx, float cy, float radius, Color color)
        {
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(cx - radius, cy - radius, radius * 2f, radius * 2f);
                using (var pgb = new PathGradientBrush(path))
                {
                    pgb.CenterColor = color;
                    pgb.SurroundColors = new[] { Color.FromArgb(0, color) };
                    g.FillPath(pgb, path);
                }
            }
        }
    }
}
