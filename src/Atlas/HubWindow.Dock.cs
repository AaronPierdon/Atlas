using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// Docking (2.28, Aaron 2026-12-13): the nav panel goes top, left, right or off; the info pane bottom, top, left, right
    /// or off; both may share a side, and then the nav panel sits inside, next to the cards. Side panels and the info pane
    /// resize by dragging their inner edge (sizes kept in Prefs). The stage is built inside-out: the centre (cards, lists,
    /// files, a document), wrapped in the nav panel, wrapped in the info pane.
    /// </summary>
    public sealed partial class HubWindow
    {
        private readonly Grid _center = new Grid();
        private readonly Border _stage = new Border();
        private DockButton _navDockBtn, _infoDockBtn;

        private void Compose()
        {
            if (_body == null) return;
            Detach(_center); Detach(_tabBar); Detach(_infoHost);
            FrameworkElement inner = _center;
            if (NavDock != "off") inner = Wrap(inner, _tabBar, NavDock, nav: true);
            if (_infoHost.Visibility == Visibility.Visible) inner = Wrap(inner, _infoHost, PaneDock, nav: false);
            _stage.Child = inner;
            _navDockBtn?.InvalidateVisual(); _infoDockBtn?.InvalidateVisual();
        }

        private static void Detach(FrameworkElement e)
        {
            switch (e.Parent)
            {
                case Panel p: p.Children.Remove(e); break;
                case Decorator d: d.Child = null; break;
                case ContentControl c: c.Content = null; break;
            }
        }

        /// <summary>The centre plus one panel on a side, with a drag handle between them (not for the nav rows on top:
        /// they're as tall as their buttons).</summary>
        private Grid Wrap(FrameworkElement center, FrameworkElement panel, string side, bool nav)
        {
            var g = new Grid();
            bool across = side is "left" or "right", first = side is "left" or "top", sized = !(nav && side == "top");
            double size = nav ? Prefs.Value.NavWidth : across ? Prefs.Value.InfoWidth : Prefs.Value.InfoHeight;
            (double min, double max) = nav ? (220, 560) : across ? (270, 760) : (150, 620);
            size = Math.Clamp(size, min, max);
            var cells = new List<FrameworkElement>();
            PaneSplit split = null;
            if (sized) split = new PaneSplit(across);
            if (first) { cells.Add(panel); if (split != null) cells.Add(split); cells.Add(center); }
            else { cells.Add(center); if (split != null) cells.Add(split); cells.Add(panel); }
            for (int i = 0; i < cells.Count; i++)
            {
                var len = cells[i] == center ? new GridLength(1, GridUnitType.Star) : cells[i] == split ? GridLength.Auto : sized ? new GridLength(size) : GridLength.Auto;
                if (across) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = len }); Grid.SetColumn(cells[i], i); Grid.SetRow(cells[i], 0); }
                else { g.RowDefinitions.Add(new RowDefinition { Height = len }); Grid.SetRow(cells[i], i); Grid.SetColumn(cells[i], 0); }
                Grid.SetRowSpan(cells[i], 1); Grid.SetColumnSpan(cells[i], 1);
                g.Children.Add(cells[i]);
            }
            if (split != null)
            {
                int pi = cells.IndexOf(panel);
                double start = size;
                split.Began = () => start = across ? g.ColumnDefinitions[pi].ActualWidth : g.RowDefinitions[pi].ActualHeight;
                split.Moved = d =>
                {
                    double room = across ? g.ActualWidth : g.ActualHeight;
                    double v = Math.Clamp(start + (first ? d : -d), min, Math.Max(min, Math.Min(max, room * 0.62)));
                    if (across) g.ColumnDefinitions[pi].Width = new GridLength(v); else g.RowDefinitions[pi].Height = new GridLength(v);
                };
                split.Ended = () =>
                {
                    double v = across ? g.ColumnDefinitions[pi].Width.Value : g.RowDefinitions[pi].Height.Value;
                    Prefs.Save(p => { if (nav) p.NavWidth = v; else if (across) p.InfoWidth = v; else p.InfoHeight = v; });
                    if (!nav) BuildInfoSoon();
                    Say((nav ? "NAV PANEL " : "INFO PANE ") + Math.Round(v) + " PX  //  DOUBLE-CLICK THE EDGE FOR THE USUAL SIZE");
                };
                split.Reset = () =>
                {
                    double v = nav ? 284 : across ? 380 : 236;
                    if (across) g.ColumnDefinitions[pi].Width = new GridLength(v); else g.RowDefinitions[pi].Height = new GridLength(v);
                    Prefs.Save(p => { if (nav) p.NavWidth = v; else if (across) p.InfoWidth = v; else p.InfoHeight = v; });
                    if (!nav) BuildInfoSoon();
                };
            }
            return g;
        }

        /// <summary>Right-click a dock button: every place, the current one ticked.</summary>
        private void DockMenu(UIElement anchor, bool nav)
        {
            string now = nav ? NavDock : PaneDock;
            var places = nav ? new[] { ("top", "On top", "rows above the cards"), ("left", "Left", "a side bar"), ("right", "Right", "a side bar"), ("off", "Off", "the NAV button brings it back") }
                             : new[] { ("bottom", "Bottom", "under the cards"), ("top", "Top", "above the cards"), ("left", "Left", "beside the cards"), ("right", "Right", "beside the cards"), ("off", "Off", "the INFO button or the mosaic brings it back") };
            var items = new List<CzMenu.Item>();
            foreach (var (id, text, hint) in places)
            {
                var iid = id;
                items.Add(new CzMenu.Item { Text = text, Hint = hint, Check = now == id, Glyph = id == "off" ? "" : "", Click = () => { if (nav) SetNavDock(iid); else SetPaneDock(iid); } });
            }
            items.Add(new CzMenu.Item { Separator = true });
            items.Add(new CzMenu.Item { Text = "Usual sizes", Glyph = "", Hint = "both panels", Click = () => { Prefs.Save(p => { p.NavWidth = 284; p.InfoWidth = 380; p.InfoHeight = 236; }); Compose(); BuildInfoSoon(); } });
            new CzMenu { Placement = PlacementMode.Bottom }.Show(anchor, nav ? "NAV PANEL" : "INFO PANE", items);
        }

        internal void DockForSnapshot(string nav, string info)
        {
            Prefs.Value.DeckLayout = nav == "left" ? "side" : nav; Prefs.Value.InfoPane = info;
            BuildTabBar(); PlaceDeck(); PlaceInfo(); Fit();
        }
    }

    /// <summary>A panel's inner edge: drag to resize, double-click for the usual size. A hairline that lights up under
    /// the pointer, with a small grip in the middle.</summary>
    public sealed class PaneSplit : FrameworkElement
    {
        private readonly bool _across; private bool _hot, _drag; private Point _from;
        public Action Began, Ended, Reset; public Action<double> Moved;
        public PaneSplit(bool across)
        {
            _across = across;
            if (across) { Width = 8; Cursor = Cursors.SizeWE; } else { Height = 8; Cursor = Cursors.SizeNS; }
            Focusable = false;
            ThemeService.I.Changed += InvalidateVisual;
            ToolTip = "DRAG TO RESIZE  //  DOUBLE-CLICK: THE USUAL SIZE";
        }
        private FrameworkElement Host => Parent as FrameworkElement;
        protected override void OnMouseEnter(MouseEventArgs e) { _hot = true; InvalidateVisual(); }
        protected override void OnMouseLeave(MouseEventArgs e) { _hot = false; InvalidateVisual(); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (e.ClickCount == 2) { Reset?.Invoke(); return; }
            _drag = true; _from = e.GetPosition(Host); Began?.Invoke(); CaptureMouse(); InvalidateVisual();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!_drag) return;
            var p = e.GetPosition(Host);
            Moved?.Invoke(_across ? p.X - _from.X : p.Y - _from.Y);
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (!_drag) return;
            _drag = false; ReleaseMouseCapture(); InvalidateVisual(); Ended?.Invoke(); e.Handled = true;
        }
        protected override void OnLostMouseCapture(MouseEventArgs e) { if (_drag) { _drag = false; InvalidateVisual(); Ended?.Invoke(); } }
        protected override void OnRender(DrawingContext dc)
        {
            var T = Cz.T; double w = ActualWidth, h = ActualHeight;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));   // the whole strip takes the mouse
            double a = _drag ? 0.95 : _hot ? 0.7 : 0.0;
            var c = _drag ? T.Select : T.Accent;
            if (a > 0)
            {
                if (_across) { var b = new LinearGradientBrush(c.A(0), c.A(0), 90); b.GradientStops.Clear(); b.GradientStops.Add(new GradientStop(c.A(0), 0)); b.GradientStops.Add(new GradientStop(c.A(a), 0.2)); b.GradientStops.Add(new GradientStop(c.A(a), 0.8)); b.GradientStops.Add(new GradientStop(c.A(0), 1)); b.Freeze(); dc.DrawRectangle(b, null, new Rect(w / 2 - 0.75, 0, 1.5, h)); }
                else { var b = new LinearGradientBrush(c.A(0), c.A(0), 0); b.GradientStops.Clear(); b.GradientStops.Add(new GradientStop(c.A(0), 0)); b.GradientStops.Add(new GradientStop(c.A(a), 0.2)); b.GradientStops.Add(new GradientStop(c.A(a), 0.8)); b.GradientStops.Add(new GradientStop(c.A(0), 1)); b.Freeze(); dc.DrawRectangle(b, null, new Rect(0, h / 2 - 0.75, w, 1.5)); }
            }
            // the grip: three short ticks in the middle, always faintly there so the edge can be found
            var grip = (_hot || _drag ? c.A(0.95) : T.Accent.A(0.28)).Brush();
            for (int i = -1; i <= 1; i++)
            {
                if (_across) dc.DrawRectangle(grip, null, new Rect(w / 2 - 1.5, h / 2 + i * 6 - 1.5, 3, 3));
                else dc.DrawRectangle(grip, null, new Rect(w / 2 + i * 6 - 1.5, h / 2 - 1.5, 3, 3));
            }
        }
    }

    /// <summary>
    /// Where a panel is docked, drawn (2.28; Aaron: the flip arrows weren't intuitive): a little window with the panel lit
    /// on its side, dashed with a slash when it's off, and its name under it. Click cycles; right-click picks.
    /// </summary>
    public sealed class DockButton : FrameworkElement
    {
        private readonly string _label; private readonly Tone _tone; private readonly Func<string> _side;
        private readonly Action _click; private readonly Action<UIElement> _menu; private bool _hot;
        public DockButton(string label, Tone tone, Func<string> side, Action click, Action<UIElement> menu)
        {
            _label = label; _tone = tone; _side = side; _click = click; _menu = menu;
            Width = 38; Height = 36; Cursor = Cursors.Hand; VerticalAlignment = VerticalAlignment.Center;
            ThemeService.I.Changed += InvalidateVisual;
        }
        protected override void OnMouseEnter(MouseEventArgs e) { _hot = true; InvalidateVisual(); }
        protected override void OnMouseLeave(MouseEventArgs e) { _hot = false; InvalidateVisual(); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { e.Handled = true; _click?.Invoke(); InvalidateVisual(); }
        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { e.Handled = true; _menu?.Invoke(this); }
        protected override void OnRender(DrawingContext dc)
        {
            var T = Cz.T; var side = _side();
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
            var tone = Cz.ToneColor(_tone);
            var frameC = _hot ? T.Accent : T.TextDim;
            var r = new Rect((ActualWidth - 24) / 2, 5, 24, 17);
            var pen = new Pen(frameC.A(_hot ? 1 : 0.8).Brush(), 1.2);
            if (side == "off") pen.DashStyle = new DashStyle(new double[] { 2, 2 }, 0);
            pen.Freeze();
            dc.DrawRectangle(null, pen, r);
            if (side == "off")
            {
                var sl = new Pen(frameC.A(0.8).Brush(), 1.2); sl.Freeze();
                dc.DrawLine(sl, new Point(r.Left + 4, r.Bottom - 3), new Point(r.Right - 4, r.Top + 3));
            }
            else
            {
                const double t = 5;
                var lit = side switch
                {
                    "left" => new Rect(r.Left + 2, r.Top + 2, t, r.Height - 4),
                    "right" => new Rect(r.Right - 2 - t, r.Top + 2, t, r.Height - 4),
                    "top" => new Rect(r.Left + 2, r.Top + 2, r.Width - 4, t - 1),
                    _ => new Rect(r.Left + 2, r.Bottom - 2 - (t - 1), r.Width - 4, t - 1),
                };
                if (_hot && Visuals.Glow && !T.Light) dc.DrawRectangle(tone.A(0.3).Brush(), null, Rect.Inflate(lit, 2, 2));
                dc.DrawRectangle(tone.Brush(), null, lit);
            }
            var ft = Deck.Text(this, _label, 7.5, (_hot ? T.Accent : T.TextFaint));
            dc.DrawText(ft, new Point((ActualWidth - ft.Width) / 2, 25));
        }
    }
}
