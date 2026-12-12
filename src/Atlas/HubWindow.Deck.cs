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
        private bool Side => Prefs.Value.DeckLayout == "side";
        private const double SideWidth = 270;

        private void InitDeck()
        {
            _tabBar.SizeChanged += (s, e) => { if (e.WidthChanged) ArrangeTop(); };
            PlaceDeck();
        }

        private void Flip()
        {
            Prefs.Save(p => p.DeckLayout = Side ? "top" : "side");
            _flipping = true; BuildTabBar(); _flipping = false;
            PlaceDeck(); PlaceInfo(); Fit();
            Say(Side ? "SIDE BAR  //  FLIP BRINGS THE ROWS BACK ON TOP" : "ROWS ON TOP  //  FLIP MAKES THEM A SIDE BAR");
        }

        /// <summary>Where the deck sits in the body grid (rows: header, top deck, main, bottom pane, footer; columns: side
        /// bar, content, right pane).</summary>
        private void PlaceDeck()
        {
            if (_body == null) return;
            if (Side)
            {
                Grid.SetRow(_tabBar, 2); Grid.SetRowSpan(_tabBar, 2); Grid.SetColumn(_tabBar, 0); Grid.SetColumnSpan(_tabBar, 1);
                _tabBar.Width = SideWidth + 14; _tabBar.Margin = new Thickness(14, 4, 4, 8);
            }
            else
            {
                Grid.SetRow(_tabBar, 1); Grid.SetRowSpan(_tabBar, 1); Grid.SetColumn(_tabBar, 0); Grid.SetColumnSpan(_tabBar, 3);
                _tabBar.Width = double.NaN; _tabBar.Margin = new Thickness(22, 0, 22, 6);
            }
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
                var g = new Grid();
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                foreach (var w in new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
                g.Children.Add(regNav);
                if (regFlt != null)
                {
                    var s1 = new SegmentSplit(true); Grid.SetColumn(s1, 1); g.Children.Add(s1);
                    Grid.SetColumn(regFlt, 2); g.Children.Add(regFlt);
                }
                if (regOps != null)
                {
                    _split2 = new SegmentSplit(true); g.Children.Add(_split2);
                    _opsRegion = regOps; g.Children.Add(regOps);
                }
                _topDeck = g; deck = g;
                ArrangeTop();
            }
            _tabBar.Children.Add(deck);
            if (_flipping && !Cz.Still)
            {
                var tt = new TranslateTransform(Side ? -40 : 0, Side ? 0 : -18); deck.RenderTransform = tt;
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                tt.BeginAnimation(Side ? TranslateTransform.XProperty : TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(320)) { EasingFunction = ease });
                deck.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320)));
            }
        }

        /// <summary>Top layout: TOOLS sits at the right when the window is wide, under the filters when it isn't.</summary>
        private void ArrangeTop()
        {
            if (_topDeck == null || _opsRegion == null) return;
            double w = _tabBar.ActualWidth;
            bool wide = w <= 0 || w >= 1500;
            if (wide) { Grid.SetRow(_opsRegion, 0); Grid.SetColumn(_opsRegion, 4); Grid.SetColumnSpan(_opsRegion, 1); _opsRegion.Margin = new Thickness(0); }
            else { Grid.SetRow(_opsRegion, 1); Grid.SetColumn(_opsRegion, 2); Grid.SetColumnSpan(_opsRegion, 3); _opsRegion.Margin = new Thickness(0, 4, 0, 0); _opsRegion.HorizontalAlignment = HorizontalAlignment.Left; }
            Grid.SetColumn(_split2, 3); _split2.Visibility = wide ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
