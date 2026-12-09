using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace BeamDropWindows
{
    /// <summary>
    /// Full-screen, click-through PerMonitorV2 transparent overlay window rendering:
    /// 1) Live Desktop Backdrop + precompiled HLSL PrismaticWaveEffect (3-pass GPU shader)
    /// 2) 3D Perspective Peel (Viewport3D RotateY +/-22deg -> 0deg, 1.0x -> 1.18x) &amp; Multi-file stack
    /// 3) Semi-implicit Euler Spring Trajectory + Landing Arc + Transfer Progress Ring
    /// 4) Zero-overhead sleep (Visibility.Hidden + unhooked render loop) when idle
    /// </summary>
    public class DesktopPortalOverlayWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN_POINT { public int X; public int Y; }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out WIN_POINT lpPoint);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_NOOWNERZORDER = 0x0200;

        private readonly Func<AnimationLabConfig> _configProvider;
        private readonly Func<Point> _mainWindowCenterProvider;

        private readonly Grid _rootGrid;
        private readonly Border _shaderTargetHost;
        private readonly ScaleTransform _shaderUpscaleTransform;
        private readonly Canvas _overlayCanvas;
        private readonly Image _backdropImage;
        private readonly PrismaticWaveEffect _waveEffect;
        private readonly PrismaticWaveCanvasRenderer _canvasFallbackRenderer = new PrismaticWaveCanvasRenderer();
        private double _activeShaderScale = 1.0;
        private int _shaderPixelWidth = 1920;
        private int _shaderPixelHeight = 1080;
        private string _lastDragStartTransferId = "";

        // 3D Card Container & Viewport3D
        private readonly Border _card3DHost;
        private readonly Viewport3D _viewport3D;
        private readonly AxisAngleRotation3D _cardRotateY;
        private readonly ScaleTransform3D _cardScale3D;
        private readonly Border _cardVisualRoot;
        private readonly Border _stackBackCard2;
        private readonly Border _stackBackCard1;
        private readonly Border _cardMainBody;
        private readonly Image _cardThumbImage;
        private readonly TextBlock _cardGlyphFallback;
        private readonly TextBlock _cardTitleText;
        private readonly TextBlock _cardMetaText;
        private readonly Border _cardCountBadge;
        private readonly TextBlock _cardCountText;
        private readonly System.Windows.Shapes.Path _progressRingArc;
        private readonly ArcSegment _progressArcSeg;
        private readonly PathFigure _progressArcFig;
        private readonly Border _progressRingHost;

        // Debug FPS & frame-time HUD
        private readonly Border _debugHudPill;
        private readonly TextBlock _debugHudText;

        // Render & timing state
        private bool _isRenderingHooked = false;
        private long _lastTimestampTicks = 0L;
        private long _scheduledSleepAtTicks = 0L;

        // Shockwave state
        private bool _waveActive = false;
        private long _waveStartTicks = 0L;
        private Point _waveOrigin = new Point(1.0, 0.5);

        // Edge drag tether state
        private bool _dragActive = false;
        private string _activeTransferId = "";
        private string _activeEdgeSide = "PHONE_LEFT_PC_RIGHT";
        private double _dragTargetYNorm = 0.5;
        private double _dragTargetProgress = 0.0;
        private double _dragCurrentYNorm = 0.5;
        private double _dragCurrentProgress = 0.0;
        private double _dragCrossTarget = 0.0;
        private double _dragCrossCurrent = 0.0;
        private long _lastDragUpdateTicks = 0L;

        // Transfer progress state
        private bool _bulkTransferRunning = false;
        private double _bulkProgress = 0.0;
        private long _transferDoneHoldUntilTicks = 0L;

        private readonly SpringTrajectoryState _spring = new SpringTrajectoryState();

        // Pre-cached card bitmap telemetry
        private ImageSource _cachedThumbSource;
        private string _cachedFileName = "Item";
        private string _cachedFileType = "FILE";
        private int _cachedItemCount = 1;
        private double _cachedAspectRatio = 1.0;

        // Persistent Right-Edge Desktop Received Dock Column (Smart Hover Click-Through)
        private sealed class DockedTileEntry
        {
            public string FileName;
            public string SavedFilePath;
            public Border RootTile;
            public Image ThumbImage;
            public TextBlock FallbackIconText;
            public TextBlock NameText;
            public Border StatusBadge;
        }
        private readonly Border _dockColumnHost;
        private readonly WrapPanel _dockWrapPanel;
        private readonly List<DockedTileEntry> _dockItems = new List<DockedTileEntry>();
        private readonly DispatcherTimer _dockHoverTimer;
        private bool _isCurrentlyClickThrough = true;
        private DockedTileEntry _pendingDockEntry;

        // Rolling FPS smoothing
        private double _smoothedFrameMs = 16.6;

        public DesktopPortalOverlayWindow(
            Func<AnimationLabConfig> configProvider,
            Func<Point> mainWindowCenterProvider)
        {
            _configProvider = configProvider;
            _mainWindowCenterProvider = mainWindowCenterProvider;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            IsHitTestVisible = false;
            Focusable = false;
            ResizeMode = ResizeMode.NoResize;

            SyncScreenBounds();

            _rootGrid = new Grid
            {
                IsHitTestVisible = false,
                Background = Brushes.Transparent,
                UseLayoutRounding = false,
                SnapsToDevicePixels = false
            };

            _waveEffect = new PrismaticWaveEffect();
            _backdropImage = new Image
            {
                Stretch = Stretch.Fill,
                IsHitTestVisible = false,
                Opacity = 0.0,
                UseLayoutRounding = false,
                SnapsToDevicePixels = false
            };
            RenderOptions.SetBitmapScalingMode(_backdropImage, BitmapScalingMode.Linear);

            _shaderUpscaleTransform = new ScaleTransform(1.0, 1.0);
            _shaderTargetHost = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false,
                UseLayoutRounding = false,
                SnapsToDevicePixels = false,
                Child = _backdropImage,
                RenderTransform = _shaderUpscaleTransform
            };
            if (PrismaticWaveEffect.IsShaderReady)
            {
                _shaderTargetHost.Effect = _waveEffect;
            }
            _rootGrid.Children.Add(_shaderTargetHost);

            _overlayCanvas = new Canvas
            {
                IsHitTestVisible = false,
                Background = Brushes.Transparent,
                ClipToBounds = true
            };
            _rootGrid.Children.Add(_overlayCanvas);

            // Build frosted 3D stackable card visual with 6px transparent feathering perimeter for anti-aliased RotateY edges
            _cardVisualRoot = new Border
            {
                Width = 292,
                Height = 212,
                Padding = new Thickness(6),
                Background = Brushes.Transparent
            };
            RenderOptions.SetBitmapScalingMode(_cardVisualRoot, BitmapScalingMode.HighQuality);
            var cardStackGrid = new Grid
            {
                Width = 280,
                Height = 200
            };

            _stackBackCard2 = new Border
            {
                Width = 236,
                Height = 164,
                CornerRadius = new CornerRadius(14),
                Background = new SolidColorBrush(Color.FromArgb(200, 22, 31, 46)),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromArgb(120, 148, 163, 184)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new TransformGroup
                {
                    Children = new TransformCollection
                    {
                        new RotateTransform(-5.5),
                        new TranslateTransform(-10, -8)
                    }
                }
            };
            _stackBackCard1 = new Border
            {
                Width = 236,
                Height = 164,
                CornerRadius = new CornerRadius(14),
                Background = new SolidColorBrush(Color.FromArgb(220, 26, 36, 54)),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromArgb(150, 100, 210, 255)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new TransformGroup
                {
                    Children = new TransformCollection
                    {
                        new RotateTransform(4.2),
                        new TranslateTransform(8, -5)
                    }
                }
            };

            _cardThumbImage = new Image
            {
                Stretch = Stretch.UniformToFill,
                Visibility = Visibility.Collapsed
            };
            _cardGlyphFallback = new TextBlock
            {
                Text = "FILE",
                Foreground = new SolidColorBrush(Color.FromRgb(100, 210, 255)),
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var thumbBox = new Border
            {
                Width = 216,
                Height = 104,
                CornerRadius = new CornerRadius(10),
                ClipToBounds = true,
                Background = new LinearGradientBrush(Color.FromRgb(17, 25, 39), Color.FromRgb(29, 43, 66), 45.0)
            };
            var thumbGrid = new Grid();
            thumbGrid.Children.Add(_cardGlyphFallback);
            thumbGrid.Children.Add(_cardThumbImage);
            thumbBox.Child = thumbGrid;

            _cardTitleText = new TextBlock
            {
                Text = "Payload",
                Foreground = Brushes.White,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 8, 0, 1)
            };
            _cardMetaText = new TextBlock
            {
                Text = "BeamDrop Liquid Glass",
                Foreground = new SolidColorBrush(Color.FromRgb(186, 214, 245)),
                FontSize = 11,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            var cardInner = new StackPanel();
            cardInner.Children.Add(thumbBox);
            cardInner.Children.Add(_cardTitleText);
            cardInner.Children.Add(_cardMetaText);

            _cardMainBody = new Border
            {
                Width = 238,
                Height = 172,
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(11),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                BorderThickness = new Thickness(1.4),
                BorderBrush = new LinearGradientBrush(
                    Color.FromArgb(220, 255, 255, 255),
                    Color.FromArgb(165, 56, 243, 255),
                    40.0),
                Background = new LinearGradientBrush(
                    Color.FromArgb(242, 16, 24, 38),
                    Color.FromArgb(232, 26, 39, 61),
                    35.0),
                Child = cardInner
            };

            // Multi-file stack count badge
            _cardCountText = new TextBlock
            {
                Text = "1",
                Foreground = Brushes.White,
                FontSize = 11.5,
                FontWeight = FontWeights.Bold
            };
            _cardCountBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(10, 132, 255)),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(8, 2, 8, 2),
                BorderThickness = new Thickness(1),
                BorderBrush = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 8, 12, 0),
                Visibility = Visibility.Collapsed,
                Child = _cardCountText
            };

            // Circular transfer progress ring for landed large files
            _progressArcSeg = new ArcSegment
            {
                Point = new Point(22, 4),
                Size = new Size(18, 18),
                SweepDirection = SweepDirection.Clockwise,
                IsLargeArc = false
            };
            _progressArcFig = new PathFigure
            {
                StartPoint = new Point(22, 4),
                IsClosed = false
            };
            _progressArcFig.Segments.Add(_progressArcSeg);
            var ringGeo = new PathGeometry();
            ringGeo.Figures.Add(_progressArcFig);

            _progressRingArc = new System.Windows.Shapes.Path
            {
                Stroke = new SolidColorBrush(Color.FromRgb(56, 243, 255)),
                StrokeThickness = 3.2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Data = ringGeo
            };
            var ringTrack = new Ellipse
            {
                Width = 36,
                Height = 36,
                Margin = new Thickness(4),
                Stroke = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
                StrokeThickness = 3.2
            };
            var ringCanvas = new Canvas { Width = 44, Height = 44 };
            ringCanvas.Children.Add(ringTrack);
            ringCanvas.Children.Add(_progressRingArc);

            _progressRingHost = new Border
            {
                Width = 44,
                Height = 44,
                CornerRadius = new CornerRadius(22),
                Background = new SolidColorBrush(Color.FromArgb(190, 12, 18, 28)),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(12, 8, 0, 0),
                Visibility = Visibility.Collapsed,
                Child = ringCanvas
            };

            cardStackGrid.Children.Add(_stackBackCard2);
            cardStackGrid.Children.Add(_stackBackCard1);
            cardStackGrid.Children.Add(_cardMainBody);
            cardStackGrid.Children.Add(_cardCountBadge);
            cardStackGrid.Children.Add(_progressRingHost);
            _cardVisualRoot.Child = cardStackGrid;

            // Hardware 3D Perspective Mesh for RotateY Peel (+/-22deg -> 0deg)
            var mesh = new MeshGeometry3D();
            mesh.Positions.Add(new Point3D(-1.12, -0.80, 0.0));
            mesh.Positions.Add(new Point3D(1.12, -0.80, 0.0));
            mesh.Positions.Add(new Point3D(1.12, 0.80, 0.0));
            mesh.Positions.Add(new Point3D(-1.12, 0.80, 0.0));
            mesh.TextureCoordinates.Add(new Point(0, 1));
            mesh.TextureCoordinates.Add(new Point(1, 1));
            mesh.TextureCoordinates.Add(new Point(1, 0));
            mesh.TextureCoordinates.Add(new Point(0, 0));
            mesh.TriangleIndices.Add(0);
            mesh.TriangleIndices.Add(1);
            mesh.TriangleIndices.Add(2);
            mesh.TriangleIndices.Add(0);
            mesh.TriangleIndices.Add(2);
            mesh.TriangleIndices.Add(3);

            var mat = new DiffuseMaterial(new VisualBrush(_cardVisualRoot) { Stretch = Stretch.Fill });
            var model = new GeometryModel3D(mesh, mat) { BackMaterial = mat };

            _cardRotateY = new AxisAngleRotation3D(new Vector3D(0, 1, 0), 0.0);
            _cardScale3D = new ScaleTransform3D(1.0, 1.0, 1.0);
            var tg = new Transform3DGroup();
            tg.Children.Add(new RotateTransform3D(_cardRotateY));
            tg.Children.Add(_cardScale3D);
            model.Transform = tg;

            var modelGroup = new Model3DGroup();
            modelGroup.Children.Add(new AmbientLight(Colors.White));
            modelGroup.Children.Add(model);
            var mv = new ModelVisual3D { Content = modelGroup };

            _viewport3D = new Viewport3D
            {
                Width = 340,
                Height = 260,
                IsHitTestVisible = false,
                Camera = new PerspectiveCamera(new Point3D(0, 0, 3.65), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 40.0)
            };
            RenderOptions.SetBitmapScalingMode(_viewport3D, BitmapScalingMode.HighQuality);
            RenderOptions.SetEdgeMode(_viewport3D, EdgeMode.Unspecified);
            _viewport3D.Children.Add(mv);

            _card3DHost = new Border
            {
                Width = 340,
                Height = 260,
                Opacity = 0.0,
                IsHitTestVisible = false,
                Child = _viewport3D,
                Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(10, 20, 40),
                    BlurRadius = 32,
                    ShadowDepth = 10,
                    Opacity = 0.60
                }
            };
            _overlayCanvas.Children.Add(_card3DHost);

            // Debug FPS & Frame-Time HUD (top-left)
            _debugHudText = new TextBlock
            {
                Text = "PORTAL FPS: 60.0 | 16.6ms",
                Foreground = new SolidColorBrush(Color.FromRgb(56, 243, 255)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold
            };
            _debugHudPill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 6, 12, 6),
                Background = new SolidColorBrush(Color.FromArgb(205, 11, 16, 24)),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromArgb(140, 56, 243, 255)),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Child = _debugHudText
            };
            Canvas.SetLeft(_debugHudPill, 20);
            Canvas.SetTop(_debugHudPill, 20);
            _overlayCanvas.Children.Add(_debugHudPill);

            // Right-edge Persistent Desktop Received Dock Column
            _dockWrapPanel = new WrapPanel
            {
                Orientation = Orientation.Vertical,
                MaxHeight = 760
            };
            var dockClearPill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 3, 10, 3),
                Margin = new Thickness(0, 0, 0, 8),
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = new SolidColorBrush(Color.FromArgb(205, 16, 24, 38)),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromArgb(140, 100, 210, 255)),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Clear received desktop dock",
                Child = new TextBlock
                {
                    Text = "Clear Dock ×",
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White
                }
            };
            dockClearPill.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                ClearDockedItems();
            };

            var dockContainerStack = new StackPanel { Orientation = Orientation.Vertical };
            dockContainerStack.Children.Add(dockClearPill);
            dockContainerStack.Children.Add(_dockWrapPanel);

            _dockColumnHost = new Border
            {
                Visibility = Visibility.Collapsed,
                Background = Brushes.Transparent,
                IsHitTestVisible = true,
                Child = dockContainerStack
            };
            Canvas.SetRight(_dockColumnHost, 18);
            Canvas.SetTop(_dockColumnHost, 44);
            _overlayCanvas.Children.Add(_dockColumnHost);

            _dockHoverTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _dockHoverTimer.Tick += OnDockHoverTick;

            Content = _rootGrid;
        }

        private void SyncScreenBounds()
        {
            Left = 0;
            Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                SetWindowLong(hwnd, GWL_EXSTYLE,
                    exStyle | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            }
            catch { }
        }

        private void WakeAndEnsureBackdrop()
        {
            if (!IsVisible)
            {
                // Capture crisp live desktop frame aligned pixel-for-pixel BEFORE showing overlay window
                IntPtr ownerHwnd = IntPtr.Zero;
                try
                {
                    if (Application.Current != null && Application.Current.MainWindow != null)
                    {
                        ownerHwnd = new WindowInteropHelper(Application.Current.MainWindow).Handle;
                    }
                }
                catch { }

                MonitorCaptureResult cap = DesktopBackdropCapturer.CaptureForMonitor(ownerHwnd);
                Left = cap.DipLeft;
                Top = cap.DipTop;
                Width = cap.DipWidth;
                Height = cap.DipHeight;

                _activeShaderScale = Math.Max(0.50, Math.Min(1.0, cap.ShaderScale));
                _shaderPixelWidth = Math.Max(1, cap.ShaderPixelWidth);
                _shaderPixelHeight = Math.Max(1, cap.ShaderPixelHeight);

                _shaderTargetHost.Width = cap.DipWidth * _activeShaderScale;
                _shaderTargetHost.Height = cap.DipHeight * _activeShaderScale;
                _backdropImage.Width = _shaderTargetHost.Width;
                _backdropImage.Height = _shaderTargetHost.Height;
                _shaderUpscaleTransform.ScaleX = 1.0 / _activeShaderScale;
                _shaderUpscaleTransform.ScaleY = 1.0 / _activeShaderScale;

                if (cap.Backdrop != null)
                {
                    _backdropImage.Source = cap.Backdrop;
                    _backdropImage.Opacity = 1.0;
                }
                else
                {
                    _backdropImage.Opacity = 0.0;
                }

                _waveEffect.Resolution = new Point(_shaderPixelWidth, _shaderPixelHeight);
                Show();

                // Pin Win32 HWND directly to exact physical monitor rect to eliminate sub-pixel DIP rounding jumps at 125/150/175%
                try
                {
                    IntPtr overlayHwnd = new WindowInteropHelper(this).Handle;
                    if (overlayHwnd != IntPtr.Zero)
                    {
                        SetWindowPos(overlayHwnd, HWND_TOPMOST, cap.MonitorLeftPx, cap.MonitorTopPx, cap.MonitorWidthPx, cap.MonitorHeightPx, SWP_NOACTIVATE | SWP_NOOWNERZORDER);
                    }
                }
                catch { }
            }

            if (!_isRenderingHooked)
            {
                _lastTimestampTicks = Stopwatch.GetTimestamp();
                CompositionTarget.Rendering += OnOverlayRenderFrame;
                _isRenderingHooked = true;
            }
            _scheduledSleepAtTicks = 0L;
        }

        private void SetClickThrough(bool clickThrough)
        {
            if (_isCurrentlyClickThrough == clickThrough) return;
            _isCurrentlyClickThrough = clickThrough;
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                if (clickThrough)
                {
                    SetWindowLong(hwnd, GWL_EXSTYLE,
                        exStyle | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
                }
                else
                {
                    int next = (exStyle & ~WS_EX_TRANSPARENT) | WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                    SetWindowLong(hwnd, GWL_EXSTYLE, next);
                }
            }
            catch { }
        }

        private void OnDockHoverTick(object sender, EventArgs e)
        {
            if (!IsVisible || _dockItems.Count == 0 || _dockColumnHost.Visibility != Visibility.Visible)
            {
                SetClickThrough(true);
                return;
            }
            try
            {
                WIN_POINT wp;
                if (!GetCursorPos(out wp))
                {
                    SetClickThrough(true);
                    return;
                }
                Point ptInDock = _dockColumnHost.PointFromScreen(new Point(wp.X, wp.Y));
                bool inside = ptInDock.X >= 0.0 && ptInDock.Y >= 0.0 &&
                              ptInDock.X <= _dockColumnHost.ActualWidth &&
                              ptInDock.Y <= _dockColumnHost.ActualHeight;
                SetClickThrough(!inside);
            }
            catch
            {
                SetClickThrough(true);
            }
        }

        public void ClearDockedItems()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _dockItems.Clear();
                _dockWrapPanel.Children.Clear();
                _dockColumnHost.Visibility = Visibility.Collapsed;
                _dockHoverTimer.Stop();
                SetClickThrough(true);
                if (!_waveActive && !_dragActive && !_spring.IsActive && !_bulkTransferRunning)
                {
                    PutOverlayToSleep();
                }
            }));
        }

        public void NotifyFileSaved(string savedFilePath, string fileName)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                string cleanName = string.IsNullOrEmpty(fileName)
                    ? (!string.IsNullOrEmpty(savedFilePath) ? System.IO.Path.GetFileName(savedFilePath) : "Received File")
                    : fileName;
                DockedTileEntry target = _pendingDockEntry;
                _pendingDockEntry = null;
                if (target == null)
                {
                    target = CreateDockedTile(cleanName, _cachedFileType, savedFilePath, _cachedThumbSource);
                }
                else
                {
                    target.FileName = cleanName;
                    target.SavedFilePath = savedFilePath;
                    target.NameText.Text = cleanName;
                }
                if (target.StatusBadge != null) target.StatusBadge.Visibility = Visibility.Collapsed;
                TryLoadHighResDockThumb(target, savedFilePath);
            }));
        }

        private DockedTileEntry CreateDockedTile(string fileName, string fileType, string savedPath, ImageSource previewThumb)
        {
            if (_dockItems.Count >= 14)
            {
                DockedTileEntry oldest = _dockItems[0];
                _dockItems.RemoveAt(0);
                _dockWrapPanel.Children.Remove(oldest.RootTile);
            }

            var thumbImg = new Image { Stretch = Stretch.UniformToFill, Visibility = Visibility.Collapsed };
            var fallbackIcon = new TextBlock
            {
                Text = ResolveVectorGlyph(fileType, fileName),
                FontSize = 22,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (previewThumb != null)
            {
                thumbImg.Source = previewThumb;
                thumbImg.Visibility = Visibility.Visible;
                fallbackIcon.Visibility = Visibility.Collapsed;
            }

            var statusBadge = new Border
            {
                Width = 10,
                Height = 10,
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(Color.FromRgb(56, 243, 255)),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 4, 4, 0),
                Visibility = _bulkTransferRunning ? Visibility.Visible : Visibility.Collapsed
            };

            var iconGrid = new Grid { Width = 58, Height = 58 };
            iconGrid.Children.Add(fallbackIcon);
            iconGrid.Children.Add(thumbImg);
            iconGrid.Children.Add(statusBadge);

            var iconFrame = new Border
            {
                Width = 60,
                Height = 60,
                CornerRadius = new CornerRadius(12),
                ClipToBounds = true,
                BorderThickness = new Thickness(1.2),
                BorderBrush = new SolidColorBrush(Color.FromArgb(195, 255, 255, 255)),
                Background = new LinearGradientBrush(
                    Color.FromArgb(230, 18, 28, 44),
                    Color.FromArgb(220, 30, 48, 76),
                    45.0),
                Child = iconGrid
            };

            var nameBlock = new TextBlock
            {
                Text = fileName,
                Width = 74,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 4, 0, 0),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 5, ShadowDepth = 1, Opacity = 0.85 }
            };

            var tileStack = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            tileStack.Children.Add(iconFrame);
            tileStack.Children.Add(nameBlock);

            var tileRoot = new Border
            {
                Width = 80,
                Margin = new Thickness(4, 0, 4, 10),
                Padding = new Thickness(2),
                Cursor = System.Windows.Input.Cursors.Hand,
                Background = Brushes.Transparent,
                ToolTip = "Click to open • Right-click to reveal in Explorer",
                Child = tileStack
            };

            var entry = new DockedTileEntry
            {
                FileName = fileName,
                SavedFilePath = savedPath,
                RootTile = tileRoot,
                ThumbImage = thumbImg,
                FallbackIconText = fallbackIcon,
                NameText = nameBlock,
                StatusBadge = statusBadge
            };

            tileRoot.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                try
                {
                    if (!string.IsNullOrEmpty(entry.SavedFilePath) && (File.Exists(entry.SavedFilePath) || Directory.Exists(entry.SavedFilePath)))
                    {
                        Process.Start(new ProcessStartInfo(entry.SavedFilePath) { UseShellExecute = true });
                    }
                }
                catch { }
            };
            tileRoot.MouseRightButtonUp += (s, e) =>
            {
                e.Handled = true;
                try
                {
                    if (!string.IsNullOrEmpty(entry.SavedFilePath) && File.Exists(entry.SavedFilePath))
                    {
                        Process.Start("explorer.exe", "/select,\"" + entry.SavedFilePath + "\"");
                    }
                    else
                    {
                        ClearDockedItems();
                    }
                }
                catch { }
            };

            _dockItems.Add(entry);
            _dockWrapPanel.Children.Add(tileRoot);
            _dockColumnHost.Visibility = Visibility.Visible;
            if (!_dockHoverTimer.IsEnabled) _dockHoverTimer.Start();
            if (!IsVisible) Show();
            return entry;
        }

        private static string ResolveVectorGlyph(string fileType, string fileName)
        {
            string ft = (fileType ?? "").ToUpperInvariant();
            string fn = (fileName ?? "").ToLowerInvariant();
            if (ft.Contains("FOLDER") || ft.Contains("DIRECTORY")) return "📁";
            if (fn.EndsWith(".pdf") || ft.Contains("PDF") || ft.Contains("DOC")) return "📄";
            if (ft.Contains("VIDEO") || fn.EndsWith(".mp4") || fn.EndsWith(".mkv")) return "🎬";
            if (ft.Contains("AUDIO") || fn.EndsWith(".mp3") || fn.EndsWith(".wav")) return "🎵";
            if (ft.Contains("ARCHIVE") || fn.EndsWith(".zip")) return "📦";
            return "🖼️";
        }

        private static void TryLoadHighResDockThumb(DockedTileEntry entry, string path)
        {
            if (entry == null || string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".bmp" && ext != ".gif") return;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 128;
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                entry.ThumbImage.Source = bmp;
                entry.ThumbImage.Visibility = Visibility.Visible;
                entry.FallbackIconText.Visibility = Visibility.Collapsed;
            }
            catch { }
        }

        private void PutOverlayToSleep()
        {
            if (_isRenderingHooked)
            {
                CompositionTarget.Rendering -= OnOverlayRenderFrame;
                _isRenderingHooked = false;
            }
            _waveActive = false;
            _dragActive = false;
            _dragCrossTarget = 0.0;
            _dragCrossCurrent = 0.0;
            _canvasFallbackRenderer.Clear();
            _bulkTransferRunning = false;
            _spring.ForceFadeOut();
            _backdropImage.Opacity = 0.0;
            _backdropImage.Source = null;
            _card3DHost.Opacity = 0.0;
            _debugHudPill.Visibility = Visibility.Collapsed;
            if (_dockItems.Count == 0)
            {
                SetClickThrough(true);
                _dockHoverTimer.Stop();
                if (IsVisible) Hide();
            }
        }

        private static bool ResolveIsRightEdge(string edgeSide)
        {
            if (string.IsNullOrEmpty(edgeSide)) return false;
            string up = edgeSide.Trim().ToUpperInvariant();
            // "PHONE_LEFT_PC_RIGHT" -> PC portal is on RIGHT monitor bezel (1.0)
            // "PHONE_RIGHT_PC_LEFT" -> PC portal is on LEFT monitor bezel (0.0)
            return up.Contains("PC_RIGHT");
        }

        private void ApplyThumbnailToCard(string fileName, string fileType, int itemCount, double aspectRatio, string thumbBase64)
        {
            _cachedFileName = string.IsNullOrEmpty(fileName) ? "BeamDrop File" : fileName;
            _cachedFileType = string.IsNullOrEmpty(fileType) ? "FILE" : fileType.ToUpperInvariant();
            _cachedItemCount = Math.Max(1, itemCount);
            _cachedAspectRatio = aspectRatio;

            _cardTitleText.Text = _cachedFileName;
            _cardMetaText.Text = _cachedItemCount > 1
                ? string.Format("{0} items • Liquid Glass Portal", _cachedItemCount)
                : string.Format("{0} • Liquid Glass Portal", _cachedFileType);
            _cardGlyphFallback.Text = ResolveVectorGlyph(_cachedFileType, _cachedFileName) + "  " + _cachedFileType;

            _stackBackCard1.Visibility = _cachedItemCount > 1 ? Visibility.Visible : Visibility.Collapsed;
            _stackBackCard2.Visibility = _cachedItemCount > 2 ? Visibility.Visible : Visibility.Collapsed;
            _cardCountBadge.Visibility = _cachedItemCount > 1 ? Visibility.Visible : Visibility.Collapsed;
            _cardCountText.Text = _cachedItemCount.ToString();

            _cachedThumbSource = DecodeBase64Thumbnail(thumbBase64);
            if (_cachedThumbSource != null)
            {
                _cardThumbImage.Source = _cachedThumbSource;
                _cardThumbImage.Visibility = Visibility.Visible;
                _cardGlyphFallback.Visibility = Visibility.Collapsed;
            }
            else
            {
                _cardThumbImage.Source = null;
                _cardThumbImage.Visibility = Visibility.Collapsed;
                _cardGlyphFallback.Visibility = Visibility.Visible;
            }
        }

        private static ImageSource DecodeBase64Thumbnail(string base64)
        {
            if (string.IsNullOrEmpty(base64)) return null;
            try
            {
                byte[] bytes = Convert.FromBase64String(base64);
                using (var ms = new MemoryStream(bytes))
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch
            {
                return null;
            }
        }

        public void TriggerPairWave(string edgeSide, double originYNorm, int delayMs)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var cfg = _configProvider();
                string effectiveEdge = !string.IsNullOrEmpty(edgeSide) ? edgeSide : cfg.EdgeSide;
                bool rightEdge = ResolveIsRightEdge(effectiveEdge);
                double ox = rightEdge ? 1.0 : 0.0;
                double oy = Math.Max(0.05, Math.Min(0.95, originYNorm));

                WakeAndEnsureBackdrop();
                _waveOrigin = new Point(ox, oy);
                long delayTicks = (long)((Math.Max(0, Math.Min(250, delayMs)) / 1000.0) * Stopwatch.Frequency);
                _waveStartTicks = Stopwatch.GetTimestamp() + delayTicks;
                _waveActive = true;
            }));
        }

        public void HandleDragStart(PortalTelemetryPacket pkt)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                string txId = pkt.TransferId ?? "";
                bool isDuplicateBurst = !string.IsNullOrEmpty(txId) && txId == _lastDragStartTransferId && _dragActive;
                _lastDragStartTransferId = txId;
                _activeTransferId = txId;
                _activeEdgeSide = string.IsNullOrEmpty(pkt.EdgeSide) ? _configProvider().EdgeSide : pkt.EdgeSide;
                _dragTargetYNorm = pkt.YNorm;
                _dragCurrentYNorm = pkt.YNorm;
                if (!isDuplicateBurst)
                {
                    _dragTargetProgress = Math.Max(_dragTargetProgress, 0.08);
                    // Pre-upload Base64 bitmap into GPU texture before finger hits bezel!
                    ApplyThumbnailToCard(pkt.FileName, pkt.FileType, pkt.ItemCount, pkt.AspectRatio, pkt.ThumbBase64Webp);
                }
                _lastDragUpdateTicks = Stopwatch.GetTimestamp();
                _dragActive = true;
                WakeAndEnsureBackdrop();
            }));
        }

        public void HandleDragUpdate(string transferId, string edgeSide, double yNorm, double edgeProgress, double crossProgress)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!string.IsNullOrEmpty(transferId)) _activeTransferId = transferId;
                if (!string.IsNullOrEmpty(edgeSide)) _activeEdgeSide = edgeSide;
                _dragTargetYNorm = Math.Max(0.05, Math.Min(0.95, yNorm));
                _dragTargetProgress = Math.Max(0.0, Math.Min(1.0, Math.Max(edgeProgress, crossProgress)));
                _dragCrossTarget = Math.Max(0.0, Math.Min(1.0, crossProgress));
                _lastDragUpdateTicks = Stopwatch.GetTimestamp();
                _dragActive = _dragTargetProgress > 0.015 || _dragCrossTarget > 0.01;
                if (_dragActive)
                {
                    WakeAndEnsureBackdrop();
                }
            }));
        }

        public void HandleDragCancel()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _dragActive = false;
                _dragTargetProgress = 0.0;
                _dragCrossTarget = 0.0;
            }));
        }

        public void HandleTransferCommit(
            string transferId,
            string edgeSide,
            double yNorm,
            double velXNorm,
            double velYNorm,
            int delayMs,
            bool startWithProgressRing)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var cfg = _configProvider();
                string effectiveEdge = !string.IsNullOrEmpty(edgeSide) ? edgeSide : (!string.IsNullOrEmpty(_activeEdgeSide) ? _activeEdgeSide : cfg.EdgeSide);
                bool rightEdge = ResolveIsRightEdge(effectiveEdge);

                if (!string.IsNullOrEmpty(transferId)) _activeTransferId = transferId;
                _dragActive = false;
                _dragTargetProgress = 0.0;
                _dragCurrentProgress = 0.0;
                _dragCrossTarget = 0.0;
                _dragCrossCurrent = 0.0;
                _bulkTransferRunning = startWithProgressRing;
                _bulkProgress = 0.0;
                _transferDoneHoldUntilTicks = 0L;
                UpdateProgressRingVisual(0.0, false);

                WakeAndEnsureBackdrop();

                _waveOrigin = new Point(rightEdge ? 1.0 : 0.0, Math.Max(0.05, Math.Min(0.95, yNorm)));
                long delayTicks = (long)((Math.Max(0, Math.Min(250, delayMs)) / 1000.0) * Stopwatch.Frequency);
                _waveStartTicks = Stopwatch.GetTimestamp() + delayTicks;
                _waveActive = true;

                Point winCenter = _mainWindowCenterProvider != null ? _mainWindowCenterProvider() : new Point(Width * 0.5, Height * 0.5);
                _spring.LaunchFromBezel(
                    rightEdge,
                    Width,
                    Height,
                    yNorm,
                    _card3DHost.Width,
                    _card3DHost.Height,
                    velXNorm,
                    velYNorm,
                    cfg.LandingAnchor,
                    winCenter.X,
                    winCenter.Y);
            }));
        }

        public void HandleTransferProgress(double progress)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _bulkTransferRunning = true;
                _bulkProgress = Math.Max(0.0, Math.Min(1.0, progress));
                UpdateProgressRingVisual(_bulkProgress, _spring.IsActive);
            }));
        }

        public void HandleTransferComplete()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _bulkProgress = 1.0;
                _bulkTransferRunning = false;
                UpdateProgressRingVisual(1.0, false);
                _transferDoneHoldUntilTicks = Stopwatch.GetTimestamp() + (long)(0.20 * Stopwatch.Frequency);
                if (_configProvider().LandingAnchor == DesktopLandingAnchor.TopRightIcons && _pendingDockEntry == null)
                {
                    _pendingDockEntry = CreateDockedTile(_cachedFileName, _cachedFileType, null, _cachedThumbSource);
                }
            }));
        }

        public void TriggerSimulatedDebug(string mode, double scrubProgress, int itemCount)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var cfg = _configProvider();
                if (mode == "PAIR_WAVE")
                {
                    TriggerPairWave(cfg.EdgeSide, 0.5, 0);
                }
                else if (mode == "DRAG_SCRUB")
                {
                    ApplyThumbnailToCard("Calibration_Preview.png", "PHOTO", 1, 1.33, null);
                    HandleDragUpdate("debug_scrub", cfg.EdgeSide, 0.5, scrubProgress, 0.0);
                }
                else if (mode == "SINGLE_TRANSFER")
                {
                    ApplyThumbnailToCard("LiquidGlass_Demo.png", "PHOTO", 1, 1.33, null);
                    HandleTransferCommit("debug_single", cfg.EdgeSide, 0.48, 1.65, -0.18, 0, false);
                }
                else if (mode == "STACK_TRANSFER")
                {
                    ApplyThumbnailToCard("Design_Assets_Pack.zip", "ARCHIVE", Math.Max(3, itemCount), 1.0, null);
                    HandleTransferCommit("debug_stack", cfg.EdgeSide, 0.52, 1.80, 0.14, 0, true);
                    HandleTransferProgress(0.62);
                }
            }));
        }

        private void UpdateProgressRingVisual(double progress, bool visible)
        {
            _progressRingHost.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (!visible) return;

            double clamped = Math.Max(0.02, Math.Min(0.995, progress));
            double angleRad = (clamped * 2.0 * Math.PI) - (Math.PI * 0.5);
            double cx = 22.0;
            double cy = 22.0;
            double r = 18.0;
            double ex = cx + r * Math.Cos(angleRad);
            double ey = cy + r * Math.Sin(angleRad);
            _progressArcSeg.Point = new Point(ex, ey);
            _progressArcSeg.IsLargeArc = clamped >= 0.5;
        }

        private void OnOverlayRenderFrame(object sender, EventArgs e)
        {
            long nowTicks = Stopwatch.GetTimestamp();
            double dtSec = (_lastTimestampTicks > 0)
                ? (double)(nowTicks - _lastTimestampTicks) / Stopwatch.Frequency
                : 0.016;
            _lastTimestampTicks = nowTicks;

            var cfg = _configProvider();
            double freq = (double)Stopwatch.Frequency;

            // Update Debug HUD FPS & Frame-time
            double frameMs = Math.Max(0.5, Math.Min(100.0, dtSec * 1000.0));
            _smoothedFrameMs = _smoothedFrameMs * 0.85 + frameMs * 0.15;
            if (cfg.DebugHudEnabled)
            {
                double fps = 1000.0 / Math.Max(0.1, _smoothedFrameMs);
                _debugHudPill.Visibility = Visibility.Visible;
                _debugHudText.Text = string.Format("PORTAL {0:F1} FPS | {1:F2} ms | {2}",
                    fps, _smoothedFrameMs, DesktopBackdropCapturer.ActiveCaptureBackend ?? "GPU");
            }
            else
            {
                _debugHudPill.Visibility = Visibility.Collapsed;
            }

            // 1. Shader uniforms & wave progress
            double waveDurSec = Math.Max(0.25, cfg.WaveDurationMs / 1000.0);
            double shaderTime = 0.0;
            if (_waveActive)
            {
                double waveElapsed = (double)(nowTicks - _waveStartTicks) / freq;
                if (waveElapsed >= waveDurSec)
                {
                    _waveActive = false;
                    shaderTime = 0.0;
                }
                else if (waveElapsed >= 0.0)
                {
                    shaderTime = Math.Max(0.001, Math.Min(0.999, waveElapsed / waveDurSec));
                }
            }

            // 2. Smooth edge drag glow tracking (with 2.2s disconnect timeout safety)
            if (_dragActive && ((double)(nowTicks - _lastDragUpdateTicks) / freq) > 2.2)
            {
                _dragActive = false;
                _dragTargetProgress = 0.0;
                _dragCrossTarget = 0.0;
            }
            _dragCurrentYNorm += (_dragTargetYNorm - _dragCurrentYNorm) * Math.Min(1.0, dtSec * 28.0);
            _dragCurrentProgress += (_dragTargetProgress - _dragCurrentProgress) * Math.Min(1.0, dtSec * 24.0);
            _dragCrossCurrent += (_dragCrossTarget - _dragCrossCurrent) * Math.Min(1.0, dtSec * 24.0);

            if (_dragCurrentProgress > 0.005)
            {
                bool rightEdge = ResolveIsRightEdge(_activeEdgeSide);
                _waveOrigin = new Point(rightEdge ? 1.0 : 0.0, _dragCurrentYNorm);
            }

            _waveEffect.Resolution = new Point(Math.Max(1.0, _shaderPixelWidth), Math.Max(1.0, _shaderPixelHeight));
            _waveEffect.Origin = _waveOrigin;
            _waveEffect.Time = shaderTime;
            _waveEffect.EdgeGlow = Math.Max(0.0, Math.Min(1.0, _dragCurrentProgress));
            _waveEffect.RefractionStrength = cfg.RefractionStrength;
            _waveEffect.ChromaticSplit = cfg.ChromaticSplit;
            _waveEffect.EdgeBloomIntensity = cfg.EdgeBloomIntensity;
            if (!PrismaticWaveEffect.IsShaderReady)
            {
                _canvasFallbackRenderer.Render(
                    _overlayCanvas,
                    Width,
                    Height,
                    _waveOrigin,
                    shaderTime,
                    _dragCurrentProgress,
                    cfg.RefractionStrength,
                    cfg.ChromaticSplit,
                    cfg.EdgeBloomIntensity);
            }

            // 3. Spring trajectory & Viewport3D RotateY card update (plus live bezel straddling during crossProgress)
            bool holdProgressRing = _bulkTransferRunning || (_transferDoneHoldUntilTicks > nowTicks);
            if (_spring.IsActive)
            {
                _spring.Step(dtSec, cfg.SpringStiffness, cfg.SpringDamping, holdProgressRing);
                _cardRotateY.Angle = _spring.RotateYDeg;
                _cardScale3D.ScaleX = _spring.Scale;
                _cardScale3D.ScaleY = _spring.Scale;
                _card3DHost.Opacity = _spring.Opacity;
                Canvas.SetLeft(_card3DHost, _spring.PosX);
                Canvas.SetTop(_card3DHost, _spring.PosY);

                UpdateProgressRingVisual(_bulkProgress, _spring.HasReachedAnchor && _bulkTransferRunning);
            }
            else if (_dragCrossCurrent > 0.01)
            {
                bool rightEdge = ResolveIsRightEdge(_activeEdgeSide);
                double cardW = _card3DHost.Width;
                double cardH = _card3DHost.Height;
                double peekX = rightEdge
                    ? (Width - _dragCrossCurrent * (cardW + 24.0))
                    : (-cardW + _dragCrossCurrent * (cardW + 24.0));
                double peekY = Math.Max(cardH * 0.6, Math.Min(Height - cardH * 0.6, _dragCurrentYNorm * Height)) - cardH * 0.5;
                _cardRotateY.Angle = (rightEdge ? 22.0 : -22.0) * (1.0 - _dragCrossCurrent);
                _cardScale3D.ScaleX = 1.0 + 0.08 * _dragCrossCurrent;
                _cardScale3D.ScaleY = 1.0 + 0.08 * _dragCrossCurrent;
                _card3DHost.Opacity = Math.Min(1.0, _dragCrossCurrent * 2.5);
                Canvas.SetLeft(_card3DHost, peekX);
                Canvas.SetTop(_card3DHost, peekY);
                UpdateProgressRingVisual(0.0, false);
            }
            else
            {
                _card3DHost.Opacity = 0.0;
                UpdateProgressRingVisual(0.0, false);
            }

            // 4. Zero-overhead sleep check (200ms after animation finishes -> Hide window + unhook loop)
            bool anyActive = _waveActive || _dragActive || _dragCurrentProgress > 0.005 || _dragCrossCurrent > 0.01 || _spring.IsActive || holdProgressRing;
            if (!anyActive)
            {
                if (_scheduledSleepAtTicks == 0L)
                {
                    _scheduledSleepAtTicks = nowTicks + (long)(0.20 * freq);
                }
                else if (nowTicks >= _scheduledSleepAtTicks)
                {
                    PutOverlayToSleep();
                }
            }
            else
            {
                _scheduledSleepAtTicks = 0L;
            }
        }
    }
}
