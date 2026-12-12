using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Atlas
{
    /// <summary>
    /// SOFTWARE with both filters off shows no software projects: a question in the middle instead, with a light
    /// animation (two transforms on the GPU, 30 fps, nothing at all under Reduce motion), built once and reused.
    /// Its buttons set the same filter the toggles up top show (Aaron, 2026-12-06).
    /// </summary>
    public partial class HubWindow
    {
        private Grid _pick;
        private TextBlock _pickQ;
        private readonly RotateTransform _pickSpin = new RotateTransform();
        private readonly ScaleTransform _pickPulse = new ScaleTransform();
        private Ellipse _pickRing;

        private const string PickQuestion = "What Software Projects do you want to see?";

        private Grid BuildPick()
        {
            _pick = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 60) };
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var emblem = new Grid { Width = 120, Height = 120, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 18) };
            Ellipse Ring(double size, string brush, double thick, DoubleCollection dash = null)
            {
                var e = new Ellipse { Width = size, Height = size, StrokeThickness = thick, StrokeDashArray = dash, RenderTransformOrigin = new Point(0.5, 0.5), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                e.SetResourceReference(Shape.StrokeProperty, brush);
                return e;
            }
            _pickRing = Ring(84, "CzAccentBrush", 1.5); _pickRing.RenderTransform = _pickPulse; _pickRing.Opacity = 0;
            var dashed = Ring(110, "CzAccentBrush", 1.2, new DoubleCollection { 6, 5 }); dashed.RenderTransform = _pickSpin; dashed.Opacity = 0.55;
            var core = Ring(64, "CzSelectBrush", 1.5); core.Opacity = 0.9;
            emblem.Children.Add(dashed); emblem.Children.Add(_pickRing); emblem.Children.Add(core);
            var icon = Cz.Icon("", 24, "CzSelectBrush"); icon.HorizontalAlignment = HorizontalAlignment.Center; icon.VerticalAlignment = VerticalAlignment.Center;
            emblem.Children.Add(icon);
            sp.Children.Add(emblem);
            _pickQ = Cz.Text(PickQuestion, 20, "CzTextBrush", "CzFontHead", FontWeights.SemiBold);
            _pickQ.HorizontalAlignment = HorizontalAlignment.Center; _pickQ.Margin = new Thickness(0, 0, 0, 18);
            sp.Children.Add(_pickQ);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            void B(string label, string glyph, string filter, string tip) => row.Children.Add(new CzButton(label, () =>
            {
                Prefs.Save(x => x.CodeFilter = filter);
                BuildTabBar(); RebuildButtons(); Filter();   // the toggles up top light to match
            }, glyph, primary: filter == "both", height: 32, tip: tip) { Margin = new Thickness(5, 0, 5, 0) });
            B("LAB PROJECTS", "", "in", "SOFTWARE PROJECTS IN THE LAB  //  SAME AS THE LAB PROJECTS BUTTON UP TOP");
            B("LOCAL PROJECTS", "", "out", "SOFTWARE PROJECTS ONLY ON THIS PC  //  SAME AS THE LOCAL PROJECTS BUTTON UP TOP");
            B("ALL PROJECTS", "", "both", "EVERY SOFTWARE PROJECT  //  BOTH UP TOP");
            sp.Children.Add(row);
            _pick.Children.Add(sp);
            return _pick;
        }

        private void ShowPick(bool show)
        {
            if (_pick == null) return;
            var was = _pick.Visibility == Visibility.Visible;
            if (show == was) return;
            _pick.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show)
            {
                _pickSpin.BeginAnimation(RotateTransform.AngleProperty, null);
                _pickPulse.BeginAnimation(ScaleTransform.ScaleXProperty, null); _pickPulse.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                _pickRing.BeginAnimation(OpacityProperty, null);
                return;
            }
            Decode.Play(_pickQ, PickQuestion, 0, 0.45);
            if (Prefs.Value.ReduceMotion) return;
            T Fps<T>(T a) where T : Timeline { Timeline.SetDesiredFrameRate(a, 30); a.RepeatBehavior = RepeatBehavior.Forever; return a; }
            _pickSpin.BeginAnimation(RotateTransform.AngleProperty, Fps(new DoubleAnimation(0, 360, TimeSpan.FromSeconds(14))));
            var grow = Fps(new DoubleAnimation(0.75, 1.55, TimeSpan.FromSeconds(2.6)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
            _pickPulse.BeginAnimation(ScaleTransform.ScaleXProperty, grow); _pickPulse.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
            _pickRing.BeginAnimation(OpacityProperty, Fps(new DoubleAnimation(0.7, 0, TimeSpan.FromSeconds(2.6)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } }));
        }
    }
}
