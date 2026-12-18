using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Atlas.Sdk;

namespace Atlas.Weaver
{
    /// <summary>Story Weaver's colours: theme roles per kind (an entry's own colour wins), never literals.</summary>
    public static class Wv
    {
        public static Color KindColor(Kind k)
        {
            var T = Cz.T;
            return k switch
            {
                Weaver.Kind.Persona => T.Accent, Weaver.Kind.Ordo => T.Warn, Weaver.Kind.Locus => T.Select, Weaver.Kind.Relic => T.Ok,
                Weaver.Kind.Event => T.Danger.Mix(T.Warn, 0.35), Weaver.Kind.Book => T.Text, Weaver.Kind.Chapter => T.TextDim,
                Weaver.Kind.Scene => T.Select.Mix(T.Text, 0.4), _ => T.TextDim,
            };
        }
        public static Color Of(Entry e) => e == null ? Cz.T.TextDim : Prefs.Hex(e.Get("color")) is Color c ? c : KindColor(e.Kind);

        /// <summary>A bond type's colour: warm for love and kin, select for allies, danger for enemies.</summary>
        public static Color Bond(string type)
        {
            var T = Cz.T;
            return (type ?? "").ToLowerInvariant() switch
            {
                "love" => T.Danger.Mix(T.Warn, 0.5), "kin" => T.Warn, "ally" or "friend" => T.Select, "mentor" or "student" => T.Accent,
                "rival" => T.Warn.Mix(T.Danger, 0.5), "enemy" => T.Danger, "master" or "servant" => T.TextDim, "creator" => T.Ok, _ => T.TextFaint,
            };
        }

        /// <summary>The theme's palette for eras and books (cycled).</summary>
        public static Color Cycle(int i)
        {
            var T = Cz.T; var all = new[] { T.Accent, T.Select, T.Warn, T.Ok, T.Danger, T.Accent.Mix(T.Select, 0.5), T.Warn.Mix(T.Ok, 0.5) };
            return all[((i % all.Length) + all.Length) % all.Length];
        }

        public static string Hex(Color c) => "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");

        public static FormattedText Ft(string s, double size, Color c, bool mono = false, bool bold = false, double dpi = 1)
        {
            var T = Cz.T;
            var tf = new Typeface(mono ? T.FontMono : T.FontUi, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal);
            return new FormattedText(s ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, size, c.Brush(), dpi);
        }

