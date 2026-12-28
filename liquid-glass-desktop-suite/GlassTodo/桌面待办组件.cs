// 桌面待办组件（原生 Win32 macOS 磨砂玻璃 / 液态玻璃版）
// 视觉与交互与 认知拓展日报组件 / GlassCalendar / MacShelf 1:1 统一：
//   - 原生 Win32 UpdateLayeredWindow 逐像素 Alpha 渲染 + 24px SDF 抗锯齿圆角 + 柔和外投影
//   - 双风格：macOS Vibrancy 磨砂玻璃（默认，贴合参考图） & 真光学液态玻璃（15px 折射色散）
//   - 实时感知桌面壁纸亮度与更换，自动切换深/浅色墨水与对比层
//   - 直接在面板横线上内联填写（零弹窗！支持中文输入法 IME 跟随、回车连续录入、双击原位编辑、Ctrl+V 多行粘贴）
//   - 参考 macOS 待办小组件：标题 + 右上角完成进度（如 1/6）+ 圆角复选框 + 勾选删除线 + 细分隔线
//   - 支持「重置全部勾选」「清除已完成项」及可选「每日零点自动重置勾选」
//   - 平时沉在桌面最底层（WS_EX_NOACTIVATE + HWND_BOTTOM），不抢焦点、不遮挡其他窗口
//   - 8 向无痕自由缩放 + 60fps 惯性滚轮 + 像素级上下边缘渐隐 + Ctrl+滚轮调字号 + 系统托盘与开机自启

