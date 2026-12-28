// 认知拓展日报 · 桌面组件（原生 Win32 液态玻璃 / 磨砂玻璃版）
// 视觉语言与 GlassCalendar / MacShelf 1:1 统一：
//   - 真光学液态玻璃（15px 边缘色散折射 + 晶透主体 + 镜面斜光 + 2px 方向高光边框 + 柔和投影）
//   - 真 macOS Vibrancy 磨砂玻璃（三遍高斯模糊 + 自适应深浅配色 + 细微磨砂颗粒）
//   - 实时感知桌面壁纸亮度与更换，自动切换深/浅色排版墨水
//   - 完整 Markdown 排版（导语、标签胶囊、二级标题、粗体、行内代码胶囊、反问卡片、动手练习卡片）
//   - 像素级上下边缘渐隐 + 丝滑惯性滚轮 + macOS 隐形悬浮滚动条 + 8 向自由无痕缩放
//   - 始终沉在桌面最底层（WS_EX_NOACTIVATE + HWND_BOTTOM），不抢焦点、不遮挡其他窗口
//   - 完全兼容同目录 data.json 与 settings.json，自动监听新一期更新

using System;
using System.Collections;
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
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace ZpdWidget
{
    internal static class Win32
    {
        public const int WS_POPUP = unchecked((int)0x80000000);
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const int ULW_ALPHA = 0x02;
        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;

        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;
        public const uint SWP_HIDEWINDOW = 0x0080;

        public const int WM_DESTROY = 0x0002;
        public const int WM_CLOSE = 0x0010;
        public const int WM_SETTINGCHANGE = 0x001A;
        public const int WM_MOUSEACTIVATE = 0x0021;
        public const int WM_WINDOWPOSCHANGING = 0x0046;
        public const int WM_DISPLAYCHANGE = 0x007E;
        public const int WM_TIMER = 0x0113;
        public const int WM_MOUSEMOVE = 0x0200;
        public const int WM_LBUTTONDOWN = 0x0201;
        public const int WM_LBUTTONUP = 0x0202;
        public const int WM_LBUTTONDBLCLK = 0x0203;
        public const int WM_RBUTTONUP = 0x0205;
        public const int WM_MOUSEWHEEL = 0x020A;
        public const int WM_POWERBROADCAST = 0x0218;
        public const int WM_MOUSELEAVE = 0x02A3;
        public const int WM_TRAY = 0x8001;

        public const int CS_DBLCLKS = 0x0008;
        public const int MA_NOACTIVATE = 3;
        public const int PBT_APMRESUMEAUTOMATIC = 0x0012;
        public const int SPI_SETDESKWALLPAPER = 0x0014;
        public const int SPI_GETWORKAREA = 0x0030;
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

        public const int ANTIALIASED_QUALITY = 4;
        public const int DT_LEFT = 0x00;
        public const int DT_CENTER = 0x01;
        public const int DT_RIGHT = 0x02;
        public const int DT_VCENTER = 0x04;
        public const int DT_SINGLELINE = 0x20;
        public const int DT_NOPREFIX = 0x0800;
        public const int DT_END_ELLIPSIS = 0x8000;
        public const int TRANSPARENT = 1;

        public const int SM_CXSCREEN = 0;
        public const int SM_CYSCREEN = 1;
        public const int LOGPIXELSX = 88;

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
        public struct WINDOWPOS
        {
            public IntPtr hwnd, hwndInsertAfter;
            public int x, y, cx, cy;
            public uint flags;
        }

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
        [DllImport("user32.dll")] public static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern void PostQuitMessage(int code);
        [DllImport("user32.dll")] public static extern int GetMessage(out MSG msg, IntPtr hWnd, uint min, uint max);
        [DllImport("user32.dll")] public static extern bool TranslateMessage(ref MSG msg);
        [DllImport("user32.dll")] public static extern IntPtr DispatchMessage(ref MSG msg);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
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

        [DllImport("gdi32.dll")] public static extern int GetDeviceCaps(IntPtr hdc, int index);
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
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        public static extern bool GetTextExtentPoint32(IntPtr hdc, string str, int len, out SIZE size);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern bool Shell_NotifyIcon(int msg, ref NOTIFYICONDATA data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll")] public static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);
    }

    // ---------- Settings & Data Models ----------
    internal sealed class WidgetSettings
    {
        public int X = int.MinValue;
        public int Y = int.MinValue;
        public int W = 396;
        public int H = 540;
        public string Style = "liquid"; // "liquid" | "frosted"
        public int ReadIssue = 0;
        public int FontSize = 14;       // 12..20
        public bool Autostart = false;

        public static WidgetSettings Load(string path)
        {
            var s = new WidgetSettings();
            var d = JsonUtil.LoadDict(path);
            if (d.Count == 0) return s;
            if (d.ContainsKey("x")) s.X = (int)Math.Round(JsonUtil.GetDouble(d, "x", int.MinValue));
            if (d.ContainsKey("y")) s.Y = (int)Math.Round(JsonUtil.GetDouble(d, "y", int.MinValue));
            s.W = Clamp((int)Math.Round(JsonUtil.GetDouble(d, "w", 396)), 300, 820);
            s.H = Clamp((int)Math.Round(JsonUtil.GetDouble(d, "h", 540)), 340, 980);
            string st = JsonUtil.GetString(d, "style", "liquid");
            s.Style = st == "frosted" ? "frosted" : "liquid";
            s.ReadIssue = JsonUtil.GetInt(d, "read_issue", 0);
            s.FontSize = Clamp(JsonUtil.GetInt(d, "font_size", 14), 12, 20);
            s.Autostart = JsonUtil.GetBool(d, "autostart", false);
            return s;
        }

        public void Save(string path)
        {
            try
            {
                var ser = new JavaScriptSerializer();
                var dict = new Dictionary<string, object>
                {
                    { "x", X }, { "y", Y }, { "w", W }, { "h", H },
                    { "style", Style }, { "read_issue", ReadIssue },
                    { "font_size", FontSize }, { "autostart", Autostart }
                };
                File.WriteAllText(path, ser.Serialize(dict), Encoding.UTF8);
            }
            catch { }
        }

        private static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
    }

    internal sealed class ArticleData
    {
        public int Issue = 1;
        public string Date = "";
        public string Title = "认知拓展日报";
        public string Subtitle = "";
        public List<string> Tags = new List<string>();
        public string Body = "";
        public List<string> Questions = new List<string>();
        public string Exercise = "";
        public string Difficulty = "";
        public string FullPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "认知拓展日报.html");

        public static ArticleData Load(string path)
        {
            var a = new ArticleData();
            var d = JsonUtil.LoadDict(path);
            if (d.Count == 0) return a;
            a.Issue = JsonUtil.GetInt(d, "issue", 1);
            a.Date = JsonUtil.GetString(d, "date", "");
            a.Title = JsonUtil.GetString(d, "title", "认知拓展日报");
            a.Subtitle = JsonUtil.GetString(d, "subtitle", "");
            a.Tags = JsonUtil.GetStringList(d, "tags");
            a.Body = JsonUtil.GetString(d, "body", "");
            a.Questions = JsonUtil.GetStringList(d, "questions");
            a.Exercise = JsonUtil.GetString(d, "exercise", "");
            a.Difficulty = JsonUtil.GetString(d, "difficulty", "");
            a.FullPath = JsonUtil.GetString(d, "full_path", a.FullPath);
            return a;
        }
    }

    internal static class JsonUtil
    {
        public static Dictionary<string, object> LoadDict(string path)
        {
            try
            {
                if (!File.Exists(path)) return new Dictionary<string, object>();
                var ser = new JavaScriptSerializer();
                var res = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(path, Encoding.UTF8));
                return res ?? new Dictionary<string, object>();
            }
            catch { return new Dictionary<string, object>(); }
        }

        public static string GetString(Dictionary<string, object> d, string key, string fallback)
        {
            object v;
            return d != null && d.TryGetValue(key, out v) && v != null ? v.ToString() : fallback;
        }

        public static int GetInt(Dictionary<string, object> d, string key, int fallback)
        {
            object v; int n;
            return d != null && d.TryGetValue(key, out v) && v != null && int.TryParse(v.ToString(), out n) ? n : fallback;
        }

        public static double GetDouble(Dictionary<string, object> d, string key, double fallback)
        {
            object v; double n;
            return d != null && d.TryGetValue(key, out v) && v != null &&
                   double.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out n) ? n : fallback;
        }

        public static bool GetBool(Dictionary<string, object> d, string key, bool fallback)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null) return fallback;
            if (v is bool) return (bool)v;
            string s = v.ToString().ToLowerInvariant();
            if (s == "true" || s == "1") return true;
            if (s == "false" || s == "0") return false;
            return fallback;
        }

        // Fixed: JavaScriptSerializer deserializes JSON arrays to ArrayList (IEnumerable), not object[]!
        public static List<string> GetStringList(Dictionary<string, object> d, string key)
        {
            var list = new List<string>();
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null && !(v is string) && v is IEnumerable)
            {
                foreach (object item in (IEnumerable)v)
                {
                    if (item != null)
                    {
                        string s = item.ToString().Trim();
                        if (s.Length > 0) list.Add(s);
                    }
                }
            }
            return list;
        }
    }

    // ---------- Optical Liquid Glass & macOS Vibrancy Frosted Glass Engine ----------
    // 1:1 unified optical shader with GlassCalendar & MacShelf
    internal sealed class WallpaperSampler
    {
        private int[] _pixels; // 0.5x screen resolution cache (~2MB)
        private int _bw, _bh, _screenW, _screenH;
        private Color _solid = Color.FromArgb(24, 30, 56);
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
            int tw = Math.Max(1, (int)Math.Round(_screenW * 0.50));
            int th = Math.Max(1, (int)Math.Round(_screenH * 0.50));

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
                        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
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

        public Bitmap CreateWallpaperRegionBitmap(int screenX, int screenY, int w, int h)
        {
            var raw = SampleRegion(screenX, screenY, w, h);
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(raw, 0, bd.Scan0, raw.Length);
            bmp.UnlockBits(bd);
            return bmp;
        }

        public unsafe void RenderCard(Bitmap fullBmp, int pad, int pw, int ph, int panelX, int panelY, int radius, bool frosted, float dpiScale, out double avgLuma)
        {
            int fw = fullBmp.Width, fh = fullBmp.Height;
            var card = SampleRegion(panelX, panelY, pw, ph);
            avgLuma = frosted
                ? RenderFrosted(card, pw, ph, radius, dpiScale)
                : RenderLiquid(card, pw, ph, radius, dpiScale);

            var bd = fullBmp.LockBits(new Rectangle(0, 0, fw, fh), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            int* dst = (int*)bd.Scan0;
            double hw = pw * 0.5, hh = ph * 0.5;
            double shOff = 5.0 * dpiScale;
            double shSpread = 16.0 * dpiScale;

            for (int y = 0; y < fh; y++)
            {
                int cy = y - pad;
                double pySh = y - (pad + shOff) + 0.5 - hh;
                int* row = dst + y * fw;
                for (int x = 0; x < fw; x++)
                {
                    int cx = x - pad;
                    if (cx >= 0 && cx < pw && cy >= 0 && cy < ph)
                    {
                        int c = card[cy * pw + cx];
                        int ca = (c >> 24) & 255;
                        if (ca == 255) { row[x] = c; continue; }
                        double dSh = RoundedRectDist(x + 0.5 - pad - hw, pySh, hw, hh, radius);
                        int sa = ShadowAlpha(dSh, shSpread);
                        if (ca == 0) { row[x] = sa << 24; continue; }
                        int outA = ca + sa * (255 - ca) / 255;
                        row[x] = (outA << 24) | (c & 0x00FFFFFF);
                    }
                    else
                    {
                        double dSh = RoundedRectDist(x + 0.5 - pad - hw, pySh, hw, hh, radius);
                        row[x] = ShadowAlpha(dSh, shSpread) << 24;
                    }
                }
            }
            fullBmp.UnlockBits(bd);
        }

        private static int ShadowAlpha(double dist, double spread)
        {
            if (dist >= 0) return 58;
            if (dist < -spread) return 0;
            double t = 1.0 + dist / spread;
            return (int)(t * t * 58.0);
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
                int y0 = Clamp((int)Math.Floor(fy), 0, bh - 1), y1 = Clamp(y0 + 1, 0, bh - 1);
                double wy = Clamp01(fy - y0);
                int row0 = y0 * bw, row1 = y1 * bw;
                for (int x = 0; x < w; x++)
                {
                    double fx = (panelX + x) * sx;
                    int x0 = Clamp((int)Math.Floor(fx), 0, bw - 1), x1 = Clamp(x0 + 1, 0, bw - 1);
                    double wx = Clamp01(fx - x0);
                    outBuf[y * w + x] = Bilerp(src[row0 + x0], src[row0 + x1], src[row1 + x0], src[row1 + x1], wx, wy);
                }
            }
            return outBuf;
        }

        private static double RenderFrosted(int[] buf, int w, int h, int radius, float dpi)
        {
            int hw = Math.Max(1, w / 2), hh = Math.Max(1, h / 2);
            var small = new int[hw * hh];
            for (int y = 0; y < hh; y++)
            {
                int sy = Math.Min(h - 1, y * 2);
                for (int x = 0; x < hw; x++)
                    small[y * hw + x] = buf[sy * w + Math.Min(w - 1, x * 2)];
            }
            var tmp = new int[hw * hh];
            int blurR = Math.Max(5, (int)Math.Round(13 * dpi));
            for (int pass = 0; pass < 3; pass++) { BoxBlurH(small, tmp, hw, hh, blurR); BoxBlurV(tmp, small, hw, hh, blurR); }

            double lumaSum = 0;
            for (int i = 0; i < small.Length; i++)
            {
                int c = small[i];
                lumaSum += (0.2126 * ((c >> 16) & 255) + 0.7152 * ((c >> 8) & 255) + 0.0722 * (c & 255)) / 255.0;
            }
            double bgLuma = small.Length > 0 ? lumaSum / small.Length : 0.4;
            bool isDark = bgLuma < 0.50;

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
                    double sat = isDark ? 1.24 : 1.18;
                    r = lum + (r - lum) * sat; g = lum + (g - lum) * sat; b = lum + (b - lum) * sat;

                    if (isDark)
                    {
                        // macOS Dark Vibrancy frosted glass (crisp long-form readability)
                        r = r * 0.50 + 18 * 0.50;
                        g = g * 0.50 + 21 * 0.50;
                        b = b * 0.50 + 30 * 0.50;
                    }
                    else
                    {
                        // macOS Light Vibrancy frosted glass
                        r = r * 0.38 + 252 * 0.62;
                        g = g * 0.38 + 253 * 0.62;
                        b = b * 0.38 + 255 * 0.62;
                    }

                    // Ultra-fine frosted glass grain
                    seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                    double n = ((int)(seed & 15) - 7.5) * (isDark ? 0.36 : 0.42);
                    r += n; g += n; b += n;

                    double nx, ny;
                    double dist = RoundedRectDistNorm(x + 0.5 - hwF, py, hwF, hhF, radius, out nx, out ny);
                    if (dist < -1.0) { buf[y * w + x] = 0; continue; }
                    if (dist < 0)
                    {
                        double alpha = Clamp01(1.0 + dist);
                        buf[y * w + x] = alpha <= 0 ? 0 : Premul((int)(alpha * 255), Clamp((int)r, 0, 255), Clamp((int)g, 0, 255), Clamp((int)b, 0, 255));
                        continue;
                    }
                    if (dist < 1.4)
                    {
                        double dir = (-nx - ny) * 0.7071;
                        double rim = isDark
                            ? (1.0 - dist / 1.4) * (dir > 0 ? 0.28 : 0.11)
                            : (1.0 - dist / 1.4) * 0.68;
                        r = r * (1 - rim) + 255 * rim; g = g * (1 - rim) + 255 * rim; b = b * (1 - rim) + 255 * rim;
                    }
                    buf[y * w + x] = unchecked((int)(0xFF000000u | ((uint)Clamp((int)r, 0, 255) << 16) | ((uint)Clamp((int)g, 0, 255) << 8) | (uint)Clamp((int)b, 0, 255)));
                }
            }
            return bgLuma;
        }

        private static double RenderLiquid(int[] src, int w, int h, int radius, float dpi)
        {
            var blur = (int[])src.Clone();
            var tmp = new int[w * h];
            int blurR = Math.Max(2, (int)Math.Round(3.0 * dpi));
            BoxBlurH(blur, tmp, w, h, blurR);
            BoxBlurV(tmp, blur, w, h, blurR);

            double hw = w * 0.5, hh = h * 0.5;
            double band = 15.0 * dpi;
            double dispPeak = 10.5 * dpi;

            double lumaSum = 0; int lumaCnt = 0;
            for (int y = 0; y < h; y += 2)
            {
                for (int x = 0; x < w; x += 2)
                {
                    if (RoundedRectDist(x + 0.5 - hw, y + 0.5 - hh, hw, hh, radius) >= band)
                    {
                        int c = blur[y * w + x];
                        lumaSum += (0.2126 * ((c >> 16) & 255) + 0.7152 * ((c >> 8) & 255) + 0.0722 * (c & 255)) / 255.0;
                        lumaCnt++;
                    }
                }
            }
            double bgLuma = lumaCnt > 0 ? lumaSum / lumaCnt : 0.4;
            bool isDark = bgLuma < 0.50;
            double sheenPeak = isDark ? 0.11 : 0.17;

            for (int y = 0; y < h; y++)
            {
                double py = y + 0.5 - hh;
                double topRatio = (double)y / h;
                for (int x = 0; x < w; x++)
                {
                    double px = x + 0.5 - hw, nx, ny;
                    double dist = RoundedRectDistNorm(px, py, hw, hh, radius, out nx, out ny);
                    if (dist < -1.0) { src[y * w + x] = 0; continue; }

                    double r, g, b;
                    // True 15px optical barrel-refraction with RGB chromatic dispersion
                    if (dist < band && dist >= 0)
                    {
                        double t = 1.0 - dist / band, s = t * t * (3.0 - 2.0 * t), disp = s * dispPeak;
                        int cR = SampleBilinear(blur, w, h, x - nx * disp * 0.90, y - ny * disp * 0.90);
                        int cG = SampleBilinear(blur, w, h, x - nx * disp * 1.05, y - ny * disp * 1.05);
                        int cB = SampleBilinear(blur, w, h, x - nx * disp * 1.22, y - ny * disp * 1.22);
                        r = (cR >> 16) & 255; g = (cG >> 8) & 255; b = cB & 255;
                    }
                    else
                    {
                        int c = blur[y * w + x];
                        r = (c >> 16) & 255; g = (c >> 8) & 255; b = c & 255;
                    }

                    // Vivid glass saturation boost
                    double lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                    r = lum + (r - lum) * 1.24; g = lum + (g - lum) * 1.24; b = lum + (b - lum) * 1.24;

                    // Subtle optical readability veil (keeps crystal-clear refraction while making long text crisp!)
                    if (isDark)
                    {
                        // Gentle 18% smoked obsidian glass depth in the reading core, tapering to 5% at the refractive rim
                        double coreT = dist >= band ? 1.0 : Math.Max(0.0, dist / band);
                        double veil = 0.05 + 0.15 * coreT;
                        r = r * (1.0 - veil) + 12.0 * veil;
                        g = g * (1.0 - veil) + 15.0 * veil;
                        b = b * (1.0 - veil) + 26.0 * veil;
                    }
                    else
                    {
                        double coreT = dist >= band ? 1.0 : Math.Max(0.0, dist / band);
                        double veil = 0.08 + 0.16 * coreT;
                        r = r * (1.0 - veil) + 252.0 * veil;
                        g = g * (1.0 - veil) + 253.0 * veil;
                        b = b * (1.0 - veil) + 255.0 * veil;
                    }

                    // Top linear glass reflection sheen
                    if (topRatio < 0.34)
                    {
                        double sh = 1.0 - topRatio / 0.34;
                        sh = sh * sh * sheenPeak;
                        r = r * (1.0 - sh) + 255.0 * sh;
                        g = g * (1.0 - sh) + 255.0 * sh;
                        b = b * (1.0 - sh) + 255.0 * sh;
                    }

                    // Delicate bottom rim inner shadow depth
                    if (dist < 10.0 * dpi && dist >= 0 && ny > 0.3)
                    {
                        double sh = (1.0 - dist / (10.0 * dpi)) * ny * (isDark ? 0.22 : 0.14);
                        r *= (1.0 - sh); g *= (1.0 - sh); b *= (1.0 - sh);
                    }

                    // Inner optical bevel (dist 2..5.5px)
                    double dir = (-nx - ny) * 0.7071;
                    if (dist >= 2.0 && dist < 5.5)
                    {
                        double bv = 1.0 - Math.Abs(dist - 3.5) / 2.0;
                        if (bv > 0)
                        {
                            double bevel = bv * bv * (dir > 0 ? 0.16 : 0.08);
                            r = r * (1.0 - bevel) + 255.0 * bevel;
                            g = g * (1.0 - bevel) + 255.0 * bevel;
                            b = b * (1.0 - bevel) + 255.0 * bevel;
                        }
                    }

                    // Razor-sharp 2px directional specular glass rim
                    if (dist >= 0 && dist < 2.0)
                    {
                        double spec = dir > 0 ? (0.42 + 0.54 * dir) : (0.18 + 0.36 * (-dir));
                        double edge = 1.0 - dist / 2.0;
                        edge = edge * edge * spec;
                        r = r * (1.0 - edge) + 255.0 * edge;
                        g = g * (1.0 - edge) + 255.0 * edge;
                        b = b * (1.0 - edge) + 255.0 * edge;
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
            if (a >= 255) return unchecked((int)(0xFF000000u | ((uint)r << 16) | ((uint)g << 8) | (uint)b));
            if (a <= 0) return 0;
            return (a << 24) | ((r * a / 255) << 16) | ((g * a / 255) << 8) | (b * a / 255);
        }

        private static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
        private static double Clamp01(double v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }
    }

    // ---------- Crisp GDI Alpha-Preserving Text Painter ----------
    // Renders razor-sharp Windows antialiased text onto any premultiplied 32bppPArgb bitmap (opaque OR transparent!).
    internal sealed class GdiTextPainter : IDisposable
    {
        private IntPtr _hdc, _dib, _oldBmp, _bits;
        private int _w, _h;

        public void EnsureSize(int w, int h)
        {
            w = Math.Max(1, w);
            h = Math.Max(1, h);
            if (_hdc != IntPtr.Zero && _w >= w && _h >= h) return;
            DisposeSurface();

            _w = Math.Max(w, _w);
            _h = Math.Max(h, _h);
            IntPtr screenDc = Win32.GetDC(IntPtr.Zero);
            _hdc = Win32.CreateCompatibleDC(screenDc);
            Win32.ReleaseDC(IntPtr.Zero, screenDc);

            var bmi = new Win32.BITMAPINFOHEADER
            {
                biSize = Marshal.SizeOf(typeof(Win32.BITMAPINFOHEADER)),
                biWidth = _w, biHeight = -_h, biPlanes = 1, biBitCount = 32, biCompression = 0
            };
            _dib = Win32.CreateDIBSection(_hdc, ref bmi, 0, out _bits, IntPtr.Zero, 0);
            _oldBmp = Win32.SelectObject(_hdc, _dib);
            Win32.SetBkMode(_hdc, Win32.TRANSPARENT);
            Win32.SetTextColor(_hdc, 0x00FFFFFF);
        }

        public IntPtr MakeFont(string face, int pxHeight, int weight, bool italic = false)
        {
            return Win32.CreateFont(-pxHeight, 0, 0, 0, weight, italic ? 1u : 0u, 0, 0, 1, 0, 0, Win32.ANTIALIASED_QUALITY, 0, face);
        }

        public int MeasureWidth(IntPtr font, string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            EnsureSize(64, 64);
            IntPtr old = Win32.SelectObject(_hdc, font);
            Win32.SIZE sz;
            Win32.GetTextExtentPoint32(_hdc, text, text.Length, out sz);
            Win32.SelectObject(_hdc, old);
            return sz.cx;
        }

        // Premultiplied Porter-Duff src-over text compositing (works cleanly on both transparent layer & opaque glass!)
        public unsafe void DrawTextOver(Bitmap dstBmp, string text, IntPtr font, Rectangle rc, Color color, int fmt, Color shadowColor, int shadowOffsetY = 0)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (shadowColor.A > 0 && shadowOffsetY != 0)
            {
                var shRc = new Rectangle(rc.X, rc.Y + shadowOffsetY, rc.Width, rc.Height);
                DrawTextOverCore(dstBmp, text, font, shRc, shadowColor, fmt);
            }
            DrawTextOverCore(dstBmp, text, font, rc, color, fmt);
        }

        private unsafe void DrawTextOverCore(Bitmap dstBmp, string text, IntPtr font, Rectangle rc, Color color, int fmt)
        {
            int bw = dstBmp.Width, bh = dstBmp.Height;
            EnsureSize(bw, bh);

            int x0 = Math.Max(0, rc.Left), y0 = Math.Max(0, rc.Top);
            int x1 = Math.Min(bw, rc.Right), y1 = Math.Min(bh, rc.Bottom);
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
            int cr = color.R, cg = color.G, cb = color.B, ca = color.A;

            for (int y = y0; y < y1; y++)
            {
                int* mRow = mask + y * _w;
                int* dRow = dst + (y - y0) * stride;
                for (int x = x0; x < x1; x++)
                {
                    int cov = mRow[x] & 255;
                    if (cov == 0) continue;
                    int sa = cov * ca / 255;
                    if (sa == 0) continue;

                    int sr = cr * sa / 255;
                    int sg = cg * sa / 255;
                    int sb = cb * sa / 255;

                    int bg = dRow[x - x0];
                    int da = (bg >> 24) & 255;
                    if (da == 0)
                    {
                        dRow[x - x0] = (sa << 24) | (sr << 16) | (sg << 8) | sb;
                    }
                    else
                    {
                        int inv = 255 - sa;
                        int oa = sa + da * inv / 255;
                        int or = sr + ((bg >> 16) & 255) * inv / 255;
                        int og = sg + ((bg >> 8) & 255) * inv / 255;
                        int ob = sb + (bg & 255) * inv / 255;
                        dRow[x - x0] = (oa << 24) | (or << 16) | (og << 8) | ob;
                    }
                }
            }
            dstBmp.UnlockBits(bd);
        }

        private void DisposeSurface()
        {
            if (_hdc != IntPtr.Zero)
            {
                Win32.SelectObject(_hdc, _oldBmp);
                Win32.DeleteObject(_dib);
                Win32.DeleteDC(_hdc);
                _hdc = IntPtr.Zero; _dib = IntPtr.Zero; _oldBmp = IntPtr.Zero; _bits = IntPtr.Zero;
            }
        }

        public void Dispose() { DisposeSurface(); }
    }

    // ---------- Rich Markdown Document Layout Engine ----------
    internal enum SpanKind { Normal, Bold, Code, Italic }

    internal struct InlineSpan
    {
        public string Text;
        public SpanKind Kind;
        public InlineSpan(string text, SpanKind kind) { Text = text; Kind = kind; }
    }

    internal struct RichSeg
    {
        public string Text;
        public SpanKind Kind;
        public int X, W;
    }

    internal sealed class RichLine
    {
        public List<RichSeg> Segs = new List<RichSeg>();
        public int Y, Height;
    }

    internal enum BlockKind
    {
        Title, Subtitle, Tags, Heading2, Heading3, Paragraph, Quote, BulletItem, Divider,
        CardQuestions, CardExercise, Footnote
    }

    internal sealed class TagChip
    {
        public string Text;
        public Rectangle Rect;
    }

    internal sealed class QuestionItemLayout
    {
        public string NumberText;
        public int TopY;
        public List<RichLine> Lines = new List<RichLine>();
    }

    internal sealed class LayoutBlock
    {
        public BlockKind Kind;
        public int Top, Height;
        public List<RichLine> Lines;
        public List<TagChip> Chips;
        public string CardTitle;
        public List<QuestionItemLayout> Questions;
        public string BulletPrefix;
        public int Bottom { get { return Top + Height; } }
    }

    internal sealed class FontPack : IDisposable
    {
        public IntPtr HeaderBrand, HeaderMeta;
        public IntPtr Title, Subtitle, Tag;
        public IntPtr H2, H3;
        public IntPtr Body, BodyBold, BodyItalic, Code;
        public IntPtr CardLabel, QNum, Footnote;
        public int BaseSize;

        public FontPack(GdiTextPainter tp, int basePx, float dpi)
        {
            BaseSize = basePx;
            Func<double, int> S = v => Math.Max(9, (int)Math.Round(v * dpi));
            string ui = "Microsoft YaHei UI";
            string mono = "Consolas";

            HeaderBrand = tp.MakeFont(ui, S(12.2), 620);
            HeaderMeta = tp.MakeFont(ui, S(11.2), 450);

            Title = tp.MakeFont(ui, S(basePx + 5.2), 700);
            Subtitle = tp.MakeFont(ui, S(Math.Max(11.5, basePx - 0.8)), 450);
            Tag = tp.MakeFont(ui, S(11.0), 550);

            H2 = tp.MakeFont(ui, S(basePx + 1.4), 700);
            H3 = tp.MakeFont(ui, S(basePx + 0.4), 650);

            Body = tp.MakeFont(ui, S(basePx), 430);
            BodyBold = tp.MakeFont(ui, S(basePx), 700);
            BodyItalic = tp.MakeFont(ui, S(basePx), 430, true);
            Code = tp.MakeFont(mono, S(Math.Max(10.5, basePx - 1.2)), 500);

            CardLabel = tp.MakeFont(ui, S(11.6), 700);
            QNum = tp.MakeFont("Segoe UI", S(10.5), 700);
            Footnote = tp.MakeFont(ui, S(Math.Max(11.0, basePx - 1.8)), 430);
        }

        public void Dispose()
        {
            foreach (var f in new[] { HeaderBrand, HeaderMeta, Title, Subtitle, Tag, H2, H3, Body, BodyBold, BodyItalic, Code, CardLabel, QNum, Footnote })
                if (f != IntPtr.Zero) Win32.DeleteObject(f);
        }
    }

    internal static class DocumentLayouter
    {
        private const string NoLineStart = "，。、：；！？）》」】”’,.!?:;%)";

        public static List<LayoutBlock> Build(ArticleData art, GdiTextPainter tp, FontPack fp, int contentWidth, float dpi, out int totalHeight)
        {
            Func<double, int> S = v => (int)Math.Round(v * dpi);
            var blocks = new List<LayoutBlock>();
            int y = S(10);
            int basePx = fp.BaseSize;

            // 1. Title
            if (!string.IsNullOrEmpty(art.Title))
            {
                int lh = S((basePx + 5.2) * 1.42);
                var lines = WrapPlain(art.Title.Trim(), tp, fp.Title, contentWidth, lh);
                int h = lines.Count * lh;
                blocks.Add(new LayoutBlock { Kind = BlockKind.Title, Top = y, Height = h, Lines = lines });
                y += h + S(10);
            }

            // 2. Subtitle / Standfirst (with left accent bar)
            if (!string.IsNullOrEmpty(art.Subtitle))
            {
                int padL = S(12);
                int lh = S(Math.Max(11.5, basePx - 0.8) * 1.66);
                var lines = WrapPlain(art.Subtitle.Trim(), tp, fp.Subtitle, Math.Max(80, contentWidth - padL), lh);
                int h = lines.Count * lh;
                blocks.Add(new LayoutBlock { Kind = BlockKind.Subtitle, Top = y, Height = h, Lines = lines });
                y += h + S(12);
            }

            // 3. Tags (glass pill capsules)
            if (art.Tags != null && art.Tags.Count > 0)
            {
                var chips = new List<TagChip>();
                int cx = 0, cy = 0;
                int chipH = S(22), gapX = S(7), gapY = S(6), padX = S(10);
                foreach (string tag in art.Tags)
                {
                    int tw = tp.MeasureWidth(fp.Tag, tag);
                    int cw = tw + padX * 2;
                    if (cx > 0 && cx + cw > contentWidth)
                    {
                        cx = 0;
                        cy += chipH + gapY;
                    }
                    chips.Add(new TagChip { Text = tag, Rect = new Rectangle(cx, cy, cw, chipH) });
                    cx += cw + gapX;
                }
                int h = cy + chipH;
                blocks.Add(new LayoutBlock { Kind = BlockKind.Tags, Top = y, Height = h, Chips = chips });
                y += h + S(14);
            }

            // 4. Markdown Body
            if (!string.IsNullOrEmpty(art.Body))
            {
                string norm = art.Body.Replace("\r\n", "\n");
                string[] rawBlocks = norm.Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
                int bodyLh = S(basePx * 1.76);

                foreach (string raw in rawBlocks)
                {
                    string b = raw.Trim();
                    if (b.Length == 0) continue;

                    if (b == "---" || b == "***")
                    {
                        blocks.Add(new LayoutBlock { Kind = BlockKind.Divider, Top = y + S(6), Height = S(12) });
                        y += S(18);
                        continue;
                    }
                    if (b.StartsWith("## "))
                    {
                        y += S(8);
                        int lh = S((basePx + 1.4) * 1.48);
                        int indent = S(10);
                        var lines = WrapPlain(b.Substring(3).Trim(), tp, fp.H2, Math.Max(80, contentWidth - indent), lh);
                        int h = lines.Count * lh;
                        blocks.Add(new LayoutBlock { Kind = BlockKind.Heading2, Top = y, Height = h, Lines = lines });
                        y += h + S(8);
                        continue;
                    }
                    if (b.StartsWith("### "))
                    {
                        y += S(5);
                        int lh = S((basePx + 0.4) * 1.50);
                        var lines = WrapPlain(b.Substring(4).Trim(), tp, fp.H3, contentWidth, lh);
                        int h = lines.Count * lh;
                        blocks.Add(new LayoutBlock { Kind = BlockKind.Heading3, Top = y, Height = h, Lines = lines });
                        y += h + S(6);
                        continue;
                    }
                    if (b.StartsWith("# "))
                    {
                        y += S(8);
                        int lh = S((basePx + 1.4) * 1.48);
                        int indent = S(10);
                        var lines = WrapPlain(b.Substring(2).Trim(), tp, fp.H2, Math.Max(80, contentWidth - indent), lh);
                        int h = lines.Count * lh;
                        blocks.Add(new LayoutBlock { Kind = BlockKind.Heading2, Top = y, Height = h, Lines = lines });
                        y += h + S(8);
                        continue;
                    }
                    if (b.StartsWith("> "))
                    {
                        string qt = b.Replace("\n> ", "\n").Substring(2).Trim().Replace("\n", " ");
                        int padX = S(12);
                        var lines = WrapRich(ParseInline(qt), tp, fp, Math.Max(80, contentWidth - padX * 2), bodyLh, dpi);
                        int h = lines.Count * bodyLh + S(12);
                        blocks.Add(new LayoutBlock { Kind = BlockKind.Quote, Top = y, Height = h, Lines = lines });
                        y += h + S(10);
                        continue;
                    }

                    string[] subLines = b.Split('\n');
                    bool isBullets = true;
                    foreach (var sl in subLines)
                    {
                        string t = sl.TrimStart();
                        if (!(t.StartsWith("- ") || t.StartsWith("* "))) { isBullets = false; break; }
                    }
                    if (isBullets)
                    {
                        int indent = S(14);
                        foreach (var sl in subLines)
                        {
                            string itemText = sl.TrimStart().Substring(2).Trim();
                            var lines = WrapRich(ParseInline(itemText), tp, fp, Math.Max(80, contentWidth - indent), bodyLh, dpi);
                            int h = lines.Count * bodyLh;
                            blocks.Add(new LayoutBlock { Kind = BlockKind.BulletItem, Top = y, Height = h, Lines = lines, BulletPrefix = "•" });
                            y += h + S(5);
                        }
                        y += S(5);
                        continue;
                    }

                    // Normal paragraph
                    string para = b.Replace("\n", "");
                    var pLines = WrapRich(ParseInline(para), tp, fp, contentWidth, bodyLh, dpi);
                    int ph = pLines.Count * bodyLh;
                    blocks.Add(new LayoutBlock { Kind = BlockKind.Paragraph, Top = y, Height = ph, Lines = pLines });
                    y += ph + S(11);
                }
            }

            // 5. Questions Card ("留给你的反问")
            if (art.Questions != null && art.Questions.Count > 0)
            {
                y += S(8);
                int padX = S(14), padTop = S(13), padBot = S(12);
                int badgeW = S(24);
                int qLh = S(basePx * 1.72);
                int innerW = Math.Max(80, contentWidth - padX * 2 - badgeW);
                int curY = padTop + S(24);
                var qLayouts = new List<QuestionItemLayout>();
                for (int i = 0; i < art.Questions.Count; i++)
                {
                    var ql = new QuestionItemLayout
                    {
                        NumberText = (i + 1).ToString("00"),
                        TopY = curY,
                        Lines = WrapRich(ParseInline(art.Questions[i]), tp, fp, innerW, qLh, dpi)
                    };
                    qLayouts.Add(ql);
                    curY += ql.Lines.Count * qLh + (i < art.Questions.Count - 1 ? S(9) : 0);
                }
                int cardH = curY + padBot;
                blocks.Add(new LayoutBlock
                {
                    Kind = BlockKind.CardQuestions,
                    Top = y,
                    Height = cardH,
                    CardTitle = "留给你的反问",
                    Questions = qLayouts
                });
                y += cardH + S(12);
            }

            // 6. Exercise Card ("动手小练习")
            if (!string.IsNullOrEmpty(art.Exercise))
            {
                int padX = S(14), padTop = S(13), padBot = S(13);
                int exLh = S(basePx * 1.74);
                int innerW = Math.Max(80, contentWidth - padX * 2);
                var lines = WrapRich(ParseInline(art.Exercise.Trim()), tp, fp, innerW, exLh, dpi);
                int cardH = padTop + S(24) + lines.Count * exLh + padBot;
                blocks.Add(new LayoutBlock
                {
                    Kind = BlockKind.CardExercise,
                    Top = y,
                    Height = cardH,
                    CardTitle = "动手小练习",
                    Lines = lines
                });
                y += cardH + S(12);
            }

            // 7. Difficulty Footnote
            if (!string.IsNullOrEmpty(art.Difficulty))
            {
                int fLh = S(Math.Max(11.0, basePx - 1.8) * 1.66);
                var lines = WrapPlain(art.Difficulty.Trim(), tp, fp.Footnote, contentWidth, fLh);
                int fh = lines.Count * fLh;
                blocks.Add(new LayoutBlock { Kind = BlockKind.Footnote, Top = y + S(2), Height = fh, Lines = lines });
                y += fh + S(8);
            }

            totalHeight = y + S(22);
            return blocks;
        }

        private static List<InlineSpan> ParseInline(string text)
        {
            var spans = new List<InlineSpan>();
            int i = 0, len = text.Length;
            while (i < len)
            {
                int b = text.IndexOf("**", i, StringComparison.Ordinal);
                int c = text.IndexOf('`', i);
                int next = -1;
                SpanKind kind = SpanKind.Normal;
                if (b >= 0 && (c < 0 || b < c)) { next = b; kind = SpanKind.Bold; }
                else if (c >= 0) { next = c; kind = SpanKind.Code; }

                if (next < 0)
                {
                    spans.Add(new InlineSpan(text.Substring(i), SpanKind.Normal));
                    break;
                }
                if (next > i) spans.Add(new InlineSpan(text.Substring(i, next - i), SpanKind.Normal));

                if (kind == SpanKind.Bold)
                {
                    int end = text.IndexOf("**", next + 2, StringComparison.Ordinal);
                    if (end < 0) { spans.Add(new InlineSpan(text.Substring(next), SpanKind.Normal)); break; }
                    spans.Add(new InlineSpan(text.Substring(next + 2, end - next - 2), SpanKind.Bold));
                    i = end + 2;
                }
                else
                {
                    int end = text.IndexOf('`', next + 1);
                    if (end < 0) { spans.Add(new InlineSpan(text.Substring(next), SpanKind.Normal)); break; }
                    spans.Add(new InlineSpan(text.Substring(next + 1, end - next - 1), SpanKind.Code));
                    i = end + 1;
                }
            }
            return spans;
        }

        private static List<RichLine> WrapPlain(string text, GdiTextPainter tp, IntPtr font, int maxW, int lineH)
        {
            var tokens = Tokenize(text, SpanKind.Normal);
            return PackTokens(tokens, tp, k => font, maxW, lineH, 0);
        }

        private static List<RichLine> WrapRich(List<InlineSpan> spans, GdiTextPainter tp, FontPack fp, int maxW, int lineH, float dpi)
        {
            var tokens = new List<InlineSpan>();
            foreach (var sp in spans)
            {
                if (sp.Kind == SpanKind.Code)
                    tokens.Add(sp);
                else
                    tokens.AddRange(Tokenize(sp.Text, sp.Kind));
            }
            int codePad = (int)Math.Round(10 * dpi);
            return PackTokens(tokens, tp, k => k == SpanKind.Bold ? fp.BodyBold : (k == SpanKind.Code ? fp.Code : (k == SpanKind.Italic ? fp.BodyItalic : fp.Body)), maxW, lineH, codePad);
        }

        private static List<InlineSpan> Tokenize(string text, SpanKind kind)
        {
            var list = new List<InlineSpan>();
            int i = 0, n = text.Length;
            while (i < n)
            {
                char ch = text[i];
                if (IsAsciiWordChar(ch))
                {
                    int start = i;
                    while (i < n && IsAsciiWordChar(text[i])) i++;
                    list.Add(new InlineSpan(text.Substring(start, i - start), kind));
                }
                else if (ch == ' ')
                {
                    int start = i;
                    while (i < n && text[i] == ' ') i++;
                    list.Add(new InlineSpan(text.Substring(start, i - start), kind));
                }
                else
                {
                    list.Add(new InlineSpan(ch.ToString(), kind));
                    i++;
                }
            }
            return list;
        }

        private static bool IsAsciiWordChar(char c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_' || c == '.' || c == '/';
        }

        private static List<RichLine> PackTokens(List<InlineSpan> tokens, GdiTextPainter tp, Func<SpanKind, IntPtr> fontOf, int maxW, int lineH, int codePad)
        {
            var lines = new List<RichLine>();
            var cur = new RichLine { Y = 0, Height = lineH };
            int curX = 0;

            Action flushLine = () =>
            {
                MergeAdjacentSegs(cur);
                lines.Add(cur);
                cur = new RichLine { Y = lines.Count * lineH, Height = lineH };
                curX = 0;
            };

            foreach (var tok in tokens)
            {
                IntPtr f = fontOf(tok.Kind);
                int extra = tok.Kind == SpanKind.Code ? codePad : 0;
                int tw = tp.MeasureWidth(f, tok.Text) + extra;

                // Skip leading spaces on a wrapped line
                if (curX == 0 && tok.Kind == SpanKind.Normal && tok.Text.Trim().Length == 0)
                    continue;

                bool isClosingPunct = tok.Kind != SpanKind.Code && tok.Text.Length == 1 && NoLineStart.IndexOf(tok.Text[0]) >= 0;

                if (curX > 0 && curX + tw > maxW && !isClosingPunct)
                {
                    flushLine();
                    if (tok.Kind == SpanKind.Normal && tok.Text.Trim().Length == 0) continue;
                }

                // If a single long ASCII/code token exceeds maxW on an empty line, split char-by-char
                if (curX == 0 && tw > maxW && tok.Text.Length > 1)
                {
                    int idx = 0;
                    while (idx < tok.Text.Length)
                    {
                        int end = idx + 1;
                        while (end < tok.Text.Length && tp.MeasureWidth(f, tok.Text.Substring(idx, end - idx + 1)) + extra <= maxW)
                            end++;
                        string piece = tok.Text.Substring(idx, end - idx);
                        int pw = tp.MeasureWidth(f, piece) + extra;
                        cur.Segs.Add(new RichSeg { Text = piece, Kind = tok.Kind, X = curX, W = pw });
                        curX += pw;
                        idx = end;
                        if (idx < tok.Text.Length) flushLine();
                    }
                    continue;
                }

                cur.Segs.Add(new RichSeg { Text = tok.Text, Kind = tok.Kind, X = curX, W = tw });
                curX += tw;
            }

            if (cur.Segs.Count > 0 || lines.Count == 0)
            {
                MergeAdjacentSegs(cur);
                lines.Add(cur);
            }
            return lines;
        }

        private static void MergeAdjacentSegs(RichLine line)
        {
            if (line.Segs.Count <= 1) return;
            var merged = new List<RichSeg>(line.Segs.Count);
            RichSeg acc = line.Segs[0];
            for (int i = 1; i < line.Segs.Count; i++)
            {
                var next = line.Segs[i];
                if (next.Kind == acc.Kind && acc.Kind != SpanKind.Code)
                {
                    acc.Text += next.Text;
                    acc.W = (next.X + next.W) - acc.X;
                }
                else
                {
                    merged.Add(acc);
                    acc = next;
                }
            }
            merged.Add(acc);
            line.Segs = merged;
        }
    }

    // ---------- Main Native Desktop Widget Host ----------
    internal sealed class CognitiveWidgetHost : IDisposable
    {
        private const int TID_ANIM = 1, TID_DATA_POLL = 2, TID_WP_POLL = 3, TID_TRIM = 4, TID_WP_RETRY = 5;
        private const int CMD_SHOW = 101, CMD_LIQUID = 102, CMD_FROSTED = 103,
                          CMD_FS_12 = 110, CMD_FS_14 = 111, CMD_FS_16 = 112, CMD_FS_18 = 113,
                          CMD_OPEN_HTML = 120, CMD_TOP = 121, CMD_RELOAD_DATA = 122, CMD_RELOAD_WP = 123,
                          CMD_AUTO = 130, CMD_RESET_POS = 131, CMD_RESET_SIZE = 132, CMD_EXIT = 199;

        private const int MinCardW = 300, MaxCardW = 820, MinCardH = 340, MaxCardH = 980;
        private const int BasePad = 16, BaseRadius = 24, BaseHeaderH = 44;

        private static readonly string AppDir = AppDomain.CurrentDomain.BaseDirectory;
        private static readonly string DataPath = Path.Combine(AppDir, "data.json");
        private static readonly string SettingsPath = Path.Combine(AppDir, "settings.json");

        private readonly WidgetSettings _cfg;
        private readonly WallpaperSampler _wp = new WallpaperSampler();
        private readonly GdiTextPainter _tp = new GdiTextPainter();
        private readonly Win32.WndProc _wndProcKeepAlive;

        private FontPack _fonts;
        private ArticleData _art = new ArticleData();
        private List<LayoutBlock> _blocks = new List<LayoutBlock>();
        private int _totalContentH;
        private DateTime _dataMtime = DateTime.MinValue;
        private long _dataLength = -1;

        private Bitmap _glassBg;
        private Bitmap _frame;
        private Bitmap _contentLayer;
        private double _avgLuma = 0.25;
        private bool _isDark = true;

        private IntPtr _hwnd, _trayIcon;
        private readonly IntPtr _curArrow, _curHand, _curSizeWE, _curSizeNS, _curSizeNWSE, _curSizeNESW;
        private float _dpi = 1.0f;

        // Card screen coordinates (excluding PAD shadow margin)
        private int _cardX, _cardY, _cardW, _cardH;
        private bool _visible = true;

        // Scroll & animation state
        private double _scrollY, _targetScrollY;
        private double _scrollBarAlpha;
        private bool _animRunning;
        private bool _windowHovered;
        private bool _mouseTracking;
        private int _hoverBtn = -1; // -1 none, 0 open HTML, 1 glass toggle, 2 scrollbar thumb
        private bool _draggingWin;
        private bool _draggingThumb;
        private int _thumbDragStartY;
        private double _thumbDragStartScroll;
        private int _resizeZone; // 1=L, 2=R, 4=T, 8=B
        private int _dragStartMouseX, _dragStartMouseY;
        private int _dragStartCardX, _dragStartCardY, _dragStartCardW, _dragStartCardH;
        private DateTime _lastGlassTick = DateTime.MinValue;
        private DateTime _lastScrollTick = DateTime.MinValue;

        // Interactive rects (window-local coords)
        private Rectangle _rcToggleBtn, _rcOpenBtn, _rcThumb;

        private int Pad { get { return (int)Math.Round(BasePad * _dpi); } }
        private int Radius { get { return (int)Math.Round(BaseRadius * _dpi); } }
        private int HeaderH { get { return (int)Math.Round(BaseHeaderH * _dpi); } }
        private int WinX { get { return _cardX - Pad; } }
        private int WinY { get { return _cardY - Pad; } }
        private int WinW { get { return _cardW + Pad * 2; } }
        private int WinH { get { return _cardH + Pad * 2; } }
        private int ViewTop { get { return Pad + HeaderH + S(2); } }
        private int ViewH { get { return Math.Max(40, _cardH - HeaderH - S(12)); } }
        private int MaxScroll { get { return Math.Max(0, _totalContentH - ViewH); } }
        private int S(double v) { return (int)Math.Round(v * _dpi); }

        public CognitiveWidgetHost(WidgetSettings cfg)
        {
            _cfg = cfg;
            _wndProcKeepAlive = WndProc;

            IntPtr screenDc = Win32.GetDC(IntPtr.Zero);
            _dpi = Math.Max(1.0f, Win32.GetDeviceCaps(screenDc, Win32.LOGPIXELSX) / 96.0f);
            Win32.ReleaseDC(IntPtr.Zero, screenDc);

            _curArrow = Win32.LoadCursor(IntPtr.Zero, 32512);
            _curHand = Win32.LoadCursor(IntPtr.Zero, 32649);
            _curSizeWE = Win32.LoadCursor(IntPtr.Zero, 32644);
            _curSizeNS = Win32.LoadCursor(IntPtr.Zero, 32645);
            _curSizeNWSE = Win32.LoadCursor(IntPtr.Zero, 32642);
            _curSizeNESW = Win32.LoadCursor(IntPtr.Zero, 32643);

            _cardW = Clamp(_cfg.W, S(MinCardW), S(MaxCardW));
            _cardH = Clamp(_cfg.H, S(MinCardH), S(MaxCardH));
            RestorePosition();
            RebuildFonts();
            LoadArticle(true);
        }

        private void RestorePosition()
        {
            var wa = new Win32.RECT();
            Win32.SystemParametersInfo(Win32.SPI_GETWORKAREA, 0, ref wa, 0);
            int sw = Win32.GetSystemMetrics(Win32.SM_CXSCREEN);
            int sh = Win32.GetSystemMetrics(Win32.SM_CYSCREEN);
            if (_cfg.X != int.MinValue && _cfg.Y != int.MinValue &&
                _cfg.X >= -_cardW + 80 && _cfg.X <= sw - 80 &&
                _cfg.Y >= -40 && _cfg.Y <= sh - 80)
            {
                _cardX = _cfg.X;
                _cardY = _cfg.Y;
                return;
            }
            _cardX = Math.Max(wa.Left + 24, wa.Right - _cardW - 36);
            _cardY = wa.Top + 36;
        }

        private void RebuildFonts()
        {
            if (_fonts != null) _fonts.Dispose();
            _fonts = new FontPack(_tp, _cfg.FontSize, _dpi);
        }

        private void LoadArticle(bool initial)
        {
            if (File.Exists(DataPath))
            {
                var fi = new FileInfo(DataPath);
                _dataMtime = fi.LastWriteTimeUtc;
                _dataLength = fi.Length;
            }
            _art = ArticleData.Load(DataPath);
            RelayoutDocument();
            if (!initial)
            {
                _scrollY = 0;
                _targetScrollY = 0;
            }
            CheckReadCompletion();
        }

        private void RelayoutDocument()
        {
            int contentW = Math.Max(140, _cardW - S(42));
            _blocks = DocumentLayouter.Build(_art, _tp, _fonts, contentW, _dpi, out _totalContentH);
            double ms = MaxScroll;
            if (_scrollY > ms) _scrollY = ms;
            if (_targetScrollY > ms) _targetScrollY = ms;
            UpdateHeaderButtons();
        }

        private void UpdateHeaderButtons()
        {
            int btnH = S(24);
            int btnY = Pad + (HeaderH - btnH) / 2;
            int rightEdge = Pad + _cardW - S(16);
            _rcToggleBtn = new Rectangle(rightEdge - S(28), btnY, S(28), btnH);
            _rcOpenBtn = new Rectangle(_rcToggleBtn.Left - S(30), btnY, S(24), btnH);
        }

        public void Create(bool show)
        {
            IntPtr hInst = Win32.GetModuleHandle(null);
            var wc = new Win32.WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf(typeof(Win32.WNDCLASSEX)),
                style = Win32.CS_DBLCLKS,
                lpfnWndProc = _wndProcKeepAlive,
                hInstance = hInst,
                hCursor = _curArrow,
                lpszClassName = "ZpdCognitiveGlassWidget"
            };
            Win32.RegisterClassEx(ref wc);

            int ex = Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE;
            _hwnd = Win32.CreateWindowEx(ex, wc.lpszClassName, "认知拓展日报", Win32.WS_POPUP,
                WinX, WinY, WinW, WinH, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);

            if (show) CreateTrayIcon();
            ReloadWallpaper();
            RebuildGlassSurface();
            ComposeAndPresent();

            if (show)
            {
                Win32.SetWindowPos(_hwnd, Win32.HWND_BOTTOM, WinX, WinY, WinW, WinH, Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW);
                _visible = true;
                Win32.SetTimer(_hwnd, (IntPtr)TID_DATA_POLL, 12000, IntPtr.Zero);
                Win32.SetTimer(_hwnd, (IntPtr)TID_WP_POLL, 2500, IntPtr.Zero);
                TrimMemorySoon();
            }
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

        // Renders live desktop-composited snapshots for both Liquid & Frosted modes (top + scrolled)
        public void SnapAndExit(string dir)
        {
            Directory.CreateDirectory(dir);
            ReloadWallpaper();
            foreach (string st in new[] { "liquid", "frosted" })
            {
                _cfg.Style = st;
                _scrollY = 0; _targetScrollY = 0; _scrollBarAlpha = 0.85;
                RebuildGlassSurface();
                ComposeAndPresent();
                SaveDesktopComposite(Path.Combine(dir, "snap_" + st + "_top.png"));

                if (MaxScroll > 0)
                {
                    _scrollY = Math.Min(MaxScroll, MaxScroll * 0.72);
                    _targetScrollY = _scrollY;
                    ComposeAndPresent();
                    SaveDesktopComposite(Path.Combine(dir, "snap_" + st + "_scrolled.png"));
                }
            }
            Win32.DestroyWindow(_hwnd);
        }

        private void SaveDesktopComposite(string outPath)
        {
            int margin = S(28);
            int bgX = Math.Max(0, WinX - margin);
            int bgY = Math.Max(0, WinY - margin);
            int outW = WinW + margin * 2;
            int outH = WinH + margin * 2;
            using (var canvas = _wp.CreateWallpaperRegionBitmap(bgX, bgY, outW, outH))
            using (var g = Graphics.FromImage(canvas))
            {
                g.CompositingMode = CompositingMode.SourceOver;
                g.DrawImage(_frame, WinX - bgX, WinY - bgY);
                canvas.Save(outPath, ImageFormat.Png);
            }
        }

        private void ReloadWallpaper()
        {
            _wp.Reload(Win32.GetSystemMetrics(Win32.SM_CXSCREEN), Win32.GetSystemMetrics(Win32.SM_CYSCREEN));
        }

        private void EnsureBitmaps()
        {
            int ww = WinW, wh = WinH;
            if (_glassBg == null || _glassBg.Width != ww || _glassBg.Height != wh)
            {
                if (_glassBg != null) _glassBg.Dispose();
                _glassBg = new Bitmap(ww, wh, PixelFormat.Format32bppPArgb);
            }
            if (_frame == null || _frame.Width != ww || _frame.Height != wh)
            {
                if (_frame != null) _frame.Dispose();
                _frame = new Bitmap(ww, wh, PixelFormat.Format32bppPArgb);
            }
            int vh = ViewH;
            if (_contentLayer == null || _contentLayer.Width != _cardW || _contentLayer.Height != vh)
            {
                if (_contentLayer != null) _contentLayer.Dispose();
                _contentLayer = new Bitmap(_cardW, vh, PixelFormat.Format32bppPArgb);
            }
        }

        private void RebuildGlassSurface()
        {
            _lastGlassTick = DateTime.UtcNow;
            EnsureBitmaps();
            _wp.RenderCard(_glassBg, Pad, _cardW, _cardH, _cardX, _cardY, Radius, _cfg.Style == "frosted", _dpi, out _avgLuma);
            _isDark = _avgLuma < 0.50;
        }

        private unsafe void CopyBitmapFast(Bitmap src, Bitmap dst)
        {
            var rect = new Rectangle(0, 0, src.Width, src.Height);
            var sbd = src.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            var dbd = dst.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                int bytes = src.Height * Math.Abs(sbd.Stride);
                byte* sp = (byte*)sbd.Scan0;
                byte* dp = (byte*)dbd.Scan0;
                for (int i = 0; i < bytes; i += 8)
                {
                    if (i + 8 <= bytes) *(long*)(dp + i) = *(long*)(sp + i);
                    else { for (int k = i; k < bytes; k++) dp[k] = sp[k]; }
                }
            }
            finally
            {
                src.UnlockBits(sbd);
                dst.UnlockBits(dbd);
            }
        }

        private unsafe void ClearBitmapFast(Bitmap bmp)
        {
            var bd = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                int bytes = bmp.Height * Math.Abs(bd.Stride);
                long* p = (long*)bd.Scan0;
                int longs = bytes / 8;
                for (int i = 0; i < longs; i++) p[i] = 0;
            }
            finally { bmp.UnlockBits(bd); }
        }

        // Smooth top/bottom alpha dissolve + premul composite onto _frame (clipped cleanly inside glass card!)
        private unsafe void CompositeContentWithEdgeFade(Bitmap content, Bitmap dstFrame, int dstX, int dstY, bool fadeTop, bool fadeBottom)
        {
            int cw = content.Width, ch = content.Height;
            int topFadePx = fadeTop ? S(14) : 0;
            int botFadePx = fadeBottom ? S(26) : 0;

            var sbd = content.LockBits(new Rectangle(0, 0, cw, ch), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            var dbd = dstFrame.LockBits(new Rectangle(dstX, dstY, cw, ch), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            try
            {
                int sStride = sbd.Stride / 4;
                int dStride = dbd.Stride / 4;
                int* sBase = (int*)sbd.Scan0;
                int* dBase = (int*)dbd.Scan0;

                for (int y = 0; y < ch; y++)
                {
                    int fade = 255;
                    if (topFadePx > 0 && y < topFadePx)
                    {
                        double t = (double)y / topFadePx;
                        fade = (int)(t * t * (3.0 - 2.0 * t) * 255.0);
                    }
                    else if (botFadePx > 0 && y >= ch - botFadePx)
                    {
                        double t = (double)(ch - 1 - y) / botFadePx;
                        fade = (int)(t * t * (3.0 - 2.0 * t) * 255.0);
                    }
                    if (fade <= 0) continue;

                    int* sRow = sBase + y * sStride;
                    int* dRow = dBase + y * dStride;
                    for (int x = 0; x < cw; x++)
                    {
                        int sc = sRow[x];
                        int sa = (sc >> 24) & 255;
                        if (sa == 0) continue;

                        int dc = dRow[x];
                        int da = (dc >> 24) & 255;
                        if (da < 200) continue; // Keep rounded corners & shadow pristine

                        int sr = (sc >> 16) & 255;
                        int sg = (sc >> 8) & 255;
                        int sb = sc & 255;

                        if (fade < 255)
                        {
                            sa = sa * fade / 255;
                            sr = sr * fade / 255;
                            sg = sg * fade / 255;
                            sb = sb * fade / 255;
                            if (sa == 0) continue;
                        }

                        int inv = 255 - sa;
                        int or = sr + ((dc >> 16) & 255) * inv / 255;
                        int og = sg + ((dc >> 8) & 255) * inv / 255;
                        int ob = sb + (dc & 255) * inv / 255;
                        dRow[x] = (da << 24) | (Clamp(or, 0, 255) << 16) | (Clamp(og, 0, 255) << 8) | Clamp(ob, 0, 255);
                    }
                }
            }
            finally
            {
                content.UnlockBits(sbd);
                dstFrame.UnlockBits(dbd);
            }
        }

        private void ComposeAndPresent()
        {
            EnsureBitmaps();
            CopyBitmapFast(_glassBg, _frame);

            bool dk = _isDark;
            bool liquid = _cfg.Style == "liquid";

            // Adaptive Ink Palette (high contrast on both dark & bright wallpapers)
            Color cPrimary = dk ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 14, 16, 22);
            Color cBody = dk ? Color.FromArgb(242, 236, 241, 252) : Color.FromArgb(242, 26, 30, 42);
            Color cSecondary = dk ? Color.FromArgb(208, 212, 224, 245) : Color.FromArgb(196, 52, 58, 74);
            Color cMuted = dk ? Color.FromArgb(165, 194, 206, 232) : Color.FromArgb(160, 74, 82, 102);
            Color cAccent = dk ? Color.FromArgb(255, 134, 178, 255) : Color.FromArgb(255, 48, 98, 224);
            Color cUnread = dk ? Color.FromArgb(255, 255, 76, 66) : Color.FromArgb(255, 238, 56, 46);
            Color cDivider = dk ? Color.FromArgb(34, 255, 255, 255) : Color.FromArgb(28, 0, 0, 0);
            Color cBtnBg = dk ? Color.FromArgb(34, 255, 255, 255) : Color.FromArgb(18, 0, 0, 0);
            Color cBtnHov = dk ? Color.FromArgb(68, 255, 255, 255) : Color.FromArgb(36, 0, 0, 0);
            Color cTagBg = dk ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(24, 30, 50, 90);
            Color cTagBorder = dk ? Color.FromArgb(58, 255, 255, 255) : Color.FromArgb(42, 30, 50, 90);
            Color cCodeBg = dk ? Color.FromArgb(46, 255, 255, 255) : Color.FromArgb(26, 20, 35, 70);
            Color cSubCardBg = dk ? Color.FromArgb(26, 255, 255, 255) : Color.FromArgb(22, 255, 255, 255);
            Color cSubCardBorder = dk ? Color.FromArgb(44, 255, 255, 255) : Color.FromArgb(36, 0, 0, 0);
            Color cShadow = (liquid && dk) ? Color.FromArgb(95, 0, 0, 0)
                          : (liquid && !dk) ? Color.FromArgb(70, 255, 255, 255)
                          : (dk ? Color.FromArgb(55, 0, 0, 0) : Color.FromArgb(0, 0, 0, 0));
            int shadowDy = cShadow.A > 0 ? 1 : 0;

            // ---------- 1. Header ----------
            bool unread = _art.Issue > _cfg.ReadIssue;
            int hLeft = Pad + S(20);
            int hMidY = Pad + HeaderH / 2;
            string shortDate = _art.Date.Length >= 10 ? _art.Date.Substring(5).Replace("-", "/") : _art.Date;
            string metaStr = "第 " + _art.Issue + " 期" + (shortDate.Length > 0 ? " · " + shortDate : "");

            using (var g = Graphics.FromImage(_frame))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                // Unread glowing coral dot
                if (unread)
                {
                    int dr = S(7);
                    using (var halo = new SolidBrush(Color.FromArgb(72, cUnread)))
                        g.FillEllipse(halo, hLeft - S(2), hMidY - dr / 2f - S(2), dr + S(4), dr + S(4));
                    using (var dot = new SolidBrush(cUnread))
                        g.FillEllipse(dot, hLeft, hMidY - dr / 2f, dr, dr);
                }

                // Header right icon buttons
                FillRoundRect(g, _rcOpenBtn, S(12), _hoverBtn == 0 ? cBtnHov : cBtnBg);
                FillRoundRect(g, _rcToggleBtn, S(12), _hoverBtn == 1 ? cBtnHov : cBtnBg);

                // Open offline HTML icon (clean external arrow box)
                DrawOpenExternalIcon(g, _rcOpenBtn, cPrimary);
                // Glass toggle icon (exact same droplet / frosted pill as GlassCalendar & MacShelf!)
                DrawGlassToggleIcon(g, _rcToggleBtn, liquid, cPrimary);

                // Hairline divider + subtle reading-progress glow line
                int divY = Pad + HeaderH;
                int divX1 = Pad + S(18), divX2 = Pad + _cardW - S(18);
                using (var pen = new Pen(cDivider, 1f))
                    g.DrawLine(pen, divX1, divY, divX2, divY);

                double ms = MaxScroll;
                if (ms > 0 && _scrollY > 0.5)
                {
                    double prog = Clamp01(_scrollY / ms);
                    float progW = (float)((divX2 - divX1) * prog);
                    if (progW > 1f)
                    {
                        using (var pPen = new Pen(Color.FromArgb(dk ? 185 : 165, cAccent), Math.Max(1.5f, 1.5f * _dpi)))
                        {
                            pPen.StartCap = LineCap.Round;
                            pPen.EndCap = LineCap.Round;
                            g.DrawLine(pPen, divX1, divY, divX1 + progW, divY);
                        }
                    }
                }
            }

            // Header text
            int brandX = unread ? hLeft + S(14) : hLeft;
            int brandW = _tp.MeasureWidth(_fonts.HeaderBrand, "认知拓展日报");
            _tp.DrawTextOver(_frame, "认知拓展日报", _fonts.HeaderBrand,
                new Rectangle(brandX, Pad, brandW + S(4), HeaderH), cPrimary,
                Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, cShadow, shadowDy);

            int metaX = brandX + brandW + S(10);
            int metaMaxW = Math.Max(20, _rcOpenBtn.Left - metaX - S(8));
            _tp.DrawTextOver(_frame, metaStr, _fonts.HeaderMeta,
                new Rectangle(metaX, Pad, metaMaxW, HeaderH), cMuted,
                Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE | Win32.DT_END_ELLIPSIS, cShadow, shadowDy);

            // ---------- 2. Scrollable Article Layer ----------
            ClearBitmapFast(_contentLayer);
            int padLeft = S(20);
            int contentW = Math.Max(140, _cardW - S(42));
            int scrollInt = (int)Math.Round(_scrollY);
            int vh = ViewH;

            using (var cg = Graphics.FromImage(_contentLayer))
            {
                cg.SmoothingMode = SmoothingMode.AntiAlias;
                cg.PixelOffsetMode = PixelOffsetMode.HighQuality;

                // Pass A: vector shapes (accent bars, tag pills, code chips, glass sub-cards, dividers)
                foreach (var blk in _blocks)
                {
                    int by = blk.Top - scrollInt;
                    if (by + blk.Height < -4 || by > vh + 4) continue;

                    if (blk.Kind == BlockKind.Subtitle)
                    {
                        FillRoundRectF(cg, new RectangleF(padLeft, by + S(3), S(2.8), Math.Max(S(10), blk.Height - S(6))), S(1.4), cAccent);
                    }
                    else if (blk.Kind == BlockKind.Tags && blk.Chips != null)
                    {
                        foreach (var ch in blk.Chips)
                        {
                            var rc = new RectangleF(padLeft + ch.Rect.X, by + ch.Rect.Y, ch.Rect.Width, ch.Rect.Height);
                            FillRoundRectF(cg, rc, rc.Height * 0.5f, cTagBg);
                            using (var pen = new Pen(cTagBorder, 1f))
                                DrawRoundRectF(cg, rc, rc.Height * 0.5f, pen);
                        }
                    }
                    else if (blk.Kind == BlockKind.Heading2)
                    {
                        int barH = S(14);
                        FillRoundRectF(cg, new RectangleF(padLeft, by + (S((_cfg.FontSize + 1.4) * 1.48) - barH) / 2f, S(3.2), barH), S(1.6), cAccent);
                    }
                    else if (blk.Kind == BlockKind.Divider)
                    {
                        using (var pen = new Pen(cDivider, 1f))
                            cg.DrawLine(pen, padLeft, by + blk.Height / 2, padLeft + contentW, by + blk.Height / 2);
                    }
                    else if (blk.Kind == BlockKind.Quote)
                    {
                        var rc = new RectangleF(padLeft, by, contentW, blk.Height);
                        FillRoundRectF(cg, rc, S(10), cSubCardBg);
                        FillRoundRectF(cg, new RectangleF(padLeft + S(2), by + S(6), S(2.8), Math.Max(S(8), blk.Height - S(12))), S(1.4), cAccent);
                        DrawCodePills(cg, blk.Lines, padLeft + S(12), by + S(6), cCodeBg);
                    }
                    else if (blk.Kind == BlockKind.Paragraph)
                    {
                        DrawCodePills(cg, blk.Lines, padLeft, by, cCodeBg);
                    }
                    else if (blk.Kind == BlockKind.BulletItem)
                    {
                        DrawCodePills(cg, blk.Lines, padLeft + S(14), by, cCodeBg);
                    }
                    else if (blk.Kind == BlockKind.CardQuestions || blk.Kind == BlockKind.CardExercise)
                    {
                        var rc = new RectangleF(padLeft, by, contentW, blk.Height);
                        FillRoundRectF(cg, rc, S(14), cSubCardBg);
                        using (var pen = new Pen(cSubCardBorder, 1f))
                            DrawRoundRectF(cg, rc, S(14), pen);

                        // Small accent pip next to section card label
                        FillRoundRectF(cg, new RectangleF(padLeft + S(14), by + S(16), S(3), S(11)), S(1.5), cAccent);

                        if (blk.Kind == BlockKind.CardQuestions && blk.Questions != null)
                        {
                            int qX = padLeft + S(14);
                            foreach (var q in blk.Questions)
                            {
                                var bRc = new RectangleF(qX, by + q.TopY + S(3), S(18), S(16));
                                FillRoundRectF(cg, bRc, S(5), Color.FromArgb(dk ? 44 : 30, cAccent));
                                DrawCodePills(cg, q.Lines, qX + S(24), by + q.TopY, cCodeBg);
                            }
                        }
                        else if (blk.Kind == BlockKind.CardExercise)
                        {
                            DrawCodePills(cg, blk.Lines, padLeft + S(14), by + S(13 + 24), cCodeBg);
                        }
                    }
                }
            }

            // Pass B: crisp GDI alpha-blended text
            foreach (var blk in _blocks)
            {
                int by = blk.Top - scrollInt;
                if (by + blk.Height < -4 || by > vh + 4) continue;

                switch (blk.Kind)
                {
                    case BlockKind.Title:
                        DrawPlainLines(_contentLayer, blk.Lines, padLeft, by, _fonts.Title, cPrimary, cShadow, shadowDy);
                        break;
                    case BlockKind.Subtitle:
                        DrawPlainLines(_contentLayer, blk.Lines, padLeft + S(12), by, _fonts.Subtitle, cSecondary, cShadow, shadowDy);
                        break;
                    case BlockKind.Tags:
                        if (blk.Chips != null)
                        {
                            foreach (var ch in blk.Chips)
                            {
                                var trc = new Rectangle(padLeft + ch.Rect.X, by + ch.Rect.Y, ch.Rect.Width, ch.Rect.Height);
                                _tp.DrawTextOver(_contentLayer, ch.Text, _fonts.Tag, trc, cPrimary,
                                    Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE, cShadow, shadowDy);
                            }
                        }
                        break;
                    case BlockKind.Heading2:
                        DrawPlainLines(_contentLayer, blk.Lines, padLeft + S(10), by, _fonts.H2, cPrimary, cShadow, shadowDy);
                        break;
                    case BlockKind.Heading3:
                        DrawPlainLines(_contentLayer, blk.Lines, padLeft, by, _fonts.H3, cPrimary, cShadow, shadowDy);
                        break;
                    case BlockKind.Paragraph:
                        DrawRichLines(_contentLayer, blk.Lines, padLeft, by, cBody, cPrimary, cAccent, cShadow, shadowDy);
                        break;
                    case BlockKind.Quote:
                        DrawRichLines(_contentLayer, blk.Lines, padLeft + S(12), by + S(6), cSecondary, cPrimary, cAccent, cShadow, shadowDy);
                        break;
                    case BlockKind.BulletItem:
                        if (blk.Lines != null && blk.Lines.Count > 0)
                        {
                            _tp.DrawTextOver(_contentLayer, "•", _fonts.BodyBold,
                                new Rectangle(padLeft, by, S(12), blk.Lines[0].Height), cAccent,
                                Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, cShadow, shadowDy);
                            DrawRichLines(_contentLayer, blk.Lines, padLeft + S(14), by, cBody, cPrimary, cAccent, cShadow, shadowDy);
                        }
                        break;
                    case BlockKind.CardQuestions:
                        _tp.DrawTextOver(_contentLayer, blk.CardTitle, _fonts.CardLabel,
                            new Rectangle(padLeft + S(23), by + S(12), contentW - S(34), S(20)), cPrimary,
                            Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, cShadow, shadowDy);
                        if (blk.Questions != null)
                        {
                            int qX = padLeft + S(14);
                            foreach (var q in blk.Questions)
                            {
                                _tp.DrawTextOver(_contentLayer, q.NumberText, _fonts.QNum,
                                    new Rectangle(qX, by + q.TopY + S(3), S(18), S(16)), cAccent,
                                    Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE, Color.Transparent, 0);
                                DrawRichLines(_contentLayer, q.Lines, qX + S(24), by + q.TopY, cBody, cPrimary, cAccent, cShadow, shadowDy);
                            }
                        }
                        break;
                    case BlockKind.CardExercise:
                        _tp.DrawTextOver(_contentLayer, blk.CardTitle, _fonts.CardLabel,
                            new Rectangle(padLeft + S(23), by + S(12), contentW - S(34), S(20)), cPrimary,
                            Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, cShadow, shadowDy);
                        DrawRichLines(_contentLayer, blk.Lines, padLeft + S(14), by + S(13 + 24), cBody, cPrimary, cAccent, cShadow, shadowDy);
                        break;
                    case BlockKind.Footnote:
                        DrawPlainLines(_contentLayer, blk.Lines, padLeft, by, _fonts.Footnote, cMuted, cShadow, shadowDy);
                        break;
                }
            }

            // Composite content layer over glass card with real smooth alpha dissolve at top/bottom!
            bool fadeTop = _scrollY > 1.0;
            bool fadeBot = _scrollY < MaxScroll - 1.0;
            CompositeContentWithEdgeFade(_contentLayer, _frame, Pad, ViewTop, fadeTop, fadeBot);

            // ---------- 3. Delicate macOS Overlay Scrollbar ----------
            _rcThumb = Rectangle.Empty;
            int maxS = MaxScroll;
            if (maxS > 0)
            {
                int trackTop = ViewTop + S(6);
                int trackH = Math.Max(20, ViewH - S(14));
                int thumbH = Math.Max(S(28), (int)Math.Round(trackH * ((double)ViewH / _totalContentH)));
                int thumbY = trackTop + (int)Math.Round((trackH - thumbH) * (_scrollY / maxS));
                int barW = (_hoverBtn == 2 || _draggingThumb) ? S(5) : S(3.5);
                int barX = Pad + _cardW - S(9) - barW;
                _rcThumb = new Rectangle(barX - S(6), thumbY - S(4), barW + S(12), thumbH + S(8));

                double sbAlpha = Math.Max(_scrollBarAlpha, (_windowHovered || _draggingThumb) ? 0.65 : 0.18);
                int a = Clamp((int)Math.Round(sbAlpha * (dk ? 165 : 135)), 0, 220);
                if (a > 2)
                {
                    using (var g = Graphics.FromImage(_frame))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        Color col = dk ? Color.FromArgb(a, 255, 255, 255) : Color.FromArgb(a, 20, 24, 34);
                        FillRoundRectF(g, new RectangleF(barX, thumbY, barW, thumbH), barW * 0.5f, col);
                    }
                }
            }

            PresentLayered();
        }

        private void DrawCodePills(Graphics g, List<RichLine> lines, int baseX, int baseY, Color bg)
        {
            if (lines == null) return;
            foreach (var line in lines)
            {
                int ly = baseY + line.Y;
                foreach (var seg in line.Segs)
                {
                    if (seg.Kind == SpanKind.Code)
                    {
                        var rc = new RectangleF(baseX + seg.X + 1, ly + S(2.5), Math.Max(4, seg.W - 2), Math.Max(10, line.Height - S(5)));
                        FillRoundRectF(g, rc, S(5), bg);
                    }
                }
            }
        }

        private void DrawPlainLines(Bitmap dst, List<RichLine> lines, int baseX, int baseY, IntPtr font, Color color, Color shadow, int shadowDy)
        {
            if (lines == null) return;
            int bh = dst.Height;
            foreach (var line in lines)
            {
                int ly = baseY + line.Y;
                if (ly + line.Height < 0 || ly > bh) continue;
                foreach (var seg in line.Segs)
                {
                    _tp.DrawTextOver(dst, seg.Text, font,
                        new Rectangle(baseX + seg.X, ly, seg.W + S(4), line.Height), color,
                        Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, shadow, shadowDy);
                }
            }
        }

        private void DrawRichLines(Bitmap dst, List<RichLine> lines, int baseX, int baseY, Color cBody, Color cBold, Color cCode, Color shadow, int shadowDy)
        {
            if (lines == null) return;
            int bh = dst.Height;
            int codeHalfPad = S(5);
            foreach (var line in lines)
            {
                int ly = baseY + line.Y;
                if (ly + line.Height < 0 || ly > bh) continue;
                foreach (var seg in line.Segs)
                {
                    if (seg.Kind == SpanKind.Bold)
                    {
                        _tp.DrawTextOver(dst, seg.Text, _fonts.BodyBold,
                            new Rectangle(baseX + seg.X, ly, seg.W + S(4), line.Height), cBold,
                            Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, shadow, shadowDy);
                    }
                    else if (seg.Kind == SpanKind.Code)
                    {
                        _tp.DrawTextOver(dst, seg.Text, _fonts.Code,
                            new Rectangle(baseX + seg.X + codeHalfPad, ly, Math.Max(4, seg.W - codeHalfPad * 2 + S(4)), line.Height), cBold,
                            Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, Color.Transparent, 0);
                    }
                    else
                    {
                        IntPtr f = seg.Kind == SpanKind.Italic ? _fonts.BodyItalic : _fonts.Body;
                        _tp.DrawTextOver(dst, seg.Text, f,
                            new Rectangle(baseX + seg.X, ly, seg.W + S(4), line.Height), cBody,
                            Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, shadow, shadowDy);
                    }
                }
            }
        }

        private void DrawGlassToggleIcon(Graphics g, Rectangle rc, bool liquid, Color c)
        {
            float tx = rc.X + rc.Width * 0.5f, ty = rc.Y + rc.Height * 0.5f;
            float sc = _dpi;
            using (var pen = new Pen(c, 1.35f * sc))
            using (var br = new SolidBrush(Color.FromArgb(44, c)))
            {
                if (liquid)
                {
                    using (var path = new GraphicsPath())
                    {
                        path.AddBezier(tx, ty - 5.6f * sc, tx + 3.0f * sc, ty - 1.8f * sc, tx + 4.2f * sc, ty + 0.5f * sc, tx + 4.2f * sc, ty + 2.0f * sc);
                        path.AddArc(tx - 4.2f * sc, ty - 2.2f * sc, 8.4f * sc, 8.4f * sc, 0, 180);
                        path.AddBezier(tx - 4.2f * sc, ty + 2.0f * sc, tx - 4.2f * sc, ty + 0.5f * sc, tx - 3.0f * sc, ty - 1.8f * sc, tx, ty - 5.6f * sc);
                        g.FillPath(br, path); g.DrawPath(pen, path);
                    }
                }
                else
                {
                    var pill = new RectangleF(tx - 6.2f * sc, ty - 3.8f * sc, 12.4f * sc, 7.6f * sc);
                    FillRoundRectF(g, pill, 3.8f * sc, Color.FromArgb(30, c));
                    DrawRoundRectF(g, pill, 3.8f * sc, pen);
                    g.DrawEllipse(pen, tx + 0.5f * sc, ty - 2.0f * sc, 4.0f * sc, 4.0f * sc);
                }
            }
        }

        private void DrawOpenExternalIcon(Graphics g, Rectangle rc, Color c)
        {
            float cx = rc.X + rc.Width * 0.5f, cy = rc.Y + rc.Height * 0.5f;
            float sc = _dpi;
            using (var pen = new Pen(Color.FromArgb(220, c), 1.35f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                // Open box
                float s = 4.2f * sc;
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - 0.5f * sc, cy - s),
                    new PointF(cx - s, cy - s),
                    new PointF(cx - s, cy + s),
                    new PointF(cx + s, cy + s),
                    new PointF(cx + s, cy + 0.5f * sc)
                });
                // Diagonal arrow out
                g.DrawLine(pen, cx - 0.8f * sc, cy + 0.8f * sc, cx + s, cy - s);
                g.DrawLines(pen, new[]
                {
                    new PointF(cx + 1.0f * sc, cy - s),
                    new PointF(cx + s, cy - s),
                    new PointF(cx + s, cy - 1.0f * sc)
                });
            }
        }

        private void PresentLayered()
        {
            if (_hwnd == IntPtr.Zero || _frame == null) return;
            IntPtr screenDc = Win32.GetDC(IntPtr.Zero);
            IntPtr memDc = Win32.CreateCompatibleDC(screenDc);
            IntPtr hBmp = _frame.GetHbitmap(Color.FromArgb(0));
            IntPtr old = Win32.SelectObject(memDc, hBmp);
            var dstPt = new Win32.POINT { X = WinX, Y = WinY };
            var sz = new Win32.SIZE { cx = WinW, cy = WinH };
            var srcPt = new Win32.POINT { X = 0, Y = 0 };
            var blend = new Win32.BLENDFUNCTION { BlendOp = Win32.AC_SRC_OVER, SourceConstantAlpha = 255, AlphaFormat = Win32.AC_SRC_ALPHA };
            Win32.UpdateLayeredWindow(_hwnd, screenDc, ref dstPt, ref sz, memDc, ref srcPt, 0, ref blend, Win32.ULW_ALPHA);
            Win32.SelectObject(memDc, old);
            Win32.DeleteObject(hBmp);
            Win32.DeleteDC(memDc);
            Win32.ReleaseDC(IntPtr.Zero, screenDc);
        }

        private void PinToBottom()
        {
            if (_hwnd == IntPtr.Zero) return;
            Win32.SetWindowPos(_hwnd, Win32.HWND_BOTTOM, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
        }

        private void EnsureAnimTimer()
        {
            if (!_animRunning && _hwnd != IntPtr.Zero)
            {
                _animRunning = true;
                Win32.SetTimer(_hwnd, (IntPtr)TID_ANIM, 16, IntPtr.Zero);
            }
        }

        private void CheckReadCompletion()
        {
            if (_art.Issue > _cfg.ReadIssue && (MaxScroll == 0 || _scrollY >= MaxScroll - 6))
            {
                _cfg.ReadIssue = _art.Issue;
                SaveSettings();
            }
        }

        private int HitTestResizeZone(int x, int y)
        {
            int g = S(9);
            int left = Pad, right = Pad + _cardW, top = Pad, bottom = Pad + _cardH;
            if (x < left - S(5) || x > right + S(5) || y < top - S(5) || y > bottom + S(5)) return 0;
            int zone = 0;
            if (x <= left + g) zone |= 1;
            else if (x >= right - g) zone |= 2;
            if (y <= top + g) zone |= 4;
            else if (y >= bottom - g) zone |= 8;
            return zone;
        }

        private int HitTestControl(int x, int y)
        {
            if (_rcOpenBtn.Contains(x, y)) return 0;
            if (_rcToggleBtn.Contains(x, y)) return 1;
            if (!_rcThumb.IsEmpty && _rcThumb.Contains(x, y)) return 2;
            return -1;
        }

        private IntPtr CursorForResizeZone(int zone)
        {
            if (zone == 5 || zone == 10) return _curSizeNWSE;
            if (zone == 6 || zone == 9) return _curSizeNESW;
            if ((zone & 3) != 0) return _curSizeWE;
            if ((zone & 12) != 0) return _curSizeNS;
            return _curArrow;
        }

        private IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case Win32.WM_MOUSEACTIVATE:
                    return (IntPtr)Win32.MA_NOACTIVATE;

                case Win32.WM_WINDOWPOSCHANGING:
                    {
                        var wp = (Win32.WINDOWPOS)Marshal.PtrToStructure(lParam, typeof(Win32.WINDOWPOS));
                        wp.hwndInsertAfter = Win32.HWND_BOTTOM;
                        wp.flags &= ~Win32.SWP_NOZORDER;
                        Marshal.StructureToPtr(wp, lParam, true);
                        return IntPtr.Zero;
                    }

                case Win32.WM_LBUTTONDBLCLK:
                    {
                        int y = (short)(((int)lParam >> 16) & 0xFFFF);
                        if (y >= Pad && y <= Pad + HeaderH)
                        {
                            _targetScrollY = 0;
                            _lastScrollTick = DateTime.UtcNow;
                            _scrollBarAlpha = 1.0;
                            EnsureAnimTimer();
                        }
                        return IntPtr.Zero;
                    }

                case Win32.WM_LBUTTONDOWN:
                    {
                        int x = (short)((int)lParam & 0xFFFF), y = (short)(((int)lParam >> 16) & 0xFFFF);
                        int btn = HitTestControl(x, y);
                        if (btn == 0) { OpenOfflineHtml(); return IntPtr.Zero; }
                        if (btn == 1) { ToggleStyle(); return IntPtr.Zero; }
                        if (btn == 2 && MaxScroll > 0)
                        {
                            Win32.POINT pt; Win32.GetCursorPos(out pt);
                            _draggingThumb = true;
                            _thumbDragStartY = pt.Y;
                            _thumbDragStartScroll = _scrollY;
                            _scrollBarAlpha = 1.0;
                            Win32.SetCapture(hwnd);
                            return IntPtr.Zero;
                        }

                        int rz = HitTestResizeZone(x, y);
                        if (rz != 0)
                        {
                            Win32.POINT pt; Win32.GetCursorPos(out pt);
                            _resizeZone = rz;
                            _dragStartMouseX = pt.X; _dragStartMouseY = pt.Y;
                            _dragStartCardX = _cardX; _dragStartCardY = _cardY;
                            _dragStartCardW = _cardW; _dragStartCardH = _cardH;
                            Win32.SetCapture(hwnd);
                            return IntPtr.Zero;
                        }

                        // Drag top header (or outer quiet margins) to move window
                        bool inHeader = x >= Pad && x <= Pad + _cardW && y >= Pad && y <= Pad + HeaderH;
                        bool inMargin = x >= Pad && x <= Pad + _cardW && y >= Pad && y <= Pad + _cardH && (x < Pad + S(18) || x > Pad + _cardW - S(18));
                        if (inHeader || inMargin)
                        {
                            Win32.POINT pt; Win32.GetCursorPos(out pt);
                            _draggingWin = true;
                            _dragStartMouseX = pt.X; _dragStartMouseY = pt.Y;
                            _dragStartCardX = _cardX; _dragStartCardY = _cardY;
                            Win32.SetCapture(hwnd);
                        }
                        return IntPtr.Zero;
                    }

                case Win32.WM_MOUSEMOVE:
                    {
                        if (!_mouseTracking)
                        {
                            var tme = new Win32.TRACKMOUSEEVENT { cbSize = Marshal.SizeOf(typeof(Win32.TRACKMOUSEEVENT)), dwFlags = Win32.TME_LEAVE, hwndTrack = hwnd };
                            Win32.TrackMouseEvent(ref tme);
                            _mouseTracking = true;
                        }
                        bool needRedraw = false;
                        if (!_windowHovered) { _windowHovered = true; needRedraw = true; }

                        if (_draggingThumb && MaxScroll > 0)
                        {
                            Win32.POINT pt; Win32.GetCursorPos(out pt);
                            int trackH = Math.Max(20, ViewH - S(14));
                            int thumbH = Math.Max(S(28), (int)Math.Round(trackH * ((double)ViewH / _totalContentH)));
                            int travel = Math.Max(1, trackH - thumbH);
                            double ratio = (double)(pt.Y - _thumbDragStartY) / travel;
                            _scrollY = ClampD(_thumbDragStartScroll + ratio * MaxScroll, 0, MaxScroll);
                            _targetScrollY = _scrollY;
                            CheckReadCompletion();
                            ComposeAndPresent();
                            return IntPtr.Zero;
                        }

                        if (_resizeZone != 0)
                        {
                            Win32.POINT pt; Win32.GetCursorPos(out pt);
                            int dx = pt.X - _dragStartMouseX, dy = pt.Y - _dragStartMouseY;
                            int l = _dragStartCardX, t = _dragStartCardY;
                            int r = _dragStartCardX + _dragStartCardW, b = _dragStartCardY + _dragStartCardH;
                            int minW = S(MinCardW), maxW = S(MaxCardW), minH = S(MinCardH), maxH = S(MaxCardH);

                            if ((_resizeZone & 1) != 0) l = Clamp(l + dx, r - maxW, r - minW);
                            if ((_resizeZone & 2) != 0) r = Clamp(r + dx, l + minW, l + maxW);
                            if ((_resizeZone & 4) != 0) t = Clamp(t + dy, b - maxH, b - minH);
                            if ((_resizeZone & 8) != 0) b = Clamp(b + dy, t + minH, t + maxH);

                            bool wChanged = (r - l) != _cardW;
                            _cardX = l; _cardY = t; _cardW = r - l; _cardH = b - t;

                            if ((DateTime.UtcNow - _lastGlassTick).TotalMilliseconds >= 28)
                            {
                                if (wChanged) RelayoutDocument(); else UpdateHeaderButtons();
                                RebuildGlassSurface();
                                ComposeAndPresent();
                            }
                            return IntPtr.Zero;
                        }

                        if (_draggingWin)
                        {
                            Win32.POINT pt; Win32.GetCursorPos(out pt);
                            _cardX = _dragStartCardX + (pt.X - _dragStartMouseX);
                            _cardY = _dragStartCardY + (pt.Y - _dragStartMouseY);
                            if ((DateTime.UtcNow - _lastGlassTick).TotalMilliseconds >= 26)
                            {
                                RebuildGlassSurface();
                                ComposeAndPresent();
                            }
                            else
                            {
                                Win32.SetWindowPos(_hwnd, Win32.HWND_BOTTOM, WinX, WinY, WinW, WinH, Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
                            }
                            return IntPtr.Zero;
                        }

                        int x = (short)((int)lParam & 0xFFFF), y = (short)(((int)lParam >> 16) & 0xFFFF);
                        int btn = HitTestControl(x, y);
                        int rz = btn >= 0 ? 0 : HitTestResizeZone(x, y);
                        Win32.SetCursor(rz != 0 ? CursorForResizeZone(rz) : (btn >= 0 ? _curHand : _curArrow));

                        if (btn != _hoverBtn) { _hoverBtn = btn; needRedraw = true; }
                        if (needRedraw) ComposeAndPresent();
                        return IntPtr.Zero;
                    }

                case Win32.WM_MOUSELEAVE:
                    _mouseTracking = false;
                    if (!_draggingWin && !_draggingThumb && _resizeZone == 0)
                    {
                        _windowHovered = false;
                        _hoverBtn = -1;
                        ComposeAndPresent();
                    }
                    return IntPtr.Zero;

                case Win32.WM_LBUTTONUP:
                    if (_draggingThumb)
                    {
                        _draggingThumb = false;
                        Win32.ReleaseCapture();
                        _lastScrollTick = DateTime.UtcNow;
                        EnsureAnimTimer();
                        ComposeAndPresent();
                    }
                    else if (_resizeZone != 0)
                    {
                        _resizeZone = 0;
                        Win32.ReleaseCapture();
                        RelayoutDocument();
                        RebuildGlassSurface();
                        ComposeAndPresent();
                        SaveSettings();
                        PinToBottom();
                        TrimMemorySoon();
                    }
                    else if (_draggingWin)
                    {
                        _draggingWin = false;
                        Win32.ReleaseCapture();
                        RebuildGlassSurface();
                        ComposeAndPresent();
                        SaveSettings();
                        PinToBottom();
                        TrimMemorySoon();
                    }
                    return IntPtr.Zero;

                case Win32.WM_RBUTTONUP:
                    {
                        Win32.POINT pt; Win32.GetCursorPos(out pt);
                        ShowContextMenu(pt.X, pt.Y);
                        return IntPtr.Zero;
                    }

                case Win32.WM_MOUSEWHEEL:
                    {
                        short delta = (short)(((long)wParam >> 16) & 0xFFFF);
                        int keys = (int)((long)wParam & 0xFFFF);
                        if ((keys & 0x0008) != 0) // Ctrl + Wheel => adjust reading font size
                        {
                            int nextFs = Clamp(_cfg.FontSize + (delta > 0 ? 1 : -1), 12, 20);
                            if (nextFs != _cfg.FontSize)
                            {
                                _cfg.FontSize = nextFs;
                                SaveSettings();
                                RebuildFonts();
                                RelayoutDocument();
                                ComposeAndPresent();
                                TrimMemorySoon();
                            }
                            return IntPtr.Zero;
                        }
                        if (MaxScroll > 0)
                        {
                            double step = S(78) * (delta / 120.0);
                            _targetScrollY = ClampD(_targetScrollY - step, 0, MaxScroll);
                            _scrollBarAlpha = 1.0;
                            _lastScrollTick = DateTime.UtcNow;
                            EnsureAnimTimer();
                        }
                        return IntPtr.Zero;
                    }

                case Win32.WM_TIMER:
                    {
                        int id = (int)wParam;
                        if (id == TID_ANIM)
                        {
                            bool changed = false;
                            double diff = _targetScrollY - _scrollY;
                            if (Math.Abs(diff) > 0.35)
                            {
                                _scrollY += diff * 0.26;
                                changed = true;
                            }
                            else if (_scrollY != _targetScrollY)
                            {
                                _scrollY = _targetScrollY;
                                changed = true;
                            }

                            if (!_draggingThumb && (DateTime.UtcNow - _lastScrollTick).TotalMilliseconds > 700)
                            {
                                if (_scrollBarAlpha > 0.01)
                                {
                                    _scrollBarAlpha = Math.Max(0.0, _scrollBarAlpha - 0.06);
                                    changed = true;
                                }
                            }

                            if (changed)
                            {
                                CheckReadCompletion();
                                ComposeAndPresent();
                            }
                            else
                            {
                                _animRunning = false;
                                Win32.KillTimer(_hwnd, (IntPtr)TID_ANIM);
                            }
                        }
                        else if (id == TID_DATA_POLL)
                        {
                            PollArticleData();
                            PinToBottom();
                        }
                        else if (id == TID_WP_POLL)
                        {
                            if (_visible && !_draggingWin && _resizeZone == 0 && _wp.HasChanged())
                            {
                                ReloadWallpaper();
                                RebuildGlassSurface();
                                ComposeAndPresent();
                                TrimMemorySoon();
                            }
                        }
                        else if (id == TID_WP_RETRY)
                        {
                            Win32.KillTimer(_hwnd, (IntPtr)TID_WP_RETRY);
                            if (_visible && _wp.HasChanged())
                            {
                                ReloadWallpaper();
                                RebuildGlassSurface();
                                ComposeAndPresent();
                                TrimMemorySoon();
                            }
                        }
                        else if (id == TID_TRIM)
                        {
                            Win32.KillTimer(_hwnd, (IntPtr)TID_TRIM);
                            GC.Collect(2, GCCollectionMode.Optimized, false);
                            Win32.SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
                        }
                        return IntPtr.Zero;
                    }

                case Win32.WM_DISPLAYCHANGE:
                    ReloadWallpaper(); RebuildGlassSurface(); ComposeAndPresent(); TrimMemorySoon();
                    return IntPtr.Zero;

                case Win32.WM_SETTINGCHANGE:
                    {
                        int wp = (int)wParam;
                        if (wp == Win32.SPI_SETDESKWALLPAPER || wp == 0)
                        {
                            if (_wp.HasChanged()) { ReloadWallpaper(); RebuildGlassSurface(); ComposeAndPresent(); TrimMemorySoon(); }
                            Win32.SetTimer(_hwnd, (IntPtr)TID_WP_RETRY, 650, IntPtr.Zero);
                        }
                        return IntPtr.Zero;
                    }

                case Win32.WM_POWERBROADCAST:
                    if ((int)wParam == Win32.PBT_APMRESUMEAUTOMATIC)
                    {
                        PollArticleData(); ReloadWallpaper(); RebuildGlassSurface(); ComposeAndPresent(); TrimMemorySoon();
                    }
                    return IntPtr.Zero;

                case Win32.WM_TRAY:
                    {
                        int m = (int)lParam & 0xFFFF;
                        if (m == Win32.WM_LBUTTONUP) ToggleVisible();
                        else if (m == Win32.WM_RBUTTONUP)
                        {
                            Win32.POINT pt; Win32.GetCursorPos(out pt);
                            ShowContextMenu(pt.X, pt.Y);
                        }
                        return IntPtr.Zero;
                    }

                case Win32.WM_CLOSE:
                    Win32.DestroyWindow(hwnd);
                    return IntPtr.Zero;

                case Win32.WM_DESTROY:
                    RemoveTrayIcon();
                    SaveSettings();
                    Win32.PostQuitMessage(0);
                    return IntPtr.Zero;
            }
            return Win32.DefWindowProc(hwnd, msg, wParam, lParam);
        }

        private void PollArticleData()
        {
            try
            {
                if (!File.Exists(DataPath)) return;
                var fi = new FileInfo(DataPath);
                if (fi.LastWriteTimeUtc != _dataMtime || fi.Length != _dataLength)
                {
                    LoadArticle(false);
                    ComposeAndPresent();
                    TrimMemorySoon();
                }
            }
            catch { }
        }

        private void ToggleStyle()
        {
            _cfg.Style = _cfg.Style == "liquid" ? "frosted" : "liquid";
            SaveSettings();
            RebuildGlassSurface();
            ComposeAndPresent();
            TrimMemorySoon();
        }

        private void SetFontSize(int fs)
        {
            _cfg.FontSize = Clamp(fs, 12, 20);
            SaveSettings();
            RebuildFonts();
            RelayoutDocument();
            ComposeAndPresent();
            TrimMemorySoon();
        }

        private void OpenOfflineHtml()
        {
            try
            {
                string path = _art.FullPath;
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    Process.Start(path);
            }
            catch { }
            PinToBottom();
        }

        private void ToggleVisible()
        {
            _visible = !_visible;
            if (_visible)
            {
                ReloadWallpaper();
                RebuildGlassSurface();
                ComposeAndPresent();
                Win32.SetWindowPos(_hwnd, Win32.HWND_BOTTOM, WinX, WinY, WinW, WinH, Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW);
                TrimMemorySoon();
            }
            else
            {
                Win32.SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE | Win32.SWP_HIDEWINDOW);
            }
        }

        private void SetAutostart(bool on)
        {
            _cfg.Autostart = on;
            SaveSettings();
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (k == null) return;
                    if (on) k.SetValue("ZpdCognitiveWidget", "\"" + Process.GetCurrentProcess().MainModule.FileName + "\"");
                    else k.DeleteValue("ZpdCognitiveWidget", false);
                }
            }
            catch { }
        }

        private void ShowContextMenu(int x, int y)
        {
            IntPtr menu = Win32.CreatePopupMenu();
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)CMD_SHOW, _visible ? "隐藏日报组件" : "显示日报组件");
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)CMD_OPEN_HTML, "打开离线版日报");
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)CMD_TOP, "回到顶部");
            Win32.AppendMenu(menu, Win32.MF_SEPARATOR, IntPtr.Zero, null);
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.Style == "liquid" ? Win32.MF_CHECKED : 0), (IntPtr)CMD_LIQUID, "液态玻璃");
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.Style == "frosted" ? Win32.MF_CHECKED : 0), (IntPtr)CMD_FROSTED, "磨砂玻璃");
            Win32.AppendMenu(menu, Win32.MF_SEPARATOR, IntPtr.Zero, null);
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.FontSize <= 12 ? Win32.MF_CHECKED : 0), (IntPtr)CMD_FS_12, "字号：紧凑 (12px)");
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.FontSize == 14 ? Win32.MF_CHECKED : 0), (IntPtr)CMD_FS_14, "字号：标准 (14px)");
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.FontSize == 16 ? Win32.MF_CHECKED : 0), (IntPtr)CMD_FS_16, "字号：舒适 (16px)");
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.FontSize >= 18 ? Win32.MF_CHECKED : 0), (IntPtr)CMD_FS_18, "字号：大字 (18px)");
            Win32.AppendMenu(menu, Win32.MF_SEPARATOR, IntPtr.Zero, null);
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)CMD_RELOAD_DATA, "立即刷新日报");
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)CMD_RELOAD_WP, "刷新壁纸采样");
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.Autostart ? Win32.MF_CHECKED : 0), (IntPtr)CMD_AUTO, "开机自动启动");
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)CMD_RESET_POS, "重置位置");
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)CMD_RESET_SIZE, "重置默认大小");
            Win32.AppendMenu(menu, Win32.MF_SEPARATOR, IntPtr.Zero, null);
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)CMD_EXIT, "退出组件");

            Win32.SetForegroundWindow(_hwnd);
            int cmd = Win32.TrackPopupMenuEx(menu, Win32.TPM_RETURNCMD | Win32.TPM_RIGHTBUTTON, x, y, _hwnd, IntPtr.Zero);
            Win32.DestroyMenu(menu);
            PinToBottom();

            if (cmd == CMD_SHOW) ToggleVisible();
            else if (cmd == CMD_OPEN_HTML) OpenOfflineHtml();
            else if (cmd == CMD_TOP) { _targetScrollY = 0; _scrollBarAlpha = 1.0; _lastScrollTick = DateTime.UtcNow; EnsureAnimTimer(); }
            else if (cmd == CMD_LIQUID) { _cfg.Style = "liquid"; SaveSettings(); RebuildGlassSurface(); ComposeAndPresent(); TrimMemorySoon(); }
            else if (cmd == CMD_FROSTED) { _cfg.Style = "frosted"; SaveSettings(); RebuildGlassSurface(); ComposeAndPresent(); TrimMemorySoon(); }
            else if (cmd == CMD_FS_12) SetFontSize(12);
            else if (cmd == CMD_FS_14) SetFontSize(14);
            else if (cmd == CMD_FS_16) SetFontSize(16);
            else if (cmd == CMD_FS_18) SetFontSize(18);
            else if (cmd == CMD_RELOAD_DATA) { LoadArticle(false); ComposeAndPresent(); TrimMemorySoon(); }
            else if (cmd == CMD_RELOAD_WP) { ReloadWallpaper(); RebuildGlassSurface(); ComposeAndPresent(); TrimMemorySoon(); }
            else if (cmd == CMD_AUTO) SetAutostart(!_cfg.Autostart);
            else if (cmd == CMD_RESET_POS) { _cfg.X = int.MinValue; _cfg.Y = int.MinValue; RestorePosition(); SaveSettings(); RebuildGlassSurface(); ComposeAndPresent(); }
            else if (cmd == CMD_RESET_SIZE) { _cardW = S(396); _cardH = S(540); RelayoutDocument(); SaveSettings(); RebuildGlassSurface(); ComposeAndPresent(); }
            else if (cmd == CMD_EXIT) Win32.DestroyWindow(_hwnd);
        }

        private void SaveSettings()
        {
            _cfg.X = _cardX; _cfg.Y = _cardY; _cfg.W = _cardW; _cfg.H = _cardH;
            _cfg.Save(SettingsPath);
        }

        private void TrimMemorySoon()
        {
            if (_hwnd != IntPtr.Zero) Win32.SetTimer(_hwnd, (IntPtr)TID_TRIM, 1600, IntPtr.Zero);
        }

        private void CreateTrayIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                FillRoundRectF(g, new RectangleF(3, 3, 26, 26), 7, Color.FromArgb(255, 58, 96, 214));
                using (var pen = new Pen(Color.White, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(pen, 9, 11, 23, 11);
                    g.DrawLine(pen, 9, 16, 21, 16);
                    g.DrawLine(pen, 9, 21, 17, 21);
                }
                _trayIcon = bmp.GetHicon();
            }
            var nid = new Win32.NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf(typeof(Win32.NOTIFYICONDATA)),
                hWnd = _hwnd, uID = 1,
                uFlags = Win32.NIF_MESSAGE | Win32.NIF_ICON | Win32.NIF_TIP,
                uCallbackMessage = Win32.WM_TRAY, hIcon = _trayIcon, szTip = "认知拓展日报 · 桌面组件"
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

        private static void FillRoundRect(Graphics g, Rectangle rc, int r, Color col)
        {
            FillRoundRectF(g, new RectangleF(rc.X, rc.Y, rc.Width, rc.Height), r, col);
        }
        private static void FillRoundRectF(Graphics g, RectangleF rc, float r, Color col)
        {
            if (rc.Width <= 0 || rc.Height <= 0) return;
            using (var br = new SolidBrush(col))
            using (var p = MakeRoundPath(rc.X, rc.Y, rc.Width, rc.Height, r))
                g.FillPath(br, p);
        }
        private static void DrawRoundRectF(Graphics g, RectangleF rc, float r, Pen pen)
        {
            if (rc.Width <= 0 || rc.Height <= 0) return;
            using (var p = MakeRoundPath(rc.X, rc.Y, rc.Width, rc.Height, r))
                g.DrawPath(pen, p);
        }
        private static GraphicsPath MakeRoundPath(float x, float y, float w, float h, float r)
        {
            float rad = Math.Min(r, Math.Min(w, h) * 0.5f);
            float d = rad * 2f;
            var p = new GraphicsPath();
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
        private static double ClampD(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }
        private static double Clamp01(double v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }

        public void Dispose()
        {
            RemoveTrayIcon();
            if (_fonts != null) _fonts.Dispose();
            if (_glassBg != null) _glassBg.Dispose();
            if (_frame != null) _frame.Dispose();
            if (_contentLayer != null) _contentLayer.Dispose();
            _tp.Dispose();
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            bool snap = args.Length >= 2 && args[0] == "--snap";
            bool created;
            using (var mutex = new Mutex(true, "ZpdDailyWidgetSingleInstance", out created))
            {
                if (!created && !snap) return;
                Win32.SetProcessDPIAware();
                var settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json");
                var cfg = WidgetSettings.Load(settingsPath);
                using (var host = new CognitiveWidgetHost(cfg))
                {
                    host.Create(!snap);
                    if (snap) host.SnapAndExit(args[1]);
                    else host.RunLoop();
                }
            }
        }
    }
}
