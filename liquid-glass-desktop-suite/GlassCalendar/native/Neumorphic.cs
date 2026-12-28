using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;

namespace GlassCalendar
{
    internal sealed class NeuPalette
    {
        public bool IsGlass;
        public bool IsDark;
        public Color CardTop, CardBot;
        public Color TroughFill, InnerDark, InnerLight;
        public Color RaisedTop, RaisedBot, RaisedDark, RaisedLight;
        public Color InkPrimary, InkSecondary, InkTertiary, Accent, TimePillBg;

        public static readonly NeuPalette Light = new NeuPalette
        {
            IsGlass = false, IsDark = false,
            CardTop = Color.FromArgb(255, 236, 240, 244),
            CardBot = Color.FromArgb(255, 224, 230, 236),
            TroughFill = Color.FromArgb(255, 214, 221, 229),
            InnerDark = Color.FromArgb(255, 162, 174, 189),
            InnerLight = Color.FromArgb(255, 255, 255, 255),
            RaisedTop = Color.FromArgb(255, 249, 251, 253),
            RaisedBot = Color.FromArgb(255, 226, 232, 239),
            RaisedDark = Color.FromArgb(255, 160, 173, 189),
            RaisedLight = Color.FromArgb(255, 255, 255, 255),
            InkPrimary = Color.FromArgb(255, 32, 37, 44),
            InkSecondary = Color.FromArgb(255, 108, 117, 130),
            InkTertiary = Color.FromArgb(255, 154, 163, 176),
            Accent = Color.FromArgb(255, 240, 98, 70),
            TimePillBg = Color.FromArgb(255, 232, 238, 244),
        };

        public static readonly NeuPalette Dark = new NeuPalette
        {
            IsGlass = false, IsDark = true,
            CardTop = Color.FromArgb(255, 44, 48, 55),
            CardBot = Color.FromArgb(255, 32, 35, 41),
            TroughFill = Color.FromArgb(255, 24, 27, 32),
            InnerDark = Color.FromArgb(255, 9, 11, 14),
            InnerLight = Color.FromArgb(255, 64, 70, 81),
            RaisedTop = Color.FromArgb(255, 58, 63, 73),
            RaisedBot = Color.FromArgb(255, 37, 41, 48),
            RaisedDark = Color.FromArgb(255, 10, 12, 16),
            RaisedLight = Color.FromArgb(255, 74, 81, 94),
            InkPrimary = Color.FromArgb(255, 240, 243, 248),
            InkSecondary = Color.FromArgb(255, 156, 164, 178),
            InkTertiary = Color.FromArgb(255, 102, 110, 124),
            Accent = Color.FromArgb(255, 255, 112, 82),
            TimePillBg = Color.FromArgb(255, 44, 48, 56),
        };

        public static readonly NeuPalette GlassDark = new NeuPalette
        {
            IsGlass = true, IsDark = true,
            TroughFill = Color.FromArgb(62, 10, 14, 22),
            InnerDark = Color.FromArgb(135, 0, 0, 0),
            InnerLight = Color.FromArgb(68, 255, 255, 255),
            RaisedTop = Color.FromArgb(88, 255, 255, 255),
            RaisedBot = Color.FromArgb(46, 255, 255, 255),
            RaisedDark = Color.FromArgb(95, 0, 0, 0),
            RaisedLight = Color.FromArgb(120, 255, 255, 255),
            InkPrimary = Color.FromArgb(255, 255, 255, 255),
            InkSecondary = Color.FromArgb(205, 255, 255, 255),
            InkTertiary = Color.FromArgb(145, 255, 255, 255),
            Accent = Color.FromArgb(255, 255, 112, 82),
            TimePillBg = Color.FromArgb(44, 255, 255, 255),
        };

        public static readonly NeuPalette GlassLight = new NeuPalette
        {
            IsGlass = true, IsDark = false,
            TroughFill = Color.FromArgb(52, 20, 30, 45),
            InnerDark = Color.FromArgb(75, 15, 25, 40),
            InnerLight = Color.FromArgb(135, 255, 255, 255),
            RaisedTop = Color.FromArgb(158, 255, 255, 255),
            RaisedBot = Color.FromArgb(105, 255, 255, 255),
            RaisedDark = Color.FromArgb(62, 20, 32, 48),
            RaisedLight = Color.FromArgb(190, 255, 255, 255),
            InkPrimary = Color.FromArgb(255, 10, 12, 16),
            InkSecondary = Color.FromArgb(190, 12, 16, 22),
            InkTertiary = Color.FromArgb(132, 15, 20, 28),
            Accent = Color.FromArgb(255, 238, 86, 58),
            TimePillBg = Color.FromArgb(92, 255, 255, 255),
        };
    }

