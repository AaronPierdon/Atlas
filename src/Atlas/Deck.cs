using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// The deck's drawn pieces (chunk S; contract docs/design/DECK.md). The three button regions are told apart by these,
    /// never by closed borders: a role-coloured tag, a micro-ruler with a light sweeping through it, two corner brackets
    /// and a floor light, a pip row, a level bar; regions are split by a column of cells lighting in turn. Ambient pieces
    /// run at ambient pace (still on low energy); every colour comes from the theme.
    /// </summary>
    public static class Deck
    {
        public static FontFamily Mono(FrameworkElement e) => (e.TryFindResource("CzFontMono") as FontFamily) ?? new FontFamily("Consolas");
        public static FormattedText Text(FrameworkElement e, string s, double size, Color c) =>
            new FormattedText(s ?? "", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Mono(e), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, c.Brush(), VisualTreeHelper.GetDpi(e).PixelsPerDip);

        /// <summary>A region's tag: a chamfered plate in the role colour, its code in the background colour.</summary>
        public static FrameworkElement Tag(string code, Tone role)
        {
            var g = new Grid { VerticalAlignment = VerticalAlignment.Center };
            var plate = new Path();
            var t = Cz.Mono(code, 9, "CzBg0Brush"); t.Margin = new Thickness(7, 1, 7, 1); t.FontWeight = FontWeights.SemiBold;
            g.Children.Add(Cz.Under(plate)); g.Children.Add(t);
            void Look() { plate.Fill = Cz.ToneColor(role).Brush(); plate.Data = Cz.Chamfer(Math.Max(4, g.ActualWidth), Math.Max(4, g.ActualHeight), 4); Cz.Glow(plate, Cz.ToneColor(role), 8, 0.6); }
            g.SizeChanged += (s, e) => Look(); ThemeService.I.Changed += Look;
            return g;
        }
    }

    /// <summary>Behind a region: a floor light fading downward and brackets on two corners (the chamfer's pair).</summary>
    public sealed class RegionFrame : FrameworkElement
    {
        public Tone Role;
        public RegionFrame(Tone role) { Role = role; IsHitTestVisible = false; ThemeService.I.Changed += InvalidateVisual; }
        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight; if (w < 8) return;
            var c = Cz.ToneColor(Role);
            var floor = new LinearGradientBrush(c.A(Cz.T.Light ? 0.07 : 0.05), c.A(0), 90); floor.Freeze();
            dc.DrawRectangle(floor, null, new Rect(0, 0, w, h));
            var p = new Pen(c.A(0.9).Brush(), 2) { StartLineCap = PenLineCap.Square, EndLineCap = PenLineCap.Square }; p.Freeze();
            double L = 12;
            dc.DrawLine(p, new Point(1, 1), new Point(L, 1)); dc.DrawLine(p, new Point(1, 1), new Point(1, L));
            dc.DrawLine(p, new Point(w - 1, h - 1), new Point(w - L, h - 1)); dc.DrawLine(p, new Point(w - 1, h - 1), new Point(w - 1, h - L));
        }
    }

    /// <summary>A line of tiny mono numbers with a light sweeping through it.</summary>
    public sealed class MicroRuler : FrameworkElement
    {
        private readonly string _text; private readonly Tone _role; private readonly double _speed; private double _t;
        public MicroRuler(string text, Tone role, double speed = 90)
        {
            _text = text; _role = role; _speed = speed; IsHitTestVisible = false; Height = 11; ClipToBounds = true;
            ThemeService.I.Changed += InvalidateVisual;
            Cz.Tick(this, dt => { _t += dt; InvalidateVisual(); return true; }, 30, Pace.Ambient);
        }
        protected override Size MeasureOverride(Size a) => new Size(Math.Min(double.IsInfinity(a.Width) ? 400 : a.Width, 400), 11);
        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth; if (w < 4) return;
            var c = Cz.ToneColor(_role);
            dc.DrawText(Deck.Text(this, _text, 8, Cz.T.TextFaint.A(0.8)), new Point(0, 0));
            if (Visuals.Fps(Pace.Ambient, 30) <= 0) return;
            double band = 60, x = (_t * _speed) % (w + band * 2) - band;
            var grad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            grad.GradientStops.Add(new GradientStop(c.A(0), 0)); grad.GradientStops.Add(new GradientStop(c, 0.5)); grad.GradientStops.Add(new GradientStop(c.A(0), 1)); grad.Freeze();
            dc.PushOpacityMask(new DrawingBrush(new GeometryDrawing(grad, null, new RectangleGeometry(new Rect(x, 0, band, 11)))) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, w, 11), ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, w, 11), Stretch = Stretch.None });
            dc.DrawText(Deck.Text(this, _text, 8, c), new Point(0, 0));
            dc.Pop();
        }
    }

    /// <summary>Between regions: a column (top layout) or a row (side bar) of small cells lighting in turn.</summary>
    public sealed class SegmentSplit : FrameworkElement
    {
        private readonly bool _vertical; private readonly int _n; private double _t;
        public SegmentSplit(bool vertical, int n = 9)
        {
            _vertical = vertical; _n = n; IsHitTestVisible = false;
            if (vertical) { Width = 26; } else { Height = 22; }
            ThemeService.I.Changed += InvalidateVisual;
            Cz.Tick(this, dt => { _t += dt; InvalidateVisual(); return true; }, 30, Pace.Ambient);
        }
        protected override void OnRender(DrawingContext dc)
        {
            var c = Cz.T.Accent; bool moving = Visuals.Fps(Pace.Ambient, 30) > 0;
            double cw = _vertical ? 7 : 12, ch = _vertical ? 4 : 3, gap = 3;
            double total = _n * (_vertical ? ch : cw) + (_n - 1) * gap;
            double x0 = _vertical ? (ActualWidth - cw) / 2 : (ActualWidth - total) / 2, y0 = _vertical ? (ActualHeight - total) / 2 : (ActualHeight - ch) / 2;
            for (int i = 0; i < _n; i++)
            {
                double ph = ((_t - i * 0.11) % 1.8 + 1.8) % 1.8 / 1.8;
                double a = moving ? 0.18 + 0.82 * Math.Max(0, 1 - Math.Abs(ph - 0.35) / 0.35) : 0.45;
                var r = _vertical ? new Rect(x0, y0 + i * (ch + gap), cw, ch) : new Rect(x0 + i * (cw + gap), y0, cw, ch);
                if (!Cz.T.Light && a > 0.6 && Visuals.Glow) dc.DrawRectangle(c.A(0.25 * a).Brush(), null, new Rect(r.X - 2, r.Y - 2, r.Width + 4, r.Height + 4));
                dc.DrawRectangle(c.A(a).Brush(), null, r);
            }
        }
    }

    /// <summary>One pip per button under a row; the lit one is where you are.</summary>
    public sealed class PipRow : FrameworkElement
    {
        private readonly int _n, _lit; private readonly Tone _role;
        public PipRow(int n, int lit, Tone role) { _n = n; _lit = lit; _role = role; Height = 9; IsHitTestVisible = false; Width = Math.Max(1, n * 12); ThemeService.I.Changed += InvalidateVisual; }
        protected override void OnRender(DrawingContext dc)
        {
            var c = Cz.ToneColor(_role);
            var ring = new Pen(Cz.T.Accent.A(0.4).Brush(), 1); ring.Freeze();
            for (int i = 0; i < _n; i++)
            {
                var p = new Point(4 + i * 12, 4.5);
                if (i == _lit)
                {
                    if (!Cz.T.Light && Visuals.Glow) { var h = new RadialGradientBrush(c.A(0.6), c.A(0)); h.Freeze(); dc.DrawEllipse(h, null, p, 8, 8); }
                    dc.DrawEllipse(c.Brush(), null, p, 3.5, 3.5);
                }
                else dc.DrawEllipse(null, ring, p, 3, 3);
            }
        }
    }

    /// <summary>A counter: shown of total as 14 squares, and the number.</summary>
    public sealed class LevelBar : FrameworkElement
    {
        private int _shown, _total;
        public LevelBar() { Height = 11; Width = 14 * 12 + 46; IsHitTestVisible = false; ThemeService.I.Changed += InvalidateVisual; }
        public void Set(int shown, int total) { if (shown == _shown && total == _total) return; _shown = shown; _total = total; ToolTip = shown + " OF " + total + " SHOWN"; InvalidateVisual(); }
        protected override void OnRender(DrawingContext dc)
        {
            var c = Cz.T.Select; int lit = _total <= 0 ? 0 : (int)Math.Round(14.0 * _shown / _total);
            for (int i = 0; i < 14; i++) dc.DrawRectangle(c.A(i < lit ? 0.95 : 0.16).Brush(), null, new Rect(i * 12, 1, 9, 9));
            dc.DrawText(Deck.Text(this, _shown.ToString("00") + "/" + _total.ToString("00"), 9.5, c), new Point(14 * 12 + 6, -1));
        }
    }

    /// <summary>Down the side bar's edge: a long pill per region (the hovered one lit) between short ones; click jumps.</summary>
    public sealed class PillRail : FrameworkElement
    {
        private readonly int _n; private int _lit; public Action<int> Jump;
        public PillRail(int n) { _n = n; Width = 10; Cursor = Cursors.Hand; ThemeService.I.Changed += InvalidateVisual; ToolTip = "REGIONS  //  CLICK: JUMP"; }
        public int Lit { get => _lit; set { if (_lit == value) return; _lit = value; InvalidateVisual(); } }
        private double Y(int i) => 6 + i * 3 * 17 + 17;
        protected override HitTestResult HitTestCore(PointHitTestParameters p) => new PointHitTestResult(this, p.HitPoint);
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            double y = e.GetPosition(this).Y; int best = 0;
            for (int i = 1; i < _n; i++) if (Math.Abs(Y(i) - y) < Math.Abs(Y(best) - y)) best = i;
            Lit = best; Jump?.Invoke(best); e.Handled = true;
        }
        protected override void OnRender(DrawingContext dc)
        {
            var a = Cz.T.Accent; var s = Cz.T.Select;
            for (int i = 0; i < _n * 3; i++)
            {
                bool longPill = i % 3 == 1, lit = longPill && i / 3 == _lit;
                double h = longPill ? 22 : 11, y = 6 + i * 17 + (17 - h) / 2;
                var r = new Rect(2, y, 6, h);
                if (lit && !Cz.T.Light && Visuals.Glow) dc.DrawRoundedRectangle(s.A(0.3).Brush(), null, new Rect(0, y - 2, 10, h + 4), 5, 5);
                dc.DrawRoundedRectangle((lit ? s : a.A(longPill ? 0.45 : 0.18)).Brush(), null, r, 3, 3);
            }
        }
        protected override Size MeasureOverride(Size a) => new Size(10, 6 + _n * 3 * 17);
    }

    /// <summary>The info pane's handle in the footer: the selection's last 7 weeks as 7×7 pixels. Click: open or hide.</summary>
    public sealed class MosaicHandle : FrameworkElement
    {
        private double[] _v = new double[49]; private bool _hot, _open; public Action Click;
        public MosaicHandle() { Width = 7 * 5 + 6 * 1.5; Height = Width; Cursor = Cursors.Hand; ThemeService.I.Changed += InvalidateVisual; }
        public void Set(double[] last49, bool open) { _v = last49 ?? new double[49]; _open = open; ToolTip = open ? "HIDE THE INFO PANE  //  THE LAST 7 WEEKS OF WHAT'S SELECTED" : "SHOW THE INFO PANE  //  THE LAST 7 WEEKS OF WHAT'S SELECTED"; InvalidateVisual(); }
        protected override void OnMouseEnter(MouseEventArgs e) { _hot = true; InvalidateVisual(); }
        protected override void OnMouseLeave(MouseEventArgs e) { _hot = false; InvalidateVisual(); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { e.Handled = true; Click?.Invoke(); }
        protected override HitTestResult HitTestCore(PointHitTestParameters p) => new PointHitTestResult(this, p.HitPoint);
        protected override void OnRender(DrawingContext dc)
        {
            var c = _open ? Cz.T.Select : Cz.T.Accent; double m = Math.Max(0.0001, _v.Max());
            if (_hot && !Cz.T.Light) { var h = new RadialGradientBrush(c.A(0.35), c.A(0)); h.Freeze(); dc.DrawEllipse(h, null, new Point(Width / 2, Height / 2), Width, Height); }
            for (int i = 0; i < 49; i++)
            {
                double v = _v[i] / m, a = v <= 0 ? 0.1 : 0.3 + 0.7 * v;
                dc.DrawRectangle(c.A(a * (_hot ? 1 : 0.85)).Brush(), null, new Rect((i / 7) * 6.5, (i % 7) * 6.5, 5, 5));
            }
        }
    }

    /// <summary>A tiny toggle: a colour swatch and a mono word (the matrix's layers, its modes, YOURS / GLOBAL).</summary>
    public sealed class MiniChip : Grid
    {
        private readonly Path _bg = new Path { StrokeThickness = 1 }; private readonly Rectangle _sw; private readonly TextBlock _t;
        private bool _on, _hot; private readonly Func<Color> _color;
        public Action Click;
        public MiniChip(string label, Func<Color> color, bool on, double height = 20, double size = 9)
        {
            _color = color; _on = on; Height = height; Cursor = Cursors.Hand; Background = Brushes.Transparent; Margin = new Thickness(0, 0, 5, 5);
            Children.Add(Cz.Under(_bg));
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(7, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            if (color != null) { _sw = new Rectangle { Width = 7, Height = 7, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center }; sp.Children.Add(_sw); }
            _t = Cz.Mono(label, size, "CzTextDimBrush"); _t.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(_t);
            Children.Add(sp);
            SizeChanged += (s, e) => Look(); ThemeService.I.Changed += Look;
            MouseEnter += (s, e) => { _hot = true; Look(); }; MouseLeave += (s, e) => { _hot = false; Look(); };
            MouseLeftButtonUp += (s, e) => { e.Handled = true; Click?.Invoke(); };
        }
        public bool On { get => _on; set { _on = value; Look(); } }
        private void Look()
        {
            var c = _on ? Cz.T.Select : Cz.T.Accent; var sc = _color?.Invoke() ?? c;
            _bg.Data = Cz.Chamfer(Math.Max(4, ActualWidth), Math.Max(4, ActualHeight), 4);
            _bg.Fill = c.A(_on ? 0.16 : _hot ? 0.12 : 0.03).Brush(); _bg.Stroke = c.A(_on || _hot ? 0.85 : 0.3).Brush();
            if (_sw != null) { _sw.Fill = sc.A(_on ? 1 : 0.35).Brush(); if (_on) Cz.Glow(_sw, sc, 6, 0.8); else _sw.Effect = null; }
            _t.SetResourceReference(TextBlock.ForegroundProperty, _on ? "CzSelectBrush" : _hot ? "CzAccentBrush" : "CzTextDimBrush");
        }
    }

    /// <summary>
    /// The activity matrix (DECK.md D7): Grid (GitHub's 7 × weeks shape), Strata (a strip per layer, a column per week)
    /// or Comb (hex cells). Layers: 0 commits, 1 files, 2 notes, 3 syncs, 4 GitHub's own calendar (may be null). Five
    /// levels by quarters of the busiest cell; one layer on = its colour, several = the accent; the top level glows.
    /// Columns decode in left to right on every new selection; a soft light sweeps across (ambient).
    /// </summary>
    public sealed class ActivityMatrix : FrameworkElement
    {
        public static readonly string[] Names = { "COMMITS", "FILES", "NOTES", "SYNCS", "GITHUB" };
        public static readonly double[] Weight = { 1, 0.6, 3, 2, 1 };
        private double[][] _layers = new double[5][];
        private bool[] _on = { true, true, true, false, false };
        private DateTime _today = DateTime.Today, _start = DateTime.Today.AddDays(-364);
        public string Mode = "grid";
        public int Weeks = 52;
        public double Cell = 11, Gap = 3;
        private double _in = 1, _sw; private readonly Action _wake;
        private readonly ToolTip _tip = new ToolTip();
        private const double LabelW = 30, Top = 15, Foot = 20;

        public ActivityMatrix()
        {
            ToolTip = _tip; ToolTipService.SetInitialShowDelay(this, 150);
            ThemeService.I.Changed += InvalidateVisual;
            _wake = Cz.Tick(this, dt => { _in = Math.Min(1, _in + dt / 0.7); InvalidateVisual(); return _in < 1; }, 60, Pace.Feedback);
            Cz.Tick(this, dt => { _sw += dt; if (_in >= 1) InvalidateVisual(); return true; }, 24, Pace.Ambient);
        }

        public static Color ColorOf(int layer)
        {
            var T = Cz.T;
            return layer switch { 0 => T.Accent, 1 => T.Select, 2 => T.Warn, 3 => T.Select.Mix(T.Danger, 0.55), _ => T.Text.Mix(T.Accent, 0.35) };
        }

        public void Set(double[][] layers, bool[] on, DateTime start, bool replay)
        {
            _layers = layers; _on = on; _start = start.Date; _today = start.Date.AddDays(ActivityData.Days - 1);
            if (replay && !Cz.Still) { _in = 0; _wake(); }
            InvalidateMeasure(); InvalidateVisual();
        }

        private int Layers => _layers[4] != null ? 5 : 4;
        private double HexW => Cell * 1.3;

        protected override Size MeasureOverride(Size a)
        {
            double step = Cell + Gap;
            if (Mode == "strata") return new Size(64 + Weeks * step, Top + Layers * (Cell + 5) + Foot);
            if (Mode == "comb") return new Size(LabelW + Weeks * (HexW + 2) + HexW / 2, Top + 7 * HexW * 0.86 + HexW * 0.3 + Foot);
            return new Size(LabelW + Weeks * step, Top + 7 * step + Foot);
        }

        private DateTime Sunday0 => _today.AddDays(-(int)_today.DayOfWeek).AddDays(-(Weeks - 1) * 7);
        private int DayIndex(DateTime d) => (int)(d - _start).TotalDays;
        private double Value(int i, int only = -1)
        {
            if (i < 0 || i >= ActivityData.Days) return -1;
            double v = 0;
            for (int l = 0; l < 5; l++) { if (only >= 0 ? l != only : !_on[l]) continue; var a = _layers[l]; if (a != null) v += a[i] * Weight[l]; }
            return v;
        }
        private Color Hue() { int n = 0, which = 0; for (int l = 0; l < 5; l++) if (_on[l] && _layers[l] != null) { n++; which = l; } return n == 1 ? ColorOf(which) : Cz.T.Accent; }
        private static int Level(double v, double max) => v <= 0 ? 0 : v < max * 0.25 ? 1 : v < max * 0.5 ? 2 : v < max * 0.75 ? 3 : 4;
        private static readonly double[] Alpha = { 0.08, 0.3, 0.52, 0.76, 1 };

        protected override void OnRender(DrawingContext dc)
        {
            var T = Cz.T; double w = ActualWidth, h = ActualHeight; if (w < 20) return;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
            var hue = Hue(); var faint = T.TextFaint;
            bool glow = !T.Light && Visuals.Glow;
            double step = Cell + Gap, x0 = Mode == "strata" ? 64 : LabelW;
            // month labels
            for (int c = 0; c < Weeks; c++)
            {
                var d = Sunday0.AddDays(c * 7);
                if (d.Day <= 7) dc.DrawText(Deck.Text(this, d.ToString("MMM", CultureInfo.InvariantCulture).ToUpperInvariant(), 8.5, faint), new Point(x0 + c * (Mode == "comb" ? HexW + 2 : step), 0));
            }
            double reveal = 1 - Math.Pow(1 - _in, 2);
            double Fade(int c) { double k = reveal * (Weeks + 4) - c; return Math.Clamp(k / 4, 0, 1); }
            if (Mode == "strata")
            {
                int row = 0;
                for (int l = 0; l < 5; l++)
                {
                    if (_layers[l] == null) continue;
                    var col = ColorOf(l); double y = Top + row * (Cell + 5);
                    dc.DrawText(Deck.Text(this, Names[l], 8.5, _on[l] ? col : faint), new Point(0, y));
                    var sums = new double[Weeks];
                    for (int c = 0; c < Weeks; c++) for (int r = 0; r < 7; r++) { var di = DayIndex(Sunday0.AddDays(c * 7 + r)); if (di >= 0 && di < ActivityData.Days) sums[c] += _layers[l][di]; }
                    double m = Math.Max(1e-9, sums.Max());
                    for (int c = 0; c < Weeks; c++)
                    {
                        int lv = Level(sums[c], m); double f = Fade(c);
                        var r = new Rect(x0 + c * step, y, Cell, Cell);
                        dc.DrawRectangle(col.A(Alpha[lv] * (_on[l] ? 1 : 0.35) * f).Brush(), null, r);
                        if (lv == 4 && glow && _on[l]) dc.DrawRectangle(col.A(0.25 * f).Brush(), null, new Rect(r.X - 2, r.Y - 2, r.Width + 4, r.Height + 4));
                    }
                    row++;
                }
            }
            else
            {
                // weekday labels
                foreach (var (r, s) in new[] { (1, "MON"), (3, "WED"), (5, "FRI") })
                    dc.DrawText(Deck.Text(this, s, 8, faint), new Point(0, Top + (Mode == "comb" ? r * HexW * 0.86 : r * step) - 1));
                double max = 1e-9;
                for (int i = 0; i < ActivityData.Days; i++) max = Math.Max(max, Value(i));
                for (int c = 0; c < Weeks; c++)
                {
                    double f = Fade(c);
                    for (int r = 0; r < 7; r++)
                    {
                        var d = Sunday0.AddDays(c * 7 + r); if (d > _today) continue;
                        double v = Value(DayIndex(d)); if (v < 0) continue;
                        int lv = Level(v, max);
                        var col = hue.A(Alpha[lv] * f);
                        if (Mode == "comb")
                        {
                            double hw = HexW, cx = x0 + c * (hw + 2) + (r % 2 == 1 ? hw / 2 : 0) + hw / 2, cy = Top + r * hw * 0.86 + hw / 2;
                            var g = new StreamGeometry();
                            using (var ctx = g.Open()) for (int k = 0; k < 6; k++) { double an = Math.PI / 3 * k + Math.PI / 6; var p = new Point(cx + hw * 0.52 * Math.Cos(an), cy + hw * 0.52 * Math.Sin(an)); if (k == 0) ctx.BeginFigure(p, true, true); else ctx.LineTo(p, true, false); }
                            g.Freeze(); dc.DrawGeometry(col.Brush(), null, g);
                        }
                        else
                        {
                            var rc = new Rect(x0 + c * step, Top + r * step, Cell, Cell);
                            if (lv == 4 && glow) dc.DrawRectangle(hue.A(0.28 * f).Brush(), null, new Rect(rc.X - 2, rc.Y - 2, rc.Width + 4, rc.Height + 4));
                            dc.DrawRectangle(col.Brush(), null, rc);
                            if (f > 0 && f < 1) dc.DrawRectangle(Colors.White.A(0.35 * (1 - f)).Brush(), null, rc);   // the decode edge
                        }
                    }
                }
            }
            // the sweep (ambient)
            if (_in >= 1 && glow && Visuals.Fps(Pace.Ambient, 24) > 0)
            {
                double gw = w - x0, bw = gw * 0.2, x = x0 + (_sw * 0.22 % 1.4 - 0.2) * gw;
                var b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(x - bw, 0), EndPoint = new Point(x + bw, 0) };
                b.GradientStops.Add(new GradientStop(Colors.Transparent, 0)); b.GradientStops.Add(new GradientStop(T.Text.A(0.07), 0.5)); b.GradientStops.Add(new GradientStop(Colors.Transparent, 1)); b.Freeze();
                dc.DrawRectangle(b, null, new Rect(x0, Top, gw, h - Top - Foot));
            }
            // legend
            double lx = w - 5 * 13 - 62, ly = h - 13;
            dc.DrawText(Deck.Text(this, "LESS", 8, faint), new Point(lx, ly - 1));
            for (int i = 0; i < 5; i++) dc.DrawRectangle(hue.A(Alpha[i]).Brush(), null, new Rect(lx + 26 + i * 13, ly, 10, 10));
            dc.DrawText(Deck.Text(this, "MORE", 8, faint), new Point(lx + 26 + 5 * 13 + 4, ly - 1));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = e.GetPosition(this); double step = Cell + Gap;
            string tip = null;
            if (Mode == "strata")
            {
                int c = (int)((p.X - 64) / step), row = (int)((p.Y - Top) / (Cell + 5));
                int l = -1, k = -1; for (int i = 0; i < 5; i++) { if (_layers[i] == null) continue; k++; if (k == row) { l = i; break; } }
                if (c >= 0 && c < Weeks && l >= 0)
                {
                    double s = 0; for (int r = 0; r < 7; r++) { var di = DayIndex(Sunday0.AddDays(c * 7 + r)); if (di >= 0 && di < ActivityData.Days) s += _layers[l][di]; }
                    tip = "WEEK OF " + Sunday0.AddDays(c * 7).ToString("MMM d", CultureInfo.InvariantCulture).ToUpperInvariant() + "  //  " + Names[l] + " " + s;
                }
            }
            else
            {
                int c, r;
                if (Mode == "comb") { r = (int)((p.Y - Top) / (HexW * 0.86)); c = (int)((p.X - LabelW - (r % 2 == 1 ? HexW / 2 : 0)) / (HexW + 2)); }
                else { c = (int)((p.X - LabelW) / step); r = (int)((p.Y - Top) / step); }
                if (c >= 0 && c < Weeks && r >= 0 && r < 7)
                {
                    var d = Sunday0.AddDays(c * 7 + r); int i = DayIndex(d);
                    if (d <= _today && i >= 0 && i < ActivityData.Days)
                    {
                        var parts = new List<string>();
                        for (int l = 0; l < 5; l++) if (_layers[l] != null && _layers[l][i] > 0) parts.Add(Names[l] + " " + _layers[l][i]);
                        tip = d.ToString("ddd MMM d yyyy", CultureInfo.InvariantCulture).ToUpperInvariant() + "  //  " + (parts.Count == 0 ? "NOTHING" : string.Join("  ·  ", parts));
                    }
                }
            }
            _tip.Content = tip; _tip.Visibility = tip == null ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
