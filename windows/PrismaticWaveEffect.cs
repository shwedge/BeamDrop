using System;
using System.IO;
using System.Reflection;
using System.Windows;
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
}
