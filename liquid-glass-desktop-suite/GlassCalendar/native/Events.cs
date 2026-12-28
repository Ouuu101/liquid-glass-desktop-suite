using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace GlassCalendar
{
    internal sealed class EventItem
    {
        public string Time = "";
        public string Title = "";
        public string Note = "";
    }

    internal sealed class EventStore
    {
        private readonly Dictionary<string, List<EventItem>> _map = new Dictionary<string, List<EventItem>>();

        private static string FilePath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "GlassCalendar", "events.tsv");
            }
        }

        public void Load()
        {
            _map.Clear();
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var p = line.Split('\t');
                    if (p.Length < 3) continue;
                    List<EventItem> list;
                    if (!_map.TryGetValue(p[0], out list)) { list = new List<EventItem>(); _map[p[0]] = list; }
                    list.Add(new EventItem { Time = p[1], Title = p[2], Note = p.Length > 3 ? p[3] : "" });
                }
            }
            catch { }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var sb = new StringBuilder();
                foreach (var kv in _map)
                {
                    foreach (var ev in kv.Value)
                    {
                        sb.Append(kv.Key).Append('\t')
                          .Append(Clean(ev.Time)).Append('\t')
                          .Append(Clean(ev.Title)).Append('\t')
                          .Append(Clean(ev.Note)).AppendLine();
                    }
                }
                File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private static string Clean(string s)
        {
            return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        public List<EventItem> Get(DateTime d)
        {
            List<EventItem> list;
            return _map.TryGetValue(d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), out list) ? list : null;
        }

        public int Count(DateTime d)
        {
            var list = Get(d);
            return list == null ? 0 : list.Count;
        }

        public void Add(DateTime d, string time, string title, string note)
        {
            if (string.IsNullOrWhiteSpace(title)) return;
            string k = d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            List<EventItem> list;
            if (!_map.TryGetValue(k, out list)) { list = new List<EventItem>(); _map[k] = list; }
            list.Add(new EventItem { Time = Clean(time), Title = Clean(title), Note = Clean(note) });
            list.Sort((a, b) => string.CompareOrdinal(a.Time, b.Time));
            Save();
        }

        public void RemoveAt(DateTime d, int index)
        {
            string k = d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            List<EventItem> list;
            if (!_map.TryGetValue(k, out list) || index < 0 || index >= list.Count) return;
            list.RemoveAt(index);
            if (list.Count == 0) _map.Remove(k);
            Save();
        }
    }

    // 极轻量原生 Win32 添加日程弹窗（零 WinForms / WPF 依赖）
    internal static class EventDialog
    {
        private const int WS_CHILD = 0x40000000;
        private const int WS_VISIBLE = 0x10000000;
        private const int WS_TABSTOP = 0x00010000;
        private const int WS_BORDER = 0x00800000;
        private const int WS_CAPTION = 0x00C00000;
        private const int WS_SYSMENU = 0x00080000;
        private const int WS_EX_DLGMODALFRAME = 0x00000001;
        private const int WS_EX_TOPMOST = 0x00000008;
        private const int ES_AUTOHSCROLL = 0x0080;
        private const int BS_DEFPUSHBUTTON = 0x0001;
        private const int WM_SETFONT = 0x0030;
        private const int WM_COMMAND = 0x0111;
        private const int ID_OK = 1, ID_CANCEL = 2;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")]
        private static extern IntPtr SetFocus(IntPtr h);
        [DllImport("user32.dll")]
        private static extern bool EnableWindow(IntPtr h, bool enable);
        [DllImport("user32.dll")]
        private static extern bool IsDialogMessage(IntPtr hDlg, ref Win32.MSG msg);

        private static bool _registered = false;
        private static bool _done, _accepted;
        private static IntPtr _hDlg, _hTime, _hTitle, _hNote;
        private static string _outTime, _outTitle, _outNote;
        private static Win32.WndProc _procKeep;

        public static bool Show(IntPtr owner, DateTime date, int anchorX, int anchorY, out string time, out string title, out string note)
        {
            time = title = note = "";
            IntPtr hInst = Win32.GetModuleHandle(null);
            if (!_registered)
            {
                _procKeep = DlgProc;
                var wc = new Win32.WNDCLASSEX
                {
                    cbSize = (uint)Marshal.SizeOf(typeof(Win32.WNDCLASSEX)),
                    lpfnWndProc = _procKeep,
                    hInstance = hInst,
                    hCursor = Win32.LoadCursor(IntPtr.Zero, 32512),
                    hbrBackground = (IntPtr)16, // COLOR_BTNFACE + 1
                    lpszClassName = "GlassCalAddEventDlg"
                };
                Win32.RegisterClassEx(ref wc);
                _registered = true;
            }

            int dw = 300, dh = 212;
            int sw = Win32.GetSystemMetrics(Win32.SM_CXSCREEN), sh = Win32.GetSystemMetrics(Win32.SM_CYSCREEN);
            int x = Math.Max(20, Math.Min(sw - dw - 20, anchorX - dw / 2));
            int y = Math.Max(20, Math.Min(sh - dh - 40, anchorY - dh / 2));

            _done = false; _accepted = false;
            _outTime = _outTitle = _outNote = "";

            string caption = "Add Event · " + date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
            _hDlg = Win32.CreateWindowEx(WS_EX_DLGMODALFRAME | WS_EX_TOPMOST, "GlassCalAddEventDlg", caption,
                WS_CAPTION | WS_SYSMENU | WS_VISIBLE, x, y, dw, dh, owner, IntPtr.Zero, hInst, IntPtr.Zero);

            IntPtr font = Win32.CreateFont(-14, 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, Win32.ANTIALIASED_QUALITY, 0, "Segoe UI");

            AddLabel(_hDlg, hInst, font, "Time", 16, 16, 52, 22);
            _hTime = AddEdit(_hDlg, hInst, font, DateTime.Now.ToString("HH:00"), 74, 14, 196, 24);

            AddLabel(_hDlg, hInst, font, "Title", 16, 52, 52, 22);
            _hTitle = AddEdit(_hDlg, hInst, font, "", 74, 50, 196, 24);

            AddLabel(_hDlg, hInst, font, "Place", 16, 88, 52, 22);
            _hNote = AddEdit(_hDlg, hInst, font, "", 74, 86, 196, 24);

            IntPtr bOk = Win32.CreateWindowEx(0, "BUTTON", "Add", WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_DEFPUSHBUTTON,
                114, 130, 74, 28, _hDlg, (IntPtr)ID_OK, hInst, IntPtr.Zero);
            SendMessage(bOk, WM_SETFONT, font, (IntPtr)1);

            IntPtr bCancel = Win32.CreateWindowEx(0, "BUTTON", "Cancel", WS_CHILD | WS_VISIBLE | WS_TABSTOP,
                196, 130, 74, 28, _hDlg, (IntPtr)ID_CANCEL, hInst, IntPtr.Zero);
            SendMessage(bCancel, WM_SETFONT, font, (IntPtr)1);

            if (owner != IntPtr.Zero) EnableWindow(owner, false);
            Win32.SetForegroundWindow(_hDlg);
            SetFocus(_hTitle);

            Win32.MSG msg;
            while (!_done && Win32.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (IsDialogMessage(_hDlg, ref msg)) continue;
                Win32.TranslateMessage(ref msg);
                Win32.DispatchMessage(ref msg);
            }

            if (owner != IntPtr.Zero) EnableWindow(owner, true);
            Win32.DestroyWindow(_hDlg);
            Win32.DeleteObject(font);
            _hDlg = IntPtr.Zero;

            if (_accepted) { time = _outTime; title = _outTitle; note = _outNote; }
            return _accepted;
        }

        private static void AddLabel(IntPtr p, IntPtr hInst, IntPtr font, string text, int x, int y, int w, int h)
        {
            IntPtr c = Win32.CreateWindowEx(0, "STATIC", text, WS_CHILD | WS_VISIBLE, x, y, w, h, p, IntPtr.Zero, hInst, IntPtr.Zero);
            SendMessage(c, WM_SETFONT, font, (IntPtr)1);
        }

        private static IntPtr AddEdit(IntPtr p, IntPtr hInst, IntPtr font, string text, int x, int y, int w, int h)
        {
            IntPtr c = Win32.CreateWindowEx(0, "EDIT", text, WS_CHILD | WS_VISIBLE | WS_TABSTOP | WS_BORDER | ES_AUTOHSCROLL,
                x, y, w, h, p, IntPtr.Zero, hInst, IntPtr.Zero);
            SendMessage(c, WM_SETFONT, font, (IntPtr)1);
            return c;
        }

        private static string ReadText(IntPtr h)
        {
            var sb = new StringBuilder(256);
            GetWindowText(h, sb, sb.Capacity);
            return sb.ToString().Trim();
        }

        private static IntPtr DlgProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_COMMAND)
            {
                int id = (int)wParam & 0xFFFF;
                if (id == ID_OK)
                {
                    _outTitle = ReadText(_hTitle);
                    if (_outTitle.Length > 0)
                    {
                        _outTime = ReadText(_hTime);
                        _outNote = ReadText(_hNote);
                        _accepted = true;
                        _done = true;
                    }
                    else SetFocus(_hTitle);
                    return IntPtr.Zero;
                }
                if (id == ID_CANCEL) { _done = true; return IntPtr.Zero; }
            }
            else if (msg == Win32.WM_CLOSE)
            {
                _done = true;
                return IntPtr.Zero;
            }
            return Win32.DefWindowProc(hwnd, msg, wParam, lParam);
        }
    }
}
