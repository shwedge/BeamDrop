using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BeamDropWindows
{
    /// <summary>
    /// Built-In Animation Lab &amp; Live Calibration Debug Sandbox (Ctrl+Shift+B / Settings).
    /// Controls shader uniforms, Euler spring constants, edge orientation, landing anchor,
    /// and local simulation triggers without needing a paired phone to calibrate visual curves.
    /// </summary>
    public class AnimationLabWindow : Window
    {
        private readonly AnimationLabConfig _config;
        private readonly DesktopPortalOverlayWindow _overlay;
        private Slider _scrubSlider;

        public AnimationLabWindow(AnimationLabConfig config, DesktopPortalOverlayWindow overlay)
        {
            _config = config;
            _overlay = overlay;

            Title = "BeamDrop Animation Lab & Calibration Sandbox";
            Width = 440;
            Height = 650;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(14, 18, 25));
            Foreground = new SolidColorBrush(Color.FromRgb(248, 250, 252));
            ResizeMode = ResizeMode.NoResize;

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(20)
            };
            var root = new StackPanel();
            scroll.Content = root;

            root.Children.Add(new TextBlock
            {
                Text = "Liquid-Glass Portal Calibration",
                FontSize = 19,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(56, 243, 255)),
                Margin = new Thickness(0, 0, 0, 4)
            });
            root.Children.Add(new TextBlock
            {
                Text = "Shortcut: Ctrl+Shift+B • Live Shader & Euler Spring Physics",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                Margin = new Thickness(0, 0, 0, 14)
            });

            // Simulation Buttons
            root.Children.Add(MakeSectionLabel("One-Click Local Simulations"));
            var btnGrid = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };

            btnGrid.Children.Add(MakeSimButton("1. Test Pair Wave (Full-Screen Shockwave)", () =>
                _overlay.TriggerSimulatedDebug("PAIR_WAVE", 0.0, 1)));
            btnGrid.Children.Add(MakeSimButton("2. Test Single File Transfer (Peel + Spring Land)", () =>
                _overlay.TriggerSimulatedDebug("SINGLE_TRANSFER", 1.0, 1)));
            btnGrid.Children.Add(MakeSimButton("3. Test Multi-File Stack Transfer (4 Files + Ring)", () =>
                _overlay.TriggerSimulatedDebug("STACK_TRANSFER", 1.0, 4)));

            root.Children.Add(btnGrid);

            // Live Drag Scrub Slider (0% - 100%)
            root.Children.Add(MakeSectionLabel("Simulate Drag Scrub (0% – 100%)"));
            _scrubSlider = new Slider
            {
                Minimum = 0.0,
                Maximum = 1.0,
                Value = 0.0,
                Margin = new Thickness(0, 2, 0, 14)
            };
            _scrubSlider.ValueChanged += (s, e) =>
            {
                _overlay.TriggerSimulatedDebug("DRAG_SCRUB", e.NewValue, 1);
            };
            root.Children.Add(_scrubSlider);

            // Optical & Spring Tuners
            root.Children.Add(MakeSectionLabel("Optical Shader & Physics Uniforms"));
            root.Children.Add(MakeTunerSlider("Wave Duration (ms)", 300, 1600, _config.WaveDurationMs, 50,
                v => _config.WaveDurationMs = v, "F0"));
            root.Children.Add(MakeTunerSlider("Refraction Strength", 0.0, 0.09, _config.RefractionStrength, 0.002,
                v => _config.RefractionStrength = v, "F3"));
            root.Children.Add(MakeTunerSlider("Chromatic Split", 0.0, 0.04, _config.ChromaticSplit, 0.001,
                v => _config.ChromaticSplit = v, "F3"));
            root.Children.Add(MakeTunerSlider("Edge Bloom Intensity", 0.0, 1.5, _config.EdgeBloomIntensity, 0.05,
                v => _config.EdgeBloomIntensity = v, "F2"));
            root.Children.Add(MakeTunerSlider("Spring Stiffness", 100, 500, _config.SpringStiffness, 10,
                v => _config.SpringStiffness = v, "F0"));
            root.Children.Add(MakeTunerSlider("Spring Damping", 8, 48, _config.SpringDamping, 1,
                v => _config.SpringDamping = v, "F0"));

            // Edge Orientation Toggle
            root.Children.Add(MakeSectionLabel("Bezel Orientation & Landing Target"));
            var edgeCombo = new ComboBox
            {
                Margin = new Thickness(0, 2, 0, 10)
            };
            edgeCombo.Items.Add("PHONE_LEFT_PC_RIGHT");
            edgeCombo.Items.Add("PHONE_RIGHT_PC_LEFT");
            edgeCombo.SelectedItem = _config.EdgeSide;
            edgeCombo.SelectionChanged += (s, e) =>
            {
                if (edgeCombo.SelectedItem != null) _config.EdgeSide = edgeCombo.SelectedItem.ToString();
            };
            root.Children.Add(edgeCombo);

            var anchorCombo = new ComboBox
            {
                Margin = new Thickness(0, 2, 0, 12)
            };
            anchorCombo.Items.Add("Top-Right Desktop Column");
            anchorCombo.Items.Add("BeamDrop Window Center");
            anchorCombo.Items.Add("System Tray Corner");
            anchorCombo.SelectedIndex = (int)_config.LandingAnchor;
            anchorCombo.SelectionChanged += (s, e) =>
            {
                if (anchorCombo.SelectedIndex >= 0) _config.LandingAnchor = (DesktopLandingAnchor)anchorCombo.SelectedIndex;
            };
            root.Children.Add(anchorCombo);

            var fpsCheck = new CheckBox
            {
                Content = "Enable Real-Time FPS & Frame-Time HUD",
                IsChecked = _config.DebugHudEnabled,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 4, 0, 8)
            };
            fpsCheck.Checked += (s, e) => _config.DebugHudEnabled = true;
            fpsCheck.Unchecked += (s, e) => _config.DebugHudEnabled = false;
            root.Children.Add(fpsCheck);

            Content = scroll;
        }

        private static TextBlock MakeSectionLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(186, 214, 245)),
                Margin = new Thickness(0, 6, 0, 4)
            };
        }

        private static Button MakeSimButton(string text, Action onClick)
        {
            var btn = new Button
            {
                Content = text,
                Height = 34,
                Margin = new Thickness(0, 3, 0, 3),
                Background = new SolidColorBrush(Color.FromRgb(23, 35, 54)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(10, 132, 255)),
                BorderThickness = new Thickness(1),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(12, 0, 12, 0)
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        private static UIElement MakeTunerSlider(
            string label, double min, double max, double initial, double step,
            Action<double> onChanged, string format)
        {
            var panel = new StackPanel { Margin = new Thickness(0, 2, 0, 6) };
            var valText = new TextBlock
            {
                Text = initial.ToString(format),
                Foreground = new SolidColorBrush(Color.FromRgb(56, 243, 255)),
                FontWeight = FontWeights.SemiBold,
                FontSize = 12
            };
            var row = new DockPanel();
            DockPanel.SetDock(valText, Dock.Right);
            row.Children.Add(valText);
            row.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                FontSize = 12
            });

            var slider = new Slider
            {
                Minimum = min,
                Maximum = max,
                Value = initial,
                SmallChange = step,
                TickFrequency = step,
                IsSnapToTickEnabled = false
            };
            slider.ValueChanged += (s, e) =>
            {
                valText.Text = e.NewValue.ToString(format);
                onChanged(e.NewValue);
            };

            panel.Children.Add(row);
            panel.Children.Add(slider);
            return panel;
        }
    }
}
