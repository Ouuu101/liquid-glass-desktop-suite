using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace GlassMonitor
{
    internal sealed class GlassRenderer
    {
        public const int BaseWidth = 316;
        public const int BaseHeight = 160;
        public const float BaseCornerRadius = 22f;

        // Hover control hit rects in logical coordinates
        public static readonly RectangleF BtnGlassRect = new RectangleF(234f, 7f, 20f, 18f);
        public static readonly RectangleF BtnThemeRect = new RectangleF(257f, 7f, 20f, 18f);
        public static readonly RectangleF BtnCloseRect = new RectangleF(280f, 7f, 20f, 18f);

        private readonly string _fontFamily;

        public GlassRenderer()
        {
            _fontFamily = PickFontFamily();
        }

        private static string PickFontFamily()
        {
            string[] preferred = new[] { "Segoe UI Variable Display", "SF Pro Display", "Segoe UI", "Arial" };
            using (var installed = new InstalledFontCollection())
            {
                foreach (string name in preferred)
                {
                    foreach (FontFamily ff in installed.Families)
                    {
                        if (string.Equals(ff.Name, name, StringComparison.OrdinalIgnoreCase))
                            return ff.Name;
                    }
                }
            }
            return "Segoe UI";
        }

        public void Render(
            Graphics g,
            int pixelWidth,
            int pixelHeight,
            float scale,
            bool frosted,
            bool darkTheme,
            float cpuPct,
            float gpuPct,
            float ramPct,
            float cpuTemp,
            float gpuTemp,
            float ramTemp,
            float hoverAlpha,
            int hoveredBtn,
            Bitmap blurredBackdrop = null)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;

            g.ScaleTransform(scale, scale);

            float w = BaseWidth;
            float h = BaseHeight;
            float r = BaseCornerRadius;
            RectangleF cardRect = new RectangleF(1.0f, 1.0f, w - 2.0f, h - 2.0f);

            using (GraphicsPath cardPath = CreateRoundedRect(cardRect, r))
            {
                GraphicsState saved = g.Save();
                g.SetClip(cardPath);

                // Draw real-time optical Liquid Glass (or macOS Frosted Glass) backdrop with 1:1 refraction & dispersion
                if (blurredBackdrop != null)
                {
                    g.DrawImage(blurredBackdrop, new RectangleF(0f, 0f, w, h));
                }
                else
                {
                    DrawGlassSurface(g, cardPath, cardRect, frosted, darkTheme);
                }

                DrawConcentricRings(g, frosted, darkTheme, cpuPct, gpuPct, ramPct);
                DrawMetricsLegend(g, frosted, darkTheme, cpuPct, gpuPct, ramPct, cpuTemp, gpuTemp, ramTemp);

                if (hoverAlpha > 0.01f)
                {
                    DrawHoverControls(g, darkTheme, frosted, hoverAlpha, hoveredBtn);
                }

                g.Restore(saved);
                if (blurredBackdrop == null)
                {
                    DrawGlassBorder(g, cardPath, cardRect, frosted, darkTheme);
                }
            }
        }

        private static void DrawGlassSurface(Graphics g, GraphicsPath path, RectangleF rect, bool frosted, bool darkTheme)
        {
            if (frosted)
            {
                // High-contrast Apple Titanium frosted glass veil over real Gaussian-blurred wallpaper
                // Guarantees crisp readability on ANY wallpaper color!
                Color topTint = darkTheme ? Color.FromArgb(172, 22, 22, 24) : Color.FromArgb(196, 244, 244, 246);
                Color botTint = darkTheme ? Color.FromArgb(192, 14, 14, 16) : Color.FromArgb(180, 228, 228, 232);
                using (var br = new LinearGradientBrush(rect, topTint, botTint, 90f))
                {
                    g.FillPath(br, path);
                }

                // Subtle top specular frost sheen
                RectangleF topSheen = new RectangleF(rect.X, rect.Y, rect.Width, rect.Height * 0.45f);
                using (var sheenBr = new LinearGradientBrush(
                    topSheen,
                    Color.FromArgb(darkTheme ? 24 : 50, 255, 255, 255),
                    Color.FromArgb(0, 255, 255, 255),
                    90f))
                {
                    g.FillRectangle(sheenBr, topSheen);
                }
            }
            else
            {
                // Clear Glass (macOS Liquid Glass): balanced optical tint so text stays readable on BOTH bright & dark wallpapers
                Color baseTop = darkTheme ? Color.FromArgb(122, 12, 12, 14) : Color.FromArgb(158, 250, 250, 252);
                Color baseBot = darkTheme ? Color.FromArgb(104, 8, 8, 10) : Color.FromArgb(136, 236, 236, 240);
                using (var br = new LinearGradientBrush(rect, baseTop, baseBot, 125f))
                {
                    g.FillPath(br, path);
                }

                // Glossy top-left diagonal liquid glass refraction highlight
                RectangleF sheenRect = new RectangleF(rect.X - 24f, rect.Y - 34f, rect.Width * 0.86f, rect.Height * 0.78f);
                using (GraphicsPath sheenPath = new GraphicsPath())
                {
                    sheenPath.AddEllipse(sheenRect);
                    using (var pgb = new PathGradientBrush(sheenPath))
                    {
                        pgb.CenterColor = darkTheme
                            ? Color.FromArgb(44, 255, 255, 255)
                            : Color.FromArgb(90, 255, 255, 255);
                        pgb.SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) };
                        g.FillPath(pgb, sheenPath);
                    }
                }

                // Subtle bottom-right silver bounce light
                RectangleF bounceRect = new RectangleF(rect.X + rect.Width * 0.45f, rect.Y + rect.Height * 0.52f, rect.Width * 0.70f, rect.Height * 0.65f);
                using (GraphicsPath bouncePath = new GraphicsPath())
                {
                    bouncePath.AddEllipse(bounceRect);
                    using (var pgb = new PathGradientBrush(bouncePath))
                    {
                        pgb.CenterColor = darkTheme
                            ? Color.FromArgb(24, 255, 255, 255)
                            : Color.FromArgb(44, 255, 255, 255);
                        pgb.SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) };
                        g.FillPath(pgb, bouncePath);
                    }
                }
            }
        }

        private static void DrawGlassBorder(Graphics g, GraphicsPath path, RectangleF rect, bool frosted, bool darkTheme)
        {
            if (frosted)
            {
                Color c1 = darkTheme ? Color.FromArgb(115, 255, 255, 255) : Color.FromArgb(210, 255, 255, 255);
                Color c2 = darkTheme ? Color.FromArgb(36, 255, 255, 255) : Color.FromArgb(75, 110, 110, 116);
                using (var br = new LinearGradientBrush(rect, c1, c2, 135f))
                using (var pen = new Pen(br, 1.25f))
                {
                    g.DrawPath(pen, path);
                }
            }
            else
            {
                // Liquid Glass crisp monochrome specular rim
                Color c1 = darkTheme ? Color.FromArgb(195, 255, 255, 255) : Color.FromArgb(238, 255, 255, 255);
                Color cMid = darkTheme ? Color.FromArgb(62, 255, 255, 255) : Color.FromArgb(110, 255, 255, 255);
                Color c2 = darkTheme ? Color.FromArgb(128, 224, 224, 230) : Color.FromArgb(175, 255, 255, 255);

                using (var br = new LinearGradientBrush(rect, c1, c2, 135f))
                {
                    var cb = new ColorBlend
                    {
                        Colors = new[] { c1, cMid, c2 },
                        Positions = new[] { 0f, 0.52f, 1f }
                    };
                    br.InterpolationColors = cb;
                    using (var pen = new Pen(br, 1.35f))
                    {
                        g.DrawPath(pen, path);
                    }
                }

                // Delicate inner optical bevel
                RectangleF innerRect = RectangleF.Inflate(rect, -1.4f, -1.4f);
                using (GraphicsPath innerPath = CreateRoundedRect(innerRect, BaseCornerRadius - 1.4f))
                using (var innerPen = new Pen(Color.FromArgb(darkTheme ? 34 : 60, 255, 255, 255), 0.75f))
                {
                    g.DrawPath(innerPen, innerPath);
                }
            }
        }

        private static void DrawConcentricRings(Graphics g, bool frosted, bool darkTheme, float cpuPct, float gpuPct, float ramPct)
        {
            float cx = 80f;
            float cy = 80f;
            // 5% thicker than previous 10.6f -> 11.2f; tighter radii (25, 39, 53 -> 14px pitch, 2.8px gap)
            float stroke = 11.2f;

            if (darkTheme)
            {
                // Inner (RAM): Smoked Titanium Gray
                DrawSingleRing(g, cx, cy, 25f, stroke, ramPct,
                    Color.FromArgb(255, 148, 150, 156),
                    Color.FromArgb(255, 104, 106, 112),
                    frosted, darkTheme);

                // Middle (GPU): Brushed Silver
                DrawSingleRing(g, cx, cy, 39f, stroke, gpuPct,
                    Color.FromArgb(255, 206, 208, 214),
                    Color.FromArgb(255, 162, 164, 172),
                    frosted, darkTheme);

                // Outer (CPU): Pure Platinum White
                DrawSingleRing(g, cx, cy, 53f, stroke, cpuPct,
                    Color.FromArgb(255, 255, 255, 255),
                    Color.FromArgb(255, 222, 224, 230),
                    frosted, darkTheme);
            }
            else
            {
                // Inner (RAM): Cool Aluminum Gray
                DrawSingleRing(g, cx, cy, 25f, stroke, ramPct,
                    Color.FromArgb(255, 122, 124, 130),
                    Color.FromArgb(255, 152, 154, 160),
                    frosted, darkTheme);

                // Middle (GPU): Graphite Gray
                DrawSingleRing(g, cx, cy, 39f, stroke, gpuPct,
                    Color.FromArgb(255, 64, 66, 72),
                    Color.FromArgb(255, 94, 96, 104),
                    frosted, darkTheme);

                // Outer (CPU): Deep Space Black
                DrawSingleRing(g, cx, cy, 53f, stroke, cpuPct,
                    Color.FromArgb(255, 14, 14, 16),
                    Color.FromArgb(255, 42, 44, 50),
                    frosted, darkTheme);
            }
        }

        private static void DrawSingleRing(
            Graphics g,
            float cx,
            float cy,
            float radius,
            float stroke,
            float pct,
            Color startColor,
            Color endColor,
            bool frosted,
            bool darkTheme)
        {
            float clamped = Math.Max(0f, Math.Min(100f, pct));
            RectangleF bounds = new RectangleF(cx - radius, cy - radius, radius * 2f, radius * 2f);

            // Crisp monochrome glass track
            Color trackColor = darkTheme
                ? Color.FromArgb(frosted ? 38 : 48, 255, 255, 255)
                : Color.FromArgb(frosted ? 30 : 40, 0, 0, 0);
            using (var trackPen = new Pen(trackColor, stroke))
            {
                g.DrawEllipse(trackPen, bounds);
            }

            if (clamped < 0.5f) return;

            float sweep = clamped * 3.6f;
            if (sweep < 2f) sweep = 2f;

            // Subtle ambient glow under active arc
            Color haloColor = darkTheme
                ? Color.FromArgb(frosted ? 34 : 44, 255, 255, 255)
                : Color.FromArgb(frosted ? 22 : 30, 0, 0, 0);
            using (var glowPen = new Pen(haloColor, stroke + 3.2f))
            {
                glowPen.StartCap = LineCap.Round;
                glowPen.EndCap = LineCap.Round;
                g.DrawArc(glowPen, bounds, -90f, sweep);
            }

            // Main monochrome metallic gradient arc (no tip dot!)
            RectangleF gradBounds = RectangleF.Inflate(bounds, stroke, stroke);
            using (var gradBrush = new LinearGradientBrush(gradBounds, startColor, endColor, 135f))
            using (var arcPen = new Pen(gradBrush, stroke))
            {
                arcPen.StartCap = LineCap.Round;
                arcPen.EndCap = LineCap.Round;
                g.DrawArc(arcPen, bounds, -90f, sweep);
            }
        }

        private void DrawMetricsLegend(
            Graphics g,
            bool frosted,
            bool darkTheme,
            float cpuPct,
            float gpuPct,
            float ramPct,
            float cpuTemp,
            float gpuTemp,
            float ramTemp)
        {
            float startX = 152f;
            float[] rowYs = new[] { 44f, 82f, 120f };

            Color cpuDot = darkTheme ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 16, 16, 18);
            Color gpuDot = darkTheme ? Color.FromArgb(255, 198, 200, 206) : Color.FromArgb(255, 72, 74, 80);
            Color ramDot = darkTheme ? Color.FromArgb(255, 136, 138, 144) : Color.FromArgb(255, 130, 132, 138);

            DrawMetricRow(g, startX, rowYs[0], "CPU", cpuPct, cpuTemp, cpuDot, frosted, darkTheme, true);
            DrawMetricRow(g, startX, rowYs[1], "GPU", gpuPct, gpuTemp, gpuDot, frosted, darkTheme, true);
            DrawMetricRow(g, startX, rowYs[2], "RAM", ramPct, ramTemp, ramDot, frosted, darkTheme, !float.IsNaN(ramTemp));
        }

        private void DrawMetricRow(
            Graphics g,
            float x,
            float cy,
            string label,
            float pct,
            float tempC,
            Color accentColor,
            bool frosted,
            bool darkTheme,
            bool showTemp)
        {
            // Maximum legibility monochrome typography across all wallpaper colors
            Color primaryText = darkTheme ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 10, 10, 12);
            Color secondaryText = darkTheme ? Color.FromArgb(236, 224, 226, 232) : Color.FromArgb(240, 32, 34, 40);
            Color tempText = darkTheme ? Color.FromArgb(245, 236, 238, 242) : Color.FromArgb(245, 26, 28, 34);

            float dotSize = 7.2f;
            using (var dot = new SolidBrush(accentColor))
            {
                g.FillEllipse(dot, x, cy - dotSize / 2f, dotSize, dotSize);
            }

            string pctStr = string.Format("{0:0}%", Math.Max(0f, Math.Min(100f, pct)));
            string tempStr = showTemp
                ? (float.IsNaN(tempC) ? "--°C" : string.Format("{0:0}°C", tempC))
                : "";

            using (var labelFont = new Font(_fontFamily, 9.5f, FontStyle.Bold, GraphicsUnit.Point))
            using (var pctFont = new Font(_fontFamily, 12.5f, FontStyle.Bold, GraphicsUnit.Point))
            using (var tempFont = new Font(_fontFamily, 9.4f, FontStyle.Regular, GraphicsUnit.Point))
            using (var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
            using (var sfRight = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
            {
                RectangleF labelRect = new RectangleF(x + 13f, cy - 13f, 38f, 26f);
                RectangleF pctRect = new RectangleF(x + 51f, cy - 14f, 52f, 28f);
                RectangleF tempRect = new RectangleF(x + 98f, cy - 13f, 50f, 26f);

                DrawCrispText(g, label, labelFont, secondaryText, labelRect, sfLeft, darkTheme);
                DrawCrispText(g, pctStr, pctFont, primaryText, pctRect, sfLeft, darkTheme);

                if (showTemp && tempStr.Length > 0)
                {
                    DrawCrispText(g, tempStr, tempFont, tempText, tempRect, sfRight, darkTheme);
                }
            }
        }

        private static void DrawCrispText(
            Graphics g,
            string text,
            Font font,
            Color color,
            RectangleF rect,
            StringFormat sf,
            bool darkTheme)
        {
            // Soft micro-shadow ensures razor-sharp contrast regardless of wallpaper brightness
            Color shadow = darkTheme ? Color.FromArgb(145, 0, 0, 0) : Color.FromArgb(130, 255, 255, 255);
            using (var sb = new SolidBrush(shadow))
            {
                g.DrawString(text, font, sb, new RectangleF(rect.X, rect.Y + 0.9f, rect.Width, rect.Height), sf);
            }
            using (var br = new SolidBrush(color))
            {
                g.DrawString(text, font, br, rect, sf);
            }
        }

        private static void DrawHoverControls(Graphics g, bool darkTheme, bool frosted, float alpha, int hoveredBtn)
        {
            int a = (int)(alpha * 255f);
            RectangleF pillRect = new RectangleF(231f, 6f, 72f, 20f);
            using (GraphicsPath pillPath = CreateRoundedRect(pillRect, 10f))
            {
                Color pillBg = darkTheme
                    ? Color.FromArgb((int)(alpha * 168f), 18, 18, 20)
                    : Color.FromArgb((int)(alpha * 198f), 252, 252, 254);
                Color pillBorder = darkTheme
                    ? Color.FromArgb((int)(alpha * 105f), 255, 255, 255)
                    : Color.FromArgb((int)(alpha * 85f), 0, 0, 0);

                using (var br = new SolidBrush(pillBg))
                {
                    g.FillPath(br, pillPath);
                }
                using (var pen = new Pen(pillBorder, 0.9f))
                {
                    g.DrawPath(pen, pillPath);
                }
            }

            Color iconColor = darkTheme ? Color.FromArgb(a, 248, 248, 250) : Color.FromArgb(a, 20, 20, 24);
            Color hoverBg = darkTheme ? Color.FromArgb((int)(alpha * 60f), 255, 255, 255) : Color.FromArgb((int)(alpha * 36f), 0, 0, 0);

            if (hoveredBtn == 0)
            {
                using (var hb = new SolidBrush(hoverBg))
                    g.FillEllipse(hb, BtnGlassRect.X + 1f, BtnGlassRect.Y, 18f, 18f);
            }
            DrawGlassIcon(g, BtnGlassRect, frosted, iconColor);

            if (hoveredBtn == 1)
            {
                using (var hb = new SolidBrush(hoverBg))
                    g.FillEllipse(hb, BtnThemeRect.X + 1f, BtnThemeRect.Y, 18f, 18f);
            }
            DrawThemeIcon(g, BtnThemeRect, darkTheme, iconColor);

            if (hoveredBtn == 2)
            {
                Color closeHover = darkTheme ? Color.FromArgb((int)(alpha * 110f), 255, 255, 255) : Color.FromArgb((int)(alpha * 50f), 0, 0, 0);
                using (var hb = new SolidBrush(closeHover))
                    g.FillEllipse(hb, BtnCloseRect.X + 1f, BtnCloseRect.Y, 18f, 18f);
            }
            DrawCloseIcon(g, BtnCloseRect, iconColor);
        }

        private static void DrawGlassIcon(Graphics g, RectangleF r, bool frosted, Color c)
        {
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            using (var pen = new Pen(c, 1.3f))
            {
                if (frosted)
                {
                    g.DrawEllipse(pen, cx - 4.3f, cy - 4.3f, 8.6f, 8.6f);
                    using (var br = new SolidBrush(Color.FromArgb(c.A, c)))
                    {
                        g.FillPie(br, cx - 4.3f, cy - 4.3f, 8.6f, 8.6f, 90f, 180f);
                    }
                }
                else
                {
                    PointF[] pts = new[]
                    {
                        new PointF(cx, cy - 4.8f),
                        new PointF(cx + 4.3f, cy),
                        new PointF(cx, cy + 4.8f),
                        new PointF(cx - 4.3f, cy)
                    };
                    g.DrawPolygon(pen, pts);
                }
            }
        }

        private static void DrawThemeIcon(Graphics g, RectangleF r, bool darkTheme, Color c)
        {
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            using (var pen = new Pen(c, 1.3f))
            {
                if (darkTheme)
                {
                    g.DrawEllipse(pen, cx - 2.5f, cy - 2.5f, 5.0f, 5.0f);
                    for (int i = 0; i < 8; i++)
                    {
                        double rad = i * Math.PI / 4.0;
                        float x1 = cx + (float)(3.9 * Math.Cos(rad));
                        float y1 = cy + (float)(3.9 * Math.Sin(rad));
                        float x2 = cx + (float)(5.2 * Math.Cos(rad));
                        float y2 = cy + (float)(5.2 * Math.Sin(rad));
                        g.DrawLine(pen, x1, y1, x2, y2);
                    }
                }
                else
                {
                    g.DrawArc(pen, cx - 4.0f, cy - 4.0f, 8.0f, 8.0f, 35f, 250f);
                    g.DrawArc(pen, cx - 1.4f, cy - 4.0f, 6.0f, 6.6f, 115f, 150f);
                }
            }
        }

        private static void DrawCloseIcon(Graphics g, RectangleF r, Color c)
        {
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            using (var pen = new Pen(c, 1.35f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, cx - 3.2f, cy - 3.2f, cx + 3.2f, cy + 3.2f);
                g.DrawLine(pen, cx + 3.2f, cy - 3.2f, cx - 3.2f, cy + 3.2f);
            }
        }

        public static GraphicsPath CreateRoundedRect(RectangleF rect, float radius)
        {
            float d = radius * 2f;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        private static int ClampI(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
        private static double Clamp01(double v) { return v < 0.0 ? 0.0 : (v > 1.0 ? 1.0 : v); }

        private static double RoundedRectDistNorm(double px, double py, double hw, double hh, double r, out double nx, out double ny)
        {
            double qx = Math.Abs(px) - (hw - r);
            double qy = Math.Abs(py) - (hh - r);
            double sx = px < 0 ? -1.0 : (px > 0 ? 1.0 : 0.0);
            double sy = py < 0 ? -1.0 : (py > 0 ? 1.0 : 0.0);
            if (qx > 0 && qy > 0)
            {
                double l = Math.Sqrt(qx * qx + qy * qy);
                if (l < 1e-6) l = 1.0;
                nx = (qx / l) * sx;
                ny = (qy / l) * sy;
                return r - l;
            }
            if (qx > qy) { nx = sx; ny = 0.0; return r - qx; }
            nx = 0.0; ny = sy; return r - qy;
        }

        private static void SampleBilinear(byte[] img, int w, int h, double fx, double fy, out double r, out double g, out double b)
        {
            int x0 = ClampI((int)Math.Floor(fx), 0, w - 1), x1 = ClampI(x0 + 1, 0, w - 1);
            int y0 = ClampI((int)Math.Floor(fy), 0, h - 1), y1 = ClampI(y0 + 1, 0, h - 1);
            double wx = Clamp01(fx - Math.Floor(fx)), wy = Clamp01(fy - Math.Floor(fy));
            double w00 = (1.0 - wx) * (1.0 - wy), w10 = wx * (1.0 - wy), w01 = (1.0 - wx) * wy, w11 = wx * wy;
            int i00 = (y0 * w + x0) * 4, i10 = (y0 * w + x1) * 4, i01 = (y1 * w + x0) * 4, i11 = (y1 * w + x1) * 4;
            b = img[i00] * w00 + img[i10] * w10 + img[i01] * w01 + img[i11] * w11;
            g = img[i00 + 1] * w00 + img[i10 + 1] * w10 + img[i01 + 1] * w01 + img[i11 + 1] * w11;
            r = img[i00 + 2] * w00 + img[i10 + 2] * w10 + img[i01 + 2] * w01 + img[i11 + 2] * w11;
        }

        /// <summary>
        /// 1:1 Optical Liquid Glass & macOS Vibrancy Frosted Glass renderer matching LiquidGlassDock / GlassCalendar / MacShelf.
        /// Produces premultiplied ARGB bitmap with 15px edge refraction + RGB chromatic dispersion + adaptive dark/light veil + SDF specular bevel.
        /// </summary>
        public static Bitmap CreateGlassBackdrop(Bitmap source, float cornerRadiusPx, float scale, bool frosted, out double avgLuma)
        {
            int w = Math.Max(1, source.Width);
            int h = Math.Max(1, source.Height);
            int bytes = w * h * 4;
            byte[] src = new byte[bytes];
            byte[] blur = new byte[bytes];
            byte[] tmp = new byte[bytes];

            Rectangle rect = new Rectangle(0, 0, w, h);
            BitmapData sData = source.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try { Marshal.Copy(sData.Scan0, src, 0, bytes); }
            finally { source.UnlockBits(sData); }

            if (frosted)
            {
                Buffer.BlockCopy(src, 0, blur, 0, bytes);
                int blurR = Math.Max(4, (int)Math.Round(12.0 * scale));
                for (int pass = 0; pass < 3; pass++)
                {
                    BoxBlurH(blur, tmp, w, h, blurR);
                    BoxBlurV(tmp, blur, w, h, blurR);
                }
            }
            else
            {
                int blurR = Math.Max(2, (int)Math.Round(3.0 * scale));
                BoxBlurH(src, tmp, w, h, blurR);
                BoxBlurV(tmp, blur, w, h, blurR);
            }

            double lumaSum = 0.0;
            int lumaCnt = 0;
            for (int y = 0; y < h; y += 2)
            {
                for (int x = 0; x < w; x += 2)
                {
                    int idx = (y * w + x) * 4;
                    lumaSum += (0.2126 * blur[idx + 2] + 0.7152 * blur[idx + 1] + 0.0722 * blur[idx]) / 255.0;
                    lumaCnt++;
                }
            }
            avgLuma = lumaCnt > 0 ? lumaSum / lumaCnt : 0.35;
            bool isDark = avgLuma < 0.54;

            double hw = w * 0.5, hh = h * 0.5;
            double band = Math.Min(15.0 * scale, Math.Min(hw, hh) * 0.55);
            double dispPeak = 10.5 * scale;
            double sheenPeak = isDark ? 0.13 : 0.20;
            uint seed = 2463534242u;

            byte[] outBuf = new byte[bytes];
            for (int y = 0; y < h; y++)
            {
                double py = y + 0.5 - hh;
                double topRatio = (double)y / h;
                for (int x = 0; x < w; x++)
                {
                    double px = x + 0.5 - hw;
                    double nx, ny;
                    double dist = RoundedRectDistNorm(px, py, hw, hh, cornerRadiusPx, out nx, out ny);
                    int oIdx = (y * w + x) * 4;
                    if (dist < -1.0)
                    {
                        outBuf[oIdx] = outBuf[oIdx + 1] = outBuf[oIdx + 2] = outBuf[oIdx + 3] = 0;
                        continue;
                    }

                    double r, g, b;
                    if (!frosted && dist < band && dist >= 0.0)
                    {
                        double t = 1.0 - dist / band;
                        double s = t * t * (3.0 - 2.0 * t);
                        double disp = s * dispPeak;
                        double rR, gR, bR, rG, gG, bG, rB, gB, bB;
                        SampleBilinear(blur, w, h, x - nx * disp * 0.88, y - ny * disp * 0.88, out rR, out gR, out bR);
                        SampleBilinear(blur, w, h, x - nx * disp * 1.05, y - ny * disp * 1.05, out rG, out gG, out bG);
                        SampleBilinear(blur, w, h, x - nx * disp * 1.24, y - ny * disp * 1.24, out rB, out gB, out bB);
                        r = rR; g = gG; b = bB;
                    }
                    else
                    {
                        b = blur[oIdx]; g = blur[oIdx + 1]; r = blur[oIdx + 2];
                    }

                    double lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                    double sat = frosted ? (isDark ? 1.22 : 1.16) : 1.24;
                    r = lum + (r - lum) * sat;
                    g = lum + (g - lum) * sat;
                    b = lum + (b - lum) * sat;

                    if (frosted)
                    {
                        if (isDark) { r = r * 0.44 + 16.0 * 0.56; g = g * 0.44 + 20.0 * 0.56; b = b * 0.44 + 26.0 * 0.56; }
                        else { r = r * 0.38 + 248.0 * 0.62; g = g * 0.38 + 250.0 * 0.62; b = b * 0.38 + 255.0 * 0.62; }
                        seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                        double n = ((int)(seed & 15) - 7.5) * 0.35;
                        r += n; g += n; b += n;
                        if (dist >= 0 && dist < 1.4)
                        {
                            double dir = (-nx - ny) * 0.7071;
                            double rim = isDark ? (1.0 - dist / 1.4) * (dir > 0 ? 0.30 : 0.12) : (1.0 - dist / 1.4) * 0.68;
                            r = r * (1.0 - rim) + 255.0 * rim; g = g * (1.0 - rim) + 255.0 * rim; b = b * (1.0 - rim) + 255.0 * rim;
                        }
                    }
                    else
                    {
                        double coreT = dist >= band ? 1.0 : Math.Max(0.0, dist / band);
                        if (isDark)
                        {
                            double veil = 0.08 + 0.18 * coreT;
                            r = r * (1.0 - veil) + 14.0 * veil; g = g * (1.0 - veil) + 18.0 * veil; b = b * (1.0 - veil) + 28.0 * veil;
                        }
                        else
                        {
                            double veil = 0.12 + 0.18 * coreT;
                            r = r * (1.0 - veil) + 238.0 * veil; g = g * (1.0 - veil) + 244.0 * veil; b = b * (1.0 - veil) + 252.0 * veil;
                        }

                        if (topRatio < 0.34)
                        {
                            double sh = 1.0 - topRatio / 0.34;
                            sh = sh * sh * sheenPeak;
                            r = r * (1.0 - sh) + 255.0 * sh; g = g * (1.0 - sh) + 255.0 * sh; b = b * (1.0 - sh) + 255.0 * sh;
                        }
                        if (dist < 10.0 * scale && dist >= 0 && ny > 0.3)
                        {
                            double sh = (1.0 - dist / (10.0 * scale)) * ny * (isDark ? 0.22 : 0.14);
                            r *= (1.0 - sh); g *= (1.0 - sh); b *= (1.0 - sh);
                        }
                        double dir = (-nx - ny) * 0.7071;
                        if (dist >= 2.0 && dist < 5.5)
                        {
                            double bv = 1.0 - Math.Abs(dist - 3.5) / 2.0;
                            if (bv > 0)
                            {
                                double bevel = bv * bv * (dir > 0 ? 0.18 : 0.08);
                                r = r * (1.0 - bevel) + 255.0 * bevel; g = g * (1.0 - bevel) + 255.0 * bevel; b = b * (1.0 - bevel) + 255.0 * bevel;
                            }
                        }
                        if (dist >= 0 && dist < 2.0)
                        {
                            double edge = 1.0 - dist / 2.0;
                            if (isDark)
                            {
                                double spec = dir > 0 ? (0.45 + 0.52 * dir) : (0.18 + 0.36 * (-dir));
                                double e = edge * edge * spec;
                                r = r * (1.0 - e) + 255.0 * e; g = g * (1.0 - e) + 255.0 * e; b = b * (1.0 - e) + 255.0 * e;
                            }
                            else
                            {
                                if (dir > 0)
                                {
                                    double e = edge * edge * (0.55 + 0.40 * dir);
                                    r = r * (1.0 - e) + 255.0 * e; g = g * (1.0 - e) + 255.0 * e; b = b * (1.0 - e) + 255.0 * e;
                                }
                                else
                                {
                                    double e = edge * edge * (0.20 + 0.18 * (-dir));
                                    r = r * (1.0 - e) + 75.0 * e; g = g * (1.0 - e) + 88.0 * e; b = b * (1.0 - e) + 110.0 * e;
                                }
                            }
                        }
                    }

                    int aa = dist < 0.0 ? (int)(Clamp01(1.0 + dist) * 255.0) : 255;
                    int ri = ClampI((int)r, 0, 255), gi = ClampI((int)g, 0, 255), bi = ClampI((int)b, 0, 255);
                    if (aa < 255)
                    {
                        ri = ri * aa / 255; gi = gi * aa / 255; bi = bi * aa / 255;
                    }
                    outBuf[oIdx] = (byte)bi;
                    outBuf[oIdx + 1] = (byte)gi;
                    outBuf[oIdx + 2] = (byte)ri;
                    outBuf[oIdx + 3] = (byte)aa;
                }
            }

            var result = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            BitmapData dData = result.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try { Marshal.Copy(outBuf, 0, dData.Scan0, bytes); }
            finally { result.UnlockBits(dData); }
            return result;
        }

        public static Bitmap CreateBlurredBackdrop(Bitmap source, int radius)
        {
            int sw = Math.Max(1, source.Width / 2);
            int sh = Math.Max(1, source.Height / 2);
            var small = new Bitmap(sw, sh, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(small))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.DrawImage(source, 0, 0, sw, sh);
            }

            Rectangle rect = new Rectangle(0, 0, sw, sh);
            BitmapData data = small.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int bytes = sw * sh * 4;
                byte[] bufA = new byte[bytes];
                byte[] bufB = new byte[bytes];
                Marshal.Copy(data.Scan0, bufA, 0, bytes);

                int r = Math.Max(2, radius / 2);
                for (int pass = 0; pass < 3; pass++)
                {
                    BoxBlurH(bufA, bufB, sw, sh, r);
                    BoxBlurV(bufB, bufA, sw, sh, r);
                }

                // Force opaque alpha on blurred wallpaper
                for (int i = 3; i < bytes; i += 4) bufA[i] = 255;
                Marshal.Copy(bufA, 0, data.Scan0, bytes);
            }
            finally
            {
                small.UnlockBits(data);
            }

            return small;
        }

        private static void BoxBlurH(byte[] src, byte[] dst, int w, int h, int r)
        {
            float inv = 1f / (r * 2 + 1);
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                int bSum = 0, gSum = 0, rSum = 0;
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = dx < 0 ? 0 : (dx >= w ? w - 1 : dx);
                    int idx = (row + x) * 4;
                    bSum += src[idx];
                    gSum += src[idx + 1];
                    rSum += src[idx + 2];
                }
                for (int x = 0; x < w; x++)
                {
                    int outIdx = (row + x) * 4;
                    dst[outIdx] = (byte)(bSum * inv);
                    dst[outIdx + 1] = (byte)(gSum * inv);
                    dst[outIdx + 2] = (byte)(rSum * inv);
                    dst[outIdx + 3] = 255;

                    int xOld = x - r; if (xOld < 0) xOld = 0;
                    int xNew = x + r + 1; if (xNew >= w) xNew = w - 1;
                    int oldIdx = (row + xOld) * 4;
                    int newIdx = (row + xNew) * 4;
                    bSum += src[newIdx] - src[oldIdx];
                    gSum += src[newIdx + 1] - src[oldIdx + 1];
                    rSum += src[newIdx + 2] - src[oldIdx + 2];
                }
            }
        }

        private static void BoxBlurV(byte[] src, byte[] dst, int w, int h, int r)
        {
            float inv = 1f / (r * 2 + 1);
            for (int x = 0; x < w; x++)
            {
                int bSum = 0, gSum = 0, rSum = 0;
                for (int dy = -r; dy <= r; dy++)
                {
                    int y = dy < 0 ? 0 : (dy >= h ? h - 1 : dy);
                    int idx = (y * w + x) * 4;
                    bSum += src[idx];
                    gSum += src[idx + 1];
                    rSum += src[idx + 2];
                }
                for (int y = 0; y < h; y++)
                {
                    int outIdx = (y * w + x) * 4;
                    dst[outIdx] = (byte)(bSum * inv);
                    dst[outIdx + 1] = (byte)(gSum * inv);
                    dst[outIdx + 2] = (byte)(rSum * inv);
                    dst[outIdx + 3] = 255;

                    int yOld = y - r; if (yOld < 0) yOld = 0;
                    int yNew = y + r + 1; if (yNew >= h) yNew = h - 1;
                    int oldIdx = (yOld * w + x) * 4;
                    int newIdx = (yNew * w + x) * 4;
                    bSum += src[newIdx] - src[oldIdx];
                    gSum += src[newIdx + 1] - src[oldIdx + 1];
                    rSum += src[newIdx + 2] - src[oldIdx + 2];
                }
            }
        }
    }
}