    internal static class NeuRenderer
    {
        public const int PW = 340;
        public const int PAD = 20;
        public const int WW = PW + PAD * 2;
        public const int PH_WEEK = 320;
        public const int PH_MONTH = 468;
        public const int WH_MAX = PH_MONTH + PAD * 2;
        public const int R = 32;

        private static readonly string[] WeekEn = { "M", "T", "W", "T", "F", "S", "S" };
        private static readonly CultureInfo En = CultureInfo.InvariantCulture;

        public static double EaseOutCubic(double t)
        {
            if (t <= 0) return 0;
            if (t >= 1) return 1;
            double u = 1.0 - t;
            return 1.0 - u * u * u;
        }

        public static double EaseInOutCubic(double t)
        {
            if (t <= 0) return 0;
            if (t >= 1) return 1;
            return t < 0.5 ? 4.0 * t * t * t : 1.0 - Math.Pow(-2.0 * t + 2.0, 3.0) / 2.0;
        }

        public static int CurrentCardHeight(double expandT)
        {
            return (int)Math.Round(PH_WEEK + (PH_MONTH - PH_WEEK) * expandT);
        }

        // 干净外沿：彻底去除外围白色光晕，仅保留极克制的底部自然阴影
        public unsafe static void FillCardBase(Bitmap frame, int curPH, NeuPalette pal)
        {
            int fw = frame.Width, fh = frame.Height;
            var bd = frame.LockBits(new Rectangle(0, 0, fw, fh), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            int* dst = (int*)bd.Scan0;
            int stride = bd.Stride / 4;
            double hw = PW * 0.5, hh = curPH * 0.5;
            double cTopR = pal.CardTop.R, cTopG = pal.CardTop.G, cTopB = pal.CardTop.B;
            double cBotR = pal.CardBot.R, cBotG = pal.CardBot.G, cBotB = pal.CardBot.B;
            int maxY = Math.Min(fh, PAD + curPH + PAD);
            double maxShA = pal.IsDark ? 0.34 : 0.22;

            for (int y = 0; y < fh; y++)
            {
                int* row = dst + y * stride;
                if (y >= maxY)
                {
                    for (int x = 0; x < fw; x++) row[x] = 0;
                    continue;
                }
                double py = y + 0.5 - PAD - hh;
                double gy = Clamp01((double)(y - PAD) / Math.Max(1, curPH));
                for (int x = 0; x < fw; x++)
                {
                    double px = x + 0.5 - PAD - hw;
                    double nx, ny;
                    double dist = RoundedRectDistNorm(px, py, hw, hh, R, out nx, out ny);
                    if (dist >= 0)
                    {
                        double gx = Clamp01((double)(x - PAD) / PW);
                        double t = gx * 0.30 + gy * 0.70;
                        double r = cTopR + (cBotR - cTopR) * t;
                        double g = cTopG + (cBotG - cTopG) * t;
                        double b = cTopB + (cBotB - cTopB) * t;
                        if (dist < 1.5)
                        {
                            double dir = (-nx - ny) * 0.7071;
                            if (dir > 0)
                            {
                                double rim = (1.0 - dist / 1.5) * dir * (pal.IsDark ? 0.16 : 0.55);
                                r = r * (1 - rim) + 255 * rim;
                                g = g * (1 - rim) + 255 * rim;
                                b = b * (1 - rim) + 255 * rim;
                            }
                            else
                            {
                                double rim = (1.0 - dist / 1.5) * (-dir) * (pal.IsDark ? 0.22 : 0.08);
                                r *= (1 - rim); g *= (1 - rim); b *= (1 - rim);
                            }
                        }
                        row[x] = unchecked((int)(0xFF000000u | ((uint)Clamp((int)r, 0, 255) << 16) | ((uint)Clamp((int)g, 0, 255) << 8) | (uint)Clamp((int)b, 0, 255)));
                        continue;
                    }

                    // 仅保留干净的纯黑下方柔和投影（无任何白色外光晕）
                    double dSh = RoundedRectDist(px, py - 5.0, hw, hh, R);
                    int sa = 0;
                    if (dSh >= 0) sa = (int)(maxShA * 255);
                    else if (dSh > -13.0) { double u = 1.0 + dSh / 13.0; sa = (int)(u * u * u * maxShA * 255); }

                    if (dist > -1.0)
                    {
                        double ca = 1.0 + dist;
                        double gx = Clamp01((double)(x - PAD) / PW);
                        double t = gx * 0.30 + gy * 0.70;
                        double cr = cTopR + (cBotR - cTopR) * t;
                        double cg = cTopG + (cBotG - cTopG) * t;
                        double cb = cTopB + (cBotB - cTopB) * t;
                        int caI = (int)(ca * 255);
                        int outA = caI + sa * (255 - caI) / 255;
                        int pr = Clamp((int)(cr * ca), 0, 255);
                        int pg = Clamp((int)(cg * ca), 0, 255);
                        int pb = Clamp((int)(cb * ca), 0, 255);
                        row[x] = (outA << 24) | (pr << 16) | (pg << 8) | pb;
                    }
                    else
                    {
                        row[x] = sa << 24;
                    }
                }
            }
            frame.UnlockBits(bd);
        }

        // 强立体凹槽：8层柔和内暗影（左上）+ 内亮光（右下）+ 清晰内缘线
        public static void DrawRecessed(Graphics g, RectangleF rc, float radius, NeuPalette pal)
        {
            using (var path = MakeRoundPath(rc.X, rc.Y, rc.Width, rc.Height, radius))
            using (var fill = new SolidBrush(pal.TroughFill))
            {
                g.FillPath(fill, path);
                var oldClip = g.Clip;
                g.SetClip(path, CombineMode.Intersect);
                int steps = pal.IsGlass ? 5 : 8;
                for (int i = steps; i >= 1; i--)
                {
                    float w = i * (pal.IsGlass ? 2.0f : 2.3f);
                    float ratio = (float)(steps - i + 1) / steps;
                    int aDark = (int)(pal.IsGlass ? (10 + ratio * 38) : (18 + ratio * 66));
                    int aLight = (int)(pal.IsGlass ? (8 + ratio * 28) : (16 + ratio * 62));
                    using (var pDark = new Pen(Color.FromArgb(aDark, pal.InnerDark), w))
                    using (var pLight = new Pen(Color.FromArgb(aLight, pal.InnerLight), w))
                    using (var dp = MakeRoundPath(rc.X + i * 0.72f, rc.Y + i * 0.85f, rc.Width, rc.Height, radius))
                    using (var lp = MakeRoundPath(rc.X - i * 0.62f, rc.Y - i * 0.70f, rc.Width, rc.Height, radius))
                    {
                        g.DrawPath(pDark, dp);
                        g.DrawPath(pLight, lp);
                    }
                }
                g.Clip = oldClip;

                using (var rim = new Pen(Color.FromArgb(pal.IsGlass ? 52 : (pal.IsDark ? 40 : 120), pal.InnerLight), 0.9f))
                    g.DrawPath(rim, path);
            }
        }

        // 强立体凸起：7层双方向软投影（右下深影 + 左上柔光）+ 饱满凸面渐变 + 高光边
        public static void DrawRaised(Graphics g, RectangleF rc, float radius, NeuPalette pal, bool hovered = false)
        {
            int steps = pal.IsGlass ? 5 : 7;
            for (int i = steps; i >= 1; i--)
            {
                float ratio = (float)(steps - i + 1) / steps;
                int aDark = (int)(pal.IsGlass ? (8 + ratio * 32) : (14 + ratio * 54));
                int aLight = (int)(pal.IsGlass ? (6 + ratio * 22) : (12 + ratio * 48));
                using (var brD = new SolidBrush(Color.FromArgb(aDark, pal.RaisedDark)))
                using (var brL = new SolidBrush(Color.FromArgb(aLight, pal.RaisedLight)))
                using (var dp = MakeRoundPath(rc.X + i * 0.90f, rc.Y + i * 1.15f, rc.Width, rc.Height, radius))
                using (var lp = MakeRoundPath(rc.X - i * 0.68f, rc.Y - i * 0.75f, rc.Width, rc.Height, radius))
                {
                    g.FillPath(brD, dp);
                    if (!pal.IsGlass || !pal.IsDark) g.FillPath(brL, lp);
                }
            }
            using (var path = MakeRoundPath(rc.X, rc.Y, rc.Width, rc.Height, radius))
            using (var br = new LinearGradientBrush(rc,
                hovered ? Lighten(pal.RaisedTop, 8) : pal.RaisedTop,
                hovered ? Lighten(pal.RaisedBot, 5) : pal.RaisedBot, 55f))
            {
                g.FillPath(br, path);
                using (var rim = new Pen(Color.FromArgb(pal.IsGlass ? 115 : (pal.IsDark ? 55 : 190), pal.RaisedLight), 1.0f))
                    g.DrawPath(rim, path);
            }
        }

        private static Color Lighten(Color c, int d)
        {
            return Color.FromArgb(c.A, Clamp(c.R + d, 0, 255), Clamp(c.G + d, 0, 255), Clamp(c.B + d, 0, 255));
        }

        public static void RenderContent(
            Bitmap frame, GdiTextPainter tp, NeuPalette pal, WallpaperSampler wp, bool isLiquidStyle,
            int winX, int winY,
            DateTime selectedDate, DateTime viewMonth, DateTime prevHeroDate,
            double expandT, double selAnimT, float selFromX, float selFromY,
            double heroAnimT, int heroDir, int hoverHit, int eventIndex, EventStore events,
            bool inlineEditing, string inlineText, bool caretOn,
            IntPtr fTab, IntPtr fHero, IntPtr fWeekday, IntPtr fMonthYear,
            IntPtr fColHead, IntPtr fDay, IntPtr fEventTime, IntPtr fEventTitle,
            out Rectangle rcWeekTab, out Rectangle rcMonthTab, out Rectangle rcMenuBtn,
            out Rectangle rcEventBar, out Rectangle rcAddBtn,
            out Rectangle[] rcCells, out DateTime[] cellDates, out float curSelX, out float curSelY)
        {
            int curPH = CurrentCardHeight(expandT);
            if (isLiquidStyle && wp != null)
            {
                double avgLuma;
                wp.RenderCard(frame, PAD, PW, curPH, winX + PAD, winY + PAD, R, false, out avgLuma);
                pal = avgLuma < 0.52 ? NeuPalette.GlassDark : NeuPalette.GlassLight;
            }
            else
            {
                FillCardBase(frame, curPH, pal);
            }

            int cx = PAD + 22, cy = PAD + 22, cw = PW - 44;
            var rcSeg = new RectangleF(cx, cy, 174, 36);
            rcWeekTab = new Rectangle(cx, cy, 87, 36);
            rcMonthTab = new Rectangle(cx + 87, cy, 87, 36);
            rcMenuBtn = new Rectangle(cx + cw - 36, cy, 36, 36);

            int trayY = cy + 36 + 88;
            int trayH = (int)Math.Round(86 + (234 - 86) * expandT);
            var rcTray = new RectangleF(cx, trayY, cw, trayH);

            int botY = PAD + curPH - 22 - 44;
            rcEventBar = new Rectangle(cx, botY, cw - 56, 44);
            rcAddBtn = new Rectangle(cx + cw - 44, botY, 44, 44);

            int offset = ((int)viewMonth.DayOfWeek + 6) % 7;
            DateTime gridStart = viewMonth.AddDays(-offset);
            cellDates = new DateTime[42];
            rcCells = new Rectangle[42];

            int activeRow = 0, selIdx = -1;
            for (int i = 0; i < 42; i++)
            {
                DateTime d = gridStart.AddDays(i);
                cellDates[i] = d;
                if (d == selectedDate) { activeRow = i / 7; selIdx = i; }
            }
            if (selIdx < 0)
            {
                int sOff = ((int)selectedDate.DayOfWeek + 6) % 7;
                DateTime ws = selectedDate.AddDays(-sOff);
                for (int c = 0; c < 7; c++) cellDates[c] = ws.AddDays(c);
                activeRow = 0; selIdx = sOff;
            }

            double colW = (cw - 16) / 7.0;
            float rowH = 34.0f;
            float gridTop = trayY + 28;
            for (int r = 0; r < 6; r++)
            {
                float yWeek = gridTop + 4;
                float yMonth = gridTop + r * rowH;
                float ry = r == activeRow ? (float)(yWeek + (yMonth - yWeek) * expandT) : yMonth;
                for (int c = 0; c < 7; c++)
                {
                    int x = (int)Math.Round(cx + 8 + c * colW);
                    int w = (int)Math.Round(cx + 8 + (c + 1) * colW) - x;
                    rcCells[r * 7 + c] = new Rectangle(x, (int)Math.Round(ry), w, (int)rowH);
                }
            }

            // 选中框滑动带轻微启动停顿感 (EaseInOutCubic)
            Rectangle selCell = rcCells[selIdx];
            float targetSelX = selCell.X + (selCell.Width - 34) * 0.5f;
            float targetSelY = selCell.Y - 2;
            double se = EaseInOutCubic(selAnimT);
            curSelX = selFromX < 0 ? targetSelX : (float)(selFromX + (targetSelX - selFromX) * se);
            curSelY = selFromY < 0 ? targetSelY : (float)(selFromY + (targetSelY - selFromY) * se);

            var dayEvents = events.Get(selectedDate);
            EventItem curEv = (dayEvents != null && dayEvents.Count > 0) ? dayEvents[eventIndex % dayEvents.Count] : null;

            using (var g = Graphics.FromImage(frame))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                // 1. 顶部凹槽 + 凸起滑块 + 右上角凸起圆形按钮
                DrawRecessed(g, rcSeg, 18, pal);
                float tabX = rcSeg.X + 3 + (float)(84.0 * EaseInOutCubic(expandT));
                DrawRaised(g, new RectangleF(tabX, rcSeg.Y + 3, 84, 30), 15, pal, hoverHit == 1 || hoverHit == 2);
                DrawRaised(g, rcMenuBtn, 18, pal, hoverHit == 3);

                using (var pen = new Pen(pal.InkSecondary, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float mx = rcMenuBtn.X + 18, my = rcMenuBtn.Y + 18;
                    g.DrawLine(pen, mx - 5.5f, my - 3.5f, mx + 5.5f, my - 3.5f);
                    g.DrawLine(pen, mx - 5.5f, my, mx + 5.5f, my);
                    g.DrawLine(pen, mx - 5.5f, my + 3.5f, mx + 2.0f, my + 3.5f);
                }

                // 2. 日历凹槽 + 凸起日期滑块
                DrawRecessed(g, rcTray, 18, pal);
                using (var trayClip = MakeRoundPath(rcTray.X + 2, rcTray.Y + 2, rcTray.Width - 4, rcTray.Height - 4, 16))
                {
                    var oldClip = g.Clip;
                    g.SetClip(trayClip, CombineMode.Intersect);
                    DrawRaised(g, new RectangleF(curSelX, curSelY, 34, 38), 12, pal);

                    for (int i = 0; i < 42; i++)
                    {
                        int r = i / 7;
                        if (r != activeRow && expandT < 0.05) continue;
                        int cnt = events.Count(cellDates[i]);
                        if (cnt <= 0) continue;
                        int alpha = r == activeRow ? 255 : (int)(255 * expandT);
                        if (cellDates[i].Month != viewMonth.Month && expandT > 0.5) alpha = alpha * 45 / 100;
                        Rectangle rc = rcCells[i];
                        float dotY = rc.Bottom - 6.5f;
                        float midX = rc.X + rc.Width * 0.5f;
                        using (var br = new SolidBrush(Color.FromArgb(alpha, pal.Accent)))
                        {
                            if (cnt == 1) g.FillEllipse(br, midX - 1.6f, dotY, 3.2f, 3.2f);
                            else
                            {
                                g.FillEllipse(br, midX - 4.0f, dotY, 3.2f, 3.2f);
                                g.FillEllipse(br, midX + 0.8f, dotY, 3.2f, 3.2f);
                            }
                        }
                    }
                    g.Clip = oldClip;
                }

                // 3. 底部日程凹槽（支持直接横线内联输入）+ 右下角凸起 + / ✓ 按钮
                DrawRecessed(g, rcEventBar, 14, pal);
                if (inlineEditing)
                {
                    using (var ulPen = new Pen(Color.FromArgb(200, pal.Accent), 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLine(ulPen, rcEventBar.X + 14, rcEventBar.Bottom - 10, rcEventBar.Right - 14, rcEventBar.Bottom - 10);
                }
                else if (curEv != null)
                {
                    using (var barPath = MakeRoundPath(rcEventBar.X + 12, rcEventBar.Y + 13, 3.2f, 18, 1.6f))
                    using (var br = new SolidBrush(pal.Accent))
                        g.FillPath(br, barPath);
                    if (!string.IsNullOrEmpty(curEv.Time))
                    {
                        using (var tpPath = MakeRoundPath(rcEventBar.X + 22, rcEventBar.Y + 12, 42, 20, 6))
                        using (var br = new SolidBrush(pal.TimePillBg))
                            g.FillPath(br, tpPath);
                    }
                }

                DrawRaised(g, rcAddBtn, 22, pal, hoverHit == 5);
                using (var pen = new Pen(pal.Accent, 1.9f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    float ax = rcAddBtn.X + 22, ay = rcAddBtn.Y + 22;
                    if (inlineEditing)
                        g.DrawLines(pen, new[] { new PointF(ax - 5.5f, ay + 0.5f), new PointF(ax - 1.5f, ay + 4.5f), new PointF(ax + 6.0f, ay - 4.0f) });
                    else
                    {
                        g.DrawLine(pen, ax - 5.5f, ay, ax + 5.5f, ay);
                        g.DrawLine(pen, ax, ay - 5.5f, ax, ay + 5.5f);
                    }
                }
            }

            // 4. 文本层
            tp.DrawText(frame, "Week", fTab, rcWeekTab, expandT < 0.5 ? pal.InkPrimary : pal.InkSecondary,
                Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE);
            tp.DrawText(frame, "Month", fTab, rcMonthTab, expandT >= 0.5 ? pal.InkPrimary : pal.InkSecondary,
                Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE);

            // 超大日期数字：两段式带停顿感过渡（0..0.36 淡出，0.36..0.50 微停顿，0.50..1.00 淡入）
            int heroY = cy + 44;
            if (heroAnimT < 0.99 && prevHeroDate != selectedDate)
            {
                if (heroAnimT < 0.36)
                {
                    double u = EaseInOutCubic(heroAnimT / 0.36);
                    int oldOff = (int)Math.Round(-10 * heroDir * u);
                    int oldA = (int)Math.Round(255 * (1.0 - u));
                    tp.DrawText(frame, prevHeroDate.Day.ToString(En), fHero, new Rectangle(cx - 2, heroY + oldOff, 120, 74),
                        pal.InkPrimary, Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, oldA);
                }
                else if (heroAnimT >= 0.50)
                {
                    double u = EaseOutCubic((heroAnimT - 0.50) / 0.50);
                    int newOff = (int)Math.Round(10 * heroDir * (1.0 - u));
                    int newA = (int)Math.Round(255 * u);
                    tp.DrawText(frame, selectedDate.Day.ToString(En), fHero, new Rectangle(cx - 2, heroY + newOff, 120, 74),
                        pal.InkPrimary, Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, newA);
                }
            }
            else
            {
                tp.DrawText(frame, selectedDate.Day.ToString(En), fHero, new Rectangle(cx - 2, heroY, 120, 74),
                    pal.InkPrimary, Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, 255);
            }

            tp.DrawText(frame, selectedDate.ToString("dddd", En), fWeekday, new Rectangle(cx + 120, heroY + 14, cw - 120, 26),
                pal.InkSecondary, 0x02 | Win32.DT_VCENTER | Win32.DT_SINGLELINE);
            tp.DrawText(frame, viewMonth.ToString("MMMM yyyy", En), fMonthYear, new Rectangle(cx + 120, heroY + 40, cw - 120, 22),
                pal.InkTertiary, 0x02 | Win32.DT_VCENTER | Win32.DT_SINGLELINE);

            for (int c = 0; c < 7; c++)
            {
                int x = (int)Math.Round(cx + 8 + c * colW);
                int w = (int)Math.Round(cx + 8 + (c + 1) * colW) - x;
                tp.DrawText(frame, WeekEn[c], fColHead, new Rectangle(x, trayY + 6, w, 20),
                    c >= 5 ? pal.Accent : pal.InkTertiary, Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE);
            }

            for (int i = 0; i < 42; i++)
            {
                int r = i / 7;
                if (r != activeRow && expandT < 0.04) continue;
                DateTime d = cellDates[i];
                bool isSel = (i == selIdx);
                bool inMonth = d.Month == viewMonth.Month;
                int aScale = r == activeRow ? 255 : (int)Math.Round(255 * expandT);
                if (!inMonth && expandT > 0.25 && !isSel) aScale = aScale * 42 / 100;

                Color col = isSel ? pal.Accent : pal.InkPrimary;
                Rectangle rc = rcCells[i];
                tp.DrawText(frame, d.Day.ToString(En), fDay, new Rectangle(rc.X, rc.Y + 2, rc.Width, 24),
                    col, Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE, aScale);
            }

            // 底部横线内联输入 OR 日程展示
            if (inlineEditing)
            {
                var inputRc = new Rectangle(rcEventBar.X + 14, rcEventBar.Y + 6, rcEventBar.Width - 28, 26);
                if (string.IsNullOrEmpty(inlineText))
                {
                    tp.DrawText(frame, "18:00 Event title...", fEventTitle, inputRc,
                        pal.InkTertiary, Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE);
                    if (caretOn)
                    {
                        using (var g = Graphics.FromImage(frame))
                        using (var pen = new Pen(pal.Accent, 1.5f))
                            g.DrawLine(pen, inputRc.X + 1, inputRc.Y + 5, inputRc.X + 1, inputRc.Bottom - 5);
                    }
                }
                else
                {
                    string shown = caretOn ? (inlineText + "|") : inlineText;
                    tp.DrawText(frame, shown, fEventTitle, inputRc,
                        pal.InkPrimary, Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE | Win32.DT_END_ELLIPSIS);
                }
            }
            else if (curEv == null)
            {
                tp.DrawText(frame, "Nothing planned", fEventTitle,
                    new Rectangle(rcEventBar.X + 16, rcEventBar.Y, rcEventBar.Width - 28, rcEventBar.Height),
                    pal.InkTertiary, Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE | Win32.DT_END_ELLIPSIS);
            }
            else
            {
                int tx = rcEventBar.X + 22;
                if (!string.IsNullOrEmpty(curEv.Time))
                {
                    tp.DrawText(frame, curEv.Time, fEventTime, new Rectangle(tx, rcEventBar.Y + 12, 42, 20),
                        pal.InkSecondary, Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE);
                    tx += 48;
                }
                string label = string.IsNullOrEmpty(curEv.Note) ? curEv.Title : (curEv.Title + "  " + curEv.Note);
                if (dayEvents.Count > 1) label += " (" + ((eventIndex % dayEvents.Count) + 1) + "/" + dayEvents.Count + ")";
                tp.DrawText(frame, label, fEventTitle,
                    new Rectangle(tx, rcEventBar.Y, rcEventBar.Right - tx - 10, rcEventBar.Height),
                    pal.InkPrimary, Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE | Win32.DT_END_ELLIPSIS);
            }
        }

        private static GraphicsPath MakeRoundPath(float x, float y, float w, float h, float r)
        {
            float d = r * 2;
            var p = new GraphicsPath();
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static double RoundedRectDist(double px, double py, double hw, double hh, double r)
        {
            double qx = Math.Abs(px) - (hw - r), qy = Math.Abs(py) - (hh - r);
            if (qx > 0 && qy > 0) return r - Math.Sqrt(qx * qx + qy * qy);
            return r - Math.Max(qx, qy);
        }

        private static double RoundedRectDistNorm(double px, double py, double hw, double hh, double r, out double nx, out double ny)
        {
            double qx = Math.Abs(px) - (hw - r), qy = Math.Abs(py) - (hh - r);
            if (qx > 0 && qy > 0)
            {
                double l = Math.Sqrt(qx * qx + qy * qy); if (l < 1e-6) l = 1;
                nx = (qx / l) * Math.Sign(px); ny = (qy / l) * Math.Sign(py);
                return r - l;
            }
            if (qx > qy) { nx = Math.Sign(px); ny = 0; return r - qx; }
            nx = 0; ny = Math.Sign(py); return r - qy;
        }

        private static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
        private static double Clamp01(double v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }
    }
}
