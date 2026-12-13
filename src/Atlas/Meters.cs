using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// A holographic ring meter (2.28, Settings): a tick ring that slowly turns, a track, the value's arc sweeping in, a
    /// counter-turning dashed inner ring, the figure in the middle. Ambient motion stops in ECO / STATIC (the sweep-in
    /// still plays as feedback, or jumps straight to the value when nothing may move).
    /// </summary>
    public sealed class HoloRing : FrameworkElement
    {
        private double _value, _shown, _spin;
        public string Figure = "", Label = "", Sub = "";
        public Tone Tone = Tone.Accent;
        public HoloRing(double size = 156)
        {
            Width = size; Height = size + 30;
            ThemeService.I.Changed += InvalidateVisual;
            Cz.Tick(this, dt => { _spin += dt * 9; InvalidateVisual(); return true; }, 30, Pace.Ambient);
        }

        /// <summary>0..1; the arc sweeps to it.</summary>
        public void Set(double value, string figure, string label, string sub = "")
        {
            _value = Math.Clamp(double.IsNaN(value) ? 0 : value, 0, 1); Figure = figure; Label = label; Sub = sub;
            if (Cz.Still) { _shown = _value; InvalidateVisual(); return; }
            double from = _shown;
            double t = 0;
            Cz.Tick(this, dt => { t = Math.Min(1, t + dt / 0.9); double e = 1 - Math.Pow(1 - t, 3); _shown = from + (_value - from) * e; InvalidateVisual(); return t < 1; }, 60, Pace.Feedback);
        }

        protected override void OnRender(DrawingContext dc)
        {
            var T = Cz.T; var c = Cz.ToneColor(Tone);
            double s = Width, r = s / 2 - 6; var o = new Point(s / 2, s / 2);
            bool glow = Visuals.Glow && !T.Light;
            // outer ticks, turning
            for (int i = 0; i < 72; i++)
            {
                double a = (i * 5 + _spin) * Math.PI / 180; bool major = i % 6 == 0;
                double r1 = r, r2 = r - (major ? 7 : 3.5);
                var p = new Pen(c.A(major ? 0.55 : 0.22).Brush(), major ? 1.4 : 1); p.Freeze();
                dc.DrawLine(p, new Point(o.X + r1 * Math.Cos(a), o.Y + r1 * Math.Sin(a)), new Point(o.X + r2 * Math.Cos(a), o.Y + r2 * Math.Sin(a)));
            }
            // track and value
            double rr = r - 14;
            var track = new Pen(T.Line.A(0.9).Brush(), 7); track.Freeze();
            dc.DrawEllipse(null, track, o, rr, rr);
            if (_shown > 0.002)
            {
                var arc = Arc(o, rr, -90, -90 + 359.9 * _shown);
                if (glow) { var gp = new Pen(c.A(0.22).Brush(), 15) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; gp.Freeze(); dc.DrawGeometry(null, gp, arc); }
                var vp = new Pen(c.Brush(), 7) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Round }; vp.Freeze();
                dc.DrawGeometry(null, vp, arc);
                // the leading spark
                double ea = (-90 + 360 * _shown) * Math.PI / 180;
                dc.DrawEllipse(Brushes.White.Color.A(0.9).Brush(), null, new Point(o.X + rr * Math.Cos(ea), o.Y + rr * Math.Sin(ea)), 2.2, 2.2);
            }
            // inner dashed ring, counter-turning
            var dash = new Pen(c.A(0.35).Brush(), 1) { DashStyle = new DashStyle(new double[] { 2, 5 }, -_spin * 0.4) }; dash.Freeze();
            dc.DrawEllipse(null, dash, o, rr - 12, rr - 12);
            // figure and label
            var fig = Txt(Figure, Figure.Length > 7 ? 15 : 18, T.Text, "CzFontHead");
            dc.DrawText(fig, new Point(o.X - fig.Width / 2, o.Y - fig.Height / 2 - 6));
            var pct = Txt((int)Math.Round(_shown * 100) + "%", 9, c, "CzFontMono");
            dc.DrawText(pct, new Point(o.X - pct.Width / 2, o.Y + 12));
            var lab = Txt(Label, 10, c, "CzFontMono");
            dc.DrawText(lab, new Point(o.X - lab.Width / 2, s + 2));
            if (!string.IsNullOrEmpty(Sub)) { var sub = Txt(Sub, 8.5, T.TextFaint, "CzFontMono"); dc.DrawText(sub, new Point(o.X - sub.Width / 2, s + 16)); }
        }

        private FormattedText Txt(string s, double size, Color col, string font)
        {
            var ff = TryFindResource(font) as FontFamily ?? new FontFamily("Segoe UI");
            return new FormattedText(s ?? "", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(ff, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size, col.Brush(), VisualTreeHelper.GetDpi(this).PixelsPerDip);
        }

        private static Geometry Arc(Point o, double r, double fromDeg, double toDeg)
        {
            double a0 = fromDeg * Math.PI / 180, a1 = toDeg * Math.PI / 180;
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(o.X + r * Math.Cos(a0), o.Y + r * Math.Sin(a0)), false, false);
                ctx.ArcTo(new Point(o.X + r * Math.Cos(a1), o.Y + r * Math.Sin(a1)), new Size(r, r), 0, toDeg - fromDeg > 180, SweepDirection.Clockwise, true, false);
            }
            g.Freeze();
            return g;
        }
    }

    /// <summary>Twelve months of bars, stacked by kind, rising in one after another, with a scan line that sweeps across.</summary>
    public sealed class MonthBars : FrameworkElement
    {
        private long[][] _rows = Array.Empty<long[]>(); private Color[] _colors = Array.Empty<Color>(); private string[] _names = Array.Empty<string>();
        private double _grow = 1, _scan;
        private DateTime _now = DateTime.Now;
        public MonthBars() { Height = 186; ThemeService.I.Changed += InvalidateVisual; Cz.Tick(this, dt => { _scan = (_scan + dt / 4) % 1; InvalidateVisual(); return true; }, 30, Pace.Ambient); }

        public void Set(long[][] rows, Color[] colors, string[] names, DateTime now)
        {
            _rows = rows; _colors = colors; _names = names; _now = now;
            if (Cz.Still) { _grow = 1; InvalidateVisual(); return; }
            _grow = 0;
            Cz.Tick(this, dt => { _grow = Math.Min(1, _grow + dt / 1.1); InvalidateVisual(); return _grow < 1; }, 60, Pace.Feedback);
        }

        protected override void OnRender(DrawingContext dc)
        {
            var T = Cz.T; double w = ActualWidth, h = ActualHeight; if (w < 60) return;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
            double top = 22, bottom = h - 20, left = 6, cw = (w - left) / 12;
            var grid = new Pen(T.Line.A(0.7).Brush(), 1) { DashStyle = new DashStyle(new double[] { 1, 4 }, 0) }; grid.Freeze();
            for (int i = 0; i <= 4; i++) { double y = top + (bottom - top) * i / 4; dc.DrawLine(grid, new Point(left, y), new Point(w, y)); }
            long max = 1;
            for (int m = 0; m < 12; m++) { long s = 0; foreach (var r in _rows) s += r[m]; max = Math.Max(max, s); }
            var first = new DateTime(_now.Year, _now.Month, 1).AddMonths(-11);
            var ff = TryFindResource("CzFontMono") as FontFamily ?? new FontFamily("Consolas");
            var tf = new Typeface(ff, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            for (int m = 0; m < 12; m++)
            {
                double local = Math.Clamp(_grow * 1.6 - m * 0.05, 0, 1);
                double x = left + m * cw + cw * 0.18, bw = cw * 0.64, y = bottom;
                for (int k = 0; k < _rows.Length; k++)
                {
                    double hh = (bottom - top) * _rows[k][m] / (double)max * local;
                    if (hh <= 0) continue;
                    var col = _colors[k % _colors.Length];
                    var br = new LinearGradientBrush(col.A(0.95), col.A(0.35), 90); br.Freeze();
                    dc.DrawRectangle(br, null, new Rect(x, y - hh, bw, hh));
                    y -= hh;
                }
                if (y < bottom) { var cap = new Pen(Brushes.White.Color.A(0.6).Brush(), 1); cap.Freeze(); dc.DrawLine(cap, new Point(x, y), new Point(x + bw, y)); }
                var ft = new FormattedText(first.AddMonths(m).ToString("MMM", CultureInfo.InvariantCulture).ToUpperInvariant(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 8.5, (m == 11 ? T.Accent : T.TextFaint).Brush(), dip);
                dc.DrawText(ft, new Point(x + (bw - ft.Width) / 2, bottom + 5));
            }
            // the legend
            double lx = left;
            for (int k = 0; k < _names.Length; k++)
            {
                dc.DrawRectangle(_colors[k % _colors.Length].Brush(), null, new Rect(lx, 4, 7, 7));
                var ft = new FormattedText(_names[k], CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 8.5, T.TextDim.Brush(), dip);
                dc.DrawText(ft, new Point(lx + 11, 1)); lx += ft.Width + 26;
            }
            if (!Cz.Still)
            {
                double sx = left + (w - left) * _scan;
                var sb = new LinearGradientBrush(T.Accent.A(0), T.Accent.A(0.25), 0); sb.Freeze();
                dc.DrawRectangle(sb, null, new Rect(sx - 40, top, 40, bottom - top));
                var sp = new Pen(T.Accent.A(0.6).Brush(), 1); sp.Freeze();
                dc.DrawLine(sp, new Point(sx, top), new Point(sx, bottom));
            }
        }
    }
}
