using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace GlassMonitor
{
    internal sealed class GlassWidgetForm : Form
    {
        private readonly WidgetConfig _config;
        private readonly HardwareMonitor _monitor;
        private readonly GlassRenderer _renderer;

        private readonly System.Windows.Forms.Timer _animTimer;
        private readonly System.Windows.Forms.Timer _sampleTimer;
        private readonly System.Windows.Forms.Timer _trimTimer;

        private float _dpiScale = 1.0f;
        private float _scale = 1.0f;

        // Edge/corner resize state
        private int _resizeZone; // 1=L, 2=R, 4=T, 8=B
        private Point _resizeStartScreen;
        private Rectangle _resizeStartBounds;
        private float _resizeStartUserScale = 1.0f;
        private DateTime _lastResizeTick = DateTime.MinValue;

        // Animated display values
        private float _dispCpu;
        private float _dispGpu;
        private float _dispRam;

        // Latest sampled targets
        private int _sampling;
        private HardwareSnapshot _target;

        // Hover state
        private bool _isHovered;
        private float _hoverAlpha;
        private int _hoveredBtn = -1; // -1 none, 0 glass, 1 theme, 2 close

        // Reusable 32-bit premultiplied ARGB DIBSection
        private IntPtr _memDc;
        private IntPtr _dibBitmap;
        private IntPtr _oldBitmap;
        private IntPtr _dibBits;
        private int _dibWidth;
        private int _dibHeight;

        // Cached real-time optical Liquid Glass / Frosted Glass backdrop
        private Bitmap _blurredBackdrop;
        private ulong _lastBackdropHash;
        private bool _adaptiveDarkTheme = true;
        private bool _manualThemeOverride = false;

        public GlassWidgetForm(WidgetConfig config)
        {
            _config = config;
            _monitor = new HardwareMonitor();
            _renderer = new GlassRenderer();

            _target = new HardwareSnapshot
            {
                CpuTempC = float.NaN,
                GpuTempC = float.NaN,
                RamTempC = float.NaN
            };

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = false;

            using (Graphics g = CreateGraphics())
            {
                _dpiScale = g.DpiX / 96.0f;
            }
            _scale = _dpiScale * _config.UserScale;

            int w = (int)Math.Round(GlassRenderer.BaseWidth * _scale);
            int h = (int)Math.Round(GlassRenderer.BaseHeight * _scale);
            ClientSize = new Size(w, h);
            Location = ClampToScreen(new Point(_config.X, _config.Y), w, h);

            _animTimer = new System.Windows.Forms.Timer { Interval = 16 };
            _animTimer.Tick += OnAnimTick;

            _sampleTimer = new System.Windows.Forms.Timer { Interval = 1500 };
            _sampleTimer.Tick += OnSampleTick;

            _trimTimer = new System.Windows.Forms.Timer { Interval = 60000 };
            _trimTimer.Tick += (s, e) => Win32Native.TrimWorkingSet();

            MouseMove += OnWidgetMouseMove;
            MouseLeave += OnWidgetMouseLeave;
            MouseDown += OnWidgetMouseDown;
            MouseUp += OnWidgetMouseUp;
            MouseWheel += OnWidgetMouseWheel;
            Move += OnWidgetMove;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // BOTH Frosted and Clear modes use pure WS_EX_LAYERED per-pixel alpha ->
                // ZERO Windows 11 DWM corner artifacts!
                cp.ExStyle |= Win32Native.WS_EX_TOOLWINDOW | Win32Native.WS_EX_NOACTIVATE | Win32Native.WS_EX_LAYERED;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            PinToDesktop();
            Win32Native.SetWindowDisplayAffinity(Handle, Win32Native.WDA_EXCLUDEFROMCAPTURE);

            // Capture real-time optical Liquid Glass backdrop BEFORE first visible frame (zero flicker!)
            CaptureGlassBackdrop(forceRender: true);

            RedrawWidget();
            TriggerSampleAsync();
            _sampleTimer.Start();
            _trimTimer.Start();

            var initTrim = new System.Windows.Forms.Timer { Interval = 2500 };
            initTrim.Tick += (s, args) =>
            {
                initTrim.Stop();
                initTrim.Dispose();
                Win32Native.TrimWorkingSet();
            };
            initTrim.Start();
        }

        private void PinToDesktop()
        {
            if (!IsHandleCreated) return;
            Win32Native.SetWindowPos(
                Handle,
                Win32Native.HWND_BOTTOM,
                0, 0, 0, 0,
                Win32Native.SWP_NOMOVE | Win32Native.SWP_NOSIZE | Win32Native.SWP_NOACTIVATE);
        }

        private static ulong QuickBitmapHash(Bitmap bmp)
        {
            int w = bmp.Width, h = bmp.Height;
            ulong hash = 1469598103934665603UL;
            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int stepX = Math.Max(1, w / 16);
                int stepY = Math.Max(1, h / 10);
                for (int y = 0; y < h; y += stepY)
                {
                    IntPtr row = IntPtr.Add(bd.Scan0, y * bd.Stride);
                    for (int x = 0; x < w; x += stepX)
                    {
                        int c = Marshal.ReadInt32(row, x * 4) & 0x00F8F8F8;
                        hash ^= (uint)c;
                        hash *= 1099511628211UL;
                    }
                }
            }
            finally { bmp.UnlockBits(bd); }
            return hash;
        }

        private bool CaptureGlassBackdrop(bool forceRender)
        {
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w <= 0 || h <= 0) return false;

            try
            {
                using (var raw = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(raw))
                {
                    g.CopyFromScreen(Left, Top, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
                    ulong hash = QuickBitmapHash(raw);
                    if (!forceRender && _blurredBackdrop != null && hash == _lastBackdropHash)
                        return false;
                    _lastBackdropHash = hash;

                    double avgLuma;
                    Bitmap old = _blurredBackdrop;
                    _blurredBackdrop = GlassRenderer.CreateGlassBackdrop(
                        raw, GlassRenderer.BaseCornerRadius * _scale, _scale, _config.Frosted, out avgLuma);
                    _adaptiveDarkTheme = avgLuma < 0.54;
                    if (old != null) old.Dispose();
                    return true;
                }
            }
            catch { return false; }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32Native.WM_ERASEBKGND)
            {
                m.Result = (IntPtr)1;
                return;
            }

            if (m.Msg == Win32Native.WM_MOUSEACTIVATE)
            {
                m.Result = (IntPtr)Win32Native.MA_NOACTIVATE;
                return;
            }

            if (m.Msg == Win32Native.WM_WINDOWPOSCHANGING)
            {
                Win32Native.WINDOWPOS wp = (Win32Native.WINDOWPOS)Marshal.PtrToStructure(m.LParam, typeof(Win32Native.WINDOWPOS));
                wp.hwndInsertAfter = Win32Native.HWND_BOTTOM;
                wp.flags &= ~Win32Native.SWP_NOZORDER;
                Marshal.StructureToPtr(wp, m.LParam, true);
            }

            base.WndProc(ref m);
        }

        private void RedrawWidget()
        {
            if (!IsHandleCreated || IsDisposed) return;

            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w <= 0 || h <= 0) return;

            EnsureDib(w, h);
            ZeroMemory(_dibBits, w * h * 4);

            using (var bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, _dibBits))
            using (var g = Graphics.FromImage(bmp))
            {
                bool effectiveDark = _manualThemeOverride ? _config.DarkTheme : _adaptiveDarkTheme;
                _renderer.Render(
                    g, w, h, _scale,
                    _config.Frosted, effectiveDark,
                    _dispCpu, _dispGpu, _dispRam,
                    _target.CpuTempC, _target.GpuTempC, _target.RamTempC,
                    _hoverAlpha, _hoveredBtn,
                    _blurredBackdrop);
            }

            PushLayeredAlpha(255);
        }

        private void PushLayeredAlpha(byte alpha)
        {
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w <= 0 || h <= 0 || _memDc == IntPtr.Zero) return;

            IntPtr screenDc = Win32Native.GetDC(IntPtr.Zero);
            try
            {
                var dst = new Win32Native.POINT(Left, Top);
                var size = new Win32Native.SIZE(w, h);
                var src = new Win32Native.POINT(0, 0);
                var blend = new Win32Native.BLENDFUNCTION
                {
                    BlendOp = Win32Native.AC_SRC_OVER,
                    BlendFlags = 0,
                    SourceConstantAlpha = alpha,
                    AlphaFormat = Win32Native.AC_SRC_ALPHA
                };
                Win32Native.UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, _memDc, ref src, 0, ref blend, Win32Native.ULW_ALPHA);
            }
            finally
            {
                Win32Native.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        private void EnsureDib(int w, int h)
        {
            if (_memDc != IntPtr.Zero && _dibWidth == w && _dibHeight == h) return;
            ReleaseDib();

            _memDc = Win32Native.CreateCompatibleDC(IntPtr.Zero);
            var bmi = new Win32Native.BITMAPINFO();
            bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(Win32Native.BITMAPINFOHEADER));
            bmi.bmiHeader.biWidth = w;
            bmi.bmiHeader.biHeight = -h;
            bmi.bmiHeader.biPlanes = 1;
            bmi.bmiHeader.biBitCount = 32;
            bmi.bmiHeader.biCompression = 0;

            _dibBitmap = Win32Native.CreateDIBSection(_memDc, ref bmi, 0, out _dibBits, IntPtr.Zero, 0);
            _oldBitmap = Win32Native.SelectObject(_memDc, _dibBitmap);
            _dibWidth = w;
            _dibHeight = h;
        }

        private void ReleaseDib()
        {
            if (_memDc != IntPtr.Zero)
            {
                if (_oldBitmap != IntPtr.Zero) Win32Native.SelectObject(_memDc, _oldBitmap);
                if (_dibBitmap != IntPtr.Zero) Win32Native.DeleteObject(_dibBitmap);
                Win32Native.DeleteDC(_memDc);
            }
            _memDc = IntPtr.Zero;
            _dibBitmap = IntPtr.Zero;
            _oldBitmap = IntPtr.Zero;
            _dibBits = IntPtr.Zero;
            _dibWidth = 0;
            _dibHeight = 0;
        }

        [DllImport("kernel32.dll", EntryPoint = "RtlZeroMemory")]
        private static extern void ZeroMemory(IntPtr dest, int size);

        private void OnSampleTick(object sender, EventArgs e)
        {
            if (_resizeZone == 0 && CaptureGlassBackdrop(forceRender: false))
            {
                RedrawWidget();
            }
            TriggerSampleAsync();
        }

        private void TriggerSampleAsync()
        {
            if (Interlocked.CompareExchange(ref _sampling, 1, 0) != 0) return;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    HardwareSnapshot snap = _monitor.Sample();
                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke((Action)(() =>
                        {
                            _target = snap;
                            StartAnimIfNeeded();
                        }));
                    }
                }
                catch { }
                finally
                {
                    Interlocked.Exchange(ref _sampling, 0);
                }
            });
        }

        private void StartAnimIfNeeded()
        {
            if (!_animTimer.Enabled) _animTimer.Start();
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            const float ease = 0.16f;
            const float eps = 0.08f;

            _dispCpu += (_target.CpuUsage - _dispCpu) * ease;
            _dispGpu += (_target.GpuUsage - _dispGpu) * ease;
            _dispRam += (_target.RamUsage - _dispRam) * ease;

            float hoverTarget = _isHovered ? 1f : 0f;
            _hoverAlpha += (hoverTarget - _hoverAlpha) * 0.25f;

            bool settled =
                Math.Abs(_target.CpuUsage - _dispCpu) < eps &&
                Math.Abs(_target.GpuUsage - _dispGpu) < eps &&
                Math.Abs(_target.RamUsage - _dispRam) < eps &&
                Math.Abs(hoverTarget - _hoverAlpha) < 0.02f;

            if (settled)
            {
                _dispCpu = _target.CpuUsage;
                _dispGpu = _target.GpuUsage;
                _dispRam = _target.RamUsage;
                _hoverAlpha = hoverTarget;
                _animTimer.Stop();
            }

            RedrawWidget();
        }

        private int HitTestResizeZone(int x, int y)
        {
            int g = Math.Max(8, (int)Math.Round(10f * _dpiScale));
            int zone = 0;
            if (x < g) zone |= 1;
            else if (x >= ClientSize.Width - g) zone |= 2;
            if (y < g) zone |= 4;
            else if (y >= ClientSize.Height - g) zone |= 8;
            return zone;
        }

        private void ApplyResizeScale(float newUserScale, bool anchorRight, bool anchorBottom, Rectangle origBounds)
        {
            newUserScale = Math.Max(0.55f, Math.Min(2.4f, newUserScale));
            _config.UserScale = newUserScale;
            _scale = _dpiScale * newUserScale;
            int newW = (int)Math.Round(GlassRenderer.BaseWidth * _scale);
            int newH = (int)Math.Round(GlassRenderer.BaseHeight * _scale);
            int newX = anchorRight ? (origBounds.Right - newW) : origBounds.Left;
            int newY = anchorBottom ? (origBounds.Bottom - newH) : origBounds.Top;
            Bounds = new Rectangle(newX, newY, newW, newH);
            RedrawWidget();
        }

        private void OnWidgetMouseMove(object sender, MouseEventArgs e)
        {
            if (_resizeZone != 0)
            {
                Point cur = Cursor.Position;
                int dx = cur.X - _resizeStartScreen.X;
                int dy = cur.Y - _resizeStartScreen.Y;
                float scaleX = _resizeStartUserScale;
                float scaleY = _resizeStartUserScale;
                bool hasX = (_resizeZone & 3) != 0;
                bool hasY = (_resizeZone & 12) != 0;
                if ((_resizeZone & 2) != 0) scaleX = (_resizeStartBounds.Width + dx) / (GlassRenderer.BaseWidth * _dpiScale);
                else if ((_resizeZone & 1) != 0) scaleX = (_resizeStartBounds.Width - dx) / (GlassRenderer.BaseWidth * _dpiScale);
                if ((_resizeZone & 8) != 0) scaleY = (_resizeStartBounds.Height + dy) / (GlassRenderer.BaseHeight * _dpiScale);
                else if ((_resizeZone & 4) != 0) scaleY = (_resizeStartBounds.Height - dy) / (GlassRenderer.BaseHeight * _dpiScale);

                float nextScale = (hasX && hasY)
                    ? (Math.Abs(scaleX - _resizeStartUserScale) >= Math.Abs(scaleY - _resizeStartUserScale) ? scaleX : scaleY)
                    : (hasX ? scaleX : scaleY);

                if ((DateTime.UtcNow - _lastResizeTick).TotalMilliseconds >= 16)
                {
                    _lastResizeTick = DateTime.UtcNow;
                    ApplyResizeScale(nextScale, (_resizeZone & 1) != 0, (_resizeZone & 4) != 0, _resizeStartBounds);
                }
                return;
            }

            if (!_isHovered)
            {
                _isHovered = true;
                StartAnimIfNeeded();
            }

            PointF logical = new PointF(e.X / _scale, e.Y / _scale);
            int btn = HitTestControl(logical);
            int zone = (btn >= 0) ? 0 : HitTestResizeZone(e.X, e.Y);

            if (zone != 0)
            {
                if (zone == 5 || zone == 10) Cursor = Cursors.SizeNWSE;
                else if (zone == 6 || zone == 9) Cursor = Cursors.SizeNESW;
                else if ((zone & 3) != 0) Cursor = Cursors.SizeWE;
                else Cursor = Cursors.SizeNS;
            }
            else
            {
                Cursor = (btn >= 0) ? Cursors.Hand : Cursors.Default;
            }

            if (btn != _hoveredBtn)
            {
                _hoveredBtn = btn;
                RedrawWidget();
            }
        }

        private void OnWidgetMouseLeave(object sender, EventArgs e)
        {
            if (_resizeZone != 0) return;
            _isHovered = false;
            _hoveredBtn = -1;
            Cursor = Cursors.Default;
            StartAnimIfNeeded();
        }

        private void OnWidgetMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;

            PointF logical = new PointF(e.X / _scale, e.Y / _scale);
            int btn = HitTestControl(logical);

            if (btn == 0)
            {
                _config.Frosted = !_config.Frosted;
                _config.Save();
                CaptureGlassBackdrop(forceRender: true);
                RedrawWidget();
                return;
            }
            if (btn == 1)
            {
                bool curDark = _manualThemeOverride ? _config.DarkTheme : _adaptiveDarkTheme;
                _manualThemeOverride = true;
                _config.DarkTheme = !curDark;
                _config.Save();
                RedrawWidget();
                return;
            }
            if (btn == 2)
            {
                Close();
                return;
            }

            int zone = HitTestResizeZone(e.X, e.Y);
            if (zone != 0)
            {
                _resizeZone = zone;
                _resizeStartScreen = Cursor.Position;
                _resizeStartBounds = Bounds;
                _resizeStartUserScale = _config.UserScale;
                Capture = true;
                return;
            }

            int oldX = Left;
            int oldY = Top;
            Win32Native.ReleaseCapture();
            Win32Native.SendMessage(Handle, Win32Native.WM_NCLBUTTONDOWN, (IntPtr)2, IntPtr.Zero);
            _config.X = Left;
            _config.Y = Top;
            _config.Save();

            // Refresh real optical Liquid Glass backdrop after moving to a new position
            if (Left != oldX || Top != oldY)
            {
                CaptureGlassBackdrop(forceRender: true);
                RedrawWidget();
            }
        }

        private void OnWidgetMouseUp(object sender, MouseEventArgs e)
        {
            if (_resizeZone != 0)
            {
                _resizeZone = 0;
                Capture = false;
                _config.X = Left;
                _config.Y = Top;
                _config.Save();
                CaptureGlassBackdrop(forceRender: true);
                RedrawWidget();
                Win32Native.TrimWorkingSet();
            }
        }

        private void OnWidgetMouseWheel(object sender, MouseEventArgs e)
        {
            if ((ModifierKeys & Keys.Control) == 0) return;
            float delta = e.Delta > 0 ? 0.08f : -0.08f;
            Rectangle orig = Bounds;
            ApplyResizeScale(_config.UserScale + delta, false, false, orig);
            _config.X = Left;
            _config.Y = Top;
            _config.Save();
            CaptureGlassBackdrop(forceRender: true);
            RedrawWidget();
            Win32Native.TrimWorkingSet();
        }

        private void OnWidgetMove(object sender, EventArgs e)
        {
            PinToDesktop();
        }

        private static int HitTestControl(PointF p)
        {
            if (GlassRenderer.BtnGlassRect.Contains(p)) return 0;
            if (GlassRenderer.BtnThemeRect.Contains(p)) return 1;
            if (GlassRenderer.BtnCloseRect.Contains(p)) return 2;
            return -1;
        }

        private static Point ClampToScreen(Point pt, int w, int h)
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int x = Math.Max(wa.Left, Math.Min(wa.Right - w, pt.X));
            int y = Math.Max(wa.Top, Math.Min(wa.Bottom - h, pt.Y));
            return new Point(x, y);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _animTimer.Stop();
                _animTimer.Dispose();
                _sampleTimer.Stop();
                _sampleTimer.Dispose();
                _trimTimer.Stop();
                _trimTimer.Dispose();
                if (_blurredBackdrop != null) _blurredBackdrop.Dispose();
            }
            ReleaseDib();
            base.Dispose(disposing);
        }
    }
}