using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DesktopTodoWidget
{
    internal static class Win32
    {
        public const int WS_POPUP = unchecked((int)0x80000000);
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int GWL_EXSTYLE = -20;

        public const int ULW_ALPHA = 0x02;
        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;

        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_FRAMECHANGED = 0x0020;
        public const uint SWP_SHOWWINDOW = 0x0040;

        public const int WM_DESTROY = 0x0002;
        public const int WM_KILLFOCUS = 0x0008;
        public const int WM_CLOSE = 0x0010;
        public const int WM_SETTINGCHANGE = 0x001A;
        public const int WM_MOUSEACTIVATE = 0x0021;
        public const int WM_WINDOWPOSCHANGING = 0x0046;
        public const int WM_DISPLAYCHANGE = 0x007E;
        public const int WM_KEYDOWN = 0x0100;
        public const int WM_CHAR = 0x0102;
        public const int WM_IME_STARTCOMPOSITION = 0x010D;
        public const int WM_IME_ENDCOMPOSITION = 0x010E;
        public const int WM_IME_COMPOSITION = 0x010F;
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
        public const int MA_ACTIVATE = 1;
        public const int MA_NOACTIVATE = 3;
        public const int PBT_APMRESUMEAUTOMATIC = 0x0012;
        public const int SPI_SETDESKWALLPAPER = 0x0014;
        public const int SPI_GETWORKAREA = 0x0030;
        public const int TME_LEAVE = 0x00000002;

        public const int GCS_COMPSTR = 0x0008;
        public const int GCS_RESULTSTR = 0x0800;
        public const int CFS_POINT = 0x0002;

        public const int VK_BACK = 0x08;
        public const int VK_RETURN = 0x0D;
        public const int VK_SHIFT = 0x10;
        public const int VK_CONTROL = 0x11;
        public const int VK_ESCAPE = 0x1B;
        public const int VK_END = 0x23;
        public const int VK_HOME = 0x24;
        public const int VK_LEFT = 0x25;
        public const int VK_RIGHT = 0x27;
        public const int VK_DELETE = 0x2E;

        public const int NIM_ADD = 0x00;
        public const int NIM_DELETE = 0x02;
        public const int NIF_MESSAGE = 0x01;
        public const int NIF_ICON = 0x02;
        public const int NIF_TIP = 0x04;

        public const uint MF_STRING = 0x0000;
        public const uint MF_CHECKED = 0x0008;
        public const uint MF_GRAYED = 0x0001;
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
        public struct COMPOSITIONFORM
        {
            public int dwStyle;
            public POINT ptCurrentPos;
            public RECT rcArea;
        }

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
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr hWnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT pt);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern IntPtr SetFocus(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern short GetKeyState(int nVirtKey);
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

        [DllImport("imm32.dll")] public static extern IntPtr ImmGetContext(IntPtr hWnd);
        [DllImport("imm32.dll")] public static extern bool ImmReleaseContext(IntPtr hWnd, IntPtr hIMC);
        [DllImport("imm32.dll")] public static extern bool ImmSetCompositionWindow(IntPtr hIMC, ref COMPOSITIONFORM lpCompForm);
        [DllImport("imm32.dll", CharSet = CharSet.Unicode)] public static extern int ImmGetCompositionStringW(IntPtr hIMC, int dwIndex, byte[] lpBuf, int dwBufLen);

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

    // ---------- Settings & Todo Data Models ----------
    internal sealed class WidgetSettings
    {
        public int X = int.MinValue;
        public int Y = int.MinValue;
        public int W = 360;
        public int H = 430;
        public string Style = "frosted"; // "frosted" | "liquid"
        public int FontSize = 15;        // 12..22 (scaled by 0.90 internally for sleek density)
        public bool Autostart = false;
        public bool DailyReset = false;

        public static WidgetSettings Load(string path)
        {
            var s = new WidgetSettings();
            var d = JsonUtil.LoadDict(path);
            if (d.Count == 0) return s;
            if (d.ContainsKey("x")) s.X = (int)Math.Round(JsonUtil.GetDouble(d, "x", int.MinValue));
            if (d.ContainsKey("y")) s.Y = (int)Math.Round(JsonUtil.GetDouble(d, "y", int.MinValue));
            s.W = Clamp((int)Math.Round(JsonUtil.GetDouble(d, "w", 360)), 260, 760);
            s.H = Clamp((int)Math.Round(JsonUtil.GetDouble(d, "h", 430)), 220, 960);
            string st = JsonUtil.GetString(d, "style", "frosted");
            s.Style = st == "liquid" ? "liquid" : "frosted";
            s.FontSize = Clamp(JsonUtil.GetInt(d, "font_size", 15), 12, 22);
            s.Autostart = JsonUtil.GetBool(d, "autostart", false);
            s.DailyReset = JsonUtil.GetBool(d, "daily_reset", false);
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
                    { "style", Style }, { "font_size", FontSize },
                    { "autostart", Autostart }, { "daily_reset", DailyReset }
                };
                File.WriteAllText(path, ser.Serialize(dict), Encoding.UTF8);
            }
            catch { }
        }

        private static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
    }

    internal sealed class TodoItem
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string Text = "";
        public bool Done = false;
    }

    internal sealed class TodoData
    {
        public string Title = "每天固定完成";
        public string LastResetDate = "";
        public List<TodoItem> Items = new List<TodoItem>();

        public static TodoData Load(string path)
        {
            var data = new TodoData();
            var d = JsonUtil.LoadDict(path);
            if (d.Count == 0)
            {
                data.LastResetDate = DateTime.Now.ToString("yyyy-MM-dd");
                return data;
            }
            data.Title = JsonUtil.GetString(d, "title", "每天固定完成");
            if (string.IsNullOrWhiteSpace(data.Title)) data.Title = "每天固定完成";
            data.LastResetDate = JsonUtil.GetString(d, "last_reset_date", DateTime.Now.ToString("yyyy-MM-dd"));

            object rawItems;
            if (d.TryGetValue("items", out rawItems) && rawItems != null && !(rawItems is string) && rawItems is IEnumerable)
            {
                foreach (object obj in (IEnumerable)rawItems)
                {
                    var dict = obj as Dictionary<string, object>;
                    if (dict == null) continue;
                    string text = JsonUtil.GetString(dict, "text", "").Trim();
                    if (text.Length == 0) continue;
                    string id = JsonUtil.GetString(dict, "id", "");
                    if (string.IsNullOrWhiteSpace(id)) id = Guid.NewGuid().ToString("N");
                    data.Items.Add(new TodoItem
                    {
                        Id = id,
                        Text = text,
                        Done = JsonUtil.GetBool(dict, "done", false)
                    });
                }
            }
            return data;
        }

        public void Save(string path)
        {
            try
            {
                var ser = new JavaScriptSerializer();
                var arr = new List<Dictionary<string, object>>();
                foreach (var it in Items)
                {
                    arr.Add(new Dictionary<string, object>
                    {
                        { "id", it.Id },
                        { "text", it.Text },
                        { "done", it.Done }
                    });
                }
                var root = new Dictionary<string, object>
                {
                    { "title", Title },
                    { "last_reset_date", LastResetDate },
                    { "items", arr }
                };
                File.WriteAllText(path, ser.Serialize(root), Encoding.UTF8);
            }
            catch { }
        }

        public int DoneCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Items.Count; i++) if (Items[i].Done) n++;
                return n;
            }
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
    }

    // ---------- Optical Liquid Glass & macOS Vibrancy Frosted Glass Engine ----------
    internal sealed class WallpaperSampler
    {
        private int[] _pixels;
        private int _bw, _bh, _screenW, _screenH;
        private Color _solid = Color.FromArgb(18, 42, 48);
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
            int blurR = Math.Max(5, (int)Math.Round(14 * dpi));
            for (int pass = 0; pass < 3; pass++) { BoxBlurH(small, tmp, hw, hh, blurR); BoxBlurV(tmp, small, hw, hh, blurR); }

            double lumaSum = 0;
            for (int i = 0; i < small.Length; i++)
            {
                int c = small[i];
                lumaSum += (0.2126 * ((c >> 16) & 255) + 0.7152 * ((c >> 8) & 255) + 0.0722 * (c & 255)) / 255.0;
            }
            double bgLuma = small.Length > 0 ? lumaSum / small.Length : 0.35;
            bool isDark = bgLuma < 0.52;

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
                    double sat = isDark ? 1.22 : 1.16;
                    r = lum + (r - lum) * sat; g = lum + (g - lum) * sat; b = lum + (b - lum) * sat;

                    if (isDark)
                    {
                        r = r * 0.44 + 16 * 0.56;
                        g = g * 0.44 + 20 * 0.56;
                        b = b * 0.44 + 26 * 0.56;
                    }
                    else
                    {
                        r = r * 0.36 + 252 * 0.64;
                        g = g * 0.36 + 253 * 0.64;
                        b = b * 0.36 + 255 * 0.64;
                    }

                    seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                    double n = ((int)(seed & 15) - 7.5) * (isDark ? 0.34 : 0.40);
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
                            ? (1.0 - dist / 1.4) * (dir > 0 ? 0.26 : 0.10)
                            : (1.0 - dist / 1.4) * 0.66;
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
            double bgLuma = lumaCnt > 0 ? lumaSum / lumaCnt : 0.35;
            bool isDark = bgLuma < 0.52;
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

                    double lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                    r = lum + (r - lum) * 1.24; g = lum + (g - lum) * 1.24; b = lum + (b - lum) * 1.24;

                    if (isDark)
                    {
                        double coreT = dist >= band ? 1.0 : Math.Max(0.0, dist / band);
                        double veil = 0.06 + 0.17 * coreT;
                        r = r * (1.0 - veil) + 12.0 * veil;
                        g = g * (1.0 - veil) + 16.0 * veil;
                        b = b * (1.0 - veil) + 24.0 * veil;
                    }
                    else
                    {
                        double coreT = dist >= band ? 1.0 : Math.Max(0.0, dist / band);
                        double veil = 0.08 + 0.16 * coreT;
                        r = r * (1.0 - veil) + 252.0 * veil;
                        g = g * (1.0 - veil) + 253.0 * veil;
                        b = b * (1.0 - veil) + 255.0 * veil;
                    }

                    if (topRatio < 0.34)
                    {
                        double sh = 1.0 - topRatio / 0.34;
                        sh = sh * sh * sheenPeak;
                        r = r * (1.0 - sh) + 255.0 * sh;
                        g = g * (1.0 - sh) + 255.0 * sh;
                        b = b * (1.0 - sh) + 255.0 * sh;
                    }

                    if (dist < 10.0 * dpi && dist >= 0 && ny > 0.3)
                    {
                        double sh = (1.0 - dist / (10.0 * dpi)) * ny * (isDark ? 0.22 : 0.14);
                        r *= (1.0 - sh); g *= (1.0 - sh); b *= (1.0 - sh);
                    }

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

    // ---------- Layout Structures ----------
    internal enum EditMode { None, NewItem, EditItem, EditTitle }

    internal sealed class WrappedLine
    {
        public string Text;
        public int StartIndex; // index in source string
        public int Length;
        public int Y;
        public int Width;
    }

    internal sealed class TodoRowLayout
    {
        public int Index; // >= 0 for existing item, -1 for inline new-item row
        public int Top;
        public int Height;
        public Rectangle CheckboxRect;
        public Rectangle EditBtnRect;
        public Rectangle DeleteBtnRect;
        public List<WrappedLine> Lines = new List<WrappedLine>();
        public int Bottom { get { return Top + Height; } }
    }

    // ---------- Main Native Desktop Todo Widget ----------
    internal sealed class TodoWidgetApp : IDisposable
    {
        private const string WindowClassName = "MacGlassTodoWidgetClass_v2";
        private const string AutostartRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AutostartAppName = "DesktopTodoWidget";

        private const int TID_ANIM = 1;
        private const int TID_WATCH = 2;
        private const int TID_TRIM = 3;
        private const int TID_CARET = 4;

        private const int MinCardW = 260;
        private const int MaxCardW = 760;
        private const int MinCardH = 220;
        private const int MaxCardH = 960;

        // 10% smaller typography factor per user request
        private const double FontScale = 0.90;

        private readonly string _dir;
        private readonly string _dataPath;
        private readonly string _settingsPath;

        private WidgetSettings _cfg;
        private TodoData _data;
        private readonly WallpaperSampler _sampler = new WallpaperSampler();
        private readonly GdiTextPainter _painter = new GdiTextPainter();

        private IntPtr _hwnd;
        private Win32.WndProc _wndProcDelegate;
        private IntPtr _trayIcon;
        private bool _trayAdded;

        private IntPtr _curArrow, _curHand, _curIBeam, _curSizeNS, _curSizeWE, _curSizeNWSE, _curSizeNESW;
        private IntPtr _fontTitle, _fontCounter, _fontItem, _fontPlaceholder;

        private float _dpiScale = 1.0f;
        private int _screenW = 1920, _screenH = 1080;
        private int _cardX, _cardY, _cardW, _cardH;
        private bool _isDark = true;
        private double _avgLuma = 0.28;

        private Bitmap _glassBg;
        private Bitmap _frameBmp;
        private DateTime _lastGlassTick = DateTime.MinValue;

        private List<TodoRowLayout> _rows = new List<TodoRowLayout>();
        private TodoRowLayout _newRow;
        private int _totalContentH;
        private double _scrollY, _targetScrollY;
        private double _scrollBarAlpha;
        private DateTime _lastScrollTick = DateTime.MinValue;
        private bool _animRunning;

        // Inline editing state (direct on-panel horizontal line editing with full IME)
        private EditMode _editMode = EditMode.None;
        private int _editIndex = -1;
        private string _editText = "";
        private string _imeComp = "";
        private int _editCaret = 0;
        private int _editSelStart = 0;
        private bool _caretVisible = true;
        private int _lastCaretWinX = 0, _lastCaretWinY = 0;

        private bool _windowHovered;
        private bool _mouseTracking;
        private int _hoverHeaderBtn = -1; // 0 = Add(+), 1 = Style(liquid/frosted)
        private int _hoverRow = -2;       // >= 0 existing row, -1 inline new row, -2 none
        private int _hoverRowAction = 0;  // 0 = row, 1 = checkbox, 2 = edit, 3 = delete

        private Rectangle _rcAddBtn, _rcStyleBtn, _rcTitleHit, _rcThumb;

        private bool _draggingWin;
        private bool _draggingThumb;
        private int _resizeZone;
        private int _dragStartMouseX, _dragStartMouseY;
        private int _dragStartCardX, _dragStartCardY, _dragStartCardW, _dragStartCardH;
        private int _thumbDragStartY;
        private double _thumbDragStartScroll;

        private int S(double v) { return (int)Math.Round(v * _dpiScale); }
        private int Pad { get { return S(22); } }
        private int Radius { get { return S(24); } }
        private int HeaderH { get { return S(52); } }
        private int ViewTop { get { return Pad + HeaderH; } }
        private int ViewH { get { return Math.Max(40, _cardH - HeaderH - S(14)); } }
        private int WinX { get { return _cardX - Pad; } }
        private int WinY { get { return _cardY - Pad; } }
        private int WinW { get { return _cardW + Pad * 2; } }
        private int WinH { get { return _cardH + Pad * 2; } }
        private double MaxScroll { get { return Math.Max(0, _totalContentH - ViewH); } }
        private int LineH { get { return S((_cfg.FontSize * FontScale) * 1.50 + 2.5); } }

        public TodoWidgetApp()
        {
            _dir = AppDomain.CurrentDomain.BaseDirectory;
            _dataPath = Path.Combine(_dir, "data.json");
            _settingsPath = Path.Combine(_dir, "settings.json");
        }

        public void Run()
        {
            Win32.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            IntPtr screenDc = Win32.GetDC(IntPtr.Zero);
            int dpi = Win32.GetDeviceCaps(screenDc, Win32.LOGPIXELSX);
            Win32.ReleaseDC(IntPtr.Zero, screenDc);
            _dpiScale = dpi > 0 ? dpi / 96.0f : 1.0f;

            _screenW = Win32.GetSystemMetrics(Win32.SM_CXSCREEN);
            _screenH = Win32.GetSystemMetrics(Win32.SM_CYSCREEN);

            _curArrow = Win32.LoadCursor(IntPtr.Zero, 32512);
            _curIBeam = Win32.LoadCursor(IntPtr.Zero, 32513);
            _curHand = Win32.LoadCursor(IntPtr.Zero, 32649);
            _curSizeNWSE = Win32.LoadCursor(IntPtr.Zero, 32642);
            _curSizeNESW = Win32.LoadCursor(IntPtr.Zero, 32643);
            _curSizeWE = Win32.LoadCursor(IntPtr.Zero, 32644);
            _curSizeNS = Win32.LoadCursor(IntPtr.Zero, 32645);

            _cfg = WidgetSettings.Load(_settingsPath);
            _data = TodoData.Load(_dataPath);
            if (!File.Exists(_dataPath)) _data.Save(_dataPath);

            CheckDailyReset(false);

            _cardW = S(_cfg.W);
            _cardH = S(_cfg.H);
            if (_cfg.X == int.MinValue || _cfg.Y == int.MinValue)
            {
                Win32.RECT wa = new Win32.RECT();
                Win32.SystemParametersInfo(Win32.SPI_GETWORKAREA, 0, ref wa, 0);
                int rightEdge = wa.Right > 0 ? wa.Right : _screenW;
                int topEdge = wa.Top >= 0 ? wa.Top : 0;
                _cardX = Math.Max(S(24), rightEdge - _cardW - S(420));
                _cardY = topEdge + S(56);
            }
            else
            {
                _cardX = _cfg.X;
                _cardY = _cfg.Y;
            }
            ClampCardToScreen();

            _sampler.Reload(_screenW, _screenH);
            RebuildFonts();
            RelayoutRows();
            RebuildGlassSurface();

            _wndProcDelegate = WndProc;
            IntPtr hInst = Win32.GetModuleHandle(null);
            var wc = new Win32.WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf(typeof(Win32.WNDCLASSEX)),
                style = Win32.CS_DBLCLKS,
                lpfnWndProc = _wndProcDelegate,
                hInstance = hInst,
                hCursor = _curArrow,
                lpszClassName = WindowClassName
            };
            Win32.RegisterClassEx(ref wc);

            int exStyle = Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE;
            _hwnd = Win32.CreateWindowEx(exStyle, WindowClassName, "桌面待办", Win32.WS_POPUP,
                WinX, WinY, WinW, WinH, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);

            AddTrayIcon();
            ComposeAndPresent();
            Win32.SetWindowPos(_hwnd, Win32.HWND_BOTTOM, WinX, WinY, WinW, WinH, Win32.SWP_SHOWWINDOW | Win32.SWP_NOACTIVATE);
            Win32.SetTimer(_hwnd, (IntPtr)TID_WATCH, 5000, IntPtr.Zero);
            TrimMemorySoon();

            Win32.MSG msg;
            while (Win32.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                Win32.TranslateMessage(ref msg);
                Win32.DispatchMessage(ref msg);
            }
        }

        private void ClampCardToScreen()
        {
            _cardW = Clamp(_cardW, S(MinCardW), S(MaxCardW));
            _cardH = Clamp(_cardH, S(MinCardH), S(MaxCardH));
            _cardX = Clamp(_cardX, -_cardW + S(80), _screenW - S(80));
            _cardY = Clamp(_cardY, 0, _screenH - S(80));
        }

        private void SaveSettings()
        {
            _cfg.X = _cardX;
            _cfg.Y = _cardY;
            _cfg.W = (int)Math.Round(_cardW / _dpiScale);
            _cfg.H = (int)Math.Round(_cardH / _dpiScale);
            _cfg.Save(_settingsPath);
        }

        private void RebuildFonts()
        {
            DeleteFont(ref _fontTitle);
            DeleteFont(ref _fontCounter);
            DeleteFont(ref _fontItem);
            DeleteFont(ref _fontPlaceholder);

            int fs = _cfg.FontSize;
            _fontTitle = _painter.MakeFont("Microsoft YaHei UI", S((fs + 4.5) * FontScale), 700);
            _fontCounter = _painter.MakeFont("Segoe UI", S((fs + 5.5) * FontScale), 400);
            _fontItem = _painter.MakeFont("Microsoft YaHei UI", S((fs + 1.0) * FontScale), 400);
            _fontPlaceholder = _painter.MakeFont("Microsoft YaHei UI", S((fs + 0.5) * FontScale), 400);
        }

        private static void DeleteFont(ref IntPtr f)
        {
            if (f != IntPtr.Zero) { Win32.DeleteObject(f); f = IntPtr.Zero; }
        }

        private void UpdateHeaderButtons()
        {
            int btnSz = S(22);
            int topY = Pad + (HeaderH - btnSz) / 2;
            string counter = _data.DoneCount + "/" + _data.Items.Count;
            int counterW = _painter.MeasureWidth(_fontCounter, counter);
            int rightAnchor = Pad + _cardW - S(22) - counterW - S(10);
            _rcStyleBtn = new Rectangle(rightAnchor - btnSz, topY, btnSz, btnSz);
            _rcAddBtn = new Rectangle(_rcStyleBtn.Left - btnSz - S(6), topY, btnSz, btnSz);

            int titleRight = (_windowHovered && _editMode != EditMode.EditTitle)
                ? (_rcAddBtn.Left - S(10))
                : (Pad + _cardW - S(22) - counterW - S(12));
            _rcTitleHit = new Rectangle(Pad + S(22), Pad + S(12), Math.Max(S(60), titleRight - (Pad + S(22))), S(30));
        }

        private string GetDisplayTextWithIme()
        {
            if (string.IsNullOrEmpty(_imeComp)) return _editText;
            int pos = Clamp(_editCaret, 0, _editText.Length);
            return _editText.Insert(pos, _imeComp);
        }

        private void RelayoutRows()
        {
            UpdateHeaderButtons();
            _rows.Clear();

            int padX = S(22);
            int cbSize = S(16);
            int cbGap = S(11);
            int textX = padX + cbSize + cbGap;
            int textMaxW = Math.Max(S(80), _cardW - textX - S(22));
            int lineH = LineH;
            int rowPadV = S(11);

            int y = S(2);
            for (int i = 0; i < _data.Items.Count; i++)
            {
                bool editingThis = (_editMode == EditMode.EditItem && _editIndex == i);
                string txt = editingThis ? GetDisplayTextWithIme() : _data.Items[i].Text;
                var row = BuildRowLayout(i, txt, y, padX, cbSize, textX, textMaxW, lineH, rowPadV);
                _rows.Add(row);
                y += row.Height;
            }

            // Always render a clean inline horizontal-line input row at the bottom
            string newTxt = (_editMode == EditMode.NewItem) ? GetDisplayTextWithIme() : "";
            _newRow = BuildRowLayout(-1, newTxt, y, padX, cbSize, textX, textMaxW, lineH, rowPadV);
            y += _newRow.Height;

            _totalContentH = y + S(10);
            _scrollY = ClampD(_scrollY, 0, MaxScroll);
            _targetScrollY = ClampD(_targetScrollY, 0, MaxScroll);
        }

        private TodoRowLayout BuildRowLayout(int index, string text, int topY, int padX, int cbSize, int textX, int textMaxW, int lineH, int rowPadV)
        {
            var row = new TodoRowLayout { Index = index, Top = topY };
            var lines = WrapTextIndexed(text, _fontItem, textMaxW);
            if (lines.Count == 0)
            {
                lines.Add(new WrappedLine { Text = "", StartIndex = 0, Length = 0, Y = topY + rowPadV, Width = 0 });
            }

            int curY = topY + rowPadV;
            for (int li = 0; li < lines.Count; li++)
            {
                lines[li].Y = curY;
                curY += lineH;
            }
            row.Lines = lines;
            row.Height = Math.Max(rowPadV * 2 + lineH, (curY - topY) + rowPadV - S(2));

            int cbTop = topY + rowPadV + Math.Max(0, (lineH - cbSize) / 2) - S(1);
            row.CheckboxRect = new Rectangle(padX, cbTop, cbSize, cbSize);

            int btnSz = S(20);
            int btnY = topY + (row.Height - btnSz) / 2;
            row.DeleteBtnRect = new Rectangle(_cardW - S(18) - btnSz, btnY, btnSz, btnSz);
            row.EditBtnRect = new Rectangle(row.DeleteBtnRect.Left - btnSz - S(4), btnY, btnSz, btnSz);
            return row;
        }

        private List<WrappedLine> WrapTextIndexed(string text, IntPtr font, int maxW)
        {
            var result = new List<WrappedLine>();
            if (string.IsNullOrEmpty(text)) return result;

            int start = 0;
            while (start < text.Length)
            {
                int best = start + 1;
                int lo = start + 1, hi = text.Length;
                while (lo <= hi)
                {
                    int mid = (lo + hi) / 2;
                    int w = _painter.MeasureWidth(font, text.Substring(start, mid - start));
                    if (w <= maxW) { best = mid; lo = mid + 1; }
                    else hi = mid - 1;
                }
                if (best < text.Length && IsAsciiWord(text[best - 1]) && IsAsciiWord(text[best]))
                {
                    int back = best - 1;
                    while (back > start && IsAsciiWord(text[back])) back--;
                    if (back > start) best = back + 1;
                }
                string seg = text.Substring(start, best - start);
                result.Add(new WrappedLine
                {
                    Text = seg,
                    StartIndex = start,
                    Length = best - start,
                    Width = _painter.MeasureWidth(font, seg)
                });
                start = best;
            }
            return result;
        }

        private static bool IsAsciiWord(char c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_';
        }

        private void RebuildGlassSurface()
        {
            _lastGlassTick = DateTime.UtcNow;
            if (_glassBg != null) { _glassBg.Dispose(); _glassBg = null; }
            _glassBg = new Bitmap(WinW, WinH, PixelFormat.Format32bppPArgb);
            bool frosted = _cfg.Style == "frosted";
            _sampler.RenderCard(_glassBg, Pad, _cardW, _cardH, _cardX, _cardY, Radius, frosted, _dpiScale, out _avgLuma);
            _isDark = _avgLuma < 0.52;
        }

        private void ComposeAndPresent()
        {
            if (_hwnd == IntPtr.Zero || _glassBg == null) return;
            if (_frameBmp == null || _frameBmp.Width != WinW || _frameBmp.Height != WinH)
            {
                if (_frameBmp != null) _frameBmp.Dispose();
                _frameBmp = new Bitmap(WinW, WinH, PixelFormat.Format32bppPArgb);
            }

            using (var g = Graphics.FromImage(_frameBmp))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(_glassBg, 0, 0);
                g.CompositingMode = CompositingMode.SourceOver;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                DrawHeader(g);
                DrawTodoList(g);
                DrawScrollbar(g);
            }

            PresentLayeredBitmap(_frameBmp);
            if (_editMode != EditMode.None) UpdateImePosition();
        }

        private void DrawHeader(Graphics g)
        {
            Color titleCol = _isDark ? Color.FromArgb(245, 248, 252) : Color.FromArgb(22, 26, 36);
            Color counterCol = _isDark ? Color.FromArgb(212, 220, 232) : Color.FromArgb(72, 82, 98);
            Color shadow = _isDark ? Color.FromArgb(75, 0, 0, 0) : Color.Empty;

            string counter = _data.DoneCount + "/" + _data.Items.Count;
            int counterW = _painter.MeasureWidth(_fontCounter, counter);

            if (_editMode == EditMode.EditTitle)
            {
                string disp = GetDisplayTextWithIme();
                DrawSelectionAndTextSingleLine(g, _frameBmp, disp, _fontTitle, _rcTitleHit, titleCol, shadow);

                // Clean glowing underline beneath title while editing
                Color ulCol = _isDark ? Color.FromArgb(145, 255, 255, 255) : Color.FromArgb(125, 28, 34, 46);
                using (var pen = new Pen(ulCol, Math.Max(1.2f, 1.4f * _dpiScale)))
                    g.DrawLine(pen, _rcTitleHit.Left, _rcTitleHit.Bottom + S(1), _rcTitleHit.Right, _rcTitleHit.Bottom + S(1));
            }
            else
            {
                _painter.DrawTextOver(_frameBmp, _data.Title, _fontTitle, _rcTitleHit, titleCol,
                    Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE | Win32.DT_END_ELLIPSIS, shadow, _isDark ? 1 : 0);
            }

            var rcCounter = new Rectangle(Pad + _cardW - S(22) - counterW - S(4), Pad + S(12), counterW + S(4), S(30));
            _painter.DrawTextOver(_frameBmp, counter, _fontCounter, rcCounter, counterCol,
                Win32.DT_RIGHT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, shadow, _isDark ? 1 : 0);

            if (_windowHovered && _editMode != EditMode.EditTitle)
            {
                DrawHeaderIconButton(g, _rcAddBtn, _hoverHeaderBtn == 0, isAdd: true);
                DrawHeaderIconButton(g, _rcStyleBtn, _hoverHeaderBtn == 1, isAdd: false);
            }
        }

        private void DrawSelectionAndTextSingleLine(Graphics g, Bitmap targetBmp, string disp, IntPtr font, Rectangle rc, Color textCol, Color shadow)
        {
            int selA = Math.Min(_editCaret, _editSelStart);
            int selB = Math.Max(_editCaret, _editSelStart);
            if (selB > selA && string.IsNullOrEmpty(_imeComp))
            {
                int x1 = rc.Left + _painter.MeasureWidth(font, _editText.Substring(0, selA));
                int x2 = rc.Left + _painter.MeasureWidth(font, _editText.Substring(0, selB));
                Color selBg = _isDark ? Color.FromArgb(95, 78, 162, 255) : Color.FromArgb(85, 0, 122, 255);
                using (var b = new SolidBrush(selBg))
                    g.FillRectangle(b, x1, rc.Top + S(3), Math.Max(2, x2 - x1), rc.Height - S(6));
            }

            _painter.DrawTextOver(targetBmp, disp, font, rc, textCol,
                Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, shadow, _isDark ? 1 : 0);

            int caretVisualIdx = Clamp(_editCaret, 0, _editText.Length) + _imeComp.Length;
            int caretX = rc.Left + _painter.MeasureWidth(font, disp.Substring(0, Math.Min(caretVisualIdx, disp.Length)));
            _lastCaretWinX = Math.Min(rc.Right, caretX);
            _lastCaretWinY = rc.Bottom;

            if (!string.IsNullOrEmpty(_imeComp))
            {
                int imeX1 = rc.Left + _painter.MeasureWidth(font, _editText.Substring(0, Clamp(_editCaret, 0, _editText.Length)));
                int imeW = _painter.MeasureWidth(font, _imeComp);
                Color imeUl = _isDark ? Color.FromArgb(190, 130, 195, 255) : Color.FromArgb(190, 0, 110, 235);
                using (var pen = new Pen(imeUl, 1.2f) { DashStyle = DashStyle.Dot })
                    g.DrawLine(pen, imeX1, rc.Bottom - S(3), imeX1 + imeW, rc.Bottom - S(3));
            }

            if (_caretVisible)
            {
                Color caretCol = _isDark ? Color.FromArgb(245, 255, 255, 255) : Color.FromArgb(240, 20, 24, 34);
                using (var pen = new Pen(caretCol, Math.Max(1.4f, 1.5f * _dpiScale)))
                    g.DrawLine(pen, _lastCaretWinX, rc.Top + S(4), _lastCaretWinX, rc.Bottom - S(4));
            }
        }

        private void DrawHeaderIconButton(Graphics g, Rectangle rc, bool hovered, bool isAdd)
        {
            Color pillBg = _isDark
                ? Color.FromArgb(hovered ? 56 : 28, 255, 255, 255)
                : Color.FromArgb(hovered ? 42 : 20, 0, 0, 0);
            Color iconCol = _isDark
                ? Color.FromArgb(hovered ? 248 : 205, 255, 255, 255)
                : Color.FromArgb(hovered ? 245 : 185, 24, 28, 38);

            using (var b = new SolidBrush(pillBg)) g.FillEllipse(b, rc);

            float cx = rc.Left + rc.Width * 0.5f;
            float cy = rc.Top + rc.Height * 0.5f;
            float r = rc.Width * 0.24f;
            using (var pen = new Pen(iconCol, Math.Max(1.3f, 1.4f * _dpiScale)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (isAdd)
                {
                    g.DrawLine(pen, cx - r, cy, cx + r, cy);
                    g.DrawLine(pen, cx, cy - r, cx, cy + r);
                }
                else
                {
                    using (var gp = new GraphicsPath())
                    {
                        float dropH = rc.Height * 0.44f;
                        float dropW = rc.Width * 0.30f;
                        gp.AddBezier(cx, cy - dropH * 0.62f, cx + dropW * 1.15f, cy + dropH * 0.05f, cx + dropW * 0.9f, cy + dropH * 0.65f, cx, cy + dropH * 0.65f);
                        gp.AddBezier(cx, cy + dropH * 0.65f, cx - dropW * 0.9f, cy + dropH * 0.65f, cx - dropW * 1.15f, cy + dropH * 0.05f, cx, cy - dropH * 0.62f);
                        gp.CloseFigure();
                        if (_cfg.Style == "liquid")
                        {
                            using (var fb = new SolidBrush(iconCol)) g.FillPath(fb, gp);
                        }
                        else
                        {
                            g.DrawPath(pen, gp);
                        }
                    }
                }
            }
        }

        private unsafe void DrawTodoList(Graphics g)
        {
            int vw = _cardW, vh = ViewH;
            using (var layer = new Bitmap(vw, vh, PixelFormat.Format32bppPArgb))
            using (var lg = Graphics.FromImage(layer))
            {
                lg.SmoothingMode = SmoothingMode.AntiAlias;
                int scroll = (int)Math.Round(_scrollY);

                Color textNormal = _isDark ? Color.FromArgb(238, 244, 248, 252) : Color.FromArgb(236, 22, 26, 36);
                Color textDone = _isDark ? Color.FromArgb(148, 220, 228, 238) : Color.FromArgb(128, 50, 58, 72);
                Color placeholderCol = _isDark ? Color.FromArgb(110, 220, 230, 242) : Color.FromArgb(115, 56, 66, 82);
                Color strikeCol = _isDark ? Color.FromArgb(195, 232, 238, 246) : Color.FromArgb(165, 50, 58, 72);
                Color dividerCol = _isDark ? Color.FromArgb(26, 255, 255, 255) : Color.FromArgb(24, 0, 0, 0);
                Color activeLineCol = _isDark ? Color.FromArgb(148, 255, 255, 255) : Color.FromArgb(125, 26, 32, 44);
                Color hoverBg = _isDark ? Color.FromArgb(18, 255, 255, 255) : Color.FromArgb(13, 0, 0, 0);
                Color shadow = _isDark ? Color.FromArgb(55, 0, 0, 0) : Color.Empty;

                int lineH = LineH;
                int textX = S(22) + S(16) + S(11);

                // 1. Existing todo rows
                for (int i = 0; i < _rows.Count; i++)
                {
                    var row = _rows[i];
                    int ry = row.Top - scroll;
                    if (ry + row.Height < -S(10) || ry > vh + S(10)) continue;

                    var item = _data.Items[i];
                    bool editingThis = (_editMode == EditMode.EditItem && _editIndex == i);
                    bool isRowHovered = _windowHovered && _hoverRow == i && !editingThis;

                    if (isRowHovered)
                    {
                        var hRc = new Rectangle(S(10), ry + S(2), vw - S(20), row.Height - S(4));
                        using (var gp = RoundedRectPath(hRc, S(9)))
                        using (var b = new SolidBrush(hoverBg))
                            lg.FillPath(b, gp);
                    }

                    var cbRc = new Rectangle(row.CheckboxRect.X, row.CheckboxRect.Y - scroll, row.CheckboxRect.Width, row.CheckboxRect.Height);
                    DrawCheckbox(lg, cbRc, item.Done, isRowHovered && _hoverRowAction == 1);

                    if (editingThis)
                    {
                        DrawEditableRowLines(lg, layer, row, scroll, textX, vw, lineH, textNormal, shadow);
                    }
                    else
                    {
                        Color txtCol = item.Done ? textDone : textNormal;
                        foreach (var ln in row.Lines)
                        {
                            int ly = ln.Y - scroll;
                            var textRc = new Rectangle(textX, ly, vw - textX - S(18), lineH);
                            _painter.DrawTextOver(layer, ln.Text, _fontItem, textRc, txtCol,
                                Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, shadow, _isDark ? 1 : 0);

                            if (item.Done && ln.Width > 0)
                            {
                                float sy = ly + lineH * 0.50f;
                                int maxLineW = Math.Min(ln.Width, vw - textX - S(22));
                                using (var pen = new Pen(strikeCol, Math.Max(1.25f, 1.35f * _dpiScale)))
                                    lg.DrawLine(pen, textX, sy, textX + maxLineW, sy);
                            }
                        }

                        if (isRowHovered)
                        {
                            var editRc = new Rectangle(row.EditBtnRect.X, row.EditBtnRect.Y - scroll, row.EditBtnRect.Width, row.EditBtnRect.Height);
                            var delRc = new Rectangle(row.DeleteBtnRect.X, row.DeleteBtnRect.Y - scroll, row.DeleteBtnRect.Width, row.DeleteBtnRect.Height);
                            DrawRowActionIcon(lg, editRc, _hoverRowAction == 2, isDelete: false);
                            DrawRowActionIcon(lg, delRc, _hoverRowAction == 3, isDelete: true);
                        }
                    }

                    // Horizontal divider line (brightens when editing this row)
                    int divY = ry + row.Height - 1;
                    using (var pen = new Pen(editingThis ? activeLineCol : dividerCol, editingThis ? Math.Max(1.2f, 1.35f * _dpiScale) : 1.0f))
                        lg.DrawLine(pen, S(22), divY, vw - S(22), divY);
                }

                // 2. Inline new-todo horizontal line at the bottom (always ready to click & type!)
                if (_newRow != null)
                {
                    int ry = _newRow.Top - scroll;
                    if (ry + _newRow.Height >= -S(10) && ry <= vh + S(10))
                    {
                        bool editingNew = (_editMode == EditMode.NewItem);
                        bool hoveringNew = _windowHovered && _hoverRow == -1 && !editingNew;

                        if (hoveringNew)
                        {
                            var hRc = new Rectangle(S(10), ry + S(2), vw - S(20), _newRow.Height - S(4));
                            using (var gp = RoundedRectPath(hRc, S(9)))
                            using (var b = new SolidBrush(hoverBg))
                                lg.FillPath(b, gp);
                        }

                        // Subtle "+" or ghost checkbox icon on left
                        var cbRc = new Rectangle(_newRow.CheckboxRect.X, _newRow.CheckboxRect.Y - scroll, _newRow.CheckboxRect.Width, _newRow.CheckboxRect.Height);
                        DrawNewRowIcon(lg, cbRc, editingNew || hoveringNew);

                        if (editingNew)
                        {
                            if (string.IsNullOrEmpty(_editText) && string.IsNullOrEmpty(_imeComp))
                            {
                                var phRc = new Rectangle(textX, _newRow.Lines[0].Y - scroll, vw - textX - S(22), lineH);
                                _painter.DrawTextOver(layer, "输入待办内容，回车添加…", _fontPlaceholder, phRc, placeholderCol,
                                    Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, Color.Empty, 0);
                            }
                            DrawEditableRowLines(lg, layer, _newRow, scroll, textX, vw, lineH, textNormal, shadow);
                        }
                        else
                        {
                            // Clean subtle prompt when empty or hovered; minimal faint line when idle with items
                            string ph = _data.Items.Count == 0 ? "点击此处直接填写待办…" : "添加待办…";
                            Color phCol = (_data.Items.Count == 0 || hoveringNew)
                                ? placeholderCol
                                : (_isDark ? Color.FromArgb(62, 220, 230, 242) : Color.FromArgb(65, 56, 66, 82));
                            var phRc = new Rectangle(textX, _newRow.Lines[0].Y - scroll, vw - textX - S(22), lineH);
                            _painter.DrawTextOver(layer, ph, _fontPlaceholder, phRc, phCol,
                                Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, Color.Empty, 0);
                        }

                        // The inline horizontal writing line (横线)
                        int divY = ry + _newRow.Height - 1;
                        Color lineCol = editingNew
                            ? activeLineCol
                            : (hoveringNew
                                ? (_isDark ? Color.FromArgb(72, 255, 255, 255) : Color.FromArgb(65, 26, 32, 44))
                                : dividerCol);
                        using (var pen = new Pen(lineCol, editingNew ? Math.Max(1.2f, 1.4f * _dpiScale) : 1.0f))
                            lg.DrawLine(pen, S(22), divY, vw - S(22), divY);
                    }
                }

                ApplyEdgeFade(layer, _scrollY > 1 ? S(14) : 0, (_scrollY < MaxScroll - 1) ? S(22) : 0);
                g.DrawImageUnscaled(layer, Pad, ViewTop);
            }
        }

        private void DrawEditableRowLines(Graphics lg, Bitmap layer, TodoRowLayout row, int scroll, int textX, int vw, int lineH, Color textCol, Color shadow)
        {
            int selA = Math.Min(_editCaret, _editSelStart);
            int selB = Math.Max(_editCaret, _editSelStart);
            int caretVisualIdx = Clamp(_editCaret, 0, _editText.Length) + _imeComp.Length;
            int imeStart = Clamp(_editCaret, 0, _editText.Length);
            int imeEnd = imeStart + _imeComp.Length;

            Color selBg = _isDark ? Color.FromArgb(95, 78, 162, 255) : Color.FromArgb(85, 0, 122, 255);
            Color imeUl = _isDark ? Color.FromArgb(195, 130, 195, 255) : Color.FromArgb(195, 0, 110, 235);
            Color caretCol = _isDark ? Color.FromArgb(245, 255, 255, 255) : Color.FromArgb(240, 20, 24, 34);

            bool caretPlaced = false;
            for (int li = 0; li < row.Lines.Count; li++)
            {
                var ln = row.Lines[li];
                int ly = ln.Y - scroll;
                int lnStart = ln.StartIndex;
                int lnEnd = ln.StartIndex + ln.Length;

                // Selection highlight
                if (selB > selA && string.IsNullOrEmpty(_imeComp))
                {
                    int s0 = Math.Max(selA, lnStart), s1 = Math.Min(selB, lnEnd);
                    if (s1 > s0)
                    {
                        int x1 = textX + _painter.MeasureWidth(_fontItem, ln.Text.Substring(0, s0 - lnStart));
                        int x2 = textX + _painter.MeasureWidth(_fontItem, ln.Text.Substring(0, s1 - lnStart));
                        using (var b = new SolidBrush(selBg))
                            lg.FillRectangle(b, x1, ly + S(2), Math.Max(2, x2 - x1), lineH - S(4));
                    }
                }

                // Text
                if (!string.IsNullOrEmpty(ln.Text))
                {
                    var textRc = new Rectangle(textX, ly, vw - textX - S(18), lineH);
                    _painter.DrawTextOver(layer, ln.Text, _fontItem, textRc, textCol,
                        Win32.DT_LEFT | Win32.DT_VCENTER | Win32.DT_SINGLELINE, shadow, _isDark ? 1 : 0);
                }

                // IME pre-edit underline
                if (!string.IsNullOrEmpty(_imeComp))
                {
                    int u0 = Math.Max(imeStart, lnStart), u1 = Math.Min(imeEnd, lnEnd);
                    if (u1 > u0)
                    {
                        int x1 = textX + _painter.MeasureWidth(_fontItem, ln.Text.Substring(0, u0 - lnStart));
                        int x2 = textX + _painter.MeasureWidth(_fontItem, ln.Text.Substring(0, u1 - lnStart));
                        using (var pen = new Pen(imeUl, 1.2f) { DashStyle = DashStyle.Dot })
                            lg.DrawLine(pen, x1, ly + lineH - S(2), x2, ly + lineH - S(2));
                    }
                }

                // Caret position
                bool isLastLine = (li == row.Lines.Count - 1);
                if (!caretPlaced && ((caretVisualIdx >= lnStart && caretVisualIdx < lnEnd) || (isLastLine && caretVisualIdx >= lnStart)))
                {
                    int localIdx = Clamp(caretVisualIdx - lnStart, 0, ln.Text.Length);
                    int cx = textX + _painter.MeasureWidth(_fontItem, ln.Text.Substring(0, localIdx));
                    _lastCaretWinX = Pad + cx;
                    _lastCaretWinY = ViewTop + ly + lineH;
                    caretPlaced = true;

                    if (_caretVisible)
                    {
                        using (var pen = new Pen(caretCol, Math.Max(1.3f, 1.45f * _dpiScale)))
                            lg.DrawLine(pen, cx, ly + S(2), cx, ly + lineH - S(3));
                    }
                }
            }
        }

        private void DrawNewRowIcon(Graphics g, Rectangle rc, bool active)
        {
            Color col = _isDark
                ? Color.FromArgb(active ? 210 : 105, 240, 246, 252)
                : Color.FromArgb(active ? 190 : 95, 32, 38, 50);
            float cx = rc.Left + rc.Width * 0.5f;
            float cy = rc.Top + rc.Height * 0.5f;
            float r = rc.Width * 0.30f;
            using (var pen = new Pen(col, Math.Max(1.3f, 1.45f * _dpiScale)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, cx - r, cy, cx + r, cy);
                g.DrawLine(pen, cx, cy - r, cx, cy + r);
            }
        }

        private void DrawCheckbox(Graphics g, Rectangle rc, bool done, bool hovered)
        {
            float r = S(4.0);
            using (var gp = RoundedRectPath(rc, r))
            {
                if (done)
                {
                    Color fill = _isDark ? Color.FromArgb(245, 255, 255, 255) : Color.FromArgb(232, 26, 32, 44);
                    using (var b = new SolidBrush(fill)) g.FillPath(b, gp);

                    Color checkCol = _isDark ? Color.FromArgb(240, 22, 34, 42) : Color.FromArgb(250, 255, 255, 255);
                    using (var pen = new Pen(checkCol, Math.Max(1.6f, 1.85f * _dpiScale))
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round,
                        LineJoin = LineJoin.Round
                    })
                    {
                        float x1 = rc.Left + rc.Width * 0.24f, y1 = rc.Top + rc.Height * 0.52f;
                        float x2 = rc.Left + rc.Width * 0.43f, y2 = rc.Top + rc.Height * 0.72f;
                        float x3 = rc.Left + rc.Width * 0.77f, y3 = rc.Top + rc.Height * 0.30f;
                        g.DrawLines(pen, new[] { new PointF(x1, y1), new PointF(x2, y2), new PointF(x3, y3) });
                    }
                }
                else
                {
                    if (hovered)
                    {
                        Color hFill = _isDark ? Color.FromArgb(35, 255, 255, 255) : Color.FromArgb(24, 0, 0, 0);
                        using (var b = new SolidBrush(hFill)) g.FillPath(b, gp);
                    }
                    Color stroke = _isDark
                        ? Color.FromArgb(hovered ? 235 : 190, 240, 246, 252)
                        : Color.FromArgb(hovered ? 210 : 155, 32, 38, 50);
                    using (var pen = new Pen(stroke, Math.Max(1.3f, 1.5f * _dpiScale)))
                        g.DrawPath(pen, gp);
                }
            }
        }

        private void DrawRowActionIcon(Graphics g, Rectangle rc, bool hovered, bool isDelete)
        {
            Color bg = _isDark
                ? Color.FromArgb(hovered ? (isDelete ? 110 : 64) : 34, isDelete && hovered ? 235 : 255, isDelete && hovered ? 78 : 255, isDelete && hovered ? 78 : 255)
                : Color.FromArgb(hovered ? (isDelete ? 90 : 42) : 22, isDelete && hovered ? 220 : 0, isDelete && hovered ? 50 : 0, isDelete && hovered ? 50 : 0);
            Color fg = _isDark
                ? Color.FromArgb(hovered ? 250 : 190, 255, 255, 255)
                : Color.FromArgb(hovered ? 245 : 165, 24, 28, 38);

            using (var b = new SolidBrush(bg)) g.FillEllipse(b, rc);

            float cx = rc.Left + rc.Width * 0.5f, cy = rc.Top + rc.Height * 0.5f;
            float r = rc.Width * 0.22f;
            using (var pen = new Pen(fg, Math.Max(1.2f, 1.3f * _dpiScale)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (isDelete)
                {
                    g.DrawLine(pen, cx - r, cy - r, cx + r, cy + r);
                    g.DrawLine(pen, cx + r, cy - r, cx - r, cy + r);
                }
                else
                {
                    g.DrawLine(pen, cx - r * 0.9f, cy + r * 0.9f, cx + r * 0.9f, cy - r * 0.9f);
                    g.DrawLine(pen, cx - r * 0.9f, cy + r * 0.9f, cx - r * 0.3f, cy + r * 0.9f);
                }
            }
        }

        private unsafe void ApplyEdgeFade(Bitmap bmp, int topFade, int bottomFade)
        {
            if (topFade <= 0 && bottomFade <= 0) return;
            int w = bmp.Width, h = bmp.Height;
            var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            int* ptr = (int*)bd.Scan0;
            int stride = bd.Stride / 4;

            for (int y = 0; y < h; y++)
            {
                double factor = 1.0;
                if (topFade > 0 && y < topFade) factor = Math.Min(factor, (double)y / topFade);
                if (bottomFade > 0 && y >= h - bottomFade) factor = Math.Min(factor, (double)(h - 1 - y) / bottomFade);
                if (factor >= 0.999) continue;
                int scale = (int)(factor * 256);
                int* row = ptr + y * stride;
                for (int x = 0; x < w; x++)
                {
                    int c = row[x];
                    if (c == 0) continue;
                    int a = ((c >> 24) & 255) * scale >> 8;
                    int r = ((c >> 16) & 255) * scale >> 8;
                    int gr = ((c >> 8) & 255) * scale >> 8;
                    int b = (c & 255) * scale >> 8;
                    row[x] = (a << 24) | (r << 16) | (gr << 8) | b;
                }
            }
            bmp.UnlockBits(bd);
        }

        private void DrawScrollbar(Graphics g)
        {
            _rcThumb = Rectangle.Empty;
            if (MaxScroll <= 0) return;

            double alpha = Math.Max(_scrollBarAlpha, _draggingThumb ? 1.0 : 0.0);
            if (alpha <= 0.02) return;

            int trackH = Math.Max(20, ViewH - S(12));
            int thumbH = Math.Max(S(28), (int)Math.Round(trackH * ((double)ViewH / _totalContentH)));
            int travel = Math.Max(1, trackH - thumbH);
            int thumbY = ViewTop + S(6) + (int)Math.Round(travel * (_scrollY / MaxScroll));
            int thumbW = Math.Max(3, S(3.5));
            int thumbX = Pad + _cardW - S(7) - thumbW;
            _rcThumb = new Rectangle(thumbX - S(4), thumbY, thumbW + S(8), thumbH);

            int a = (int)(alpha * (_isDark ? 120 : 95));
            Color col = _isDark ? Color.FromArgb(a, 255, 255, 255) : Color.FromArgb(a, 24, 30, 42);
            using (var gp = RoundedRectPath(new Rectangle(thumbX, thumbY, thumbW, thumbH), thumbW * 0.5f))
            using (var b = new SolidBrush(col))
                g.FillPath(b, gp);
        }

        private static GraphicsPath RoundedRectPath(Rectangle rc, float r)
        {
            var gp = new GraphicsPath();
            float d = Math.Min(r * 2f, Math.Min(rc.Width, rc.Height));
            if (d <= 0.5f) { gp.AddRectangle(rc); return gp; }
            gp.AddArc(rc.Left, rc.Top, d, d, 180, 90);
            gp.AddArc(rc.Right - d, rc.Top, d, d, 270, 90);
            gp.AddArc(rc.Right - d, rc.Bottom - d, d, d, 0, 90);
            gp.AddArc(rc.Left, rc.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        private void PresentLayeredBitmap(Bitmap bmp)
        {
            IntPtr screenDc = Win32.GetDC(IntPtr.Zero);
            IntPtr memDc = Win32.CreateCompatibleDC(screenDc);
            IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0));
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

        // ---------- Inline Editing Engine (Direct On-Panel with Native IME) ----------
        private void SetNoActivateStyle(bool noActivate)
        {
            if (_hwnd == IntPtr.Zero) return;
            int ex = Win32.GetWindowLong(_hwnd, Win32.GWL_EXSTYLE);
            if (noActivate) ex |= Win32.WS_EX_NOACTIVATE;
            else ex &= ~Win32.WS_EX_NOACTIVATE;
            Win32.SetWindowLong(_hwnd, Win32.GWL_EXSTYLE, ex);
        }

        private void BeginInlineEdit(EditMode mode, int itemIndex = -1)
        {
            if (_editMode != EditMode.None) CommitInlineEdit(keepAdding: false);

            _editMode = mode;
            _editIndex = itemIndex;
            _imeComp = "";
            if (mode == EditMode.NewItem) _editText = "";
            else if (mode == EditMode.EditItem && itemIndex >= 0 && itemIndex < _data.Items.Count) _editText = _data.Items[itemIndex].Text;
            else if (mode == EditMode.EditTitle) _editText = _data.Title;
            else { _editMode = EditMode.None; return; }

            _editCaret = _editText.Length;
            _editSelStart = (mode == EditMode.EditTitle) ? 0 : _editText.Length;
            _caretVisible = true;

            SetNoActivateStyle(false);
            Win32.SetForegroundWindow(_hwnd);
            Win32.SetFocus(_hwnd);
            PinToBottom();

            RelayoutRows();
            if (mode == EditMode.NewItem)
            {
                _targetScrollY = MaxScroll;
                _scrollY = MaxScroll;
            }
            else if (mode == EditMode.EditItem && itemIndex >= 0 && itemIndex < _rows.Count)
            {
                EnsureRowVisible(_rows[itemIndex]);
            }

            Win32.SetTimer(_hwnd, (IntPtr)TID_CARET, 520, IntPtr.Zero);
            ComposeAndPresent();
        }

        private void CommitInlineEdit(bool keepAdding)
        {
            if (_editMode == EditMode.None) return;

            EditMode prevMode = _editMode;
            int prevIdx = _editIndex;
            string trimmed = (_editText ?? "").Trim();

            _imeComp = "";
            if (prevMode == EditMode.NewItem)
            {
                if (trimmed.Length > 0)
                {
                    _data.Items.Add(new TodoItem { Text = trimmed, Done = false });
                    _data.Save(_dataPath);
                }
                if (keepAdding && trimmed.Length > 0)
                {
                    _editText = "";
                    _editCaret = 0;
                    _editSelStart = 0;
                    _caretVisible = true;
                    RelayoutRows();
                    _targetScrollY = MaxScroll;
                    _scrollY = MaxScroll;
                    ComposeAndPresent();
                    return;
                }
            }
            else if (prevMode == EditMode.EditItem && prevIdx >= 0 && prevIdx < _data.Items.Count)
            {
                if (trimmed.Length == 0) _data.Items.RemoveAt(prevIdx);
                else _data.Items[prevIdx].Text = trimmed;
                _data.Save(_dataPath);
            }
            else if (prevMode == EditMode.EditTitle)
            {
                if (trimmed.Length > 0)
                {
                    _data.Title = trimmed;
                    _data.Save(_dataPath);
                }
            }

            EndInlineEditCore();
        }

        private void CancelInlineEdit()
        {
            if (_editMode == EditMode.None) return;
            EndInlineEditCore();
        }

        private void EndInlineEditCore()
        {
            _editMode = EditMode.None;
            _editIndex = -1;
            _editText = "";
            _imeComp = "";
            _editCaret = 0;
            _editSelStart = 0;
            Win32.KillTimer(_hwnd, (IntPtr)TID_CARET);
            SetNoActivateStyle(true);
            RelayoutRows();
            ComposeAndPresent();
            PinToBottom();
            TrimMemorySoon();
        }

        private void EnsureRowVisible(TodoRowLayout row)
        {
            if (row.Top < _scrollY) { _scrollY = row.Top; _targetScrollY = row.Top; }
            else if (row.Bottom > _scrollY + ViewH)
            {
                double ny = ClampD(row.Bottom - ViewH + S(8), 0, MaxScroll);
                _scrollY = ny; _targetScrollY = ny;
            }
        }

        private void ResetCaretBlink()
        {
            _caretVisible = true;
            if (_editMode != EditMode.None) Win32.SetTimer(_hwnd, (IntPtr)TID_CARET, 520, IntPtr.Zero);
        }

        private void UpdateImePosition()
        {
            try
            {
                IntPtr himc = Win32.ImmGetContext(_hwnd);
                if (himc != IntPtr.Zero)
                {
                    var cf = new Win32.COMPOSITIONFORM
                    {
                        dwStyle = Win32.CFS_POINT,
                        ptCurrentPos = new Win32.POINT { X = _lastCaretWinX, Y = _lastCaretWinY + S(2) }
                    };
                    Win32.ImmSetCompositionWindow(himc, ref cf);
                    Win32.ImmReleaseContext(_hwnd, himc);
                }
            }
            catch { }
        }

        private void DeleteSelectedOrChar(bool forward)
        {
            int a = Math.Min(_editCaret, _editSelStart);
            int b = Math.Max(_editCaret, _editSelStart);
            if (b > a)
            {
                _editText = _editText.Remove(a, b - a);
                _editCaret = a;
                _editSelStart = a;
            }
            else if (!forward && _editCaret > 0)
            {
                _editText = _editText.Remove(_editCaret - 1, 1);
                _editCaret--;
                _editSelStart = _editCaret;
            }
            else if (forward && _editCaret < _editText.Length)
            {
                _editText = _editText.Remove(_editCaret, 1);
            }
        }

        private void InsertTextAtCaret(string ins)
        {
            if (string.IsNullOrEmpty(ins)) return;
            int a = Math.Min(_editCaret, _editSelStart);
            int b = Math.Max(_editCaret, _editSelStart);
            if (b > a)
            {
                _editText = _editText.Remove(a, b - a);
                _editCaret = a;
            }
            _editText = _editText.Insert(_editCaret, ins);
            _editCaret += ins.Length;
            _editSelStart = _editCaret;
        }

        private void HandlePaste()
        {
            try
            {
                if (!Clipboard.ContainsText()) return;
                string clip = Clipboard.GetText();
                if (string.IsNullOrEmpty(clip)) return;

                string[] lines = clip.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                if (_editMode == EditMode.NewItem && lines.Length > 1)
                {
                    // Multi-line paste directly on the inline line adds every non-empty line as a todo!
                    bool addedAny = false;
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string t = (i == 0 ? (_editText + lines[i]) : lines[i]).Trim();
                        if (t.Length > 0)
                        {
                            _data.Items.Add(new TodoItem { Text = t, Done = false });
                            addedAny = true;
                        }
                    }
                    if (addedAny)
                    {
                        _data.Save(_dataPath);
                        _editText = "";
                        _editCaret = 0;
                        _editSelStart = 0;
                        RelayoutRows();
                        _targetScrollY = MaxScroll;
                        _scrollY = MaxScroll;
                        ComposeAndPresent();
                    }
                    return;
                }

                string single = clip.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');
                InsertTextAtCaret(single);
                ResetCaretBlink();
                RelayoutRows();
                if (_editMode == EditMode.NewItem) { _targetScrollY = MaxScroll; _scrollY = MaxScroll; }
                ComposeAndPresent();
            }
            catch { }
        }

        private void HandleInlineKeyDown(int vk)
        {
            bool ctrl = (Win32.GetKeyState(Win32.VK_CONTROL) & 0x8000) != 0;
            bool shift = (Win32.GetKeyState(Win32.VK_SHIFT) & 0x8000) != 0;

            if (vk == Win32.VK_RETURN)
            {
                CommitInlineEdit(keepAdding: (_editMode == EditMode.NewItem));
                return;
            }
            if (vk == Win32.VK_ESCAPE)
            {
                CancelInlineEdit();
                return;
            }
            if (ctrl && vk == 'A')
            {
                _editSelStart = 0;
                _editCaret = _editText.Length;
                ResetCaretBlink();
                ComposeAndPresent();
                return;
            }
            if (ctrl && vk == 'C')
            {
                int a = Math.Min(_editCaret, _editSelStart), b = Math.Max(_editCaret, _editSelStart);
                if (b > a) try { Clipboard.SetText(_editText.Substring(a, b - a)); } catch { }
                return;
            }
            if (ctrl && vk == 'X')
            {
                int a = Math.Min(_editCaret, _editSelStart), b = Math.Max(_editCaret, _editSelStart);
                if (b > a)
                {
                    try { Clipboard.SetText(_editText.Substring(a, b - a)); } catch { }
                    DeleteSelectedOrChar(false);
                    ResetCaretBlink();
                    RelayoutRows();
                    ComposeAndPresent();
                }
                return;
            }
            if (ctrl && vk == 'V')
            {
                HandlePaste();
                return;
            }
            if (vk == Win32.VK_BACK)
            {
                DeleteSelectedOrChar(false);
                ResetCaretBlink();
                RelayoutRows();
                ComposeAndPresent();
                return;
            }
            if (vk == Win32.VK_DELETE)
            {
                DeleteSelectedOrChar(true);
                ResetCaretBlink();
                RelayoutRows();
                ComposeAndPresent();
                return;
            }
            if (vk == Win32.VK_LEFT)
            {
                if (!shift && _editCaret != _editSelStart) _editCaret = Math.Min(_editCaret, _editSelStart);
                else if (_editCaret > 0) _editCaret--;
                if (!shift) _editSelStart = _editCaret;
                ResetCaretBlink();
                ComposeAndPresent();
                return;
            }
            if (vk == Win32.VK_RIGHT)
            {
                if (!shift && _editCaret != _editSelStart) _editCaret = Math.Max(_editCaret, _editSelStart);
                else if (_editCaret < _editText.Length) _editCaret++;
                if (!shift) _editSelStart = _editCaret;
                ResetCaretBlink();
                ComposeAndPresent();
                return;
            }
            if (vk == Win32.VK_HOME)
            {
                _editCaret = 0;
                if (!shift) _editSelStart = 0;
                ResetCaretBlink();
                ComposeAndPresent();
                return;
            }
            if (vk == Win32.VK_END)
            {
                _editCaret = _editText.Length;
                if (!shift) _editSelStart = _editCaret;
                ResetCaretBlink();
                ComposeAndPresent();
                return;
            }
        }

        private void HandleInlineChar(char ch)
        {
            if (ch < 32) return; // ignore control chars (handled in KeyDown)
            InsertTextAtCaret(ch.ToString());
            ResetCaretBlink();
            RelayoutRows();
            if (_editMode == EditMode.NewItem)
            {
                _targetScrollY = MaxScroll;
                _scrollY = MaxScroll;
            }
            ComposeAndPresent();
        }

        // ---------- Hit Testing ----------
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

        private int HitTestHeaderBtn(int x, int y)
        {
            if (!_windowHovered || _editMode == EditMode.EditTitle) return -1;
            if (_rcAddBtn.Contains(x, y)) return 0;
            if (_rcStyleBtn.Contains(x, y)) return 1;
            return -1;
        }

        private void HitTestRow(int x, int y, out int rowIdx, out int action)
        {
            rowIdx = -2; action = 0;
            if (x < Pad || x > Pad + _cardW || y < ViewTop || y > ViewTop + ViewH) return;

            int lx = x - Pad;
            int docY = (y - ViewTop) + (int)Math.Round(_scrollY);
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (docY >= r.Top && docY < r.Bottom)
                {
                    rowIdx = i;
                    var cbHit = Rectangle.Inflate(r.CheckboxRect, S(6), S(6));
                    if (r.DeleteBtnRect.Contains(lx, docY)) action = 3;
                    else if (r.EditBtnRect.Contains(lx, docY)) action = 2;
                    else if (cbHit.Contains(lx, docY)) action = 1;
                    else action = 0;
                    return;
                }
            }

            if (_newRow != null && docY >= _newRow.Top && docY < _newRow.Bottom + S(24))
            {
                rowIdx = -1;
                action = 0;
            }
        }

        private IntPtr CursorForResizeZone(int zone)
        {
            if (zone == 5 || zone == 10) return _curSizeNWSE;
            if (zone == 6 || zone == 9) return _curSizeNESW;
            if ((zone & 3) != 0) return _curSizeWE;
            if ((zone & 12) != 0) return _curSizeNS;
            return _curArrow;
        }

        // ---------- Todo Actions ----------
        private void ToggleTodo(int index)
        {
            if (index < 0 || index >= _data.Items.Count) return;
            _data.Items[index].Done = !_data.Items[index].Done;
            _data.Save(_dataPath);
            UpdateHeaderButtons();
            ComposeAndPresent();
        }

        private void DeleteTodo(int index)
        {
            if (index < 0 || index >= _data.Items.Count) return;
            _data.Items.RemoveAt(index);
            _data.Save(_dataPath);
            _hoverRow = -2;
            RelayoutRows();
            ComposeAndPresent();
        }

        private void MoveTodo(int index, int delta)
        {
            int target = index + delta;
            if (index < 0 || index >= _data.Items.Count || target < 0 || target >= _data.Items.Count) return;
            var tmp = _data.Items[index];
            _data.Items[index] = _data.Items[target];
            _data.Items[target] = tmp;
            _data.Save(_dataPath);
            RelayoutRows();
            ComposeAndPresent();
        }

        private void ResetAllChecks()
        {
            for (int i = 0; i < _data.Items.Count; i++) _data.Items[i].Done = false;
            _data.LastResetDate = DateTime.Now.ToString("yyyy-MM-dd");
            _data.Save(_dataPath);
            UpdateHeaderButtons();
            ComposeAndPresent();
        }

        private void ClearCompleted()
        {
            _data.Items.RemoveAll(it => it.Done);
            _data.Save(_dataPath);
            RelayoutRows();
            ComposeAndPresent();
        }

        private void CheckDailyReset(bool redraw)
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (_cfg.DailyReset && _data.LastResetDate != today)
            {
                for (int i = 0; i < _data.Items.Count; i++) _data.Items[i].Done = false;
                _data.LastResetDate = today;
                _data.Save(_dataPath);
                if (redraw)
                {
                    UpdateHeaderButtons();
                    ComposeAndPresent();
                }
            }
        }

        private void ToggleStyle()
        {
            _cfg.Style = _cfg.Style == "frosted" ? "liquid" : "frosted";
            SaveSettings();
            RebuildGlassSurface();
            ComposeAndPresent();
            TrimMemorySoon();
        }

        private void SetStyle(string style)
        {
            if (_cfg.Style == style) return;
            _cfg.Style = style;
            SaveSettings();
            RebuildGlassSurface();
            ComposeAndPresent();
            TrimMemorySoon();
        }

        private void SetFontSize(int size)
        {
            size = Clamp(size, 12, 22);
            if (_cfg.FontSize == size) return;
            _cfg.FontSize = size;
            SaveSettings();
            RebuildFonts();
            RelayoutRows();
            ComposeAndPresent();
            TrimMemorySoon();
        }

        private void ToggleAutostart()
        {
            _cfg.Autostart = !_cfg.Autostart;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(AutostartRegKey, true))
                {
                    if (k != null)
                    {
                        if (_cfg.Autostart) k.SetValue(AutostartAppName, "\"" + Application.ExecutablePath + "\"");
                        else k.DeleteValue(AutostartAppName, false);
                    }
                }
            }
            catch { }
            SaveSettings();
        }

        private void ResetPositionAndSize()
        {
            _cardW = S(360);
            _cardH = S(430);
            Win32.RECT wa = new Win32.RECT();
            Win32.SystemParametersInfo(Win32.SPI_GETWORKAREA, 0, ref wa, 0);
            int rightEdge = wa.Right > 0 ? wa.Right : _screenW;
            _cardX = Math.Max(S(24), rightEdge - _cardW - S(420));
            _cardY = (wa.Top >= 0 ? wa.Top : 0) + S(56);
            ClampCardToScreen();
            RelayoutRows();
            RebuildGlassSurface();
            ComposeAndPresent();
            SaveSettings();
            PinToBottom();
        }

        // ---------- Context Menu & Tray ----------
        private void ShowContextMenu(int screenX, int screenY, int targetRow = -1)
        {
            if (_editMode != EditMode.None) CommitInlineEdit(keepAdding: false);

            IntPtr menu = Win32.CreatePopupMenu();
            if (targetRow >= 0 && targetRow < _data.Items.Count)
            {
                Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)201, "原位编辑此项");
                Win32.AppendMenu(menu, targetRow > 0 ? Win32.MF_STRING : Win32.MF_GRAYED, (IntPtr)202, "上移此项");
                Win32.AppendMenu(menu, targetRow < _data.Items.Count - 1 ? Win32.MF_STRING : Win32.MF_GRAYED, (IntPtr)203, "下移此项");
                Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)204, "删除此项");
                Win32.AppendMenu(menu, Win32.MF_SEPARATOR, IntPtr.Zero, null);
            }

            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)101, "＋ 在面板填写新待办");
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)103, "修改清单标题");
            Win32.AppendMenu(menu, Win32.MF_SEPARATOR, IntPtr.Zero, null);

            Win32.AppendMenu(menu, _data.DoneCount > 0 ? Win32.MF_STRING : Win32.MF_GRAYED, (IntPtr)104, "重置全部勾选");
            Win32.AppendMenu(menu, _data.DoneCount > 0 ? Win32.MF_STRING : Win32.MF_GRAYED, (IntPtr)105, "清除已完成项");
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.DailyReset ? Win32.MF_CHECKED : 0), (IntPtr)106, "每日零点自动重置勾选");
            Win32.AppendMenu(menu, Win32.MF_SEPARATOR, IntPtr.Zero, null);

            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.Style == "frosted" ? Win32.MF_CHECKED : 0), (IntPtr)110, "磨砂玻璃（Mac 风格）");
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.Style == "liquid" ? Win32.MF_CHECKED : 0), (IntPtr)111, "液态玻璃（折射风格）");
            Win32.AppendMenu(menu, Win32.MF_SEPARATOR, IntPtr.Zero, null);

            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.FontSize <= 13 ? Win32.MF_CHECKED : 0), (IntPtr)120, "字号：小");
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.FontSize >= 14 && _cfg.FontSize <= 16 ? Win32.MF_CHECKED : 0), (IntPtr)121, "字号：中（默认）");
            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.FontSize >= 17 ? Win32.MF_CHECKED : 0), (IntPtr)122, "字号：大");
            Win32.AppendMenu(menu, Win32.MF_SEPARATOR, IntPtr.Zero, null);

            Win32.AppendMenu(menu, Win32.MF_STRING | (_cfg.Autostart ? Win32.MF_CHECKED : 0), (IntPtr)130, "开机自启");
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)131, "重置位置与大小");
            Win32.AppendMenu(menu, Win32.MF_STRING, (IntPtr)199, "退出");

            Win32.SetForegroundWindow(_hwnd);
            int cmd = Win32.TrackPopupMenuEx(menu, Win32.TPM_RETURNCMD | Win32.TPM_RIGHTBUTTON, screenX, screenY, _hwnd, IntPtr.Zero);
            Win32.DestroyMenu(menu);
            PinToBottom();

            switch (cmd)
            {
                case 201: BeginInlineEdit(EditMode.EditItem, targetRow); break;
                case 202: MoveTodo(targetRow, -1); break;
                case 203: MoveTodo(targetRow, 1); break;
                case 204: DeleteTodo(targetRow); break;
                case 101: BeginInlineEdit(EditMode.NewItem); break;
                case 103: BeginInlineEdit(EditMode.EditTitle); break;
                case 104: ResetAllChecks(); break;
                case 105: ClearCompleted(); break;
                case 106:
                    _cfg.DailyReset = !_cfg.DailyReset;
                    SaveSettings();
                    break;
                case 110: SetStyle("frosted"); break;
                case 111: SetStyle("liquid"); break;
                case 120: SetFontSize(13); break;
                case 121: SetFontSize(15); break;
                case 122: SetFontSize(18); break;
                case 130: ToggleAutostart(); break;
                case 131: ResetPositionAndSize(); break;
                case 199: Win32.DestroyWindow(_hwnd); break;
            }
        }

        private void AddTrayIcon()
        {
            try
            {
                using (var bmp = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var gp = RoundedRectPath(new Rectangle(2, 2, 28, 28), 8))
                    using (var br = new LinearGradientBrush(new Point(0, 0), new Point(32, 32), Color.FromArgb(46, 130, 146), Color.FromArgb(24, 52, 68)))
                        g.FillPath(br, gp);
                    using (var pen = new Pen(Color.White, 2.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        g.DrawLines(pen, new[] { new PointF(9, 16.5f), new PointF(14, 21.5f), new PointF(23.5f, 11) });
                    _trayIcon = bmp.GetHicon();
                }

                var nid = new Win32.NOTIFYICONDATA
                {
                    cbSize = Marshal.SizeOf(typeof(Win32.NOTIFYICONDATA)),
                    hWnd = _hwnd,
                    uID = 1,
                    uFlags = Win32.NIF_MESSAGE | Win32.NIF_ICON | Win32.NIF_TIP,
                    uCallbackMessage = Win32.WM_TRAY,
                    hIcon = _trayIcon,
                    szTip = "桌面待办组件（右键管理）"
                };
                _trayAdded = Win32.Shell_NotifyIcon(Win32.NIM_ADD, ref nid);
            }
            catch { }
        }

        private void RemoveTrayIcon()
        {
            if (_trayAdded)
            {
                var nid = new Win32.NOTIFYICONDATA { cbSize = Marshal.SizeOf(typeof(Win32.NOTIFYICONDATA)), hWnd = _hwnd, uID = 1 };
                Win32.Shell_NotifyIcon(Win32.NIM_DELETE, ref nid);
                _trayAdded = false;
            }
            if (_trayIcon != IntPtr.Zero) { Win32.DestroyIcon(_trayIcon); _trayIcon = IntPtr.Zero; }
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

        private void TrimMemorySoon()
        {
            if (_hwnd != IntPtr.Zero) Win32.SetTimer(_hwnd, (IntPtr)TID_TRIM, 1500, IntPtr.Zero);
        }

        // ---------- Window Procedure ----------
        private IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case Win32.WM_MOUSEACTIVATE:
                    return (IntPtr)(_editMode != EditMode.None ? Win32.MA_ACTIVATE : Win32.MA_NOACTIVATE);

                case Win32.WM_WINDOWPOSCHANGING:
                    {
                        var wp = (Win32.WINDOWPOS)Marshal.PtrToStructure(lParam, typeof(Win32.WINDOWPOS));
                        wp.hwndInsertAfter = Win32.HWND_BOTTOM;
                        wp.flags &= ~Win32.SWP_NOZORDER;
                        Marshal.StructureToPtr(wp, lParam, true);
                        return IntPtr.Zero;
                    }

                case Win32.WM_KILLFOCUS:
                    if (_editMode != EditMode.None) CommitInlineEdit(keepAdding: false);
                    return IntPtr.Zero;

                case Win32.WM_KEYDOWN:
                    if (_editMode != EditMode.None)
                    {
                        HandleInlineKeyDown((int)wParam);
                        return IntPtr.Zero;
                    }
                    break;

                case Win32.WM_CHAR:
                    if (_editMode != EditMode.None)
                    {
                        HandleInlineChar((char)wParam);
                        return IntPtr.Zero;
                    }
                    break;

                case Win32.WM_IME_STARTCOMPOSITION:
                    if (_editMode != EditMode.None)
                    {
                        UpdateImePosition();
                        return IntPtr.Zero;
                    }
                    break;

                case Win32.WM_IME_COMPOSITION:
                    if (_editMode != EditMode.None)
                    {
                        int flags = (int)lParam;
                        if ((flags & Win32.GCS_RESULTSTR) != 0)
                        {
                            _imeComp = "";
                        }
                        else if ((flags & Win32.GCS_COMPSTR) != 0)
                        {
                            IntPtr himc = Win32.ImmGetContext(hwnd);
                            if (himc != IntPtr.Zero)
                            {
                                int len = Win32.ImmGetCompositionStringW(himc, Win32.GCS_COMPSTR, null, 0);
                                if (len > 0)
                                {
                                    byte[] buf = new byte[len];
                                    Win32.ImmGetCompositionStringW(himc, Win32.GCS_COMPSTR, buf, len);
                                    _imeComp = Encoding.Unicode.GetString(buf);
                                }
                                else _imeComp = "";
                                Win32.ImmReleaseContext(hwnd, himc);
                            }
                            RelayoutRows();
                            ComposeAndPresent();
                        }
                        // Let DefWindowProc translate GCS_RESULTSTR into WM_CHAR cleanly
                        return Win32.DefWindowProc(hwnd, msg, wParam, lParam);
                    }
                    break;

                case Win32.WM_IME_ENDCOMPOSITION:
                    if (_editMode != EditMode.None)
                    {
                        _imeComp = "";
                        RelayoutRows();
                        ComposeAndPresent();
                        return IntPtr.Zero;
                    }
                    break;

                case Win32.WM_LBUTTONDBLCLK:
                    {
                        int x = (short)((int)lParam & 0xFFFF), y = (short)(((int)lParam >> 16) & 0xFFFF);
                        if (HitTestHeaderBtn(x, y) >= 0) return IntPtr.Zero;
                        if (_rcTitleHit.Contains(x, y))
                        {
                            BeginInlineEdit(EditMode.EditTitle);
                            return IntPtr.Zero;
                        }
                        int rIdx, act;
                        HitTestRow(x, y, out rIdx, out act);
                        if (rIdx >= 0 && act != 1)
                        {
                            BeginInlineEdit(EditMode.EditItem, rIdx);
                        }
                        else if (rIdx == -1)
                        {
                            BeginInlineEdit(EditMode.NewItem);
                        }
                        return IntPtr.Zero;
                    }

                case Win32.WM_LBUTTONDOWN:
                    {
                        int x = (short)((int)lParam & 0xFFFF), y = (short)(((int)lParam >> 16) & 0xFFFF);

                        int hBtn = HitTestHeaderBtn(x, y);
                        if (hBtn == 0) { BeginInlineEdit(EditMode.NewItem); return IntPtr.Zero; }
                        if (hBtn == 1) { ToggleStyle(); return IntPtr.Zero; }

                        if (!_rcThumb.IsEmpty && _rcThumb.Contains(x, y) && MaxScroll > 0)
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
                            if (_editMode != EditMode.None) CommitInlineEdit(keepAdding: false);
                            Win32.POINT pt; Win32.GetCursorPos(out pt);
                            _resizeZone = rz;
                            _dragStartMouseX = pt.X; _dragStartMouseY = pt.Y;
                            _dragStartCardX = _cardX; _dragStartCardY = _cardY;
                            _dragStartCardW = _cardW; _dragStartCardH = _cardH;
                            Win32.SetCapture(hwnd);
                            return IntPtr.Zero;
                        }

                        // If clicking inside currently active title edit, keep editing
                        if (_editMode == EditMode.EditTitle && _rcTitleHit.Contains(x, y))
                        {
                            _editCaret = _editText.Length;
                            _editSelStart = _editCaret;
                            ResetCaretBlink();
                            ComposeAndPresent();
                            return IntPtr.Zero;
                        }

                        int rIdx, act;
                        HitTestRow(x, y, out rIdx, out act);

                        // Clicking on the inline new-todo horizontal line
                        if (rIdx == -1)
                        {
                            if (_editMode != EditMode.NewItem) BeginInlineEdit(EditMode.NewItem);
                            else { _editCaret = _editText.Length; _editSelStart = _editCaret; ResetCaretBlink(); ComposeAndPresent(); }
                            return IntPtr.Zero;
                        }

                        // Clicking on an existing todo row
                        if (rIdx >= 0)
                        {
                            if (_editMode == EditMode.EditItem && _editIndex == rIdx && act != 1)
                            {
                                _editCaret = _editText.Length;
                                _editSelStart = _editCaret;
                                ResetCaretBlink();
                                ComposeAndPresent();
                                return IntPtr.Zero;
                            }
                            if (_editMode != EditMode.None) CommitInlineEdit(keepAdding: false);

                            if (act == 3) { DeleteTodo(rIdx); return IntPtr.Zero; }
                            if (act == 2) { BeginInlineEdit(EditMode.EditItem, rIdx); return IntPtr.Zero; }
                            ToggleTodo(rIdx);
                            return IntPtr.Zero;
                        }

                        if (_editMode != EditMode.None) CommitInlineEdit(keepAdding: false);

                        // Drag header or empty card area to move window
                        bool inCard = x >= Pad && x <= Pad + _cardW && y >= Pad && y <= Pad + _cardH;
                        if (inCard)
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
                            int trackH = Math.Max(20, ViewH - S(12));
                            int thumbH = Math.Max(S(28), (int)Math.Round(trackH * ((double)ViewH / _totalContentH)));
                            int travel = Math.Max(1, trackH - thumbH);
                            double ratio = (double)(pt.Y - _thumbDragStartY) / travel;
                            _scrollY = ClampD(_thumbDragStartScroll + ratio * MaxScroll, 0, MaxScroll);
                            _targetScrollY = _scrollY;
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
                                if (wChanged) RelayoutRows(); else UpdateHeaderButtons();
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
                        int hBtn = HitTestHeaderBtn(x, y);
                        int rIdx, act;
                        HitTestRow(x, y, out rIdx, out act);
                        int rz = (hBtn >= 0) ? 0 : HitTestResizeZone(x, y);

                        IntPtr cur = _curArrow;
                        if (rz != 0) cur = CursorForResizeZone(rz);
                        else if (hBtn >= 0) cur = _curHand;
                        else if (rIdx == -1 || (_editMode == EditMode.EditItem && _editIndex == rIdx && act != 1) || (_editMode == EditMode.EditTitle && _rcTitleHit.Contains(x, y)))
                            cur = _curIBeam;
                        else if (rIdx >= 0) cur = _curHand;
                        Win32.SetCursor(cur);

                        if (hBtn != _hoverHeaderBtn) { _hoverHeaderBtn = hBtn; needRedraw = true; }
                        if (rIdx != _hoverRow || act != _hoverRowAction) { _hoverRow = rIdx; _hoverRowAction = act; needRedraw = true; }
                        if (needRedraw) ComposeAndPresent();
                        return IntPtr.Zero;
                    }

                case Win32.WM_MOUSELEAVE:
                    _mouseTracking = false;
                    if (!_draggingWin && !_draggingThumb && _resizeZone == 0)
                    {
                        _windowHovered = false;
                        _hoverHeaderBtn = -1;
                        _hoverRow = -2;
                        _hoverRowAction = 0;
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
                        RelayoutRows();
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
                        int x = (short)((int)lParam & 0xFFFF), y = (short)(((int)lParam >> 16) & 0xFFFF);
                        int rIdx, act;
                        HitTestRow(x, y, out rIdx, out act);
                        Win32.POINT pt; Win32.GetCursorPos(out pt);
                        ShowContextMenu(pt.X, pt.Y, rIdx >= 0 ? rIdx : -1);
                        return IntPtr.Zero;
                    }

                case Win32.WM_MOUSEWHEEL:
                    {
                        short delta = (short)(((long)wParam >> 16) & 0xFFFF);
                        int keys = (int)((long)wParam & 0xFFFF);
                        if ((keys & 0x0008) != 0)
                        {
                            SetFontSize(_cfg.FontSize + (delta > 0 ? 1 : -1));
                            return IntPtr.Zero;
                        }
                        if (MaxScroll > 0)
                        {
                            double step = S(68) * (delta / 120.0);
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
                        if (id == TID_CARET)
                        {
                            if (_editMode != EditMode.None)
                            {
                                _caretVisible = !_caretVisible;
                                ComposeAndPresent();
                            }
                            else Win32.KillTimer(hwnd, (IntPtr)TID_CARET);
                        }
                        else if (id == TID_ANIM)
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

                            if (!_draggingThumb && (DateTime.UtcNow - _lastScrollTick).TotalMilliseconds > 850)
                            {
                                if (_scrollBarAlpha > 0)
                                {
                                    _scrollBarAlpha = Math.Max(0, _scrollBarAlpha - 0.08);
                                    changed = true;
                                }
                            }

                            if (changed) ComposeAndPresent();
                            else if (Math.Abs(_targetScrollY - _scrollY) <= 0.35 && _scrollBarAlpha <= 0)
                            {
                                Win32.KillTimer(hwnd, (IntPtr)TID_ANIM);
                                _animRunning = false;
                            }
                        }
                        else if (id == TID_WATCH)
                        {
                            CheckDailyReset(true);
                            if (_sampler.HasChanged())
                            {
                                _sampler.Reload(_screenW, _screenH);
                                RebuildGlassSurface();
                                ComposeAndPresent();
                                TrimMemorySoon();
                            }
                        }
                        else if (id == TID_TRIM)
                        {
                            Win32.KillTimer(hwnd, (IntPtr)TID_TRIM);
                            try { Win32.SetProcessWorkingSetSize(System.Diagnostics.Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1)); } catch { }
                        }
                        return IntPtr.Zero;
                    }

                case Win32.WM_SETTINGCHANGE:
                    if ((int)wParam == Win32.SPI_SETDESKWALLPAPER || _sampler.HasChanged())
                    {
                        _sampler.Reload(_screenW, _screenH);
                        RebuildGlassSurface();
                        ComposeAndPresent();
                    }
                    return IntPtr.Zero;

                case Win32.WM_DISPLAYCHANGE:
                case Win32.WM_POWERBROADCAST:
                    if (msg == Win32.WM_DISPLAYCHANGE || (int)wParam == Win32.PBT_APMRESUMEAUTOMATIC)
                    {
                        _screenW = Win32.GetSystemMetrics(Win32.SM_CXSCREEN);
                        _screenH = Win32.GetSystemMetrics(Win32.SM_CYSCREEN);
                        ClampCardToScreen();
                        _sampler.Reload(_screenW, _screenH);
                        RebuildGlassSurface();
                        ComposeAndPresent();
                        PinToBottom();
                    }
                    return IntPtr.Zero;

                case Win32.WM_TRAY:
                    if ((int)lParam == Win32.WM_RBUTTONUP || (int)lParam == Win32.WM_LBUTTONUP)
                    {
                        Win32.POINT pt; Win32.GetCursorPos(out pt);
                        ShowContextMenu(pt.X, pt.Y, -1);
                    }
                    return IntPtr.Zero;

                case Win32.WM_CLOSE:
                    Win32.DestroyWindow(hwnd);
                    return IntPtr.Zero;

                case Win32.WM_DESTROY:
                    if (_editMode != EditMode.None) CommitInlineEdit(keepAdding: false);
                    SaveSettings();
                    RemoveTrayIcon();
                    Win32.PostQuitMessage(0);
                    return IntPtr.Zero;
            }
            return Win32.DefWindowProc(hwnd, msg, wParam, lParam);
        }

        private static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
        private static double ClampD(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }

        public void Dispose()
        {
            RemoveTrayIcon();
            DeleteFont(ref _fontTitle);
            DeleteFont(ref _fontCounter);
            DeleteFont(ref _fontItem);
            DeleteFont(ref _fontPlaceholder);
            if (_glassBg != null) { _glassBg.Dispose(); _glassBg = null; }
            if (_frameBmp != null) { _frameBmp.Dispose(); _frameBmp = null; }
            _painter.Dispose();
        }
    }

    internal static class Program
    {
        [STAThread]
        public static void Main()
        {
            bool created;
            using (var mutex = new Mutex(true, "MacGlassDesktopTodoWidget_SingleInstance_v2", out created))
            {
                if (!created) return;
                using (var app = new TodoWidgetApp())
                {
                    app.Run();
                }
            }
        }
    }
}
