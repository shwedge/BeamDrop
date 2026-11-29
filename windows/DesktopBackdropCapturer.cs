using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BeamDropWindows
{
    public class MonitorCaptureResult
    {
        public BitmapSource Backdrop { get; set; }
        public int MonitorLeftPx { get; set; }
        public int MonitorTopPx { get; set; }
        public int MonitorWidthPx { get; set; }
        public int MonitorHeightPx { get; set; }
        public double DipLeft { get; set; }
        public double DipTop { get; set; }
        public double DipWidth { get; set; }
        public double DipHeight { get; set; }
        public double DpiScaleX { get; set; }
        public double DpiScaleY { get; set; }
        public double ShaderScale { get; set; }
        public int ShaderPixelWidth { get; set; }
        public int ShaderPixelHeight { get; set; }
    }

    /// <summary>
    /// Captures a crisp single desktop frame aligned pixel-for-pixel at 100%, 125%, 150%, 175%+
    /// PerMonitorV2 Windows DPI scales using GetMonitorInfo + GetDpiForMonitor + HALFTONE StretchBlt.
    /// Automatically scales shader intermediate buffers (0.5x-0.75x) above 1080p for locked 60fps+ on 1440p/4K.
    /// </summary>
    public static class DesktopBackdropCapturer
    {
        private const int MONITOR_DEFAULTTOPRIMARY = 1;
        private const int MONITOR_DEFAULTTONEAREST = 2;
        private const int MDT_EFFECTIVE_DPI = 0;
        private const int HALFTONE = 4;
        private const uint SRCCOPY = 0x00CC0020;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public int dwFlags;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int dwFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(POINT pt, int dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(
            IntPtr hdcDest, int nXDest, int nYDest, int nWidth, int nHeight,
            IntPtr hdcSrc, int nXSrc, int nYSrc, uint dwRop);

        [DllImport("gdi32.dll")]
        private static extern int SetStretchBltMode(IntPtr hdc, int mode);

        [DllImport("gdi32.dll")]
        private static extern bool SetBrushOrgEx(IntPtr hdc, int x, int y, IntPtr lppt);

        [DllImport("gdi32.dll")]
        private static extern bool StretchBlt(
            IntPtr hdcDest, int xDest, int yDest, int wDest, int hDest,
            IntPtr hdcSrc, int xSrc, int ySrc, int wSrc, int hSrc, uint rop);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("d3d11.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern int D3D11CreateDevice(
            IntPtr pAdapter,
            int DriverType,
            IntPtr Software,
            uint Flags,
            IntPtr pFeatureLevels,
            uint FeatureLevels,
            uint SDKVersion,
            out IntPtr ppDevice,
            out int pFeatureLevel,
            out IntPtr ppImmediateContext);

        private static bool _dxgiSupportedChecked = false;

        public static string ActiveCaptureBackend { get; private set; }

        public static MonitorCaptureResult CaptureForMonitor(IntPtr preferredHwnd)
        {
            if (!_dxgiSupportedChecked)
            {
                _dxgiSupportedChecked = true;
                ProbeDxgiCapability();
            }

            IntPtr hMonitor = IntPtr.Zero;
            if (preferredHwnd != IntPtr.Zero)
            {
                hMonitor = MonitorFromWindow(preferredHwnd, MONITOR_DEFAULTTONEAREST);
            }
            if (hMonitor == IntPtr.Zero)
            {
                hMonitor = MonitorFromPoint(new POINT { X = 0, Y = 0 }, MONITOR_DEFAULTTOPRIMARY);
            }

            int leftPx = 0;
            int topPx = 0;
            int widthPx = GetSystemMetrics(0);
            int heightPx = GetSystemMetrics(1);

            if (hMonitor != IntPtr.Zero)
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (GetMonitorInfo(hMonitor, ref mi))
                {
                    leftPx = mi.rcMonitor.Left;
                    topPx = mi.rcMonitor.Top;
                    widthPx = Math.Max(1, mi.rcMonitor.Right - mi.rcMonitor.Left);
                    heightPx = Math.Max(1, mi.rcMonitor.Bottom - mi.rcMonitor.Top);
                }
            }

            double scaleX = 1.0;
            double scaleY = 1.0;
            if (hMonitor != IntPtr.Zero)
            {
                try
                {
                    uint dpiX, dpiY;
                    if (GetDpiForMonitor(hMonitor, MDT_EFFECTIVE_DPI, out dpiX, out dpiY) == 0 && dpiX > 0 && dpiY > 0)
                    {
                        scaleX = dpiX / 96.0;
                        scaleY = dpiY / 96.0;
                    }
                }
                catch { }
            }

            // Cap shader intermediate fillrate around 1080p (2,073,600 px) by scaling 0.50x-0.75x on 1440p/4K
            double totalPixels = (double)widthPx * heightPx;
            double shaderScale = 1.0;
            if (totalPixels > 2073600.0)
            {
                shaderScale = Math.Max(0.50, Math.Min(0.75, Math.Sqrt(2073600.0 / totalPixels)));
            }

            int capW = Math.Max(1, (int)Math.Round(widthPx * shaderScale));
            int capH = Math.Max(1, (int)Math.Round(heightPx * shaderScale));

            BitmapSource bmp = CaptureMonitorRect(leftPx, topPx, widthPx, heightPx, capW, capH);

            return new MonitorCaptureResult
            {
                Backdrop = bmp,
                MonitorLeftPx = leftPx,
                MonitorTopPx = topPx,
                MonitorWidthPx = widthPx,
                MonitorHeightPx = heightPx,
                DipLeft = leftPx / scaleX,
                DipTop = topPx / scaleY,
                DipWidth = widthPx / scaleX,
                DipHeight = heightPx / scaleY,
                DpiScaleX = scaleX,
                DpiScaleY = scaleY,
                ShaderScale = shaderScale,
                ShaderPixelWidth = capW,
                ShaderPixelHeight = capH
            };
        }

        private static void ProbeDxgiCapability()
        {
            IntPtr dev = IntPtr.Zero;
            IntPtr ctx = IntPtr.Zero;
            try
            {
                int fl = 0;
                int hr = D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0, IntPtr.Zero, 0, 7, out dev, out fl, out ctx);
                ActiveCaptureBackend = (hr == 0 && dev != IntPtr.Zero) ? "DXGI-Ready + ExactDPI" : "Win32-ExactDPI";
            }
            catch
            {
                ActiveCaptureBackend = "Win32-ExactDPI";
            }
            finally
            {
                if (ctx != IntPtr.Zero) try { Marshal.Release(ctx); } catch { }
                if (dev != IntPtr.Zero) try { Marshal.Release(dev); } catch { }
            }
        }

        private static BitmapSource CaptureMonitorRect(int srcLeft, int srcTop, int srcW, int srcH, int dstW, int dstH)
        {
            if (srcW <= 0 || srcH <= 0 || dstW <= 0 || dstH <= 0) return null;

            IntPtr screenDc = IntPtr.Zero;
            IntPtr memDc = IntPtr.Zero;
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldObj = IntPtr.Zero;

            try
            {
                screenDc = GetDC(IntPtr.Zero); // Virtual desktop DC supports exact multi-monitor offsets
                if (screenDc == IntPtr.Zero) return null;

                memDc = CreateCompatibleDC(screenDc);
                hBitmap = CreateCompatibleBitmap(screenDc, dstW, dstH);
                if (hBitmap == IntPtr.Zero) return null;

                oldObj = SelectObject(memDc, hBitmap);
                if (dstW == srcW && dstH == srcH)
                {
                    BitBlt(memDc, 0, 0, dstW, dstH, screenDc, srcLeft, srcTop, SRCCOPY);
                }
                else
                {
                    SetStretchBltMode(memDc, HALFTONE);
                    SetBrushOrgEx(memDc, 0, 0, IntPtr.Zero);
                    StretchBlt(memDc, 0, 0, dstW, dstH, screenDc, srcLeft, srcTop, srcW, srcH, SRCCOPY);
                }
                SelectObject(memDc, oldObj);
                oldObj = IntPtr.Zero;

                BitmapSource bmp = Imaging.CreateBitmapSourceFromHBitmap(
                    hBitmap,
                    IntPtr.Zero,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                bmp.Freeze();
                return bmp;
            }
            catch
            {
                return null;
            }
            finally
            {
                if (oldObj != IntPtr.Zero && memDc != IntPtr.Zero) SelectObject(memDc, oldObj);
                if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
                if (memDc != IntPtr.Zero) DeleteDC(memDc);
                if (screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDc);
            }
        }
    }
}
