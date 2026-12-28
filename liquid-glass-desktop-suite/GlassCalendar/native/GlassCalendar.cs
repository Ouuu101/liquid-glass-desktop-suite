using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace GlassCalendar
{
    internal static class Win32
    {
        public const int WS_POPUP = unchecked((int)0x80000000);
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_TOOLWINDOW = 0x00000080;

        public const int ULW_ALPHA = 0x02;
        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;

        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;
        public const uint SWP_HIDEWINDOW = 0x0080;

        public const int WM_DESTROY = 0x0002;
        public const int WM_CLOSE = 0x0010;
        public const int WM_SETTINGCHANGE = 0x001A;
        public const int WM_DISPLAYCHANGE = 0x007E;
        public const int WM_KEYDOWN = 0x0100;
        public const int WM_CHAR = 0x0102;
        public const int WM_KILLFOCUS = 0x0008;
        public const int WM_TIMER = 0x0113;
        public const int WM_MOUSEMOVE = 0x0200;
        public const int WM_LBUTTONDOWN = 0x0201;
        public const int WM_LBUTTONUP = 0x0202;
        public const int WM_RBUTTONUP = 0x0205;
        public const int WM_MOUSEWHEEL = 0x020A;
        public const int WM_POWERBROADCAST = 0x0218;
        public const int WM_MOUSELEAVE = 0x02A3;
        public const int WM_TRAY = 0x8001;

        public const int PBT_APMRESUMEAUTOMATIC = 0x0012;
        public const int SPI_SETDESKWALLPAPER = 0x0014;
        public const int TME_LEAVE = 0x00000002;

        public const int NIM_ADD = 0x00;
        public const int NIM_DELETE = 0x02;
        public const int NIF_MESSAGE = 0x01;
        public const int NIF_ICON = 0x02;
        public const int NIF_TIP = 0x04;

        public const uint MF_STRING = 0x0000;
        public const uint MF_CHECKED = 0x0008;
        public const uint MF_SEPARATOR = 0x0800;
        public const uint TPM_RETURNCMD = 0x0100;
        public const uint TPM_RIGHTBUTTON = 0x0002;

        public const int FW_NORMAL = 400;
        public const int FW_MEDIUM = 500;
        public const int FW_SEMIBOLD = 600;
        public const int ANTIALIASED_QUALITY = 4;
        public const int DT_CENTER = 0x01;
        public const int DT_VCENTER = 0x04;
        public const int DT_SINGLELINE = 0x20;
        public const int DT_LEFT = 0x00;
        public const int DT_NOPREFIX = 0x0800;
        public const int DT_END_ELLIPSIS = 0x8000;
        public const int TRANSPARENT = 1;

        public const int SM_CXSCREEN = 0;
        public const int SM_CYSCREEN = 1;
        public const int SPI_GETWORKAREA = 0x0030;

        public delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct WNDCLASSEX
        {
            public uint cbSize, style;
            public WndProc lpfnWndProc;
            public int cbClsExtra, cbWndExtra;
            public IntPtr hInstance, hIcon, hCursor, hbrBackground;
            public string lpszMenuName, lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public POINT pt; }

        [StructLayout(LayoutKind.Sequential)]
        public struct TRACKMOUSEEVENT { public int cbSize, dwFlags; public IntPtr hwndTrack; public int dwHoverTime; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct NOTIFYICONDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public int uID, uFlags, uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int nIndex);
        [DllImport("user32.dll")] public static extern bool SystemParametersInfo(int uiAction, int uiParam, ref RECT pvParam, int fWinIni);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern ushort RegisterClassEx(ref WNDCLASSEX wc);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr CreateWindowEx(int exStyle, string cls, string title, int style,
            int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern void PostQuitMessage(int code);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetMessage(out MSG msg, IntPtr hWnd, uint min, uint max);
        [DllImport("user32.dll")] public static extern bool TranslateMessage(ref MSG msg);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr DispatchMessage(ref MSG msg);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr hWnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT pt);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern IntPtr SetTimer(IntPtr hWnd, IntPtr id, uint ms, IntPtr proc);
        [DllImport("user32.dll")] public static extern bool KillTimer(IntPtr hWnd, IntPtr id);
        [DllImport("user32.dll")] public static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT tme);
        [DllImport("user32.dll")] public static extern IntPtr LoadCursor(IntPtr inst, int id);
        [DllImport("user32.dll")] public static extern IntPtr SetCursor(IntPtr hCur);
        [DllImport("user32.dll")] public static extern IntPtr SetCapture(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int DrawText(IntPtr hdc, string text, int len, ref RECT rc, int fmt);
        [DllImport("user32.dll")] public static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool AppendMenu(IntPtr hMenu, uint flags, IntPtr id, string text);
        [DllImport("user32.dll")] public static extern int TrackPopupMenuEx(IntPtr hMenu, uint flags, int x, int y, IntPtr hWnd, IntPtr tpm);
        [DllImport("user32.dll")] public static extern bool DestroyMenu(IntPtr hMenu);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr CreateFont(int h, int w, int esc, int ori, int weight, uint italic, uint ul, uint strike,
            uint charset, uint outPrec, uint clipPrec, uint quality, uint pitch, string face);
        [DllImport("gdi32.dll")] public static extern int SetTextColor(IntPtr hdc, int color);
        [DllImport("gdi32.dll")] public static extern int SetBkMode(IntPtr hdc, int mode);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern bool Shell_NotifyIcon(int msg, ref NOTIFYICONDATA data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll")] public static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

        [StructLayout(LayoutKind.Sequential)]
        public struct COMPOSITIONFORM { public int dwStyle; public POINT ptCurrentPos; public RECT rcArea; }
        [DllImport("imm32.dll")] public static extern IntPtr ImmGetContext(IntPtr hWnd);
        [DllImport("imm32.dll")] public static extern bool ImmSetCompositionWindow(IntPtr hIMC, ref COMPOSITIONFORM lpCompForm);
        [DllImport("imm32.dll")] public static extern bool ImmReleaseContext(IntPtr hWnd, IntPtr hIMC);
        [DllImport("user32.dll")] public static extern bool OpenClipboard(IntPtr hWndNewOwner);
        [DllImport("user32.dll")] public static extern bool CloseClipboard();
        [DllImport("user32.dll")] public static extern IntPtr GetClipboardData(uint uFormat);
        [DllImport("kernel32.dll")] public static extern IntPtr GlobalLock(IntPtr hMem);
        [DllImport("kernel32.dll")] public static extern bool GlobalUnlock(IntPtr hMem);
        [DllImport("user32.dll")] public static extern short GetKeyState(int nVirtKey);
    }

    internal sealed class Config
    {
        public string Style = "liquid"; // liquid | frosted | neu-light | neu-dark | neu-liquid
        public int X = int.MinValue;
        public int Y = int.MinValue;
        public float Scale = 1.0f;
        public bool Autostart = false;
        public bool NeuMonth = false;

        public bool IsNeu { get { return Style == "neu-light" || Style == "neu-dark" || Style == "neu-liquid"; } }
        public bool NeedsWallpaper { get { return Style == "liquid" || Style == "frosted" || Style == "neu-liquid"; } }

        private static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GlassCalendar"); } }
        private static string FilePath { get { return Path.Combine(Dir, "config.ini"); } }

        public static Config Load()
        {
            var c = new Config();
            try
            {
                if (!File.Exists(FilePath)) return c;
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                    double d;
                    if (k == "style")
                    {
                        if (v == "frosted" || v == "neu-light" || v == "neu-dark" || v == "neu-liquid" || v == "liquid") c.Style = v;
                    }
                    else if (k == "x" && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) c.X = (int)Math.Round(d);
                    else if (k == "y" && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) c.Y = (int)Math.Round(d);
                    else if (k == "scale" && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) c.Scale = (float)Math.Max(0.60, Math.Min(1.85, d));
                    else if (k == "autostart") c.Autostart = v == "1" || v == "true";
                    else if (k == "neumonth") c.NeuMonth = v == "1" || v == "true";
                }
            }
            catch { }
            return c;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var sb = new StringBuilder();
                sb.AppendLine("style=" + Style);
                if (X != int.MinValue) sb.AppendLine("x=" + X);
                if (Y != int.MinValue) sb.AppendLine("y=" + Y);
                sb.AppendLine("scale=" + Scale.ToString("0.00", CultureInfo.InvariantCulture));
                sb.AppendLine("autostart=" + (Autostart ? "1" : "0"));
                sb.AppendLine("neumonth=" + (NeuMonth ? "1" : "0"));
                File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }
    }

    internal static class CalendarLogic
    {
        private static readonly ChineseLunisolarCalendar Lunar = new ChineseLunisolarCalendar();
        private static readonly string[] Gan = { "甲", "乙", "丙", "丁", "戊", "己", "庚", "辛", "壬", "癸" };
        private static readonly string[] Zhi = { "子", "丑", "寅", "卯", "辰", "巳", "午", "未", "申", "酉", "戌", "亥" };
        private static readonly string[] Zodiac = { "鼠", "牛", "虎", "兔", "龙", "蛇", "马", "羊", "猴", "鸡", "狗", "猪" };
        private static readonly string[] LunarMonths = { "正月", "二月", "三月", "四月", "五月", "六月", "七月", "八月", "九月", "十月", "冬月", "腊月" };
        private static readonly string[] Digits = { "一", "二", "三", "四", "五", "六", "七", "八", "九", "十" };
        private static readonly string[] LunarDays = BuildLunarDays();

        private static string[] BuildLunarDays()
        {
            var a = new string[30];
            for (int i = 1; i <= 30; i++)
            {
                if (i <= 10) a[i - 1] = "初" + Digits[i - 1];
                else if (i < 20) a[i - 1] = "十" + Digits[i - 11];
                else if (i == 20) a[i - 1] = "二十";
                else if (i < 30) a[i - 1] = "廿" + Digits[i - 21];
                else a[i - 1] = "三十";
            }
            return a;
        }

        private static readonly string[] TermNames = {
            "小寒", "大寒", "立春", "雨水", "惊蛰", "春分", "清明", "谷雨",
            "立夏", "小满", "芒种", "夏至", "小暑", "大暑", "立秋", "处暑",
            "白露", "秋分", "寒露", "霜降", "立冬", "小雪", "大雪", "冬至"
        };
        private static readonly double[] TermC = {
            5.4055, 20.12, 3.87, 18.73, 5.63, 20.646, 4.81, 20.1,
            5.52, 21.04, 5.678, 21.37, 7.108, 22.83, 7.5, 23.13,
            7.646, 23.042, 8.318, 23.438, 7.438, 22.36, 7.18, 21.94
        };
        private static readonly Dictionary<string, int> TermFix = new Dictionary<string, int> {
            {"2002立秋",1},{"2008小满",1},{"2016小暑",1},{"2019小寒",-1},{"2021冬至",-1},
            {"2026雨水",-1},{"2082大寒",1},{"2084春分",1},{"2089霜降",1},{"2089立冬",1}
        };

        private static readonly Dictionary<string, Tuple<string, bool>> SolarFest = new Dictionary<string, Tuple<string, bool>> {
            {"01-01", Tuple.Create("元旦", true)}, {"02-14", Tuple.Create("情人节", false)},
            {"03-08", Tuple.Create("妇女节", false)}, {"03-12", Tuple.Create("植树节", false)},
            {"04-01", Tuple.Create("愚人节", false)}, {"05-01", Tuple.Create("劳动节", true)},
            {"05-04", Tuple.Create("青年节", false)}, {"06-01", Tuple.Create("儿童节", false)},
            {"07-01", Tuple.Create("建党节", false)}, {"08-01", Tuple.Create("建军节", false)},
            {"09-10", Tuple.Create("教师节", false)}, {"10-01", Tuple.Create("国庆节", true)},
            {"10-31", Tuple.Create("万圣夜", false)}, {"12-24", Tuple.Create("平安夜", false)},
            {"12-25", Tuple.Create("圣诞节", true)}
        };

        private static readonly Dictionary<string, Tuple<string, bool>> LunarFest = new Dictionary<string, Tuple<string, bool>> {
            {"1-1", Tuple.Create("春节", true)}, {"1-15", Tuple.Create("元宵节", true)},
            {"2-2", Tuple.Create("龙抬头", false)}, {"5-5", Tuple.Create("端午节", true)},
            {"7-7", Tuple.Create("七夕", true)}, {"7-15", Tuple.Create("中元节", false)},
            {"8-15", Tuple.Create("中秋节", true)}, {"9-9", Tuple.Create("重阳节", true)},
            {"12-8", Tuple.Create("腊八节", false)}, {"12-23", Tuple.Create("小年", false)}
        };

        private static readonly Dictionary<int, Tuple<string[], string[]>> ScheduleRaw = new Dictionary<int, Tuple<string[], string[]>> {
            { 2025, Tuple.Create(new[]{"01-01","01-28~02-04","04-04~04-06","05-01~05-05","05-31~06-02","10-01~10-08"}, new[]{"01-26","02-08","04-27","09-28","10-11"}) },
            { 2026, Tuple.Create(new[]{"01-01~01-03","02-15~02-23","04-04~04-06","05-01~05-05","06-19~06-21","09-25~09-27","10-01~10-07"}, new[]{"01-04","02-14","02-28","05-09","09-20","10-10"}) },
            { 2027, Tuple.Create(new[]{"01-01~01-03","02-05~02-13","04-03~04-05","05-01~05-05","06-09","09-15","10-01~10-07"}, new[]{"01-31","02-14","05-08","09-26","10-09"}) }
        };
        private static readonly Dictionary<int, Dictionary<string, string>> ScheduleCache = new Dictionary<int, Dictionary<string, string>>();
        private static readonly Dictionary<int, Dictionary<string, string>> FloatCache = new Dictionary<int, Dictionary<string, string>>();

        public struct DayInfo
        {
            public string GzZodiac, LunarMonth, LunarDay, Term, Fest, OffWork, Label;
            public int LunarDayNum;
            public bool MajorFest, HighlightLabel;
        }

        private static string SolarTerm(DateTime d)
        {
            if (d.Year < 2001 || d.Year > 2099) return null;
            int mi = d.Month - 1, y = d.Year % 100, L = mi < 2 ? (y - 1) / 4 : y / 4;
            for (int k = 0; k < 2; k++)
            {
                int idx = mi * 2 + k;
                string name = TermNames[idx];
                int fix; TermFix.TryGetValue(d.Year + name, out fix);
                if (d.Day == (int)Math.Floor(y * 0.2422 + TermC[idx]) - L + fix) return name;
            }
            return null;
        }

        private static Dictionary<string, string> GetSchedule(int y)
        {
            Dictionary<string, string> map;
            if (ScheduleCache.TryGetValue(y, out map)) return map;
            map = new Dictionary<string, string>();
            Tuple<string[], string[]> raw;
            if (ScheduleRaw.TryGetValue(y, out raw))
            {
                foreach (var r in raw.Item1)
                {
                    var parts = r.Split('~');
                    var a = DateTime.ParseExact(y + "-" + parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture);
                    var b = parts.Length > 1 ? DateTime.ParseExact(y + "-" + parts[1], "yyyy-MM-dd", CultureInfo.InvariantCulture) : a;
                    for (var t = a; t <= b; t = t.AddDays(1)) map[t.ToString("MM-dd")] = "off";
                }
                foreach (var w in raw.Item2) map[w] = "work";
            }
            ScheduleCache[y] = map;
            return map;
        }

        private static Dictionary<string, string> GetFloating(int y)
        {
            Dictionary<string, string> map;
            if (FloatCache.TryGetValue(y, out map)) return map;
            map = new Dictionary<string, string>();
            int a = y % 19, b = y / 100, c = y % 100, d = b / 4, e = b % 4;
            int f = (b + 8) / 25, g = (b - f + 1) / 3, h = (19 * a + b - d - g + 15) % 30;
            int i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7;
            int m = (a + 11 * h + 22 * l) / 451;
            int em = (h + l - 7 * m + 114) / 31, ed = ((h + l - 7 * m + 114) % 31) + 1;
            map[em.ToString("00") + "-" + ed.ToString("00")] = "复活节";
            Func<int, int, int, int> nth = (mo, wd, n) => 1 + ((wd - (int)new DateTime(y, mo, 1).DayOfWeek + 7) % 7) + (n - 1) * 7;
            map["05-" + nth(5, 0, 2).ToString("00")] = "母亲节";
            map["06-" + nth(6, 0, 3).ToString("00")] = "父亲节";
            map["11-" + nth(11, 4, 4).ToString("00")] = "感恩节";
            FloatCache[y] = map;
            return map;
        }

        public static DayInfo GetDayInfo(DateTime d)
        {
            var info = new DayInfo();
            if (d.Year >= 1902 && d.Year <= 2099)
            {
                int ly = Lunar.GetYear(d), lm = Lunar.GetMonth(d), ld = Lunar.GetDayOfMonth(d);
                int leap = Lunar.GetLeapMonth(ly);
                bool isLeap = leap > 0 && lm == leap;
                int realM = (leap > 0 && lm >= leap) ? lm - 1 : lm;
                int sexa = (ly - 4) % 60; if (sexa < 0) sexa += 60;
                info.GzZodiac = Gan[sexa % 10] + Zhi[sexa % 12] + Zodiac[sexa % 12];
                info.LunarMonth = (isLeap ? "闰" : "") + LunarMonths[realM - 1];
                info.LunarDay = LunarDays[ld - 1];
                info.LunarDayNum = ld;

                if (!isLeap)
                {
                    Tuple<string, bool> lf;
                    if (LunarFest.TryGetValue(realM + "-" + ld, out lf)) { info.Fest = lf.Item1; info.MajorFest = lf.Item2; }
                    if (realM == 12 && ld >= 29)
                    {
                        var next = d.AddDays(1);
                        if (Lunar.GetDayOfMonth(next) == 1 && Lunar.GetMonth(next) == 1) { info.Fest = "除夕"; info.MajorFest = true; }
                    }
                }
            }
            string md = d.ToString("MM-dd");
            Tuple<string, bool> sf;
            if (SolarFest.TryGetValue(md, out sf) && (string.IsNullOrEmpty(info.Fest) || (!info.MajorFest && sf.Item2)))
            { info.Fest = sf.Item1; info.MajorFest = sf.Item2; }
            if (string.IsNullOrEmpty(info.Fest))
            { string ff; if (GetFloating(d.Year).TryGetValue(md, out ff)) info.Fest = ff; }
            info.Term = SolarTerm(d);
            string ow;
            if (GetSchedule(d.Year).TryGetValue(md, out ow)) info.OffWork = ow;

            if (info.MajorFest) { info.Label = info.Fest; info.HighlightLabel = true; }
            else if (!string.IsNullOrEmpty(info.Term)) { info.Label = info.Term; info.HighlightLabel = true; }
            else if (!string.IsNullOrEmpty(info.Fest)) { info.Label = info.Fest; info.HighlightLabel = true; }
            else if (info.LunarDayNum == 1) { info.Label = info.LunarMonth; info.HighlightLabel = true; }
            else { info.Label = info.LunarDay; info.HighlightLabel = false; }
            return info;
        }
    }

    internal sealed class WallpaperSampler
    {
        private int[] _pixels; // 0.35x 屏幕分辨率缓存（~1MB）
        private int _bw, _bh, _screenW, _screenH;
        private Color _solid = Color.FromArgb(180, 200, 225);
        private string _lastSig = "";

        private static string ReadWallpaperMeta(out string regPath, out string style, out string bgColor, out string chosenFile)
        {
            regPath = null; style = "10"; bgColor = null; chosenFile = null;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"))
                {
                    if (k != null) { regPath = k.GetValue("WallPaper") as string; style = (k.GetValue("WallpaperStyle") as string) ?? "10"; }
                }
                using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Colors"))
                {
                    if (k != null) bgColor = k.GetValue("Background") as string;
                }
            }
            catch { }

            string transcoded = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Windows\Themes\TranscodedWallpaper");

            if (!string.IsNullOrEmpty(regPath))
            {
                bool hasT = File.Exists(transcoded);
                bool hasR = File.Exists(regPath);
                if (hasT && hasR)
                    chosenFile = File.GetLastWriteTimeUtc(transcoded) >= File.GetLastWriteTimeUtc(regPath) ? transcoded : regPath;
                else if (hasT) chosenFile = transcoded;
                else if (hasR) chosenFile = regPath;
            }

            long ticks = 0, len = 0;
            if (!string.IsNullOrEmpty(chosenFile))
            {
                try { var fi = new FileInfo(chosenFile); ticks = fi.LastWriteTimeUtc.Ticks; len = fi.Length; } catch { }
            }
            return (regPath ?? "") + "|" + style + "|" + (bgColor ?? "") + "|" + (chosenFile ?? "") + "|" + ticks + "|" + len;
        }

        public bool HasChanged()
        {
            string rp, st, bg, cf;
            return ReadWallpaperMeta(out rp, out st, out bg, out cf) != _lastSig;
        }

        public void Reload(int screenW, int screenH)
        {
            _screenW = Math.Max(1, screenW);
            _screenH = Math.Max(1, screenH);
            int tw = Math.Max(1, (int)Math.Round(_screenW * 0.35));
            int th = Math.Max(1, (int)Math.Round(_screenH * 0.35));

            string regPath, style, bg, chosenFile;
            _lastSig = ReadWallpaperMeta(out regPath, out style, out bg, out chosenFile);

            if (!string.IsNullOrEmpty(chosenFile))
            {
                try
                {
                    using (var fs = new FileStream(chosenFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var src = new Bitmap(fs))
                    using (var scaled = new Bitmap(tw, th, PixelFormat.Format32bppArgb))
                    using (var g = Graphics.FromImage(scaled))
                    {
                        g.InterpolationMode = InterpolationMode.Bilinear;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        if (style == "2") g.DrawImage(src, new Rectangle(0, 0, tw, th));
                        else
                        {
                            double s = Math.Max((double)tw / src.Width, (double)th / src.Height);
                            int cw = Math.Min(src.Width, (int)Math.Round(tw / s)), ch = Math.Min(src.Height, (int)Math.Round(th / s));
                            g.DrawImage(src, new Rectangle(0, 0, tw, th),
                                new Rectangle((src.Width - cw) / 2, (src.Height - ch) / 2, cw, ch), GraphicsUnit.Pixel);
                        }
                        var data = scaled.LockBits(new Rectangle(0, 0, tw, th), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                        var buf = new int[tw * th];
                        Marshal.Copy(data.Scan0, buf, 0, buf.Length);
                        scaled.UnlockBits(data);
                        _pixels = buf; _bw = tw; _bh = th;
                        return;
                    }
                }
                catch { }
            }

            _pixels = null;
            if (!string.IsNullOrEmpty(bg))
            {
                try
                {
                    var sp = bg.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (sp.Length == 3) _solid = Color.FromArgb(int.Parse(sp[0]), int.Parse(sp[1]), int.Parse(sp[2]));
                }
                catch { }
            }
        }

        public unsafe void RenderCard(Bitmap fullBmp, int pad, int pw, int ph, int panelX, int panelY, int radius, bool frosted, out double avgLuma)
        {
            int fw = pw + pad * 2, fh = ph + pad * 2;
            var card = SampleRegion(panelX, panelY, pw, ph);
            avgLuma = frosted ? RenderFrosted(card, pw, ph, radius) : RenderLiquid(card, pw, ph, radius);

            var bd = fullBmp.LockBits(new Rectangle(0, 0, fw, fh), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            int* dst = (int*)bd.Scan0;
            int stride = bd.Stride / 4;
            double hw = pw * 0.5, hh = ph * 0.5;

            for (int y = 0; y < fh; y++)
            {
                int cy = y - pad;
                double pySh = y - (pad + 5.0) + 0.5 - hh;
                int* row = dst + y * stride;
                for (int x = 0; x < fw; x++)
                {
                    int cx = x - pad;
                    if (cx >= 0 && cx < pw && cy >= 0 && cy < ph)
                    {
                        int c = card[cy * pw + cx];
                        int ca = (c >> 24) & 255;
                        if (ca == 255) { row[x] = c; continue; }
                        double dSh = RoundedRectDist(x + 0.5 - pad - hw, pySh, hw, hh, radius);
                        int sa = ShadowAlpha(dSh);
                        if (ca == 0) { row[x] = sa << 24; continue; }
                        int outA = ca + sa * (255 - ca) / 255;
                        row[x] = (outA << 24) | (c & 0x00FFFFFF);
                    }
                    else
                    {
                        double dSh = RoundedRectDist(x + 0.5 - pad - hw, pySh, hw, hh, radius);
                        row[x] = ShadowAlpha(dSh) << 24;
                    }
                }
            }
            fullBmp.UnlockBits(bd);
        }

        private static int ShadowAlpha(double dist)
        {
            if (dist >= 0) return 44;
            if (dist < -13.0) return 0;
            double t = 1.0 + dist / 13.0;
            return (int)(t * t * t * 44.0);
        }

        private int[] SampleRegion(int panelX, int panelY, int w, int h)
        {
            var outBuf = new int[w * h];
            if (_pixels == null)
            {
                int col = unchecked((int)(0xFF000000u | ((uint)_solid.R << 16) | ((uint)_solid.G << 8) | _solid.B));
                for (int i = 0; i < outBuf.Length; i++) outBuf[i] = col;
                return outBuf;
            }
            double sx = (double)_bw / _screenW, sy = (double)_bh / _screenH;
            int bw = _bw, bh = _bh;
            int[] src = _pixels;
            for (int y = 0; y < h; y++)
            {
                double fy = (panelY + y) * sy;
                int y0 = Clamp((int)fy, 0, bh - 1), y1 = Clamp(y0 + 1, 0, bh - 1);
                double wy = fy - y0; if (wy < 0) wy = 0; if (wy > 1) wy = 1;
                int row0 = y0 * bw, row1 = y1 * bw;
                for (int x = 0; x < w; x++)
                {
                    double fx = (panelX + x) * sx;
                    int x0 = Clamp((int)fx, 0, bw - 1), x1 = Clamp(x0 + 1, 0, bw - 1);
                    double wx = fx - x0; if (wx < 0) wx = 0; if (wx > 1) wx = 1;
                    outBuf[y * w + x] = Bilerp(src[row0 + x0], src[row0 + x1], src[row1 + x0], src[row1 + x1], wx, wy);
                }
            }
            return outBuf;
        }

        private static double RenderFrosted(int[] buf, int w, int h, int radius)
        {
            int hw = w / 2, hh = h / 2;
            var small = new int[hw * hh];
            for (int y = 0; y < hh; y++) for (int x = 0; x < hw; x++) small[y * hw + x] = buf[(y * 2) * w + x * 2];
            var tmp = new int[hw * hh];
            for (int pass = 0; pass < 3; pass++) { BoxBlurH(small, tmp, hw, hh, 13); BoxBlurV(tmp, small, hw, hh, 13); }

            // 计算底层背景真实平均亮度，自适应深色/浅色磨砂质感
            double lumaSum = 0;
            for (int i = 0; i < small.Length; i++)
            {
                int c = small[i];
                lumaSum += (0.2126 * ((c >> 16) & 255) + 0.7152 * ((c >> 8) & 255) + 0.0722 * (c & 255)) / 255.0;
            }
            double bgLuma = small.Length > 0 ? lumaSum / small.Length : 0.5;
            bool isDark = bgLuma < 0.48;

            double hwF = w * 0.5, hhF = h * 0.5;
            uint seed = 2463534242u;
            for (int y = 0; y < h; y++)
            {
                double fy = y * 0.5;
                int y0 = Clamp((int)fy, 0, hh - 1), y1 = Clamp(y0 + 1, 0, hh - 1);
                double wy = fy - y0;
                double py = y + 0.5 - hhF;
                for (int x = 0; x < w; x++)
                {
                    double fx = x * 0.5;
                    int x0 = Clamp((int)fx, 0, hw - 1), x1 = Clamp(x0 + 1, 0, hw - 1);
                    int c = Bilerp(small[y0 * hw + x0], small[y0 * hw + x1], small[y1 * hw + x0], small[y1 * hw + x1], fx - x0, wy);
                    double r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
                    double lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                    double sat = isDark ? 1.28 : 1.22;
                    r = lum + (r - lum) * sat; g = lum + (g - lum) * sat; b = lum + (b - lum) * sat;

                    if (isDark)
                    {
                        // 深色毛玻璃（macOS Dark Vibrancy）：保留环境暗色 + 44% 深炭灰半透层
                        r = r * 0.56 + 22 * 0.44;
                        g = g * 0.56 + 24 * 0.44;
                        b = b * 0.56 + 30 * 0.44;
                    }
                    else
                    {
                        // 浅色毛玻璃（macOS Light Vibrancy）：保留环境亮色 + 58% 奶白半透层
                        r = r * 0.42 + 255 * 0.58;
                        g = g * 0.42 + 255 * 0.58;
                        b = b * 0.42 + 255 * 0.58;
                    }

                    seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                    double n = ((int)(seed & 15) - 7.5) * (isDark ? 0.35 : 0.45);
                    r += n; g += n; b += n;

                    double nx, ny;
                    double dist = RoundedRectDistNorm(x + 0.5 - hwF, py, hwF, hhF, radius, out nx, out ny);
                    if (dist < 0)
                    {
                        double alpha = Clamp01(1.0 + dist);
                        buf[y * w + x] = alpha <= 0 ? 0 : Premul((int)(alpha * 255), Clamp((int)r, 0, 255), Clamp((int)g, 0, 255), Clamp((int)b, 0, 255));
                        continue;
                    }
                    if (dist < 1.3)
                    {
                        double dir = (-nx - ny) * 0.7071;
                        double rim = isDark
                            ? (1.0 - dist / 1.3) * (dir > 0 ? 0.22 : 0.10)
                            : (1.0 - dist / 1.3) * 0.65;
                        r = r * (1 - rim) + 255 * rim; g = g * (1 - rim) + 255 * rim; b = b * (1 - rim) + 255 * rim;
                    }
                    buf[y * w + x] = unchecked((int)(0xFF000000u | ((uint)Clamp((int)r, 0, 255) << 16) | ((uint)Clamp((int)g, 0, 255) << 8) | (uint)Clamp((int)b, 0, 255)));
                }
            }
            return bgLuma;
        }

        private static double RenderLiquid(int[] src, int w, int h, int radius)
        {
            var blur = (int[])src.Clone();
            var tmp = new int[w * h];
            BoxBlurH(blur, tmp, w, h, 3); BoxBlurV(tmp, blur, w, h, 3);

            double hw = w * 0.5, hh = h * 0.5;
            const double Band = 15.0;
            double lumaSum = 0; int lumaCnt = 0;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (RoundedRectDist(x + 0.5 - hw, y + 0.5 - hh, hw, hh, radius) >= Band)
                    {
                        int c = blur[y * w + x];
                        lumaSum += (0.2126 * ((c >> 16) & 255) + 0.7152 * ((c >> 8) & 255) + 0.0722 * (c & 255)) / 255.0;
                        lumaCnt++;
                    }
                }
            }
            double bgLuma = lumaCnt > 0 ? lumaSum / lumaCnt : 0.5;
            bool isDark = bgLuma < 0.48;
            double whiteTint = isDark ? 0.03 : 0.10;
            double sheenPeak = isDark ? 0.11 : 0.17;

            for (int y = 0; y < h; y++)
            {
                double py = y + 0.5 - hh;
                for (int x = 0; x < w; x++)
                {
                    double px = x + 0.5 - hw, nx, ny;
                    double dist = RoundedRectDistNorm(px, py, hw, hh, radius, out nx, out ny);
                    if (dist < -1.0) { src[y * w + x] = 0; continue; }

                    double r, g, b;
                    if (dist < Band && dist >= 0)
                    {
                        double t = 1.0 - dist / Band, s = t * t * (3.0 - 2.0 * t), disp = s * 10.5;
                        int cR = SampleBilinear(blur, w, h, x - nx * disp * 0.90, y - ny * disp * 0.90);
                        int cG = SampleBilinear(blur, w, h, x - nx * disp * 1.05, y - ny * disp * 1.05);
                        int cB = SampleBilinear(blur, w, h, x - nx * disp * 1.22, y - ny * disp * 1.22);
                        r = (cR >> 16) & 255; g = (cG >> 8) & 255; b = cB & 255;
                    }
                    else { int c = blur[y * w + x]; r = (c >> 16) & 255; g = (c >> 8) & 255; b = c & 255; }

                    double lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                    r = lum + (r - lum) * 1.25; g = lum + (g - lum) * 1.25; b = lum + (b - lum) * 1.25;

                    double topRatio = (double)y / h;
                    if (topRatio < 0.40)
                    {
                        double sheen = (1.0 - topRatio / 0.40); sheen = sheen * sheen * sheenPeak;
                        r = r * (1 - sheen) + 255 * sheen; g = g * (1 - sheen) + 255 * sheen; b = b * (1 - sheen) + 255 * sheen;
                    }
                    r = r * (1 - whiteTint) + 255 * whiteTint;
                    g = g * (1 - whiteTint) + 255 * whiteTint;
                    b = b * (1 - whiteTint) + 255 * whiteTint;

                    if (dist < 10 && dist >= 0 && ny > 0.3)
                    { double sh = (1.0 - dist / 10.0) * ny * (isDark ? 0.20 : 0.14); r *= (1 - sh); g *= (1 - sh); b *= (1 - sh); }

                    double dir = (-nx - ny) * 0.7071;
                    if (dist >= 2.0 && dist < 5.5)
                    {
                        double bv = 1.0 - Math.Abs(dist - 3.5) / 2.0;
                        if (bv > 0)
                        {
                            double bevel = bv * bv * (dir > 0 ? 0.14 : 0.08);
                            r = r * (1 - bevel) + 255 * bevel; g = g * (1 - bevel) + 255 * bevel; b = b * (1 - bevel) + 255 * bevel;
                        }
                    }
                    if (dist >= 0 && dist < 2.0)
                    {
                        double spec = dir > 0 ? (0.38 + 0.58 * dir) : (0.18 + 0.36 * (-dir));
                        double edge = (1.0 - dist / 2.0); edge = edge * edge * spec;
                        r = r * (1 - edge) + 255 * edge; g = g * (1 - edge) + 255 * edge; b = b * (1 - edge) + 255 * edge;
                    }

                    int aa = dist < 0 ? (int)(Clamp01(1.0 + dist) * 255) : 255;
                    src[y * w + x] = Premul(aa, Clamp((int)r, 0, 255), Clamp((int)g, 0, 255), Clamp((int)b, 0, 255));
                }
            }
            return bgLuma;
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

        private static int SampleBilinear(int[] img, int w, int h, double fx, double fy)
        {
            int x0 = Clamp((int)Math.Floor(fx), 0, w - 1), x1 = Clamp(x0 + 1, 0, w - 1);
            int y0 = Clamp((int)Math.Floor(fy), 0, h - 1), y1 = Clamp(y0 + 1, 0, h - 1);
            return Bilerp(img[y0 * w + x0], img[y0 * w + x1], img[y1 * w + x0], img[y1 * w + x1], fx - Math.Floor(fx), fy - Math.Floor(fy));
        }

        private static int Bilerp(int c00, int c10, int c01, int c11, double wx, double wy)
        {
            double w00 = (1 - wx) * (1 - wy), w10 = wx * (1 - wy), w01 = (1 - wx) * wy, w11 = wx * wy;
            int r = (int)(((c00 >> 16) & 255) * w00 + ((c10 >> 16) & 255) * w10 + ((c01 >> 16) & 255) * w01 + ((c11 >> 16) & 255) * w11);
            int g = (int)(((c00 >> 8) & 255) * w00 + ((c10 >> 8) & 255) * w10 + ((c01 >> 8) & 255) * w01 + ((c11 >> 8) & 255) * w11);
            int b = (int)((c00 & 255) * w00 + (c10 & 255) * w10 + (c01 & 255) * w01 + (c11 & 255) * w11);
            return unchecked((int)(0xFF000000u | ((uint)r << 16) | ((uint)g << 8) | (uint)b));
        }

        private static void BoxBlurH(int[] src, int[] dst, int w, int h, int r)
        {
            int d = r * 2 + 1;
            for (int y = 0; y < h; y++)
            {
                int row = y * w, sr = 0, sg = 0, sb = 0;
                for (int i = -r; i <= r; i++) { int c = src[row + Clamp(i, 0, w - 1)]; sr += (c >> 16) & 255; sg += (c >> 8) & 255; sb += c & 255; }
                for (int x = 0; x < w; x++)
                {
                    dst[row + x] = unchecked((int)(0xFF000000u | ((uint)(sr / d) << 16) | ((uint)(sg / d) << 8) | (uint)(sb / d)));
                    int cOut = src[row + Clamp(x - r, 0, w - 1)], cIn = src[row + Clamp(x + r + 1, 0, w - 1)];
                    sr += ((cIn >> 16) & 255) - ((cOut >> 16) & 255); sg += ((cIn >> 8) & 255) - ((cOut >> 8) & 255); sb += (cIn & 255) - (cOut & 255);
                }
            }
        }

        private static void BoxBlurV(int[] src, int[] dst, int w, int h, int r)
        {
            int d = r * 2 + 1;
            for (int x = 0; x < w; x++)
            {
                int sr = 0, sg = 0, sb = 0;
                for (int i = -r; i <= r; i++) { int c = src[Clamp(i, 0, h - 1) * w + x]; sr += (c >> 16) & 255; sg += (c >> 8) & 255; sb += c & 255; }
                for (int y = 0; y < h; y++)
                {
                    dst[y * w + x] = unchecked((int)(0xFF000000u | ((uint)(sr / d) << 16) | ((uint)(sg / d) << 8) | (uint)(sb / d)));
                    int cOut = src[Clamp(y - r, 0, h - 1) * w + x], cIn = src[Clamp(y + r + 1, 0, h - 1) * w + x];
                    sr += ((cIn >> 16) & 255) - ((cOut >> 16) & 255); sg += ((cIn >> 8) & 255) - ((cOut >> 8) & 255); sb += (cIn & 255) - (cOut & 255);
                }
            }
        }

        private static int Premul(int a, int r, int g, int b)
        {
            if (a == 255) return unchecked((int)(0xFF000000u | ((uint)r << 16) | ((uint)g << 8) | (uint)b));
            if (a == 0) return 0;
            return (a << 24) | ((r * a / 255) << 16) | ((g * a / 255) << 8) | (b * a / 255);
        }

        private static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
        private static double Clamp01(double v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }
    }

    internal sealed class GdiTextPainter : IDisposable
    {
        private readonly IntPtr _hdc, _dib, _oldBmp, _bits;
        private readonly int _w, _h;

        public GdiTextPainter(int w, int h)
        {
            _w = w; _h = h;
            IntPtr screenDc = Win32.GetDC(IntPtr.Zero);
            _hdc = Win32.CreateCompatibleDC(screenDc);
            Win32.ReleaseDC(IntPtr.Zero, screenDc);

            var bmi = new Win32.BITMAPINFOHEADER
            {
                biSize = Marshal.SizeOf(typeof(Win32.BITMAPINFOHEADER)),
                biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32, biCompression = 0
            };
            _dib = Win32.CreateDIBSection(_hdc, ref bmi, 0, out _bits, IntPtr.Zero, 0);
            _oldBmp = Win32.SelectObject(_hdc, _dib);
            Win32.SetBkMode(_hdc, Win32.TRANSPARENT);
            Win32.SetTextColor(_hdc, 0x00FFFFFF);
        }

        public IntPtr MakeFont(string face, int pxHeight, int weight)
        {
            return Win32.CreateFont(-pxHeight, 0, 0, 0, weight, 0, 0, 0, 1, 0, 0, Win32.ANTIALIASED_QUALITY, 0, face);
        }

        public unsafe void DrawText(Bitmap dstBmp, string text, IntPtr font, Rectangle rc, Color color, int fmt, int alphaScale = 255)
        {
            if (string.IsNullOrEmpty(text)) return;
            int x0 = Math.Max(0, rc.Left), y0 = Math.Max(0, rc.Top);
            int x1 = Math.Min(_w, rc.Right), y1 = Math.Min(_h, rc.Bottom);
            if (x1 <= x0 || y1 <= y0) return;

            int* mask = (int*)_bits;
            for (int y = y0; y < y1; y++)
            {
                int* row = mask + y * _w;
                for (int x = x0; x < x1; x++) row[x] = 0;
            }

            IntPtr oldF = Win32.SelectObject(_hdc, font);
            var wrc = new Win32.RECT { Left = rc.Left, Top = rc.Top, Right = rc.Right, Bottom = rc.Bottom };
            Win32.DrawText(_hdc, text, text.Length, ref wrc, fmt | Win32.DT_NOPREFIX);
            Win32.SelectObject(_hdc, oldF);

            var bd = dstBmp.LockBits(new Rectangle(x0, y0, x1 - x0, y1 - y0), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            int* dst = (int*)bd.Scan0;
            int stride = bd.Stride / 4;
            int effA = color.A * alphaScale / 255;
            int cr = color.R, cg = color.G, cb = color.B;

            for (int y = y0; y < y1; y++)
            {
                int* mRow = mask + y * _w;
                int* dRow = dst + (y - y0) * stride;
                for (int x = x0; x < x1; x++)
                {
                    int cov = mRow[x] & 255;
                    if (cov == 0) continue;
                    int a = cov * effA / 255;
                    if (a == 0) continue;
                    int bg = dRow[x - x0];
                    int ba = (bg >> 24) & 255;
                    if (ba == 0) continue;
                    int br = (bg >> 16) & 255, bgc = (bg >> 8) & 255, bb = bg & 255;
                    int inv = 255 - a;
                    int or = (br * inv + cr * a) / 255;
                    int og = (bgc * inv + cg * a) / 255;
                    int ob = (bb * inv + cb * a) / 255;
                    dRow[x - x0] = (ba << 24) | (or << 16) | (og << 8) | ob;
                }
            }
            dstBmp.UnlockBits(bd);
        }

        public void Dispose()
        {
            Win32.SelectObject(_hdc, _oldBmp);
            Win32.DeleteObject(_dib);
            Win32.DeleteDC(_hdc);
        }
    }

    internal sealed class CalendarHost : IDisposable
    {
        private const int PW = 340, PH = 380, PAD = 18, R = 26, WW = PW + PAD * 2, WH = PH + PAD * 2;
        private const int TID_MIDNIGHT = 1, TID_TRIM = 2, TID_WP_POLL = 3, TID_WP_RETRY = 4, TID_ANIM = 5, TID_CARET = 6;
        private const int CMD_SHOW = 101, CMD_TODAY = 102, CMD_LIQUID = 103, CMD_FROSTED = 104,
                          CMD_NEU_LIGHT = 110, CMD_NEU_DARK = 111, CMD_NEU_LIQUID = 113, CMD_DEL_EVENT = 112,
                          CMD_AUTO = 105, CMD_REFRESH = 106, CMD_RESET = 107, CMD_RESET_SIZE = 109, CMD_EXIT = 108;

        private static readonly string[] WeekLabels = { "一", "二", "三", "四", "五", "六", "日" };
        private static readonly string[] WeekZh = { "日", "一", "二", "三", "四", "五", "六" };

        private readonly Config _cfg;
        private readonly EventStore _events = new EventStore();
        private readonly WallpaperSampler _wp = new WallpaperSampler();
        private readonly GdiTextPainter _tp = new GdiTextPainter(NeuRenderer.WW, NeuRenderer.WH_MAX);
        private readonly Bitmap _frame = new Bitmap(NeuRenderer.WW, NeuRenderer.WH_MAX, PixelFormat.Format32bppPArgb);
        private readonly Win32.WndProc _wndProcKeepAlive;
        private IntPtr _hwnd, _trayIcon;
        private readonly IntPtr _curArrow, _curHand, _curSizeWE, _curSizeNS, _curSizeNWSE, _curSizeNESW;
        private readonly IntPtr _fTitle, _fSub, _fWeek, _fNum, _fNumBold, _fLunar, _fLunarMed, _fOw, _fTodayBtn;
        private readonly IntPtr _fNeuTab, _fNeuHero, _fNeuWeekday, _fNeuMonthYear, _fNeuColHead, _fNeuDay, _fNeuEvTime, _fNeuEvTitle, _fNeuEvNote;

        private DateTime _today = DateTime.Today;
        private DateTime _view = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        private DateTime? _selected = null;
        private int _hoverHit = -1;
        private bool _dragging = false;
        private int _resizeZone = 0; // 1=L, 2=R, 4=T, 8=B
        private int _resizeStartMouseX, _resizeStartMouseY;
        private int _resizeStartWinX, _resizeStartWinY, _resizeStartW, _resizeStartH;
        private float _resizeStartScale = 1.0f;
        private int _dragOffX, _dragOffY, _winX, _winY;
        private DateTime _lastGlassTick = DateTime.MinValue;
        private bool _visible = true;

        // 新拟态动画与日程状态
        private double _expandFrom, _expandTo, _expandT;
        private DateTime _expandStart = DateTime.MinValue;
        private float _selFromX = -1, _selFromY = -1, _selCurX = -1, _selCurY = -1;
        private double _selAnimT = 1.0;
        private DateTime _selStart = DateTime.MinValue;
        private DateTime _prevHeroDate = DateTime.Today;
        private int _heroDir = 1;
        private double _heroAnimT = 1.0;
        private DateTime _heroStart = DateTime.MinValue;
        private int _eventIdx = 0;
        private bool _animRunning = false;
        private bool _inlineEditing = false;
        private string _inlineText = "";
        private bool _caretOn = true;

        private int LogicalW { get { return _cfg.IsNeu ? NeuRenderer.WW : WW; } }
        private int LogicalH { get { return _cfg.IsNeu ? (NeuRenderer.CurrentCardHeight(_expandT) + NeuRenderer.PAD * 2) : WH; } }
        private int ActivePad { get { return _cfg.IsNeu ? NeuRenderer.PAD : PAD; } }
        private int ActiveCardW { get { return _cfg.IsNeu ? NeuRenderer.PW : PW; } }
        private int ActiveCardH { get { return _cfg.IsNeu ? NeuRenderer.CurrentCardHeight(_expandT) : PH; } }
        private int CurW { get { return Math.Max(180, (int)Math.Round(LogicalW * _cfg.Scale)); } }
        private int CurH { get { return Math.Max(180, (int)Math.Round(LogicalH * _cfg.Scale)); } }

        private Rectangle _rcTitle, _rcTodayBtn, _rcPrev, _rcNext, _rcToggle;
        private Rectangle _rcNeuWeek, _rcNeuMonth, _rcNeuMenu, _rcNeuEvent, _rcNeuAdd;
        private bool _showTodayBtn = false;
        private Rectangle[] _rcCells = new Rectangle[42];
        private DateTime[] _cellDates = new DateTime[42];

        public CalendarHost(Config cfg)
        {
            _cfg = cfg;
            _events.Load();
            _expandT = _expandFrom = _expandTo = _cfg.NeuMonth ? 1.0 : 0.0;
            _wndProcKeepAlive = WndProc;
            _curArrow = Win32.LoadCursor(IntPtr.Zero, 32512);
            _curHand = Win32.LoadCursor(IntPtr.Zero, 32649);
            _curSizeWE = Win32.LoadCursor(IntPtr.Zero, 32644);
            _curSizeNS = Win32.LoadCursor(IntPtr.Zero, 32645);
            _curSizeNWSE = Win32.LoadCursor(IntPtr.Zero, 32642);
            _curSizeNESW = Win32.LoadCursor(IntPtr.Zero, 32643);

            string uiFace = "Microsoft YaHei UI", numFace = "Segoe UI";
            _fTitle = _tp.MakeFont(uiFace, 20, 620);
            _fSub = _tp.MakeFont(uiFace, 12, 450);
            _fWeek = _tp.MakeFont(uiFace, 11, 600);
            _fNum = _tp.MakeFont(numFace, 16, 560);
            _fNumBold = _tp.MakeFont(numFace, 16, 620);
            _fLunar = _tp.MakeFont(uiFace, 10, 450);
            _fLunarMed = _tp.MakeFont(uiFace, 10, 550);
            _fOw = _tp.MakeFont(uiFace, 8, 620);
            _fTodayBtn = _tp.MakeFont(uiFace, 11, 600);

            _fNeuTab = _tp.MakeFont(numFace, 13, 550);
            _fNeuHero = _tp.MakeFont("Segoe UI Light", 60, 350);
            _fNeuWeekday = _tp.MakeFont(numFace, 16, 550);
            _fNeuMonthYear = _tp.MakeFont(numFace, 12, 400);
            _fNeuColHead = _tp.MakeFont(numFace, 11, 600);
            _fNeuDay = _tp.MakeFont(numFace, 14, 600);
            _fNeuEvTime = _tp.MakeFont(numFace, 11, 500);
            _fNeuEvTitle = _tp.MakeFont(uiFace, 12, 500);
            _fNeuEvNote = _tp.MakeFont(uiFace, 11, 400);

            ComputeLayoutRects();
            RestorePosition();
        }

        private void ComputeLayoutRects()
        {
            int cx = PAD + 18, cy = PAD + 16, cw = PW - 36;
            _rcTitle = new Rectangle(cx, cy + 2, 130, 30);
            _rcToggle = new Rectangle(cx + cw - 30, cy + 5, 30, 24);
            _rcNext = new Rectangle(_rcToggle.Left - 30, cy + 5, 24, 24);
            _rcPrev = new Rectangle(_rcNext.Left - 28, cy + 5, 24, 24);
            _rcTodayBtn = new Rectangle(_rcPrev.Left - 46, cy + 5, 40, 24);

            int gridTop = cy + 34 + 24 + 24;
            int gridH = PH - 16 - 14 - 34 - 24 - 24;
            double cellW = cw / 7.0, cellH = gridH / 6.0;
            for (int r = 0; r < 6; r++)
                for (int c = 0; c < 7; c++)
                {
                    int x = cx + (int)Math.Round(c * cellW) + 2;
                    int y = gridTop + (int)Math.Round(r * cellH) + 1;
                    int w = (int)Math.Round((c + 1) * cellW) - (int)Math.Round(c * cellW) - 4;
                    int h = (int)Math.Round((r + 1) * cellH) - (int)Math.Round(r * cellH) - 2;
                    _rcCells[r * 7 + c] = new Rectangle(x, y, w, h);
                }
        }

        private void RestorePosition()
        {
            var wa = new Win32.RECT();
            Win32.SystemParametersInfo(Win32.SPI_GETWORKAREA, 0, ref wa, 0);
            if (_cfg.X != int.MinValue && _cfg.Y != int.MinValue)
            {
                int sw = Win32.GetSystemMetrics(Win32.SM_CXSCREEN), sh = Win32.GetSystemMetrics(Win32.SM_CYSCREEN);
                if (_cfg.X + PAD >= -40 && _cfg.Y + PAD >= -40 && _cfg.X + PAD + PW <= sw + 40 && _cfg.Y + PAD + PH <= sh + 40)
                { _winX = _cfg.X; _winY = _cfg.Y; return; }
            }
            _winX = wa.Right - PW - PAD - 24;
            _winY = wa.Top + 24 - PAD;
        }

        public void Create(bool show)
        {
            IntPtr hInst = Win32.GetModuleHandle(null);
            var wc = new Win32.WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf(typeof(Win32.WNDCLASSEX)),
                lpfnWndProc = _wndProcKeepAlive,
                hInstance = hInst,
                hCursor = _curArrow,
                lpszClassName = "GlassCalendarWin32"
            };
            Win32.RegisterClassEx(ref wc);

            int ex = Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW;
            _hwnd = Win32.CreateWindowEx(ex, wc.lpszClassName, "日历", Win32.WS_POPUP,
                _winX, _winY, CurW, CurH, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);

            CreateTrayIcon();
            ReloadWallpaper();
            RenderAndPresent();
            if (show)
            {
                Win32.SetWindowPos(_hwnd, IntPtr.Zero, _winX, _winY, CurW, CurH, Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW);
                _visible = true;
                Win32.SetTimer(_hwnd, (IntPtr)TID_WP_POLL, 2000, IntPtr.Zero);
            }
            ScheduleMidnight();
            TrimMemorySoon();
        }

        public void RunLoop()
        {
            Win32.MSG msg;
            while (Win32.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                Win32.TranslateMessage(ref msg);
                Win32.DispatchMessage(ref msg);
            }
        }

        public void SnapAndExit(string dir)
        {
            ReloadWallpaper();
            var snapEvents = new EventStore();
            snapEvents.Load();
            DateTime sd = _selected ?? _today;
            bool addedTemp = false;
            if (snapEvents.Count(sd) == 0) { snapEvents.Add(sd, "18:00", "Christmas dinner", "Home"); addedTemp = true; }

            var savedEvents = _events.Get(sd);
            // 1. 液态玻璃
            _cfg.Style = "liquid";
            RenderAndPresent();
            SaveCrop(Path.Combine(dir, "snap_liquid.png"), LogicalW, LogicalH);

            // 2. 新拟态 · 奶白灰（周视图 & 月视图）
            _cfg.Style = "neu-light";
            _expandT = _expandFrom = _expandTo = 0.0; _selAnimT = 1.0; _heroAnimT = 1.0; _selFromX = -1;
            RenderNeuFrame(snapEvents);
            SaveCrop(Path.Combine(dir, "snap_neu_light_week.png"), LogicalW, LogicalH);

            _expandT = _expandFrom = _expandTo = 1.0; _selFromX = -1;
            RenderNeuFrame(snapEvents);
            SaveCrop(Path.Combine(dir, "snap_neu_light_month.png"), LogicalW, LogicalH);

            // 3. 新拟态 · 炭灰（月视图）
            _cfg.Style = "neu-dark";
            _selFromX = -1;
            RenderNeuFrame(snapEvents);
            SaveCrop(Path.Combine(dir, "snap_neu_dark_month.png"), LogicalW, LogicalH);

            // 4. 新款 · 液态玻璃（月视图 + 横线内联输入预览）
            _cfg.Style = "neu-liquid";
            _selFromX = -1;
            RenderNeuFrame(snapEvents);
            SaveCrop(Path.Combine(dir, "snap_neu_liquid_month.png"), LogicalW, LogicalH);

            _cfg.Style = "neu-light";
            _inlineEditing = true; _inlineText = "19:30 项目评审 会议室"; _caretOn = true;
            RenderNeuFrame(snapEvents);
            SaveCrop(Path.Combine(dir, "snap_neu_inline.png"), LogicalW, LogicalH);
            _inlineEditing = false; _inlineText = "";

            if (addedTemp) snapEvents.RemoveAt(sd, 0);

            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            var proc = Process.GetCurrentProcess();
            Win32.SetProcessWorkingSetSize(proc.Handle, (IntPtr)(-1), (IntPtr)(-1));
            proc.Refresh();
            string json = "{\"ws_mb\":" + (proc.WorkingSet64 / 1048576.0).ToString("F1", CultureInfo.InvariantCulture)
                + ",\"priv_mb\":" + (proc.PrivateMemorySize64 / 1048576.0).ToString("F1", CultureInfo.InvariantCulture) + "}";
            File.WriteAllText(Path.Combine(dir, "native_metrics.json"), json);
            Win32.DestroyWindow(_hwnd);
        }

        private void SaveCrop(string path, int w, int h)
        {
            using (var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(b))
            {
                g.DrawImage(_frame, new Rectangle(0, 0, w, h), new Rectangle(0, 0, w, h), GraphicsUnit.Pixel);
                b.Save(path, ImageFormat.Png);
            }
        }

        private void ReloadWallpaper()
        {
            _wp.Reload(Win32.GetSystemMetrics(Win32.SM_CXSCREEN), Win32.GetSystemMetrics(Win32.SM_CYSCREEN));
        }

        private void RenderNeuFrame(EventStore store)
        {
            bool isLiq = _cfg.Style == "neu-liquid";
            NeuPalette pal = _cfg.Style == "neu-dark" ? NeuPalette.Dark : NeuPalette.Light;
            DateTime sel = _selected ?? _today;
            NeuRenderer.RenderContent(
                _frame, _tp, pal, _wp, isLiq, _winX, _winY,
                sel, _view, _prevHeroDate,
                _expandT, _selAnimT, _selFromX, _selFromY,
                _heroAnimT, _heroDir, _hoverHit, _eventIdx, store,
                _inlineEditing, _inlineText, _caretOn,
                _fNeuTab, _fNeuHero, _fNeuWeekday, _fNeuMonthYear,
                _fNeuColHead, _fNeuDay, _fNeuEvTime, _fNeuEvTitle,
                out _rcNeuWeek, out _rcNeuMonth, out _rcNeuMenu, out _rcNeuEvent, out _rcNeuAdd,
                out _rcCells, out _cellDates, out _selCurX, out _selCurY);
        }

        private void RenderAndPresent()
        {
            _lastGlassTick = DateTime.UtcNow;
            if (_cfg.IsNeu)
            {
                RenderNeuFrame(_events);
                PresentLayered();
                return;
            }
            ComputeLayoutRects();
            double avgLuma;
            _wp.RenderCard(_frame, PAD, PW, PH, _winX + PAD, _winY + PAD, R, _cfg.Style == "frosted", out avgLuma);
            bool dk = avgLuma < 0.52;

            Color cPrimary = dk ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 7, 7, 9);
            Color cWeekend = dk ? Color.FromArgb(200, 255, 255, 255) : Color.FromArgb(182, 7, 7, 9);
            Color cSub = dk ? Color.FromArgb(185, 255, 255, 255) : Color.FromArgb(148, 12, 12, 15);
            Color cSubHi = dk ? Color.FromArgb(238, 255, 255, 255) : Color.FromArgb(228, 7, 7, 9);
            Color cWeek = dk ? Color.FromArgb(196, 255, 255, 255) : Color.FromArgb(162, 10, 10, 14);
            Color cWeekEnd = dk ? Color.FromArgb(132, 255, 255, 255) : Color.FromArgb(108, 10, 10, 14);
            Color cAccent = dk ? Color.FromArgb(255, 255, 69, 58) : Color.FromArgb(255, 255, 59, 48);
            Color cOff = dk ? Color.FromArgb(225, 110, 235, 155) : Color.FromArgb(215, 28, 130, 56);
            Color cWork = dk ? Color.FromArgb(225, 255, 160, 130) : Color.FromArgb(215, 196, 54, 34);
            Color cBtnBg = dk ? Color.FromArgb(46, 255, 255, 255) : Color.FromArgb(22, 0, 0, 0);
            Color cBtnHov = dk ? Color.FromArgb(72, 255, 255, 255) : Color.FromArgb(38, 0, 0, 0);
            Color cSelBg = dk ? Color.FromArgb(48, 255, 255, 255) : Color.FromArgb(22, 0, 0, 0);
            Color cHoverBg = dk ? Color.FromArgb(30, 255, 255, 255) : Color.FromArgb(12, 0, 0, 0);

            _showTodayBtn = !(_view.Year == _today.Year && _view.Month == _today.Month && !_selected.HasValue);

            using (var g = Graphics.FromImage(_frame))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                if (_showTodayBtn) FillRoundRect(g, _rcTodayBtn, 12, _hoverHit == 1 ? cBtnHov : cBtnBg);
                FillRoundRect(g, _rcPrev, 12, _hoverHit == 2 ? cBtnHov : cBtnBg);
                FillRoundRect(g, _rcNext, 12, _hoverHit == 3 ? cBtnHov : cBtnBg);
                FillRoundRect(g, _rcToggle, 12, _hoverHit == 4 ? cBtnHov : cBtnBg);

                using (var pen = new Pen(cPrimary, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    float px = _rcPrev.X + _rcPrev.Width * 0.5f, py = _rcPrev.Y + _rcPrev.Height * 0.5f;
                    g.DrawLines(pen, new[] { new PointF(px + 2.2f, py - 4.2f), new PointF(px - 2.3f, py), new PointF(px + 2.2f, py + 4.2f) });
                    float nx = _rcNext.X + _rcNext.Width * 0.5f, ny = _rcNext.Y + _rcNext.Height * 0.5f;
                    g.DrawLines(pen, new[] { new PointF(nx - 2.2f, ny - 4.2f), new PointF(nx + 2.3f, ny), new PointF(nx - 2.2f, ny + 4.2f) });
                }

                float tx = _rcToggle.X + _rcToggle.Width * 0.5f, ty = _rcToggle.Y + _rcToggle.Height * 0.5f;
                using (var pen = new Pen(cPrimary, 1.4f))
                using (var br = new SolidBrush(Color.FromArgb(40, cPrimary)))
                {
                    if (_cfg.Style == "liquid")
                    {
                        using (var path = new GraphicsPath())
                        {
                            path.AddBezier(tx, ty - 6.0f, tx + 3.2f, ty - 2.0f, tx + 4.5f, ty + 0.5f, tx + 4.5f, ty + 2.2f);
                            path.AddArc(tx - 4.5f, ty - 2.3f, 9.0f, 9.0f, 0, 180);
                            path.AddBezier(tx - 4.5f, ty + 2.2f, tx - 4.5f, ty + 0.5f, tx - 3.2f, ty - 2.0f, tx, ty - 6.0f);
                            g.FillPath(br, path); g.DrawPath(pen, path);
                        }
                    }
                    else
                    {
                        var pill = new RectangleF(tx - 6.5f, ty - 4.0f, 13.0f, 8.0f);
                        FillRoundRectF(g, pill, 4.0f, Color.FromArgb(30, cPrimary));
                        DrawRoundRectF(g, pill, 4.0f, pen);
                        g.DrawEllipse(pen, tx + 0.6f, ty - 2.1f, 4.2f, 4.2f);
                    }
                }

                int offset = ((int)_view.DayOfWeek + 6) % 7;
                DateTime start = _view.AddDays(-offset);
                for (int i = 0; i < 42; i++)
                {
                    DateTime d = start.AddDays(i);
                    _cellDates[i] = d;
                    Rectangle rc = _rcCells[i];
                    bool inMonth = d.Month == _view.Month;
                    bool isToday = d == _today;
                    bool isSel = _selected.HasValue && d == _selected.Value && !isToday;

                    if (isToday)
                    {
                        FillRoundRect(g, new Rectangle(rc.X + 1, rc.Y + 2, rc.Width - 2, rc.Height - 2), 11, Color.FromArgb(65, cAccent));
                        FillRoundRect(g, rc, 11, cAccent);
                    }
                    else if (isSel) FillRoundRect(g, rc, 11, cSelBg);
                    else if (_hoverHit == 10 + i) FillRoundRect(g, rc, 11, cHoverBg);

                    if (inMonth && !isToday)
                    {
                        var info = CalendarLogic.GetDayInfo(d);
                        if (string.IsNullOrEmpty(info.OffWork) && info.MajorFest)
                        {
                            using (var br = new SolidBrush(Color.FromArgb(205, cAccent)))
                                g.FillEllipse(br, rc.Right - 8.5f, rc.Top + 4.0f, 3.8f, 3.8f);
                        }
                    }
                }
            }

            _tp.DrawText(_frame, _view.Year + "年" + _view.Month + "月", _fTitle, _rcTitle, cPrimary, Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE);
            if (_showTodayBtn)
                _tp.DrawText(_frame, "今天", _fTodayBtn, _rcTodayBtn, cPrimary, Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE);

            DateTime cur = _selected ?? _today;
            var ci = CalendarLogic.GetDayInfo(cur);
            int diff = (cur - _today).Days;
            string prefix = diff == 0 ? "" : (diff > 0 ? diff + "天后 · " : (-diff) + "天前 · ");
            var extra = new List<string>();
            if (!string.IsNullOrEmpty(ci.Fest)) extra.Add(ci.Fest);
            if (!string.IsNullOrEmpty(ci.Term)) extra.Add(ci.Term);
            if (ci.OffWork == "off") extra.Add("放假");
            else if (ci.OffWork == "work") extra.Add("调休上班");
            string tail = extra.Count > 0 ? " · " + string.Join(" ", extra) : "";
            string subStr = string.Format("{0}{1}月{2}日 星期{3} · {4}{5} ({6}年){7}",
                prefix, cur.Month, cur.Day, WeekZh[(int)cur.DayOfWeek], ci.LunarMonth, ci.LunarDay, ci.GzZodiac, tail);
            _tp.DrawText(_frame, subStr, _fSub, new Rectangle(PAD + 18, PAD + 50, PW - 36, 24), cSub, Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE | Win32.DT_END_ELLIPSIS);

            double cellW = (PW - 36) / 7.0;
            for (int c = 0; c < 7; c++)
            {
                var wrc = new Rectangle(PAD + 18 + (int)Math.Round(c * cellW), PAD + 74, (int)Math.Round(cellW), 24);
                _tp.DrawText(_frame, WeekLabels[c], _fWeek, wrc, c >= 5 ? cWeekEnd : cWeek, Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE);
            }

            for (int i = 0; i < 42; i++)
            {
                DateTime d = _cellDates[i];
                Rectangle rc = _rcCells[i];
                bool inMonth = d.Month == _view.Month;
                bool isToday = d == _today;
                bool isWe = d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday;
                var info = CalendarLogic.GetDayInfo(d);
                int aScale = inMonth ? 255 : 82;

                var numRc = new Rectangle(rc.X, rc.Y + 5, rc.Width, 19);
                Color numCol = isToday ? Color.White : (isWe && inMonth ? cWeekend : cPrimary);
                _tp.DrawText(_frame, d.Day.ToString(), isToday ? _fNumBold : _fNum, numRc, numCol, Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE, aScale);

                var subRc = new Rectangle(rc.X - 1, rc.Y + 23, rc.Width + 2, 13);
                Color subCol = isToday ? Color.FromArgb(242, 255, 255, 255) : (info.HighlightLabel && inMonth ? cSubHi : cSub);
                _tp.DrawText(_frame, info.Label, (info.HighlightLabel && inMonth) ? _fLunarMed : _fLunar, subRc, subCol, Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE, aScale);

                if (inMonth && !string.IsNullOrEmpty(info.OffWork))
                {
                    var owRc = new Rectangle(rc.Right - 14, rc.Top + 2, 12, 11);
                    Color owCol = isToday ? Color.FromArgb(235, 255, 255, 255) : (info.OffWork == "off" ? cOff : cWork);
                    _tp.DrawText(_frame, info.OffWork == "off" ? "休" : "班", _fOw, owRc, owCol, Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE);
                }
            }

            PresentLayered();
        }

        private void PresentLayered()
        {
            if (_hwnd == IntPtr.Zero) return;
            int lw = LogicalW, lh = LogicalH;
            int cw = CurW, ch = CurH;
            Bitmap presentBmp = _frame;
            Bitmap scaledBmp = null;
            if (cw != _frame.Width || ch != _frame.Height || lw != _frame.Width || lh != _frame.Height)
            {
                scaledBmp = new Bitmap(cw, ch, PixelFormat.Format32bppPArgb);
                using (var sg = Graphics.FromImage(scaledBmp))
                {
                    sg.InterpolationMode = (cw == lw && ch == lh) ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                    sg.SmoothingMode = SmoothingMode.HighQuality;
                    sg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    sg.DrawImage(_frame, new Rectangle(0, 0, cw, ch), new Rectangle(0, 0, lw, lh), GraphicsUnit.Pixel);
                }
                presentBmp = scaledBmp;
            }
            IntPtr screenDc = Win32.GetDC(IntPtr.Zero);
            IntPtr memDc = Win32.CreateCompatibleDC(screenDc);
            IntPtr hBmp = presentBmp.GetHbitmap(Color.FromArgb(0));
            IntPtr old = Win32.SelectObject(memDc, hBmp);
            var dstPt = new Win32.POINT { X = _winX, Y = _winY };
            var sz = new Win32.SIZE { cx = cw, cy = ch };
            var srcPt = new Win32.POINT { X = 0, Y = 0 };
            var blend = new Win32.BLENDFUNCTION { BlendOp = Win32.AC_SRC_OVER, SourceConstantAlpha = 255, AlphaFormat = Win32.AC_SRC_ALPHA };
            Win32.UpdateLayeredWindow(_hwnd, screenDc, ref dstPt, ref sz, memDc, ref srcPt, 0, ref blend, Win32.ULW_ALPHA);
            Win32.SelectObject(memDc, old);
            Win32.DeleteObject(hBmp);
            Win32.DeleteDC(memDc);
            Win32.ReleaseDC(IntPtr.Zero, screenDc);
            if (scaledBmp != null) scaledBmp.Dispose();
        }

        private static void FillRoundRect(Graphics g, Rectangle rc, int r, Color col)
        {
            using (var br = new SolidBrush(col))
            using (var p = MakeRoundPath(rc.X, rc.Y, rc.Width, rc.Height, r))
                g.FillPath(br, p);
        }
        private static void FillRoundRectF(Graphics g, RectangleF rc, float r, Color col)
        {
            using (var br = new SolidBrush(col))
            using (var p = MakeRoundPath(rc.X, rc.Y, rc.Width, rc.Height, r))
                g.FillPath(br, p);
        }
        private static void DrawRoundRectF(Graphics g, RectangleF rc, float r, Pen pen)
        {
            using (var p = MakeRoundPath(rc.X, rc.Y, rc.Width, rc.Height, r))
                g.DrawPath(pen, p);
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

        private int HitTestResizeZone(int lx, int ly)
        {
            int g = 10;
            int left = ActivePad, right = ActivePad + ActiveCardW, top = ActivePad, bottom = ActivePad + ActiveCardH;
            if (lx < left - 6 || lx > right + 6 || ly < top - 6 || ly > bottom + 6) return 0;
            int zone = 0;
            if (lx <= left + g) zone |= 1;
            else if (lx >= right - g) zone |= 2;
            if (ly <= top + g) zone |= 4;
            else if (ly >= bottom - g) zone |= 8;
            return zone;
        }

        private IntPtr CursorForResizeZone(int zone)
        {
            if (zone == 5 || zone == 10) return _curSizeNWSE;
            if (zone == 6 || zone == 9) return _curSizeNESW;
            if ((zone & 3) != 0) return _curSizeWE;
            if ((zone & 12) != 0) return _curSizeNS;
            return _curArrow;
        }

        private int HitTest(int x, int y)
        {
            int lx = (int)Math.Round(x / _cfg.Scale);
            int ly = (int)Math.Round(y / _cfg.Scale);
            if (_cfg.IsNeu)
            {
                if (_rcNeuWeek.Contains(lx, ly)) return 1;
                if (_rcNeuMonth.Contains(lx, ly)) return 2;
                if (_rcNeuMenu.Contains(lx, ly)) return 3;
                if (_rcNeuEvent.Contains(lx, ly)) return 4;
                if (_rcNeuAdd.Contains(lx, ly)) return 5;
                int activeRow = 0;
                DateTime sel = _selected ?? _today;
                for (int i = 0; i < 42; i++) if (_cellDates[i] == sel) { activeRow = i / 7; break; }
                for (int i = 0; i < 42; i++)
                {
                    if (!_cfg.NeuMonth && (i / 7) != activeRow) continue;
                    if (_rcCells[i].Contains(lx, ly)) return 10 + i;
                }
                return -1;
            }
            if (_rcTitle.Contains(lx, ly)) return 0;
            if (_showTodayBtn && _rcTodayBtn.Contains(lx, ly)) return 1;
            if (_rcPrev.Contains(lx, ly)) return 2;
            if (_rcNext.Contains(lx, ly)) return 3;
            if (_rcToggle.Contains(lx, ly)) return 4;
            for (int i = 0; i < 42; i++) if (_rcCells[i].Contains(lx, ly)) return 10 + i;
            return -1;
        }

        private IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case Win32.WM_LBUTTONDOWN:
                    {
                        int x = (short)((int)lParam & 0xFFFF), y = (short)(((int)lParam >> 16) & 0xFFFF);
                        int lx = (int)Math.Round(x / _cfg.Scale), ly = (int)Math.Round(y / _cfg.Scale);
                        int rz = HitTestResizeZone(lx, ly);
                        int hit = HitTest(x, y);
                        if (rz != 0 && hit < 0)
                        {
                            Win32.POINT pt; Win32.GetCursorPos(out pt);
                            _resizeZone = rz;
                            _resizeStartMouseX = pt.X; _resizeStartMouseY = pt.Y;
                            _resizeStartWinX = _winX; _resizeStartWinY = _winY;
                            _resizeStartW = CurW; _resizeStartH = CurH;
                            _resizeStartScale = _cfg.Scale;
                            Win32.SetCapture(hwnd);
                            return IntPtr.Zero;
                        }
                        if (_cfg.IsNeu)
                        {
                            if (_inlineEditing)
                            {
                                if (hit == 5) { CommitInlineEdit(); return IntPtr.Zero; }
                                if (hit == 4) { Win32.SetForegroundWindow(_hwnd); return IntPtr.Zero; }
                                if (!string.IsNullOrWhiteSpace(_inlineText)) CommitInlineEdit();
                                else CancelInlineEdit();
                            }
                            if (hit == 1) SetNeuMonth(false);
                            else if (hit == 2) SetNeuMonth(true);
                            else if (hit == 3) { Win32.POINT pt; Win32.GetCursorPos(out pt); ShowMenu(pt.X, pt.Y, false); }
                            else if (hit == 4)
                            {
                                DateTime sel = _selected ?? _today;
                                int cnt = _events.Count(sel);
                                if (cnt > 1) { _eventIdx = (_eventIdx + 1) % cnt; RenderAndPresent(); TrimMemorySoon(); }
                                else if (cnt == 0) StartInlineEdit();
                            }
                            else if (hit == 5) StartInlineEdit();
                            else if (hit >= 10) SelectDateAnimated(_cellDates[hit - 10]);
                            else if (lx >= ActivePad && lx < ActivePad + ActiveCardW && ly >= ActivePad && ly < ActivePad + ActiveCardH)
                            {
                                Win32.POINT pt; Win32.GetCursorPos(out pt);
                                _dragging = true; _dragOffX = pt.X - _winX; _dragOffY = pt.Y - _winY;
                                Win32.SetCapture(hwnd);
                            }
                            return IntPtr.Zero;
                        }
                        if (hit == 0 || hit == 1) GoToday();
                        else if (hit == 2) ShiftMonth(-1);
                        else if (hit == 3) ShiftMonth(1);
                        else if (hit == 4) { Win32.POINT pt; Win32.GetCursorPos(out pt); ShowMenu(pt.X, pt.Y, false); }
                        else if (hit >= 10)
                        {
                            DateTime d = _cellDates[hit - 10];
                            _selected = d == _today ? (DateTime?)null : d;
                            if (d.Month != _view.Month) _view = new DateTime(d.Year, d.Month, 1);
                            RenderAndPresent();
                            TrimMemorySoon();
                        }
                        else if (lx >= PAD && lx < PAD + PW && ly >= PAD && ly < PAD + PH)
                        {
                            Win32.POINT pt; Win32.GetCursorPos(out pt);
                            _dragging = true;
                            _dragOffX = pt.X - _winX;
                            _dragOffY = pt.Y - _winY;
                            Win32.SetCapture(hwnd);
                        }
                        return IntPtr.Zero;
                    }
                case Win32.WM_MOUSEMOVE:
                    {
                        if (_resizeZone != 0)
                        {
                            Win32.POINT pt; Win32.GetCursorPos(out pt);
                            int dx = pt.X - _resizeStartMouseX, dy = pt.Y - _resizeStartMouseY;
                            float sx = _resizeStartScale, sy = _resizeStartScale;
                            bool hasX = (_resizeZone & 3) != 0, hasY = (_resizeZone & 12) != 0;
                            if ((_resizeZone & 2) != 0) sx = (_resizeStartW + dx) / (float)LogicalW;
                            else if ((_resizeZone & 1) != 0) sx = (_resizeStartW - dx) / (float)LogicalW;
                            if ((_resizeZone & 8) != 0) sy = (_resizeStartH + dy) / (float)LogicalH;
                            else if ((_resizeZone & 4) != 0) sy = (_resizeStartH - dy) / (float)LogicalH;
                            float ns = (hasX && hasY)
                                ? (Math.Abs(sx - _resizeStartScale) >= Math.Abs(sy - _resizeStartScale) ? sx : sy)
                                : (hasX ? sx : sy);
                            ns = Math.Max(0.60f, Math.Min(1.85f, ns));
                            _cfg.Scale = ns;
                            if ((_resizeZone & 1) != 0) _winX = _resizeStartWinX + (_resizeStartW - CurW);
                            if ((_resizeZone & 4) != 0) _winY = _resizeStartWinY + (_resizeStartH - CurH);
                            if ((DateTime.UtcNow - _lastGlassTick).TotalMilliseconds >= 24)
                                RenderAndPresent();
                            return IntPtr.Zero;
                        }
                        if (_dragging)
                        {
                            Win32.POINT pt; Win32.GetCursorPos(out pt);
                            _winX = pt.X - _dragOffX;
                            _winY = pt.Y - _dragOffY;
                            if ((DateTime.UtcNow - _lastGlassTick).TotalMilliseconds >= 24)
                                RenderAndPresent();
                            else
                                Win32.SetWindowPos(_hwnd, IntPtr.Zero, _winX, _winY, CurW, CurH, Win32.SWP_NOSIZE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
                            return IntPtr.Zero;
                        }
                        int x = (short)((int)lParam & 0xFFFF), y = (short)(((int)lParam >> 16) & 0xFFFF);
                        int lx = (int)Math.Round(x / _cfg.Scale), ly = (int)Math.Round(y / _cfg.Scale);
                        int hit = HitTest(x, y);
                        int rz = (hit < 0) ? HitTestResizeZone(lx, ly) : 0;
                        Win32.SetCursor(rz != 0 ? CursorForResizeZone(rz) : (hit >= 0 ? _curHand : _curArrow));
                        if (hit != _hoverHit)
                        {
                            _hoverHit = hit;
                            var tme = new Win32.TRACKMOUSEEVENT { cbSize = Marshal.SizeOf(typeof(Win32.TRACKMOUSEEVENT)), dwFlags = Win32.TME_LEAVE, hwndTrack = hwnd };
                            Win32.TrackMouseEvent(ref tme);
                            RenderAndPresent();
                        }
                        return IntPtr.Zero;
                    }
                case Win32.WM_MOUSELEAVE:
                    if (_hoverHit != -1) { _hoverHit = -1; RenderAndPresent(); }
                    return IntPtr.Zero;
                case Win32.WM_LBUTTONUP:
                    if (_resizeZone != 0)
                    {
                        _resizeZone = 0;
                        Win32.ReleaseCapture();
                        _cfg.X = _winX; _cfg.Y = _winY; _cfg.Save();
                        RenderAndPresent();
                        TrimMemorySoon();
                    }
                    else if (_dragging)
                    {
                        _dragging = false;
                        Win32.ReleaseCapture();
                        _cfg.X = _winX; _cfg.Y = _winY; _cfg.Save();
                        RenderAndPresent();
                        TrimMemorySoon();
                    }
                    return IntPtr.Zero;
                case Win32.WM_RBUTTONUP:
                    {
                        int x = (short)((int)lParam & 0xFFFF), y = (short)(((int)lParam >> 16) & 0xFFFF);
                        bool onEventBar = _cfg.IsNeu && HitTest(x, y) == 4 && _events.Count(_selected ?? _today) > 0;
                        Win32.POINT pt; Win32.GetCursorPos(out pt);
                        ShowMenu(pt.X, pt.Y, onEventBar);
                        return IntPtr.Zero;
                    }
                case Win32.WM_MOUSEWHEEL:
                    {
                        short delta = (short)(((long)wParam >> 16) & 0xFFFF);
                        int keys = (int)((long)wParam & 0xFFFF);
                        if ((keys & 0x0008) != 0) // Ctrl + Wheel => smooth resize
                        {
                            _cfg.Scale = Math.Max(0.60f, Math.Min(1.85f, _cfg.Scale + (delta > 0 ? 0.06f : -0.06f)));
                            _cfg.Save();
                            RenderAndPresent();
                            TrimMemorySoon();
                        }
                        else if (_cfg.IsNeu && !_cfg.NeuMonth)
                        {
                            SelectDateAnimated((_selected ?? _today).AddDays(delta < 0 ? 7 : -7));
                        }
                        else
                        {
                            ShiftMonth(delta < 0 ? 1 : -1);
                        }
                        return IntPtr.Zero;
                    }
                case Win32.WM_KEYDOWN:
                    if (_inlineEditing)
                    {
                        int vk = (int)wParam;
                        if (vk == 0x1B) { CancelInlineEdit(); return IntPtr.Zero; } // Esc
                        if (vk == 0x0D) { CommitInlineEdit(); return IntPtr.Zero; } // Enter
                        if (vk == 0x56 && (Win32.GetKeyState(0x11) & 0x8000) != 0) // Ctrl+V
                        {
                            string clip = ReadClipboardText();
                            if (!string.IsNullOrEmpty(clip))
                            {
                                _inlineText = (_inlineText + clip).Substring(0, Math.Min(80, _inlineText.Length + clip.Length));
                                _caretOn = true; RenderAndPresent();
                            }
                            return IntPtr.Zero;
                        }
                    }
                    return IntPtr.Zero;
                case Win32.WM_CHAR:
                    if (_inlineEditing)
                    {
                        char ch = (char)((int)wParam & 0xFFFF);
                        if (ch == '\r' || ch == '\n') { CommitInlineEdit(); return IntPtr.Zero; }
                        if (ch == 27) { CancelInlineEdit(); return IntPtr.Zero; }
                        if (ch == '\b')
                        {
                            if (_inlineText.Length > 0) { _inlineText = _inlineText.Substring(0, _inlineText.Length - 1); _caretOn = true; RenderAndPresent(); }
                            return IntPtr.Zero;
                        }
                        if (ch >= 32 && _inlineText.Length < 80)
                        {
                            _inlineText += ch;
                            _caretOn = true;
                            RenderAndPresent();
                        }
                        return IntPtr.Zero;
                    }
                    return IntPtr.Zero;
                case Win32.WM_KILLFOCUS:
                    if (_inlineEditing)
                    {
                        if (!string.IsNullOrWhiteSpace(_inlineText)) CommitInlineEdit();
                        else CancelInlineEdit();
                    }
                    return IntPtr.Zero;
                case Win32.WM_TIMER:
                    {
                        int id = (int)wParam;
                        if (id == TID_ANIM) StepAnimations();
                        else if (id == TID_CARET)
                        {
                            if (_inlineEditing) { _caretOn = !_caretOn; RenderAndPresent(); }
                            else Win32.KillTimer(_hwnd, (IntPtr)TID_CARET);
                        }
                        else if (id == TID_MIDNIGHT) CheckToday();
                        else if (id == TID_TRIM)
                        {
                            Win32.KillTimer(_hwnd, (IntPtr)TID_TRIM);
                            GC.Collect(2, GCCollectionMode.Optimized, false);
                            Win32.SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
                        }
                        else if (id == TID_WP_POLL)
                        {
                            if (_visible && !_dragging && _cfg.NeedsWallpaper && _wp.HasChanged())
                            { ReloadWallpaper(); RenderAndPresent(); TrimMemorySoon(); }
                        }
                        else if (id == TID_WP_RETRY)
                        {
                            Win32.KillTimer(_hwnd, (IntPtr)TID_WP_RETRY);
                            if (_visible && _cfg.NeedsWallpaper && _wp.HasChanged())
                            { ReloadWallpaper(); RenderAndPresent(); TrimMemorySoon(); }
                        }
                        return IntPtr.Zero;
                    }
                case Win32.WM_DISPLAYCHANGE:
                    ReloadWallpaper(); RenderAndPresent(); TrimMemorySoon();
                    return IntPtr.Zero;
                case Win32.WM_SETTINGCHANGE:
                    {
                        int wp = (int)wParam;
                        if (wp == Win32.SPI_SETDESKWALLPAPER || wp == 0)
                        {
                            if (_wp.HasChanged()) { ReloadWallpaper(); RenderAndPresent(); TrimMemorySoon(); }
                            Win32.SetTimer(_hwnd, (IntPtr)TID_WP_RETRY, 600, IntPtr.Zero);
                        }
                        return IntPtr.Zero;
                    }
                case Win32.WM_POWERBROADCAST:
                    if ((int)wParam == Win32.PBT_APMRESUMEAUTOMATIC) { CheckToday(); ReloadWallpaper(); RenderAndPresent(); TrimMemorySoon(); }
                    return IntPtr.Zero;
                case Win32.WM_TRAY:
                    {
                        int m = (int)lParam & 0xFFFF;
                        if (m == Win32.WM_LBUTTONUP) ToggleVisible();
                        else if (m == Win32.WM_RBUTTONUP)
                        {
                            Win32.POINT pt; Win32.GetCursorPos(out pt);
                            ShowMenu(pt.X, pt.Y, false);
                        }
                        return IntPtr.Zero;
                    }
                case Win32.WM_CLOSE:
                    Win32.DestroyWindow(hwnd);
                    return IntPtr.Zero;
                case Win32.WM_DESTROY:
                    RemoveTrayIcon();
                    Win32.PostQuitMessage(0);
                    return IntPtr.Zero;
            }
            return Win32.DefWindowProc(hwnd, msg, wParam, lParam);
        }

        private void StartAnimLoop()
        {
            if (!_animRunning && _hwnd != IntPtr.Zero)
            {
                _animRunning = true;
                Win32.SetTimer(_hwnd, (IntPtr)TID_ANIM, 16, IntPtr.Zero);
            }
        }

        private void StepAnimations()
        {
            DateTime now = DateTime.UtcNow;
            bool any = false;
            if (_expandStart != DateTime.MinValue)
            {
                double u = (now - _expandStart).TotalMilliseconds / 380.0;
                if (u >= 1.0) { _expandT = _expandTo; _expandStart = DateTime.MinValue; }
                else { _expandT = _expandFrom + (_expandTo - _expandFrom) * NeuRenderer.EaseInOutCubic(u); any = true; }
            }
            if (_selStart != DateTime.MinValue)
            {
                double u = (now - _selStart).TotalMilliseconds / 340.0;
                if (u >= 1.0) { _selAnimT = 1.0; _selStart = DateTime.MinValue; }
                else { _selAnimT = u; any = true; }
            }
            if (_heroStart != DateTime.MinValue)
            {
                double u = (now - _heroStart).TotalMilliseconds / 380.0;
                if (u >= 1.0) { _heroAnimT = 1.0; _heroStart = DateTime.MinValue; }
                else { _heroAnimT = u; any = true; }
            }
            RenderAndPresent();
            if (!any)
            {
                _animRunning = false;
                Win32.KillTimer(_hwnd, (IntPtr)TID_ANIM);
                TrimMemorySoon();
            }
        }

        private void SetNeuMonth(bool month)
        {
            if (_cfg.NeuMonth == month && _expandStart == DateTime.MinValue) return;
            _cfg.NeuMonth = month;
            _cfg.Save();
            _expandFrom = _expandT;
            _expandTo = month ? 1.0 : 0.0;
            _expandStart = DateTime.UtcNow;
            _selFromX = -1; _selAnimT = 1.0; _selStart = DateTime.MinValue;
            StartAnimLoop();
            StepAnimations();
        }

        private void SelectDateAnimated(DateTime d)
        {
            DateTime old = _selected ?? _today;
            if (d == old) return;
            _prevHeroDate = old;
            _heroDir = d > old ? 1 : -1;
            _heroAnimT = 0.0; _heroStart = DateTime.UtcNow;
            _selFromX = _selCurX; _selFromY = _selCurY;
            _selAnimT = 0.0; _selStart = DateTime.UtcNow;
            _selected = d == _today ? (DateTime?)null : d;
            _eventIdx = 0;
            if (d.Month != _view.Month || d.Year != _view.Year)
            {
                _view = new DateTime(d.Year, d.Month, 1);
                _selFromX = -1; _selAnimT = 1.0; _selStart = DateTime.MinValue;
            }
            StartAnimLoop();
            StepAnimations();
        }

        private void StartInlineEdit()
        {
            _inlineEditing = true;
            _inlineText = "";
            _caretOn = true;
            Win32.SetForegroundWindow(_hwnd);
            // 将中文输入法候选窗定位在底部横线附近
            IntPtr imc = Win32.ImmGetContext(_hwnd);
            if (imc != IntPtr.Zero)
            {
                var cf = new Win32.COMPOSITIONFORM
                {
                    dwStyle = 0x0002, // CFS_POINT
                    ptCurrentPos = new Win32.POINT
                    {
                        X = (int)Math.Round((_rcNeuEvent.X + 16) * _cfg.Scale),
                        Y = (int)Math.Round((_rcNeuEvent.Bottom - 6) * _cfg.Scale)
                    }
                };
                Win32.ImmSetCompositionWindow(imc, ref cf);
                Win32.ImmReleaseContext(_hwnd, imc);
            }
            Win32.SetTimer(_hwnd, (IntPtr)TID_CARET, 530, IntPtr.Zero);
            RenderAndPresent();
        }

        private void CommitInlineEdit()
        {
            string raw = (_inlineText ?? "").Trim();
            _inlineEditing = false;
            _inlineText = "";
            Win32.KillTimer(_hwnd, (IntPtr)TID_CARET);
            if (raw.Length > 0)
            {
                string time = "", title = raw;
                // 若开头为 HH:MM 或 H:MM，自动拆分时间与日程标题
                int sp = raw.IndexOf(' ');
                if (sp >= 4 && sp <= 5 && raw.IndexOf(':') > 0 && raw.IndexOf(':') < sp)
                {
                    time = raw.Substring(0, sp).Trim();
                    title = raw.Substring(sp + 1).Trim();
                    if (title.Length == 0) { title = time; time = ""; }
                }
                DateTime sel = _selected ?? _today;
                _events.Add(sel, time, title, "");
                _eventIdx = Math.Max(0, _events.Count(sel) - 1);
            }
            RenderAndPresent();
            TrimMemorySoon();
        }

        private void CancelInlineEdit()
        {
            _inlineEditing = false;
            _inlineText = "";
            Win32.KillTimer(_hwnd, (IntPtr)TID_CARET);
            RenderAndPresent();
            TrimMemorySoon();
        }

        private static string ReadClipboardText()
        {
            if (!Win32.OpenClipboard(IntPtr.Zero)) return "";
            try
            {
                IntPtr h = Win32.GetClipboardData(13); // CF_UNICODETEXT
                if (h == IntPtr.Zero) return "";
                IntPtr p = Win32.GlobalLock(h);
                if (p == IntPtr.Zero) return "";
                try { return (Marshal.PtrToStringUni(p) ?? "").Replace("\r", " ").Replace("\n", " ").Trim(); }
                finally { Win32.GlobalUnlock(h); }
            }
            finally { Win32.CloseClipboard(); }
        }

        private void SwitchStyle(string st)
        {
            if (_inlineEditing) CancelInlineEdit();
            _cfg.Style = st;
            _cfg.Save();
            _hoverHit = -1;
            _selFromX = -1; _selAnimT = 1.0; _heroAnimT = 1.0;
            _expandT = _expandFrom = _expandTo = _cfg.NeuMonth ? 1.0 : 0.0;
            if (_cfg.NeedsWallpaper) ReloadWallpaper();
            RenderAndPresent();
            TrimMemorySoon();
        }

        private void ShiftMonth(int delta) { _view = _view.AddMonths(delta); _selFromX = -1; RenderAndPresent(); TrimMemorySoon(); }
        private void GoToday()
        {
            _today = DateTime.Today;
            _view = new DateTime(_today.Year, _today.Month, 1);
            if (_cfg.IsNeu && _selected.HasValue && _selected.Value != _today) SelectDateAnimated(_today);
            else { _selected = null; _eventIdx = 0; _selFromX = -1; RenderAndPresent(); TrimMemorySoon(); }
        }

        private void CheckToday()
        {
            if (DateTime.Today != _today)
            {
                bool onCur = _view.Year == _today.Year && _view.Month == _today.Month;
                _today = DateTime.Today;
                if (onCur) _view = new DateTime(_today.Year, _today.Month, 1);
                RenderAndPresent();
                TrimMemorySoon();
            }
            ScheduleMidnight();
        }

        private void ScheduleMidnight()
        {
            DateTime now = DateTime.Now, next = now.Date.AddDays(1).AddSeconds(2);
            uint ms = (uint)Math.Min(int.MaxValue, Math.Max(5000, (next - now).TotalMilliseconds));
            Win32.SetTimer(_hwnd, (IntPtr)TID_MIDNIGHT, ms, IntPtr.Zero);
        }

        private void TrimMemorySoon()
        {
            Win32.SetTimer(_hwnd, (IntPtr)TID_TRIM, 1500, IntPtr.Zero);
        }

        private void ToggleVisible()
        {
            _visible = !_visible;
            if (_visible)
            {
                ReloadWallpaper();
                RenderAndPresent();
                Win32.SetWindowPos(_hwnd, IntPtr.Zero, _winX, _winY, CurW, CurH, Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW);
                Win32.SetTimer(_hwnd, (IntPtr)TID_WP_POLL, 2000, IntPtr.Zero);
                TrimMemorySoon();
            }
            else
            {
                Win32.KillTimer(_hwnd, (IntPtr)TID_WP_POLL);
                Win32.SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, 0, 0, Win32Ext.SWP_NOMOVE_HIDE);
            }
        }

        private void ShowMenu(int x, int y, bool canDeleteEvent)
        {
            IntPtr menu = Win32.CreatePopupMenu();
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)CMD_SHOW, _visible ? "隐藏面板" : "显示面板");
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)CMD_TODAY, "回到今天");
            if (canDeleteEvent)
                Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)CMD_DEL_EVENT, "删除当前日程");
            Win32.AppendMenu(menu, Win32.MF_SEPARATOR, IntPtr.Zero, null);
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.Style == "liquid" ? Win32.MF_CHECKED : 0), (IntPtr)CMD_LIQUID, "液态玻璃");
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.Style == "frosted" ? Win32.MF_CHECKED : 0), (IntPtr)CMD_FROSTED, "磨砂玻璃");
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.Style == "neu-light" ? Win32.MF_CHECKED : 0), (IntPtr)CMD_NEU_LIGHT, "新款 · 奶白灰");
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.Style == "neu-dark" ? Win32.MF_CHECKED : 0), (IntPtr)CMD_NEU_DARK, "新款 · 炭灰");
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.Style == "neu-liquid" ? Win32.MF_CHECKED : 0), (IntPtr)CMD_NEU_LIQUID, "新款 · 液态玻璃");
            Win32.AppendMenu(menu, Win32.MF_SEPARATOR, IntPtr.Zero, null);
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.Autostart ? Win32.MF_CHECKED : 0), (IntPtr)CMD_AUTO, "开机自动启动");
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)CMD_REFRESH, "刷新壁纸");
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)CMD_RESET, "重置位置");
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)CMD_RESET_SIZE, "重置大小");
            Win32.AppendMenu(menu, Win32.MF_SEPARATOR, IntPtr.Zero, null);
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)CMD_EXIT, "退出");

            Win32.SetForegroundWindow(_hwnd);
            int cmd = Win32.TrackPopupMenuEx(menu, Win32.TPM_RETURNCMD | Win32.TPM_RIGHTBUTTON, x, y, _hwnd, IntPtr.Zero);
            Win32.DestroyMenu(menu);

            if (cmd == CMD_SHOW) ToggleVisible();
            else if (cmd == CMD_TODAY) { if (!_visible) ToggleVisible(); GoToday(); }
            else if (cmd == CMD_DEL_EVENT)
            {
                DateTime sel = _selected ?? _today;
                int cnt = _events.Count(sel);
                if (cnt > 0) { _events.RemoveAt(sel, _eventIdx % cnt); _eventIdx = 0; RenderAndPresent(); TrimMemorySoon(); }
            }
            else if (cmd == CMD_LIQUID) SwitchStyle("liquid");
            else if (cmd == CMD_FROSTED) SwitchStyle("frosted");
            else if (cmd == CMD_NEU_LIGHT) SwitchStyle("neu-light");
            else if (cmd == CMD_NEU_DARK) SwitchStyle("neu-dark");
            else if (cmd == CMD_NEU_LIQUID) SwitchStyle("neu-liquid");
            else if (cmd == CMD_AUTO) SetAutostart(!_cfg.Autostart);
            else if (cmd == CMD_REFRESH) { ReloadWallpaper(); RenderAndPresent(); TrimMemorySoon(); }
            else if (cmd == CMD_RESET) { _cfg.X = int.MinValue; _cfg.Y = int.MinValue; _cfg.Save(); RestorePosition(); RenderAndPresent(); TrimMemorySoon(); }
            else if (cmd == CMD_RESET_SIZE) { _cfg.Scale = 1.0f; _cfg.Save(); RenderAndPresent(); TrimMemorySoon(); }
            else if (cmd == CMD_EXIT) Win32.DestroyWindow(_hwnd);
        }

        private void SetAutostart(bool on)
        {
            _cfg.Autostart = on; _cfg.Save();
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (k == null) return;
                    if (on) k.SetValue("GlassCalendar", "\"" + Process.GetCurrentProcess().MainModule.FileName + "\"");
                    else k.DeleteValue("GlassCalendar", false);
                }
            }
            catch { }
        }

        private void CreateTrayIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var bg = new SolidBrush(Color.FromArgb(248, 248, 250))) g.FillRectangle(bg, 3, 4, 26, 25);
                using (var top = new SolidBrush(Color.FromArgb(255, 59, 48))) g.FillRectangle(top, 3, 4, 26, 8);
                using (var dot = new SolidBrush(Color.FromArgb(72, 72, 74)))
                {
                    g.FillRectangle(dot, 8, 16, 4, 3); g.FillRectangle(dot, 14, 16, 4, 3); g.FillRectangle(dot, 20, 16, 4, 3);
                    g.FillRectangle(dot, 8, 22, 4, 3); g.FillRectangle(dot, 14, 22, 4, 3); g.FillRectangle(dot, 20, 22, 4, 3);
                }
                _trayIcon = bmp.GetHicon();
            }
            var nid = new Win32.NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf(typeof(Win32.NOTIFYICONDATA)),
                hWnd = _hwnd, uID = 1,
                uFlags = Win32.NIF_MESSAGE | Win32.NIF_ICON | Win32.NIF_TIP,
                uCallbackMessage = Win32.WM_TRAY, hIcon = _trayIcon, szTip = "日历小面板"
            };
            Win32.Shell_NotifyIcon(Win32.NIM_ADD, ref nid);
        }

        private void RemoveTrayIcon()
        {
            if (_trayIcon == IntPtr.Zero) return;
            var nid = new Win32.NOTIFYICONDATA { cbSize = Marshal.SizeOf(typeof(Win32.NOTIFYICONDATA)), hWnd = _hwnd, uID = 1 };
            Win32.Shell_NotifyIcon(Win32.NIM_DELETE, ref nid);
            Win32.DestroyIcon(_trayIcon);
            _trayIcon = IntPtr.Zero;
        }

        public void Dispose()
        {
            RemoveTrayIcon();
            foreach (var f in new[] { _fTitle, _fSub, _fWeek, _fNum, _fNumBold, _fLunar, _fLunarMed, _fOw, _fTodayBtn,
                _fNeuTab, _fNeuHero, _fNeuWeekday, _fNeuMonthYear, _fNeuColHead, _fNeuDay, _fNeuEvTime, _fNeuEvTitle, _fNeuEvNote })
                Win32.DeleteObject(f);
            _tp.Dispose();
            _frame.Dispose();
        }
    }

    internal static class Win32Ext
    {
        public const uint SWP_NOMOVE_HIDE = 0x0002 | 0x0001 | 0x0004 | 0x0010 | 0x0080;
    }

    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            bool created;
            using (var mutex = new Mutex(true, "Global\\GlassCalendarSingleInstance", out created))
            {
                if (!created && (args.Length == 0 || args[0] != "--snap")) return;
                Win32.SetProcessDPIAware();
                var cfg = Config.Load();
                bool snap = args.Length >= 2 && args[0] == "--snap";
                using (var host = new CalendarHost(cfg))
                {
                    host.Create(!snap);
                    if (snap) host.SnapAndExit(args[1]);
                    else host.RunLoop();
                }
            }
        }
    }
}
