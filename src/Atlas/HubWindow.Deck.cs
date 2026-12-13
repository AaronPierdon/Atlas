using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// The deck (2.25.0, chunk S, docs/design/DECK.md D1–D2): the three button regions (NAV·01 moves you, FLT·02 filters
    /// what you see, OPS·03 acts), each with its tag, micro-ruler, two corner brackets, floor light and pips, split by a
    /// column of lit cells; and the FLIP between rows across the top and a fixed 270 px side bar with a pill rail.
    /// BuildTabBar (HubWindow.LabV2.cs) fills the three panels; this wraps and places them.
    /// </summary>
    public sealed partial class HubWindow
    {
        private Grid _body;
        private readonly LevelBar _level = new LevelBar { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        private bool _flipping;
        private Grid _topDeck; private FrameworkElement _opsRegion, _split2;
        /// <summary>2.28: "top", "left", "right" or "off" (the stored "side" is the old name for left).</summary>
        private string NavDock => Prefs.Value.DeckLayout switch { "side" or "left" => "left", "right" => "right", "off" => "off", _ => "top" };
        private bool Side => NavDock is "left" or "right";

        private void InitDeck()
        {
            _tabBar.SizeChanged += (s, e) => { if (e.WidthChanged) ArrangeTop(); };
            PlaceDeck();
        }

        /// <summary>The NAV dock button: top → left → right → off → top.</summary>
        private void Flip() => SetNavDock(NavDock switch { "top" => "left", "left" => "right", "right" => "off", _ => "top" });

        private void SetNavDock(string to)
        {
            Prefs.Save(p => p.DeckLayout = to == "left" ? "side" : to);
            _flipping = true; BuildTabBar(); _flipping = false;
            PlaceDeck(); PlaceInfo(); Fit();
            Say(to switch { "top" => "NAV ON TOP", "left" => "NAV ON THE LEFT", "right" => "NAV ON THE RIGHT", _ => "NAV OFF  //  THE NAV BUTTON UP TOP BRINGS IT BACK" });
        }

        /// <summary>The deck's margins for its side; Compose (HubWindow.Dock.cs) puts it in the stage.</summary>
        private void PlaceDeck()
        {
            if (_body == null) return;
            _tabBar.Width = double.NaN;
            _tabBar.Margin = NavDock switch { "left" => new Thickness(14, 4, 0, 8), "right" => new Thickness(0, 4, 14, 8), _ => new Thickness(28, 0, 10, 6) };
            _navDockBtn?.InvalidateVisual();
            Compose();
        }

        private static readonly string[] Rulers =
        {
            "0.1.1.2.3.5.8.13.21.34.55.89.144.233.377.610.987.1597",
            "1597.987.610.377.233.144.89.55.34.21.13.8.5.3.2.1.1.0  //  LMA·45",
            "R01 T78-454 · R02 GH8-7.8 · R03 J/8-7.85 · R04 U79-456",
        };

        /// <summary>One region: the frame behind, then tag + caption (+ level bar), the ruler, the buttons, the pips.</summary>
        private FrameworkElement Region(Tone role, string code, string caption, int ruler, Panel buttons, FrameworkElement pips, FrameworkElement right = null)
        {
            var g = new Grid { Background = Brushes.Transparent };
            g.Children.Add(new RegionFrame(role));
            var sp = new StackPanel { Margin = new Thickness(14, 9, 14, 9) };
            var head = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 3) };
            var tag = Deck.Tag(code, role); DockPanel.SetDock(tag, Dock.Left); head.Children.Add(tag);
            var cap = Cz.Mono(caption, 9, "CzTextFaintBrush"); cap.Margin = new Thickness(9, 0, 0, 0); cap.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(cap, Dock.Left); head.Children.Add(cap);
            if (right != null) { DockPanel.SetDock(right, Dock.Right); head.Children.Add(right); }
            var line = new System.Windows.Shapes.Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            void LineLook() { var c = Cz.ToneColor(role); var b = new LinearGradientBrush(c.A(0.45), c.A(0), 0); b.Freeze(); line.Fill = b; }
            LineLook(); ThemeService.I.Changed += LineLook;
            head.Children.Add(line);
            sp.Children.Add(head);
            sp.Children.Add(new MicroRuler(Rulers[ruler], role, 70 + ruler * 25) { Margin = new Thickness(0, 0, 0, 7), HorizontalAlignment = HorizontalAlignment.Left });
            sp.Children.Add(buttons);
            if (pips != null) { pips.HorizontalAlignment = HorizontalAlignment.Left; pips.Margin = new Thickness(2, 3, 0, 0); sp.Children.Add(pips); }
            g.Children.Add(sp);
            return g;
        }

        /// <summary>Wrap BuildTabBar's three panels into regions and lay them out for the current layout.</summary>
        private void BuildDeck(Panel nav, Panel filter, Panel tools, int filterCount, int filterLit)
        {
            _tabBar.Children.Clear(); _topDeck = null; _opsRegion = _split2 = null;
            if (_level.Parent is Panel held) held.Children.Remove(_level);   // one level bar, moved into each new FLT·02
            foreach (Panel p in new[] { nav, filter, tools }) { p.HorizontalAlignment = HorizontalAlignment.Left; }
            int tabLit = Tab switch { "atlas" => 0, "cabinet" => 1, "lab" => 2, _ => 3 };
            var regNav = Region(Tone.Accent, "NAV·01", "MAIN  //  04 DECKS", 0, nav, new PipRow(4, tabLit, Tone.Accent));
            bool cards = Tab == "lab" && LabSub is not "groups" and not "remote";
            var regFlt = filter.Children.Count > 0 ? Region(Tone.Select, "FLT·02", Tab == "cabinet" ? "SHELF  //  WHAT YOU SEE" : "FILTER  //  WHAT YOU SEE", 1, filter, new PipRow(filterCount, filterLit, Tone.Select), cards ? _level : null) : null;
            var regOps = tools.Children.Count > 0 ? Region(Tone.Warn, "OPS·03", "TOOLS  //  ACT ON IT", 2, tools, null) : null;
            FrameworkElement deck;
            if (Side)
            {
                var stack = new StackPanel();
                var regions = new List<FrameworkElement> { regNav };
                stack.Children.Add(regNav);
                foreach (var r in new[] { regFlt, regOps }) if (r != null) { stack.Children.Add(new SegmentSplit(false, 14)); stack.Children.Add(r); regions.Add(r); }
                var scroll = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
                var rail = new PillRail(regions.Count) { Margin = new Thickness(0, 4, 6, 0), VerticalAlignment = VerticalAlignment.Top };
                rail.Jump = i => regions[i].BringIntoView();
                for (int i = 0; i < regions.Count; i++) { int k = i; regions[i].MouseEnter += (s, e) => rail.Lit = k; }
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition());
                g.Children.Add(rail); Grid.SetColumn(scroll, 1); g.Children.Add(scroll);
                deck = g;
            }
            else
            {
                // 2.28: the top deck snaps to the card columns (Aaron, 2026-12-13: the top row's centre didn't line up with
                // the cards'), so ArrangeTop lays it out from Fit's numbers
                var g = new Grid();
                _regNav = regNav; _regFlt = regFlt; _opsRegion = regOps;
                g.Children.Add(regNav);
                if (regFlt != null) g.Children.Add(regFlt);
                if (regOps != null) g.Children.Add(regOps);
                _split1 = new SegmentSplit(true) { HorizontalAlignment = HorizontalAlignment.Left }; g.Children.Add(_split1);
                _split2 = new SegmentSplit(true) { HorizontalAlignment = HorizontalAlignment.Left }; g.Children.Add(_split2);
                _topDeck = g; deck = g;
                ArrangeTop();
            }
            _tabBar.Children.Add(deck);
            if (_flipping && !Cz.Still)
            {
                var tt = new TranslateTransform(NavDock == "left" ? -40 : NavDock == "right" ? 40 : 0, Side ? 0 : -18); deck.RenderTransform = tt;
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                tt.BeginAnimation(Side ? TranslateTransform.XProperty : TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(320)) { EasingFunction = ease });
                deck.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320)));
            }
        }

        private FrameworkElement _regNav, _regFlt, _split1;
        // Fit's numbers: how many card columns, each column's width with its gutter, the gutter (all in screen units)
        private int _fitCols; private double _fitCell, _fitGap = 18;

        /// <summary>
        /// Top layout (2.28): the regions sit on the card grid, so every region edge lines up with a card edge and the deck's
        /// centre is the cards' centre at any width. Wide: NAV · FILTER · TOOLS in one row (NAV and TOOLS one column each,
        /// or more when the cards are small). Narrower: NAV · TOOLS, FILTER under them; one column: stacked.
        /// </summary>
        private void ArrangeTop()
        {
            if (_topDeck == null) return;
            int n = _fitCols; double cell = _fitCell, gap = _fitGap;
            if (n <= 0 || cell <= 0)
            {
                // no cards on screen (lists, files): the same sums from the deck's own width
                double avail = _tabBar.ActualWidth; if (avail <= 0) return;
                double s = Math.Max(0.1, _cardScale.ScaleX); gap = 18 * s;
                n = Math.Max(1, (int)((avail / s) / (ProjectCard.W + 18)));
                cell = Math.Floor(avail / n);
            }
            var g = _topDeck;
            g.ColumnDefinitions.Clear(); g.RowDefinitions.Clear();
            for (int i = 0; i < n; i++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(cell) });
            for (int i = 0; i < 3; i++) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            int Span(double min) => Math.Max(1, (int)Math.Ceiling((min + gap) / cell));
            int nav = Span(330), ops = _opsRegion != null ? Span(330) : 0, flt = _regFlt != null ? n - nav - ops : 0;
            void Put(FrameworkElement e, int row, int col, int span, bool lastInRow)
            {
                if (e == null) return;
                Grid.SetRow(e, row); Grid.SetColumn(e, Math.Min(col, n - 1)); Grid.SetColumnSpan(e, Math.Max(1, Math.Min(span, n - col)));
                e.Margin = new Thickness(0, row > 0 ? 6 : 0, gap, 0);
                e.HorizontalAlignment = HorizontalAlignment.Stretch;
            }
            void SplitAt(FrameworkElement sp, int row, int col)
            {
                if (col <= 0 || col >= n) { sp.Visibility = Visibility.Collapsed; return; }
                sp.Visibility = Visibility.Visible; Grid.SetRow(sp, row); Grid.SetColumn(sp, col); Grid.SetColumnSpan(sp, 1);
                sp.Margin = new Thickness(-(gap + sp.Width) / 2, 0, 0, 0);
            }
            _split1.Visibility = _split2.Visibility = Visibility.Collapsed;
            if (_regFlt != null && flt >= 1)
            {
                Put(_regNav, 0, 0, nav, false); Put(_regFlt, 0, nav, flt, _opsRegion == null); SplitAt(_split1, 0, nav);
                if (_opsRegion != null) { Put(_opsRegion, 0, nav + flt, ops, true); SplitAt(_split2, 0, nav + flt); }
            }
            else if (n >= nav + Math.Max(ops, 1))
            {
                // NAV and TOOLS share the first row; FILTER takes the whole second row
                int opsSpan = n - nav;
                Put(_regNav, 0, 0, nav, _opsRegion == null);
                if (_opsRegion != null) { Put(_opsRegion, 0, nav, opsSpan, true); SplitAt(_split2, 0, nav); }
                Put(_regFlt, 1, 0, n, true);
            }
            else
            {
                Put(_regNav, 0, 0, n, true); Put(_regFlt, 1, 0, n, true); Put(_opsRegion, 2, 0, n, true);
            }
        }
    }
}