        /// <summary>A soft glowing star (core + halo), the Weaver's mark for a thing in the world.</summary>
        public static void Star(DrawingContext dc, Point p, double r, Color c, double lit = 0)
        {
            if (!Cz.T.Light && Visuals.Glow)
            {
                var halo = new RadialGradientBrush(c.A(0.35 + 0.3 * lit), c.A(0)); halo.Freeze();
                dc.DrawEllipse(halo, null, p, r * (3 + lit), r * (3 + lit));
            }
            dc.DrawEllipse(c.A(0.9).Brush(), null, p, r, r);
            dc.DrawEllipse(Colors.White.A(0.55 + 0.3 * lit).Brush(), null, p, r * 0.42, r * 0.42);
        }
    }

    /// <summary>
    /// The Weaver's floor: deep space. Nebula clouds in the theme's colours and a field of stars, still on low graphics
    /// levels; on FULL the clouds drift and the stars breathe. Solid, so nothing under the layer shows through.
    /// </summary>
    public sealed class Nebula : FrameworkElement
    {
        private double _t; private DrawingGroup _stars; private Size _for; private string _theme;
        private readonly List<(double x, double y, double r, double ph)> _pts = new List<(double, double, double, double)>();
        public Nebula()
        {
            IsHitTestVisible = false;
            ThemeService.I.Changed += () => { _stars = null; InvalidateVisual(); };
            // Pace.Ambient stops below FULL by itself (and wakes again when the level comes back)
            Cz.Tick(this, dt => { if (Visuals.Level == VisualLevel.Full) { _t += dt; InvalidateVisual(); } return true; }, 20, Pace.Ambient);
        }
        private void Build(Size s)
        {
            var T = Cz.T; var r = new Random(11);
            _pts.Clear();
            int n = (int)Math.Clamp(s.Width * s.Height / 5200, 80, 420);
            for (int i = 0; i < n; i++) _pts.Add((r.NextDouble(), r.NextDouble(), 0.4 + Math.Pow(r.NextDouble(), 3) * 1.6, r.NextDouble() * 6.28));
            _stars = new DrawingGroup();
            using (var dc = _stars.Open())
                foreach (var (x, y, rr, ph) in _pts)
                    dc.DrawEllipse((ph > 4.4 ? T.Select : ph > 2.2 ? T.Text : T.Accent).A(0.25 + 0.35 * (rr / 2)).Brush(), null, new Point(x * s.Width, y * s.Height), rr, rr);
            _stars.Freeze(); _for = s; _theme = T.Id;
        }
        protected override void OnRender(DrawingContext dc)
        {
            var s = RenderSize; if (s.Width < 10 || s.Height < 10) return;
            var T = Cz.T;
            var floor = new LinearGradientBrush(T.Bg0, T.Bg1.Mix(T.Bg0, 0.5), 90); floor.Freeze();
            dc.DrawRectangle(floor, null, new Rect(s));
            if (T.Light) return;
            if (_stars == null || _for != s || _theme != T.Id) Build(s);
            double w = s.Width, h = s.Height, lv = Visuals.Level == VisualLevel.Static ? 0.6 : 1;
            var clouds = new[]
            {
                (0.18 + 0.03 * Math.Sin(_t * 0.05), 0.28 + 0.02 * Math.Cos(_t * 0.04), 0.55, T.Accent, 0.10),
                (0.82 + 0.03 * Math.Cos(_t * 0.045), 0.70 + 0.03 * Math.Sin(_t * 0.05), 0.5, T.Select, 0.09),
                (0.55 + 0.04 * Math.Sin(_t * 0.03 + 2), 0.12, 0.38, T.Warn.Mix(T.Danger, 0.3), 0.05),
                (0.4, 0.86 + 0.02 * Math.Sin(_t * 0.06), 0.42, T.Accent.Mix(T.Select, 0.5), 0.06),
            };
            foreach (var (cx, cy, rad, c, a) in clouds)
            {
                var p = new Point(cx * w, cy * h); double R = Math.Max(w, h) * rad;
                var b = new RadialGradientBrush { Center = p, GradientOrigin = p, RadiusX = R, RadiusY = R * 0.6, MappingMode = BrushMappingMode.Absolute };
                b.GradientStops.Add(new GradientStop(c.A(a * lv), 0)); b.GradientStops.Add(new GradientStop(c.A(a * 0.35 * lv), 0.45)); b.GradientStops.Add(new GradientStop(c.A(0), 1));
                b.Freeze(); dc.DrawRectangle(b, null, new Rect(s));
            }
            dc.PushOpacity(0.8 * lv); dc.DrawDrawing(_stars); dc.Pop();
            if (Visuals.Level == VisualLevel.Full)
                for (int i = 0; i < _pts.Count; i += 9)
                {
                    var (x, y, rr, ph) = _pts[i];
                    double tw = Math.Max(0, Math.Sin(_t * 1.3 + ph * 3));
                    if (tw < 0.6) continue;
                    var halo = new RadialGradientBrush(T.Text.A(0.35 * tw), T.Text.A(0)); halo.Freeze();
                    dc.DrawEllipse(halo, null, new Point(x * w, y * h), rr * 5, rr * 5);
                }
            var vig = new RadialGradientBrush { RadiusX = 0.8, RadiusY = 0.8 };
            vig.GradientStops.Add(new GradientStop(Colors.Transparent, 0.5)); vig.GradientStops.Add(new GradientStop(T.Bg0.A(0.75), 1)); vig.Freeze();
            dc.DrawRectangle(vig, null, new Rect(s));
        }
    }

    /// <summary>A Weaver card: glass tinted by the entry's colour, its glyph, name, blurb and a line of facts.</summary>
    public sealed class EntryCard : Grid
    {
        private readonly Glass _g;
        public EntryCard(Entry e, string facts, Action open, double width = 286, double height = 138, FrameworkElement extra = null)
        {
            Width = width; Height = height; Margin = new Thickness(0, 0, 14, 14); Cursor = Cursors.Hand; Background = Brushes.Transparent;
            var c = Wv.Of(e);
            _g = new Glass { Tint = c, Cut = 10 };
            Children.Add(_g);
            var g = new Grid { Margin = new Thickness(16, 12, 14, 10) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition());
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var top = new DockPanel();
            var orb = new StarDot(c, 5) { Width = 22, Height = 22, Margin = new Thickness(-4, 0, 6, 0) };
            DockPanel.SetDock(orb, Dock.Left); top.Children.Add(orb);
            var kind = Cz.Mono(Schema.Singular(e.Kind).ToUpperInvariant(), 9, "CzTextFaintBrush"); kind.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(kind, Dock.Right); top.Children.Add(kind);
            var name = Cz.Text(e.Name, 15.5, "CzTextBrush", "CzFontHead", FontWeights.SemiBold); name.VerticalAlignment = VerticalAlignment.Center;
            top.Children.Add(name);
            g.Children.Add(top);
            var blurb = Cz.Text(e.Blurb, 12, "CzTextDimBrush"); blurb.TextWrapping = TextWrapping.Wrap; blurb.TextTrimming = TextTrimming.WordEllipsis; blurb.Margin = new Thickness(0, 6, 0, 4);
            Grid.SetRow(blurb, 1); g.Children.Add(blurb);
            var bottom = new DockPanel();
            if (extra != null) { DockPanel.SetDock(extra, Dock.Right); bottom.Children.Add(extra); }
            var f = Cz.Mono(facts ?? "", 9.5, "CzAccentBrush"); f.VerticalAlignment = VerticalAlignment.Center;
            f.SetValue(TextBlock.ForegroundProperty, c.Mix(Cz.T.Text, 0.25).Brush());
            bottom.Children.Add(f);
            Grid.SetRow(bottom, 2); g.Children.Add(bottom);
            Children.Add(g);
            MouseEnter += (s, a) => Lit(1); MouseLeave += (s, a) => Lit(0);
            MouseLeftButtonUp += (s, a) => { a.Handled = true; open?.Invoke(); };
        }
        private void Lit(double to) => _g.Lit = to;
    }

    /// <summary>The Moirai at work: threads of light running across a loom (still on low graphics levels).</summary>
    public sealed class Loom : FrameworkElement
    {
        private double _t;
        public Loom() { IsHitTestVisible = false; Cz.Tick(this, dt => { _t += dt; InvalidateVisual(); return true; }, 30, Pace.Feedback); }
        protected override void OnRender(DrawingContext dc)
        {
            var T = Cz.T; double w = ActualWidth, h = ActualHeight; if (w < 10) return;
            var pen = new Pen(T.Line.A(0.6).Brush(), 1); pen.Freeze();
            for (int i = 0; i < 3; i++) dc.DrawLine(pen, new Point(0, h * (i + 1) / 4), new Point(w, h * (i + 1) / 4));
            for (int i = 0; i < 3; i++)
            {
                var c = i == 1 ? T.Select : i == 2 ? T.Warn : T.Accent;
                double x = ((_t * (0.35 + 0.12 * i) + i * 0.33) % 1.2 - 0.1) * w, y = h * (i + 1) / 4;
                var band = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(x - 70, 0), EndPoint = new Point(x, 0) };
                band.GradientStops.Add(new GradientStop(c.A(0), 0)); band.GradientStops.Add(new GradientStop(c.A(0.85), 1)); band.Freeze();
                dc.DrawRectangle(band, null, new Rect(x - 70, y - 1, 70, 2));
                Wv.Star(dc, new Point(x, y), 2.4, c, 0.5);
            }
        }
    }

    /// <summary>A star (a glowing dot) as an element.</summary>
    public sealed class StarDot : FrameworkElement
    {
        private readonly Color _c; private readonly double _r;
        public StarDot(Color c, double r) { _c = c; _r = r; IsHitTestVisible = false; }
        protected override void OnRender(DrawingContext dc) => Wv.Star(dc, new Point(ActualWidth / 2, ActualHeight / 2), _r, _c);
    }

    /// <summary>A 0..100 slider in the Atlas look: a chamfered track, the lit part glowing, drag or wheel to set.</summary>
    public sealed class WSlider : FrameworkElement
    {
        private double _v; private bool _drag, _hot;
        public Color? Tint;
        public Action<int> Changed;
        public double Value { get => _v; set { _v = Math.Clamp(value, 0, 100); InvalidateVisual(); } }
        public WSlider(double v, Action<int> changed) { _v = Math.Clamp(v, 0, 100); Changed = changed; Height = 16; Cursor = Cursors.Hand; Focusable = false; }
        protected override void OnRender(DrawingContext dc)
        {
            var T = Cz.T; double w = ActualWidth, h = ActualHeight; if (w < 8) return;
            var c = Tint ?? T.Accent;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
            double y = h / 2 - 3; var track = Cz.Chamfer(w, 6, 2);
            dc.PushTransform(new TranslateTransform(0, y));
            dc.DrawGeometry(T.Line.A(0.5).Brush(), null, track);
            double x = w * _v / 100;
            if (x > 1)
            {
                var lit = new LinearGradientBrush(c.A(0.35), c.A(_hot || _drag ? 1 : 0.85), 0); lit.Freeze();
                dc.PushClip(new RectangleGeometry(new Rect(0, 0, x, 6)));
                dc.DrawGeometry(lit, null, track); dc.Pop();
            }
            for (int i = 1; i < 10; i++) dc.DrawRectangle(T.Bg0.A(0.5).Brush(), null, new Rect(w * i / 10, 0, 1, 6));
            dc.Pop();
            Wv.Star(dc, new Point(Math.Clamp(x, 3, w - 3), h / 2), _hot || _drag ? 3.6 : 3, c, _hot ? 0.6 : 0);
        }
        protected override void OnMouseEnter(MouseEventArgs e) { _hot = true; InvalidateVisual(); }
        protected override void OnMouseLeave(MouseEventArgs e) { _hot = false; InvalidateVisual(); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { _drag = true; CaptureMouse(); Set(e.GetPosition(this).X); e.Handled = true; }
        protected override void OnMouseMove(MouseEventArgs e) { if (_drag) Set(e.GetPosition(this).X); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!_drag) return; _drag = false; ReleaseMouseCapture(); Changed?.Invoke((int)Math.Round(_v)); e.Handled = true; }
        protected override void OnMouseWheel(MouseWheelEventArgs e) { Value = _v + (e.Delta > 0 ? 5 : -5); Changed?.Invoke((int)Math.Round(_v)); e.Handled = true; }
        private void Set(double x) { Value = Math.Round(x / Math.Max(1, ActualWidth) * 100); }
    }

    /// <summary>A persona's mind as a radar: six traits on a hexagon, the shape filled with its colour.</summary>
    public sealed class Radar : FrameworkElement
    {
        public (string label, double v)[] Axes = Array.Empty<(string, double)>();
        public Color Tint;
        public Radar() { IsHitTestVisible = false; }
        protected override void OnRender(DrawingContext dc)
        {
            var T = Cz.T; double w = ActualWidth, h = ActualHeight; int n = Axes.Length; if (n < 3 || w < 40) return;
            var c = new Point(w / 2, h / 2); double R = Math.Min(w, h) / 2 - 26;
            Point At(int i, double k) { double a = -Math.PI / 2 + 2 * Math.PI * i / n; return new Point(c.X + Math.Cos(a) * R * k, c.Y + Math.Sin(a) * R * k); }
            var grid = new Pen(T.Line.A(0.7).Brush(), 1); grid.Freeze();
            foreach (var ring in new[] { 0.25, 0.5, 0.75, 1.0 })
            {
                var g = new StreamGeometry();
                using (var ctx = g.Open()) { ctx.BeginFigure(At(0, ring), false, true); for (int i = 1; i < n; i++) ctx.LineTo(At(i, ring), true, false); }
                g.Freeze(); dc.DrawGeometry(null, grid, g);
            }
            for (int i = 0; i < n; i++) dc.DrawLine(grid, c, At(i, 1));
            var shape = new StreamGeometry();
            using (var ctx = shape.Open()) { ctx.BeginFigure(At(0, Axes[0].v / 100), true, true); for (int i = 1; i < n; i++) ctx.LineTo(At(i, Axes[i].v / 100), true, false); }
            shape.Freeze();
            var fill = new RadialGradientBrush(Tint.A(0.45), Tint.A(0.12)); fill.Freeze();
            var edge = new Pen(Tint.A(0.95).Brush(), 1.6); edge.Freeze();
            dc.DrawGeometry(fill, edge, shape);
            for (int i = 0; i < n; i++)
            {
                Wv.Star(dc, At(i, Axes[i].v / 100), 2.6, Tint);
                var ft = Wv.Ft(Axes[i].label.ToUpperInvariant() + "  " + (int)Axes[i].v, 9, T.TextDim, mono: true);
                var p = At(i, 1.0); double dx = p.X < c.X - 4 ? -ft.Width - 6 : p.X > c.X + 4 ? 6 : -ft.Width / 2;
                double dy = p.Y < c.Y - 4 ? -ft.Height - 2 : p.Y > c.Y + 4 ? 2 : -ft.Height / 2;
                dc.DrawText(ft, new Point(p.X + dx, p.Y + dy));
            }
        }
    }

    /// <summary>A book's tension across its scenes: a glowing line over the chapters, a star per scene (click opens it).</summary>
    public sealed class TensionLine : FrameworkElement
    {
        public List<(Entry scene, double v, string chapter)> Points = new List<(Entry, double, string)>();
        public Color Tint;
        public Action<Entry> Open;
        private int _hot = -1;
        public TensionLine() { Height = 150; Cursor = Cursors.Hand; }
        private Point P(int i)
        {
            double w = ActualWidth, h = ActualHeight, padX = 18, padY = 22;
            double x = Points.Count <= 1 ? w / 2 : padX + (w - 2 * padX) * i / (Points.Count - 1);
            return new Point(x, h - padY - (h - 2 * padY) * Points[i].v / 100);
        }
        protected override void OnRender(DrawingContext dc)
        {
            var T = Cz.T; double w = ActualWidth, h = ActualHeight; if (w < 40) return;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
            var faint = new Pen(T.Line.A(0.6).Brush(), 1) { DashStyle = DashStyles.Dot }; faint.Freeze();
            foreach (var k in new[] { 0.25, 0.5, 0.75 }) dc.DrawLine(faint, new Point(0, 22 + (h - 44) * k), new Point(w, 22 + (h - 44) * k));
            if (Points.Count == 0) { dc.DrawText(Wv.Ft("NO SCENES YET  //  ADD SCENES TO SEE THE BOOK'S TENSION", 10, T.TextFaint, true), new Point(18, h / 2 - 6)); return; }
            // chapter marks
            string last = null;
            for (int i = 0; i < Points.Count; i++)
            {
                if (Points[i].chapter == last) continue;
                last = Points[i].chapter; var p = P(i);
                var pen = new Pen(T.Line.Brush(), 1); pen.Freeze();
                dc.DrawLine(pen, new Point(p.X, 14), new Point(p.X, h - 14));
                dc.DrawText(Wv.Ft((last ?? "").ToUpperInvariant(), 8.5, T.TextFaint, true), new Point(p.X + 4, 2));
            }
            if (Points.Count > 1)
            {
                var g = new StreamGeometry(); var area = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    ctx.BeginFigure(P(0), false, false);
                    for (int i = 1; i < Points.Count; i++) { var a = P(i - 1); var b = P(i); double mx = (a.X + b.X) / 2; ctx.BezierTo(new Point(mx, a.Y), new Point(mx, b.Y), b, true, true); }
                }
                using (var ctx = area.Open())
                {
                    ctx.BeginFigure(new Point(P(0).X, h - 14), true, true); ctx.LineTo(P(0), false, false);
                    for (int i = 1; i < Points.Count; i++) { var a = P(i - 1); var b = P(i); double mx = (a.X + b.X) / 2; ctx.BezierTo(new Point(mx, a.Y), new Point(mx, b.Y), b, false, true); }
                    ctx.LineTo(new Point(P(Points.Count - 1).X, h - 14), false, false);
                }
                g.Freeze(); area.Freeze();
                var fill = new LinearGradientBrush(Tint.A(0.28), Tint.A(0.0), 90); fill.Freeze();
                dc.DrawGeometry(fill, null, area);
                if (!T.Light && Visuals.Glow) { var glow = new Pen(Tint.A(0.25).Brush(), 7); glow.Freeze(); dc.DrawGeometry(null, glow, g); }
                var line = new Pen(Tint.Brush(), 2); line.Freeze();
                dc.DrawGeometry(null, line, g);
            }
            for (int i = 0; i < Points.Count; i++) Wv.Star(dc, P(i), i == _hot ? 4.2 : 3, Wv.Of(Points[i].scene).Mix(Tint, 0.5), i == _hot ? 0.8 : 0);
            if (_hot >= 0)
            {
                var p = P(_hot); var ft = Wv.Ft(Points[_hot].scene.Name + "  ·  " + (int)Points[_hot].v, 11, T.Text);
                double x = Math.Clamp(p.X - ft.Width / 2, 2, w - ft.Width - 2);
                dc.DrawRectangle(T.Bg0.A(0.85).Brush(), null, new Rect(x - 6, p.Y - 30, ft.Width + 12, ft.Height + 6));
                dc.DrawText(ft, new Point(x, p.Y - 27));
            }
        }
        private int Hit(Point m) { for (int i = 0; i < Points.Count; i++) if ((P(i) - m).Length < 10) return i; return -1; }
        protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.GetPosition(this)); if (h != _hot) { _hot = h; InvalidateVisual(); } }
        protected override void OnMouseLeave(MouseEventArgs e) { _hot = -1; InvalidateVisual(); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { int h = Hit(e.GetPosition(this)); if (h >= 0) { e.Handled = true; Open?.Invoke(Points[h].scene); } }
    }

    /// <summary>
    /// CHRONOS: the timeline. Eras as bands, events as stars sized by their weight (a bar when they last), on one lane or
    /// a lane per persona / place so a life reads left to right. Wheel zooms where the mouse is, drag pans, a click opens
    /// an event, a double-click on empty sky makes one at that moment.
    /// </summary>
    public sealed class ChronosView : FrameworkElement
    {
        public Mythos M;
        /// <summary>"era" | "personae" | "loci".</summary>
        public string Lanes = "era";
        public bool Compact;
        public Action<Entry> Open;
        public Action<double> NewAt;
        private double _a = double.NaN, _b;
        private Point _down; private bool _dragging; private double _da, _db;
        private readonly List<(Rect r, Entry e)> _hits = new List<(Rect, Entry)>();
        private Entry _hot; private double _t;
        private const double LabelW = 150;

        public ChronosView()
        {
            ClipToBounds = true; Cursor = Cursors.Cross; Focusable = false;
            Cz.Tick(this, dt => { if (Visuals.Level == VisualLevel.Full) { _t += dt; InvalidateVisual(); } return true; }, 24, Pace.Ambient);
        }

        public void Fit()
        {
            var ev = M?.Timeline() ?? new List<Entry>();
            var ts = ev.Select(e => e.Num("when", 0)).Concat(ev.Select(e => e.Num("when", 0) + Math.Max(0, e.Num("span", 0))))
                .Concat(M?.Config.Eras.SelectMany(x => new[] { x.From, x.To }) ?? Enumerable.Empty<double>()).ToList();
            if (ts.Count == 0) { _a = 0; _b = 100; }
            else { _a = ts.Min(); _b = ts.Max(); if (_b - _a < 1) { _a -= 5; _b += 5; } double pad = (_b - _a) * 0.06; _a -= pad; _b += pad; }
            InvalidateVisual();
        }

        private double Left => Lanes == "era" || Compact ? 14 : LabelW;
        private double X(double t) => Left + (ActualWidth - Left - 14) * (t - _a) / (_b - _a);
        private double T(double x) => _a + (x - Left) / Math.Max(1, ActualWidth - Left - 14) * (_b - _a);

        private List<(string name, Entry e, Color c)> LaneList()
        {
            var list = new List<(string, Entry, Color)>();
            if (M == null || Lanes == "era" || Compact) { list.Add(("", null, Cz.T.Accent)); return list; }
            var kinds = Lanes == "loci" ? new[] { Kind.Locus } : new[] { Kind.Persona, Kind.Ordo };
            string key = Lanes == "loci" ? "where" : "who";
            var counts = M.Of(kinds).Select(x => (x, n: M.Of(Kind.Event).Count(ev => ev.List(key).Any(w => w.Trim().ToLowerInvariant() == x.Key))))
                .Where(t => t.n > 0).OrderByDescending(t => t.n).Take(14).ToList();
            foreach (var (x, _) in counts) list.Add((x.Name, x, Wv.Of(x)));
            if (list.Count == 0) list.Add(("", null, Cz.T.Accent));
            return list;
        }

        protected override void OnRender(DrawingContext dc)
        {
            var Th = Cz.T; double w = ActualWidth, h = ActualHeight; if (w < 60 || h < 40) return;
            if (double.IsNaN(_a)) Fit();
            _hits.Clear();
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
            double axisY = h - (Compact ? 18 : 26), top = Compact ? 6 : 26;
            // eras
            int ei = 0;
            foreach (var era in M?.Config.Eras ?? new List<Era>())
            {
                var c = Prefs.Hex(era.Color) ?? Wv.Cycle(ei); ei++;
                double x0 = Math.Max(Left, X(era.From)), x1 = Math.Min(w - 14, X(era.To)); if (x1 <= x0) continue;
                var band = new LinearGradientBrush(c.A(0.10), c.A(0.03), 90); band.Freeze();
                dc.DrawRectangle(band, null, new Rect(x0, top - (Compact ? 0 : 18), x1 - x0, axisY - top + (Compact ? 0 : 18)));
                var edge = new Pen(c.A(0.5).Brush(), 1); edge.Freeze(); dc.DrawLine(edge, new Point(x0, top - (Compact ? 0 : 18)), new Point(x0, axisY));
                if (!Compact) { var ft = Wv.Ft(era.Name.ToUpperInvariant(), 9.5, c, true, true); if (ft.Width < x1 - x0 - 8) dc.DrawText(ft, new Point(x0 + 6, 4)); }
            }
            // axis
            var axis = new Pen(Th.Line.Brush(), 1); axis.Freeze();
            dc.DrawLine(axis, new Point(Left, axisY), new Point(w - 14, axisY));
            double span = _b - _a, step = Nice(span / Math.Max(2, (w - Left) / 110));
            for (double t = Math.Ceiling(_a / step) * step; t <= _b; t += step)
            {
                double x = X(t); dc.DrawLine(axis, new Point(x, axisY), new Point(x, axisY + 4));
                if (!Compact) { var ft = Wv.Ft(Fmt(t) + (M?.Config.Clock is string ck && ck != "" && t == Math.Ceiling(_a / step) * step ? " " + ck.ToUpperInvariant() : ""), 9, Th.TextFaint, true); dc.DrawText(ft, new Point(x - ft.Width / 2, axisY + 6)); }
            }
            // lanes
            var lanes = LaneList();
            double laneH = (axisY - top - 8) / lanes.Count;
            var events = M?.Timeline() ?? new List<Entry>();
            var laneOf = new Dictionary<Entry, List<double>>();
            for (int li = 0; li < lanes.Count; li++)
            {
                var (name, who, c) = lanes[li];
                double y = top + laneH * (li + 0.5);
                if (who != null)
                {
                    var lp = new Pen(c.A(0.22).Brush(), 1); lp.Freeze(); dc.DrawLine(lp, new Point(Left, y), new Point(w - 14, y));
                    var ft = Wv.Ft(name, 11, c.Mix(Th.Text, 0.3)); ft.MaxTextWidth = LabelW - 24; ft.Trimming = TextTrimming.CharacterEllipsis; ft.MaxLineCount = 1;
                    Wv.Star(dc, new Point(10, y), 2.6, c);
                    dc.DrawText(ft, new Point(20, y - ft.Height / 2));
                }
                string key = Lanes == "loci" ? "where" : "who";
                double lastLabelEnd = double.MinValue; int row = 0;
                foreach (var ev in events)
                {
                    if (who != null && !ev.List(key).Any(n => n.Trim().ToLowerInvariant() == who.Key)) continue;
                    double t0 = ev.Num("when", 0), sp = Math.Max(0, ev.Num("span", 0)), x = X(t0);
                    if (x < Left - 40 || x > w + 40) continue;
                    double wt = ev.Num("weight", 50) / 100;
                    var ec = who != null ? c : (M.Find(ev.List("who").FirstOrDefault(), Kind.Persona, Kind.Ordo) is Entry p0 ? Wv.Of(p0) : Wv.Of(ev));
                    double ly = y;
                    if (who == null && !Compact) { ly = y + ((row++ % 3) - 1) * Math.Min(26, laneH / 4); }
                    if (sp > 0)
                    {
                        double x1 = X(t0 + sp);
                        var bar = new LinearGradientBrush(ec.A(0.55), ec.A(0.15), 0); bar.Freeze();
                        dc.DrawRoundedRectangle(bar, null, new Rect(x, ly - 3, Math.Max(2, x1 - x), 6), 3, 3);
                    }
                    bool hot = ev == _hot;
                    double pulse = Visuals.Level == VisualLevel.Full ? 0.15 * Math.Sin(_t * 2 + t0) : 0;
                    double r = (Compact ? 2.4 : 3.2) + wt * (Compact ? 3 : 6);
                    Wv.Star(dc, new Point(x, ly), r * (1 + pulse * wt), ec, hot ? 0.9 : wt * 0.4);
                    if (!laneOf.TryGetValue(ev, out var ys)) laneOf[ev] = ys = new List<double>();
                    ys.Add(ly);
                    _hits.Add((new Rect(x - r - 4, ly - r - 4, 2 * r + 8, 2 * r + 8), ev));
                    if (!Compact && (x > lastLabelEnd + 6 || hot))
                    {
                        var ft = Wv.Ft(ev.Name, hot ? 11.5 : 10.5, hot ? Th.Text : Th.TextDim);
                        ft.MaxTextWidth = 180; ft.MaxLineCount = 1; ft.Trimming = TextTrimming.CharacterEllipsis;
                        dc.DrawText(ft, new Point(x + r + 4, ly - ft.Height / 2 - (who == null ? 0 : 9)));
                        lastLabelEnd = x + r + 4 + ft.Width;
                    }
                }
            }
            // an event on several lanes: a thread through them
            foreach (var kv in laneOf.Where(k => k.Value.Count > 1))
            {
                double x = X(kv.Key.Num("when", 0));
                var pen = new Pen(Wv.Of(kv.Key).A(kv.Key == _hot ? 0.8 : 0.3).Brush(), 1) { DashStyle = DashStyles.Dash }; pen.Freeze();
                dc.DrawLine(pen, new Point(x, kv.Value.Min()), new Point(x, kv.Value.Max()));
            }
            if (events.Count == 0 && !Compact)
                dc.DrawText(Wv.Ft("THE TIMELINE IS EMPTY  //  DOUBLE-CLICK THE SKY TO PLACE AN EVENT", 11, Th.TextFaint, true), new Point(Left + 10, top + 20));
            if (_hot != null && !Compact)
            {
                var info = Wv.Ft(_hot.Name + "   " + Fmt(_hot.Num("when", 0)) + (M.Config.EraAt(_hot.Num("when", 0)) is Era er ? "  ·  " + er.Name : "") + "\n" + _hot.Blurb, 11, Th.Text);
                info.MaxTextWidth = 360;
                var hit = _hits.FirstOrDefault(x => x.e == _hot);
                if (hit.e == null) return;
                var hr = hit.r;
                double bx = Math.Clamp(hr.Right + 8, 4, w - info.Width - 20), by = Math.Clamp(hr.Top - info.Height - 8, 2, h - info.Height - 10);
                dc.DrawGeometry(Th.Bg0.A(0.92).Brush(), new Pen(Wv.Of(_hot).A(0.8).Brush(), 1), Cz.Chamfer(info.Width + 16, info.Height + 10, 5).Clone().Also(g => g.Transform = new TranslateTransform(bx - 8, by - 5)));
                dc.DrawText(info, new Point(bx, by));
            }
        }

        public static string Fmt(double t) => Math.Abs(t) >= 10000 ? t.ToString("#,0", CultureInfo.InvariantCulture) : Math.Round(t, 2).ToString(CultureInfo.InvariantCulture);
        private static double Nice(double raw)
        {
            if (raw <= 0 || double.IsNaN(raw)) return 1;
            double p = Math.Pow(10, Math.Floor(Math.Log10(raw))), f = raw / p;
            return (f < 1.5 ? 1 : f < 3.5 ? 2 : f < 7.5 ? 5 : 10) * p;
        }

        private Entry Hit(Point p) { for (int i = _hits.Count - 1; i >= 0; i--) if (_hits[i].r.Contains(p)) return _hits[i].e; return null; }
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            if (Compact) return;
            double x = e.GetPosition(this).X, at = T(x), k = e.Delta > 0 ? 0.8 : 1.25;
            _a = at - (at - _a) * k; _b = at + (_b - at) * k; InvalidateVisual(); e.Handled = true;
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if (Compact) return;
            if (e.ClickCount == 2 && Hit(e.GetPosition(this)) == null) { NewAt?.Invoke(Math.Round(T(e.GetPosition(this).X))); e.Handled = true; return; }
            _down = e.GetPosition(this); _da = _a; _db = _b; _dragging = false; CaptureMouse();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = e.GetPosition(this);
            if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed)
            {
                if (Math.Abs(p.X - _down.X) > 3) _dragging = true;
                if (_dragging) { double d = (p.X - _down.X) / Math.Max(1, ActualWidth - Left - 14) * (_db - _da); _a = _da - d; _b = _db - d; InvalidateVisual(); }
                return;
            }
            var h = Hit(p); if (h != _hot) { _hot = h; Cursor = h != null ? Cursors.Hand : Cursors.Cross; InvalidateVisual(); }
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            bool drag = _dragging; _dragging = false; if (IsMouseCaptured) ReleaseMouseCapture();
            if (drag) return;
            if (Hit(e.GetPosition(this)) is Entry ev) { e.Handled = true; Open?.Invoke(ev); }
        }
        protected override void OnMouseLeave(MouseEventArgs e) { if (_hot != null) { _hot = null; InvalidateVisual(); } }
    }

    /// <summary>
    /// SYNDESMOS: who is bound to whom. Personae down and across; a cell lights in the bond's colour (its strength is the
    /// light), and a ring counts the scenes the two share. Hover reads it out, a click opens the row's persona.
    /// </summary>
    public sealed class WebMatrix : FrameworkElement
    {
        public Mythos M;
        public Action<Entry> Open;
        private List<Entry> _p = new List<Entry>();
        private int _hr = -1, _hc = -1;
        private const double Head = 150;
        public WebMatrix() { Cursor = Cursors.Hand; }
        public void Refresh()
        {
            _p = M == null ? new List<Entry>() : M.Of(Kind.Persona).OrderByDescending(p => M.Backlinks(p).Count + p.Bonds().Count).ThenBy(p => p.Name).Take(28).ToList();
            InvalidateMeasure(); InvalidateVisual();
        }
        private double _w = 900;
        private double CellFor(double w) => Math.Clamp((w - Head - 300) / Math.Max(1, _p.Count), 22, 64);
        private double Cell => CellFor(ActualWidth > 0 ? ActualWidth : _w);
        protected override Size MeasureOverride(Size avail)
        {
            _w = double.IsInfinity(avail.Width) ? 900 : avail.Width;
            return new Size(_w, Head + CellFor(_w) * Math.Max(1, _p.Count) + 70);
        }
        protected override void OnRender(DrawingContext dc)
        {
            var T = Cz.T; double w = ActualWidth, h = ActualHeight;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
            if (_p.Count < 2) { dc.DrawText(Wv.Ft("THE WEB NEEDS TWO PERSONAE OR MORE  //  GIVE THEM BONDS IN THEIR WEB PANEL", 11, T.TextFaint, true), new Point(10, 10)); return; }
            double c = Cell;
            for (int i = 0; i < _p.Count; i++)
            {
                var col = Wv.Of(_p[i]);
                var ft = Wv.Ft(_p[i].Name, 11, i == _hr ? T.Text : col.Mix(T.TextDim, 0.4)); ft.MaxTextWidth = Head - 16; ft.MaxLineCount = 1; ft.Trimming = TextTrimming.CharacterEllipsis;
                dc.DrawText(ft, new Point(Head - 10 - ft.Width, Head + c * i + (c - ft.Height) / 2));
                var ft2 = Wv.Ft(_p[i].Name, 10.5, i == _hc ? T.Text : col.Mix(T.TextDim, 0.4)); ft2.MaxTextWidth = Head - 16; ft2.MaxLineCount = 1; ft2.Trimming = TextTrimming.CharacterEllipsis;
                dc.PushTransform(new TranslateTransform(Head + c * i + c / 2 + ft2.Height / 2, Head - 8));
                dc.PushTransform(new RotateTransform(-60));
                dc.DrawText(ft2, new Point(0, 0)); dc.Pop(); dc.Pop();
            }
            var grid = new Pen(T.Line.A(0.45).Brush(), 1); grid.Freeze();
            for (int i = 0; i <= _p.Count; i++)
            {
                dc.DrawLine(grid, new Point(Head, Head + c * i), new Point(Head + c * _p.Count, Head + c * i));
                dc.DrawLine(grid, new Point(Head + c * i, Head), new Point(Head + c * i, Head + c * _p.Count));
            }
            for (int r = 0; r < _p.Count; r++)
                for (int k = 0; k < _p.Count; k++)
                {
                    var rect = new Rect(Head + c * k + 1, Head + c * r + 1, c - 2, c - 2);
                    if (r == k) { dc.DrawRectangle(Wv.Of(_p[r]).A(0.12).Brush(), null, rect); continue; }
                    var b = _p[r].Bonds().FirstOrDefault(x => x.To.Trim().ToLowerInvariant() == _p[k].Key);
                    if (b != null)
                    {
                        var bc = Wv.Bond(b.Type);
                        var fill = new RadialGradientBrush(bc.A(0.25 + 0.6 * b.Strength / 100), bc.A(0.08)); fill.Freeze();
                        dc.DrawRectangle(fill, null, rect);
                    }
                    if (r < k || b != null)
                    {
                        int shared = M.Shared(_p[r], _p[k]);
                        if (shared > 0) { var ring = new Pen(T.Text.A(0.5).Brush(), 1); ring.Freeze(); dc.DrawEllipse(null, ring, rect.TopLeft + new Vector(c / 2 - 1, c / 2 - 1), Math.Min(c / 2 - 3, 3 + shared), Math.Min(c / 2 - 3, 3 + shared)); }
                    }
                    if (r == _hr && k == _hc) { var hp = new Pen(T.Select.Brush(), 1.5); hp.Freeze(); dc.DrawRectangle(null, hp, rect); }
                }
            if (_hr >= 0 && _hc >= 0 && _hr != _hc)
            {
                var a = _p[_hr]; var bb = _p[_hc];
                var ab = a.Bonds().FirstOrDefault(x => x.To.Trim().ToLowerInvariant() == bb.Key);
                var ba = bb.Bonds().FirstOrDefault(x => x.To.Trim().ToLowerInvariant() == a.Key);
                string s = a.Name + " → " + bb.Name + ": " + (ab != null ? ab.Type.ToUpperInvariant() + " " + ab.Strength : "—") + "\n" +
                           bb.Name + " → " + a.Name + ": " + (ba != null ? ba.Type.ToUpperInvariant() + " " + ba.Strength : "—") + "\nSHARED SCENES: " + M.Shared(a, bb);
                var ft = Wv.Ft(s, 11, T.Text, true);
                double x = Head + c * _p.Count + 24; if (x + ft.Width > w) x = 8;
                dc.DrawText(ft, new Point(x, Head));
            }
            // legend
            double ly = Head + c * _p.Count + 18, lx = Head;
            foreach (var t in Schema.Bonds)
            {
                Wv.Star(dc, new Point(lx + 4, ly + 7), 3, Wv.Bond(t));
                var ft = Wv.Ft(t.ToUpperInvariant(), 9, T.TextDim, true); dc.DrawText(ft, new Point(lx + 12, ly + 1));
                lx += ft.Width + 28; if (lx > w - 80) { lx = Head; ly += 18; }
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = e.GetPosition(this); double c = Cell;
            int r = (int)Math.Floor((p.Y - Head) / c), k = (int)Math.Floor((p.X - Head) / c);
            if (p.Y < Head || r >= _p.Count) r = -1; if (p.X < Head || k >= _p.Count) k = -1;
            if (r != _hr || k != _hc) { _hr = r; _hc = k; InvalidateVisual(); }
        }
        protected override void OnMouseLeave(MouseEventArgs e) { _hr = _hc = -1; InvalidateVisual(); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            var p = e.GetPosition(this); double c = Cell;
            int r = (int)Math.Floor((p.Y - Head) / c);
            if (p.Y >= Head && r >= 0 && r < _p.Count) { e.Handled = true; Open?.Invoke(_p[r]); return; }
            int k = (int)Math.Floor((p.X - Head) / c);
            if (p.Y < Head && p.X >= Head && k >= 0 && k < _p.Count) { e.Handled = true; Open?.Invoke(_p[k]); }
        }
    }

    /// <summary>
    /// A long text box: the plugin's editor (Glyph: a page with lists, tables and pictures) when it can take loose text
    /// (API 9), else Atlas's own text box. Every long field in the Weaver is one of these.
    /// </summary>
    public sealed class WText
    {
        public readonly FrameworkElement View;
        private readonly IDocEditor _ed; private readonly IDocText _t; private readonly TextBox _box;
        private string _orig;
        public event Action Changed;
        /// <summary>Set by the window: a new plugin editor for a .md path, or null.</summary>
        public static Func<IDocEditor> Factory;
        public static Action<IDocEditor> Look;
        public bool IsGlyph => _t != null;

        public WText(string text, string path, bool compact, double fontSize = 13.5)
        {
            IDocEditor ed = null;
            try { ed = Factory?.Invoke(); } catch { ed = null; }
            if (ed is IDocText t)
            {
                _ed = ed; _t = t;
                try
                {
                    Look?.Invoke(ed);
                    t.SetCompact(compact, Visuals.Level <= VisualLevel.Balanced && !Cz.Still);
                    t.LoadText(text ?? "", path);
                    ed.Changed += () => Changed?.Invoke();
                    View = ed.View;
                    return;
                }
                catch (Exception ex) { Log.Write("weaver text: " + ex.Message); _ed = null; _t = null; }
            }
            _orig = text ?? "";
            _box = new TextBox { Text = _orig, AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(8, 6, 8, 6) };
            _box.Background = Brushes.Transparent; _box.BorderThickness = new Thickness(0); _box.FontSize = fontSize; _box.FocusVisualStyle = null;
            _box.SetResourceReference(Control.ForegroundProperty, "CzTextBrush");
            _box.SetResourceReference(System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, "CzSelectBrush");
            _box.SetResourceReference(System.Windows.Controls.Primitives.TextBoxBase.SelectionBrushProperty, "CzSelectBrush");
            _box.SetResourceReference(Control.FontFamilyProperty, "CzFontUi");
            _box.TextChanged += (s, e) => Changed?.Invoke();
            View = _box;
        }

        public string Text => _t != null ? _t.Text : _box.Text;
        public bool Dirty => _t != null ? _ed.IsDirty : _box.Text != _orig;
        public void Saved() { if (_t != null) _t.MarkSaved(); else _orig = _box.Text; }
        public void Focus() { try { if (_ed != null) _ed.FocusIn(); else _box.Focus(); } catch { } }
        public void Close() { try { _ed?.Close(); } catch { } }
    }
}
