using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Atlas
{
    /// <summary>
    /// The size sliders in the header (2.24.0, Aaron 2026-12-12: "slider in main view to control sizing of the ui
    /// elements.. cards and what not.. if we need two that's fine"; the look is MAWP's picture sliders, TuneSliders.cs).
    /// Two, because they answer different wants:
    ///   UI   zooms the whole window: text, header, tabs, cards, dialogs (readability, a far-away or 4K screen).
    ///   CARD scales only the card field: bigger tiles or more of them per row, the chrome stays put (density).
    /// Vertical bars with chamfered knobs; drag, wheel, double-click resets one; the ring resets both. A tick marks
    /// "as designed" and the knob snaps to it. Keys: Ctrl + / Ctrl - / Ctrl 0 for UI, Ctrl + wheel over the cards for CARD.
    /// </summary>
    public sealed class Tune : FrameworkElement
    {
        public sealed class Bar { public string Label, Name; public Func<double> Get; public Action<double> Set; public double Min, Max, Def; internal Rect Track; internal double Hover; }
        private readonly List<Bar> _bars;
        private int _drag = -1, _hot = -1;
        private Rect _reset; private bool _resetHot;
        private readonly DispatcherTimer _save = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        private readonly Action _wake;

        public Tune(params Bar[] bars)
        {
            _bars = new List<Bar>(bars);
            Width = 30 * _bars.Count + 30; Height = 76; Cursor = Cursors.Hand; Focusable = false;
            _save.Tick += (s, e) => { _save.Stop(); Prefs.Save(_ => { }); };
            ThemeService.I.Changed += InvalidateVisual;
            _wake = Cz.Tick(this, dt =>
            {
                bool moving = false;
                for (int i = 0; i < _bars.Count; i++)
                {
                    double want = i == _hot || i == _drag ? 1 : 0, b = _bars[i].Hover;
                    _bars[i].Hover = b + (want - b) * Math.Min(1, dt * 12);
                    if (Math.Abs(_bars[i].Hover - want) > 0.01) moving = true; else _bars[i].Hover = want;
                }
                InvalidateVisual(); return moving;
            }, 60, Pace.Feedback);
            UpdateTip();
        }

        /// <summary>Something changed a value from outside (a key, Ctrl+wheel): redraw and save soon.</summary>
        public void Changed() { InvalidateVisual(); UpdateTip(); _save.Stop(); _save.Start(); }

        private void Layout()
        {
            double w = ActualWidth, h = ActualHeight;
            for (int i = 0; i < _bars.Count; i++) _bars[i].Track = new Rect(14 + i * 30, 6, 6, h - 26);
            _reset = new Rect(14 + _bars.Count * 30 - 4, h / 2 - 17, 22, 22);
        }

        private int At(Point p) { for (int i = 0; i < _bars.Count; i++) { var r = _bars[i].Track; r.Inflate(12, 6); if (r.Contains(p)) return i; } return -1; }
        private bool OnReset(Point p) { var r = _reset; r.Inflate(3, 3); return r.Contains(p); }
        private static double Frac(Bar b) => Math.Clamp((b.Get() - b.Min) / (b.Max - b.Min), 0, 1);
        private bool OffNeutral() { foreach (var b in _bars) if (Math.Abs(b.Get() - b.Def) > 0.001) return true; return false; }

        private void SetFrom(int i, Point p)
        {
            var b = _bars[i]; var t = b.Track;
            double f = Math.Clamp(1 - (p.Y - t.Y) / t.Height, 0, 1);
            double v = b.Min + (b.Max - b.Min) * f;
            if (Math.Abs(v - b.Def) < (b.Max - b.Min) * 0.03) v = b.Def;   // snaps to "as designed"
            b.Set(Math.Round(v, 3)); Changed();
        }

        private void UpdateTip()
        {
            var parts = new List<string>();
            foreach (var b in _bars) parts.Add(b.Name + " " + (int)Math.Round(b.Get() * 100) + "%");
            ToolTip = string.Join("  ·  ", parts) + "  //  DRAG OR WHEEL  ·  DOUBLE-CLICK RESETS ONE  ·  THE RING RESETS BOTH  ·  CTRL +/-/0";
        }

        protected override HitTestResult HitTestCore(PointHitTestParameters p) => new PointHitTestResult(this, p.HitPoint);
        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = e.GetPosition(this); int h = At(p); bool r = OnReset(p);
            if (h != _hot || r != _resetHot) { _hot = h; _resetHot = r; _wake(); InvalidateVisual(); }
            if (_drag >= 0) SetFrom(_drag, p);
        }
        protected override void OnMouseLeave(MouseEventArgs e) { _hot = -1; _resetHot = false; _wake(); InvalidateVisual(); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            e.Handled = true; var p = e.GetPosition(this);
            if (OnReset(p)) { foreach (var b in _bars) b.Set(b.Def); Changed(); return; }
            int i = At(p); if (i < 0) return;
            if (e.ClickCount >= 2) { _bars[i].Set(_bars[i].Def); Changed(); return; }
            _drag = i; CaptureMouse(); SetFrom(i, p); _wake();
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { e.Handled = true; if (_drag >= 0) { _drag = -1; ReleaseMouseCapture(); _wake(); } }
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            int i = At(e.GetPosition(this)); if (i < 0) return;
            var b = _bars[i]; b.Set(Math.Round(Math.Clamp(b.Get() + Math.Sign(e.Delta) * 0.05, b.Min, b.Max), 3)); Changed(); e.Handled = true;
        }

        protected override void OnRender(DrawingContext dc)
        {
            Layout();
            var T = Cz.T; double w = ActualWidth, h = ActualHeight;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
            var mono = (TryFindResource("CzFontMono") as FontFamily) ?? new FontFamily("Consolas");
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            FormattedText Txt(string s, double size, Color c) => new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(mono, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, c.Brush(), dpi);
            foreach (var b in _bars)
            {
                var t = b.Track; double f = Frac(b), d = (b.Def - b.Min) / (b.Max - b.Min);
                bool off = Math.Abs(b.Get() - b.Def) > 0.001; var col = off ? T.Select : T.Accent;
                dc.DrawRectangle(T.TextFaint.A(0.22).Brush(), null, t);
                double y = t.Bottom - t.Height * f;
                if (!T.Light && Visuals.Glow && (off || b.Hover > 0.05))
                {
                    var glow = new LinearGradientBrush(col.A(0.0), col.A(0.35 + 0.3 * b.Hover), 90); glow.Freeze();
                    dc.DrawRectangle(glow, null, new Rect(t.X - 3, y, t.Width + 6, t.Bottom - y));
                }
                var fill = new LinearGradientBrush(col.A(0.95), col.A(0.3), 90); fill.Freeze();
                dc.DrawRectangle(fill, null, new Rect(t.X + 1.5, y, 3, Math.Max(0, t.Bottom - y)));
                double dy = t.Bottom - t.Height * d;   // the "as designed" tick
                var tp = new Pen(T.TextDim.Brush(), 1); tp.Freeze();
                dc.DrawLine(tp, new Point(t.X - 5, dy), new Point(t.X - 1, dy));
                double kw = 16 + 4 * b.Hover, kh = 6;
                var knob = Cz.Chamfer(kw, kh, 2).CloneCurrentValue(); knob.Transform = new TranslateTransform(t.X + t.Width / 2 - kw / 2, y - kh / 2);
                var kp = new Pen(col.Brush(), 1); kp.Freeze();
                dc.DrawGeometry(col.A(0.35 + 0.3 * b.Hover).Brush(), kp, knob);
                var lab = Txt(b.Label, 8.5, off ? T.Select : T.TextDim);
                dc.DrawText(lab, new Point(t.X + t.Width / 2 - lab.Width / 2, t.Bottom + 5));
                if (b.Hover > 0.05) { var v = Txt(((int)Math.Round(b.Get() * 100)).ToString(), 8.5, T.Text.A(b.Hover)); dc.DrawText(v, new Point(t.Right + 6, y - 6)); }
            }
            // the reset ring: a small circular arrow, lit while anything is off "as designed"
            var rc = new Point(_reset.X + _reset.Width / 2, _reset.Y + _reset.Height / 2);
            var rcol = OffNeutral() ? (_resetHot ? T.Text : T.Select) : T.TextFaint.A(_resetHot ? 1 : 0.65);
            if (_resetHot) { var hr = new Pen(T.Accent.A(0.4).Brush(), 1); hr.Freeze(); dc.DrawEllipse(null, hr, rc, 10, 10); }
            var ap = new Pen(rcol.Brush(), 1.3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; ap.Freeze();
            double r = 5.5, a0 = -Math.PI * 0.15, a1 = Math.PI * 1.45;
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(rc.X + r * Math.Cos(a0), rc.Y + r * Math.Sin(a0)), false, false);
                ctx.ArcTo(new Point(rc.X + r * Math.Cos(a1), rc.Y + r * Math.Sin(a1)), new Size(r, r), 0, true, SweepDirection.Clockwise, true, false);
                var tip = new Point(rc.X + r * Math.Cos(a0), rc.Y + r * Math.Sin(a0));
                ctx.BeginFigure(new Point(tip.X - 3.5, tip.Y - 2.5), false, false); ctx.LineTo(tip, true, false); ctx.LineTo(new Point(tip.X + 0.5, tip.Y - 4), true, false);
            }
            g.Freeze(); dc.DrawGeometry(null, ap, g);
        }
    }
}
