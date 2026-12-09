using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace BeamDropWindows
{
    /// <summary>
    /// Hardware-accelerated WPF ShaderEffect hosting the precompiled ps_3_0
    /// 3-pass optical liquid-glass PrismaticWave.ps fragment shader.
    /// </summary>
    public class PrismaticWaveEffect : ShaderEffect
    {
        private static readonly PixelShader SharedPixelShader = LoadCompiledShader();

        public static readonly DependencyProperty InputProperty =
            RegisterPixelShaderSamplerProperty("Input", typeof(PrismaticWaveEffect), 0);

        public static readonly DependencyProperty ResolutionProperty =
            DependencyProperty.Register("Resolution", typeof(Point), typeof(PrismaticWaveEffect),
                new UIPropertyMetadata(new Point(1920.0, 1080.0), PixelShaderConstantCallback(0)));

        public static readonly DependencyProperty OriginProperty =
            DependencyProperty.Register("Origin", typeof(Point), typeof(PrismaticWaveEffect),
                new UIPropertyMetadata(new Point(1.0, 0.5), PixelShaderConstantCallback(1)));

        public static readonly DependencyProperty TimeProperty =
            DependencyProperty.Register("Time", typeof(double), typeof(PrismaticWaveEffect),
                new UIPropertyMetadata(0.0, PixelShaderConstantCallback(2)));

        public static readonly DependencyProperty EdgeGlowProperty =
            DependencyProperty.Register("EdgeGlow", typeof(double), typeof(PrismaticWaveEffect),
                new UIPropertyMetadata(0.0, PixelShaderConstantCallback(3)));

        public static readonly DependencyProperty RefractionStrengthProperty =
            DependencyProperty.Register("RefractionStrength", typeof(double), typeof(PrismaticWaveEffect),
                new UIPropertyMetadata(0.035, PixelShaderConstantCallback(4)));

        public static readonly DependencyProperty ChromaticSplitProperty =
            DependencyProperty.Register("ChromaticSplit", typeof(double), typeof(PrismaticWaveEffect),
                new UIPropertyMetadata(0.014, PixelShaderConstantCallback(5)));

        public static readonly DependencyProperty EdgeBloomIntensityProperty =
            DependencyProperty.Register("EdgeBloomIntensity", typeof(double), typeof(PrismaticWaveEffect),
                new UIPropertyMetadata(0.95, PixelShaderConstantCallback(6)));

        public static bool IsShaderReady
        {
            get { return SharedPixelShader != null; }
        }

        public PrismaticWaveEffect()
        {
            if (SharedPixelShader != null)
            {
                PixelShader = SharedPixelShader;
            }
            UpdateShaderValue(InputProperty);
            UpdateShaderValue(ResolutionProperty);
            UpdateShaderValue(OriginProperty);
            UpdateShaderValue(TimeProperty);
            UpdateShaderValue(EdgeGlowProperty);
            UpdateShaderValue(RefractionStrengthProperty);
            UpdateShaderValue(ChromaticSplitProperty);
            UpdateShaderValue(EdgeBloomIntensityProperty);
        }

        public Brush Input
        {
            get { return (Brush)GetValue(InputProperty); }
            set { SetValue(InputProperty, value); }
        }

        public Point Resolution
        {
            get { return (Point)GetValue(ResolutionProperty); }
            set { SetValue(ResolutionProperty, value); }
        }

        public Point Origin
        {
            get { return (Point)GetValue(OriginProperty); }
            set { SetValue(OriginProperty, value); }
        }

        public double Time
        {
            get { return (double)GetValue(TimeProperty); }
            set { SetValue(TimeProperty, value); }
        }

        public double EdgeGlow
        {
            get { return (double)GetValue(EdgeGlowProperty); }
            set { SetValue(EdgeGlowProperty, value); }
        }

        public double RefractionStrength
        {
            get { return (double)GetValue(RefractionStrengthProperty); }
            set { SetValue(RefractionStrengthProperty, value); }
        }

        public double ChromaticSplit
        {
            get { return (double)GetValue(ChromaticSplitProperty); }
            set { SetValue(ChromaticSplitProperty, value); }
        }

        public double EdgeBloomIntensity
        {
            get { return (double)GetValue(EdgeBloomIntensityProperty); }
            set { SetValue(EdgeBloomIntensityProperty, value); }
        }

        private static PixelShader LoadCompiledShader()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                string[] names = asm.GetManifestResourceNames();
                string match = null;
                for (int i = 0; i < names.Length; i++)
                {
                    if (names[i].EndsWith("PrismaticWave.ps", StringComparison.OrdinalIgnoreCase))
                    {
                        match = names[i];
                        break;
                    }
                }
                if (match != null)
                {
                    using (Stream stream = asm.GetManifestResourceStream(match))
                    {
                        if (stream != null)
                        {
                            var ms = new MemoryStream();
                            stream.CopyTo(ms);
                            ms.Position = 0;
                            var ps = new PixelShader();
                            ps.SetStreamSource(ms);
                            return ps;
                        }
                    }
                }

                string diskPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Shaders", "PrismaticWave.ps");
                if (File.Exists(diskPath))
                {
                    var ps = new PixelShader { UriSource = new Uri(diskPath, UriKind.Absolute) };
                    return ps;
                }
            }
            catch { }
            return null;
        }
    }

    /// <summary>
    /// Zero-dependency C# 5 WPF fallback renderer matching the 3-Pass Optical
    /// Refractive Wave (Pass 1 refracted halo, Pass 2 3-band chromatic dispersion,
    /// Pass 3 specular bezel bloom) whenever PrismaticWave.ps hardware shader bytecode
    /// is unavailable on the host system.
    /// </summary>
    public sealed class PrismaticWaveCanvasRenderer
    {
        private readonly System.Windows.Shapes.Ellipse _refractHalo = new System.Windows.Shapes.Ellipse();
        private readonly System.Windows.Shapes.Ellipse _outerVioletRing = new System.Windows.Shapes.Ellipse();
        private readonly System.Windows.Shapes.Ellipse _coreCyanRing = new System.Windows.Shapes.Ellipse();
        private readonly System.Windows.Shapes.Ellipse _innerAmberRing = new System.Windows.Shapes.Ellipse();
        private readonly System.Windows.Shapes.Ellipse _originBloom = new System.Windows.Shapes.Ellipse();
        private bool _attached = false;

        public void EnsureAttached(Canvas targetCanvas)
        {
            if (_attached || targetCanvas == null) return;
            _attached = true;

            _refractHalo.IsHitTestVisible = false;
            _outerVioletRing.IsHitTestVisible = false;
            _coreCyanRing.IsHitTestVisible = false;
            _innerAmberRing.IsHitTestVisible = false;
            _originBloom.IsHitTestVisible = false;

            _refractHalo.Stroke = new SolidColorBrush(Color.FromArgb(95, 220, 240, 255));
            _refractHalo.Effect = new BlurEffect { Radius = 18.0 };

            _outerVioletRing.Stroke = new SolidColorBrush(Color.FromArgb(200, 124, 77, 255));
            _coreCyanRing.Stroke = new SolidColorBrush(Color.FromArgb(235, 190, 248, 255));
            _innerAmberRing.Stroke = new SolidColorBrush(Color.FromArgb(205, 255, 138, 101));

            targetCanvas.Children.Add(_refractHalo);
            targetCanvas.Children.Add(_outerVioletRing);
            targetCanvas.Children.Add(_coreCyanRing);
            targetCanvas.Children.Add(_innerAmberRing);
            targetCanvas.Children.Add(_originBloom);
            Clear();
        }

        public void Render(
            Canvas targetCanvas,
            double width,
            double height,
            Point originNorm,
            double waveTime,
            double edgeGlow,
            double refractionStrength,
            double chromaticSplit,
            double bloomIntensity)
        {
            EnsureAttached(targetCanvas);
            if (width <= 1.0 || height <= 1.0)
            {
                Clear();
                return;
            }

            double ox = originNorm.X * width;
            double oy = originNorm.Y * height;
            double maxDim = Math.Max(width, height);
            double t = Math.Max(0.0, Math.Min(1.0, waveTime));
            bool waveVisible = t > 0.0005 && t < 0.9995;

            if (waveVisible)
            {
                double maxCorner = Math.Sqrt(
                    Math.Pow(Math.Max(ox, width - ox), 2.0) +
                    Math.Pow(Math.Max(oy, height - oy), 2.0));
                double R = (1.0 - Math.Pow(1.0 - t, 3.2)) * maxCorner * 1.15;
                double bandW = (0.045 + (0.140 - 0.045) * t) * height;
                double fade = Math.Max(0.0, Math.Min(1.0, 1.0 - Math.Pow(Math.Max(0.0, (t - 0.65) / 0.35), 1.6)));
                double splitPx = chromaticSplit * height * (0.45 + 0.55 * (1.0 - t));

                PositionRing(_refractHalo, ox, oy, R, Math.Max(8.0, bandW * (1.0 + refractionStrength * 6.0)), fade * 0.55);
                PositionRing(_innerAmberRing, ox, oy, Math.Max(2.0, R - splitPx), Math.Max(2.0, bandW * 0.42), fade * 0.72);
                PositionRing(_coreCyanRing, ox, oy, R, Math.Max(3.0, bandW * 0.52), fade * 0.92);
                PositionRing(_outerVioletRing, ox, oy, R + splitPx, Math.Max(2.0, bandW * 0.44), fade * 0.75);
            }
            else
            {
                _refractHalo.Visibility = Visibility.Collapsed;
                _innerAmberRing.Visibility = Visibility.Collapsed;
                _coreCyanRing.Visibility = Visibility.Collapsed;
                _outerVioletRing.Visibility = Visibility.Collapsed;
            }

            double impulseUp = Math.Min(1.0, t / 0.16);
            double impulseDown = t <= 0.16 ? 1.0 : Math.Max(0.0, 1.0 - ((t - 0.16) / 0.56));
            double impulse = waveVisible ? (impulseUp * impulseDown) : 0.0;
            double bloomDrive = Math.Max(0.0, Math.Min(1.0, Math.Max(edgeGlow, impulse) * bloomIntensity));

            if (bloomDrive > 0.01)
            {
                double rBloom = maxDim * (0.10 + 0.14 * bloomDrive);
                _originBloom.Width = rBloom * 2.0;
                _originBloom.Height = rBloom * 2.0;
                _originBloom.Fill = new RadialGradientBrush(
                    Color.FromArgb((byte)(235 * bloomDrive), 245, 252, 255),
                    Color.FromArgb(0, 56, 243, 255));
                _originBloom.Visibility = Visibility.Visible;
                Canvas.SetLeft(_originBloom, ox - rBloom);
                Canvas.SetTop(_originBloom, oy - rBloom);
            }
            else
            {
                _originBloom.Visibility = Visibility.Collapsed;
            }
        }

        private static void PositionRing(System.Windows.Shapes.Ellipse el, double cx, double cy, double radius, double strokeW, double opacity)
        {
            if (radius <= 1.0 || opacity <= 0.01)
            {
                el.Visibility = Visibility.Collapsed;
                return;
            }
            el.Width = radius * 2.0;
            el.Height = radius * 2.0;
            el.StrokeThickness = strokeW;
            el.Opacity = opacity;
            el.Visibility = Visibility.Visible;
            Canvas.SetLeft(el, cx - radius);
            Canvas.SetTop(el, cy - radius);
        }

        public void Clear()
        {
            _refractHalo.Visibility = Visibility.Collapsed;
            _outerVioletRing.Visibility = Visibility.Collapsed;
            _coreCyanRing.Visibility = Visibility.Collapsed;
            _innerAmberRing.Visibility = Visibility.Collapsed;
            _originBloom.Visibility = Visibility.Collapsed;
        }
    }
}
