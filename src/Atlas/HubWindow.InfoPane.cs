using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Atlas.Lab;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// The info pane (2.25.0, chunk S, DECK.md D3–D7): what's selected on the board, told as numbers and an activity
    /// matrix. Click a card = that one; Ctrl / Shift-click or MULTI-SELECT = several; a group card (GROUPS) = the group;
    /// Esc clears; nothing selected = the whole tab. Docked bottom or right, or off; the footer's mosaic handle opens
    /// and hides it. Selecting never filters the board. Selected cards get a rim drawn over them (an adorner: the cards
    /// themselves are untouched until their own redesign).
    /// </summary>
    public sealed partial class HubWindow
    {
        private readonly Selection _selection = new Selection();
        private readonly Grid _infoHost = new Grid { Visibility = Visibility.Collapsed };
        private readonly ContentControl _infoBody = new ContentControl { Focusable = false };
        private readonly MosaicHandle _mosaic = new MosaicHandle { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        private readonly Dictionary<string, ActivityData> _act = new Dictionary<string, ActivityData>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _actLoading = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<ProjectCard, SelectRim> _rims = new Dictionary<ProjectCard, SelectRim>();
        private double[] _ghCal; private bool _calLoading; private string _ghSay;
        private bool _multi, _infoQueued, _replay = true;
        private string _infoWas;

        private sealed class Subject { public string Key, Name, Desc, Repo, Lab; }

        /// <summary>2.28: "bottom", "top", "left", "right" or "off".</summary>
        private string PaneDock => Prefs.Value.InfoPane is "right" or "left" or "top" or "off" ? Prefs.Value.InfoPane : "bottom";
        /// <summary>Docked beside the cards (a tall, narrow pane) rather than above or under them.</summary>
        private bool PaneTall => PaneDock is "left" or "right";
        private bool PaneShown => PaneDock != "off" && Tab == "lab" && LabSub != "remote" && !WeaverOpen;   // 2.29: Story Weaver takes the whole stage

        private void InitInfo()
        {
            var edge = new Rectangle { IsHitTestVisible = false };
            void EdgeLook()
            {
                bool right = PaneTall; var d = PaneDock;   // the lit edge is the one facing the cards
                edge.Width = right ? 2 : double.NaN; edge.Height = right ? double.NaN : 2;
                edge.HorizontalAlignment = d == "right" ? HorizontalAlignment.Left : d == "left" ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
                edge.VerticalAlignment = d == "top" ? VerticalAlignment.Bottom : d == "bottom" ? VerticalAlignment.Top : VerticalAlignment.Stretch;
                var b = new LinearGradientBrush(Cz.T.Accent.A(0), Cz.T.Accent, right ? 90 : 0); b.GradientStops.Clear();
                b.GradientStops.Add(new GradientStop(Cz.T.Accent.A(0), 0)); b.GradientStops.Add(new GradientStop(Cz.T.Accent, 0.35)); b.GradientStops.Add(new GradientStop(Cz.T.Select, 0.7)); b.GradientStops.Add(new GradientStop(Cz.T.Select.A(0), 1)); b.Freeze();
                edge.Fill = b; Cz.Glow(edge, Cz.T.Accent, 14, 0.9);
            }
            _infoEdgeLook = EdgeLook;
            ThemeService.I.Changed += () => { EdgeLook(); BuildInfoSoon(); };
            _infoHost.Children.Add(new Glass { Cut = 12, Solid = true, Brackets = false });
            var scroll = new ScrollViewer { Content = _infoBody, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, Padding = new Thickness(18, 14, 16, 12) };
            _infoHost.Children.Add(scroll);
            _infoHost.Children.Add(edge);
            _mosaic.Click = TogglePane;
            _selection.Changed += () => { _replay = true; UpdateRims(); if (Tab == "lab" && LabSub == "groups") BuildPane(); BuildInfoSoon(); };
            _board.Changed += () => { _selection.Keep(k => _board.Items.Any(p => string.Equals(p.Folder, k, StringComparison.OrdinalIgnoreCase))); _rims.Clear(); UpdateRims(); BuildInfoSoon(); };
            _board.GitLoaded += p => BuildInfoSoon();
            _cards.PreviewMouseLeftButtonUp += (s, e) =>
            {
                var src = e.OriginalSource as DependencyObject;
                if (Cz.IsInteractive(src, _cards)) return;
                ProjectCard card = null;
                for (var d = src; d != null && d != _cards; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d)) if (d is ProjectCard pc) { card = pc; break; }
                if (card == null) return;
                bool add = _multi || (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0;
                _selection.Click(card.P.Folder, add);
            };
            _infoHost.SizeChanged += (s, e) => { if (e.WidthChanged && Math.Abs(e.NewSize.Width - _infoBuiltW) > 24) BuildInfoSoon(); };
            PlaceInfo();
        }
        private Action _infoEdgeLook;
        private double _infoBuiltW;

        private void CyclePane()
        {
            SetPaneDock(PaneDock switch { "bottom" => "left", "left" => "right", "right" => "top", "top" => "off", _ => "bottom" });
        }

        private void SetPaneDock(string next)
        {
            Prefs.Save(p => { p.InfoPane = next; if (next != "off") p.InfoPaneLast = next; });
            PlaceInfo(); Fit(); Say("INFO PANE  //  " + next.ToUpperInvariant() + (next == "off" ? "  ·  THE INFO BUTTON OR THE MOSAIC BRINGS IT BACK" : ""));
        }

        private void TogglePane()
        {
            Prefs.Save(p => { if (p.InfoPane == "off") p.InfoPane = p.InfoPaneLast is "right" or "left" or "top" ? p.InfoPaneLast : "bottom"; else { p.InfoPaneLast = p.InfoPane; p.InfoPane = "off"; } });
            PlaceInfo();
        }

        /// <summary>Dock it (bottom: under the cards; right: beside them) and slide it in from its lit edge.</summary>
        private void PlaceInfo()
        {
            if (_body == null) return;
            bool show = PaneShown, right = PaneTall;
            var was = _infoWas; _infoWas = show ? PaneDock : "hidden";
            if (!show) { _infoHost.Visibility = Visibility.Collapsed; UpdateMosaic(); Compose(); return; }
            _infoHost.Width = double.NaN; _infoHost.MaxHeight = double.PositiveInfinity;
            _infoHost.Margin = PaneDock switch
            {
                "right" => new Thickness(0, 4, 18, 8), "left" => new Thickness(18, 4, 0, 8),
                "top" => new Thickness(28, 2, 18, 0), _ => new Thickness(28, 0, 18, 6),
            };
            _infoEdgeLook?.Invoke();
            _infoHost.Visibility = Visibility.Visible;
            Compose();
            _infoDockBtn?.InvalidateVisual();
            if (was != PaneDock && !Cz.Still)
            {
                var tt = new TranslateTransform(); _infoHost.RenderTransform = tt;
                double from = PaneDock switch { "right" => 60, "left" => -60, "top" => -50, _ => 50 };
                tt.BeginAnimation(right ? TranslateTransform.XProperty : TranslateTransform.YProperty, new DoubleAnimation(from, 0, TimeSpan.FromMilliseconds(300)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                _infoHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300)));
                _replay = true;
            }
            BuildInfo();
        }

        // ------------------------------------------------------------------ who's selected

        private Subject SubjectOf(Project p) => new Subject { Key = p.Folder, Name = p.Name, Desc = p.Description, Repo = IsRepo(p) ? p.Folder : null, Lab = LabItemOf(p)?.Folder ?? (p.Origin == "lab" ? p.Folder : null) };
        private Subject SubjectOf(LabV2.Item it)
        {
            var p = _board.Items.FirstOrDefault(x => LabItemOf(x) == it && IsRepo(x)) ?? _board.Items.FirstOrDefault(x => LabItemOf(x) == it);
            return p != null ? SubjectOf(p) : new Subject { Key = it.Folder, Name = it.Name, Desc = it.Description, Lab = it.Folder };
        }

        private (string tag, Tone tone, string title, string sub, List<Subject> who) Who()
        {
            switch (_selection.Now)
            {
                case Selection.Kind.Group:
                    var members = LabItems.Where(i => i.Group == _selection.GroupId).Select(SubjectOf).ToList();
                    return ("GROUP", Tone.Select, (GroupName(_selection.GroupId) ?? "A GROUP").ToUpperInvariant(), members.Count + " project" + (members.Count == 1 ? "" : "s") + ", added up. Each one's share of the work is on the right.", members);
                case Selection.Kind.One:
                case Selection.Kind.Many:
                    var sel = _selection.Keys.Select(k => _board.Items.FirstOrDefault(p => string.Equals(p.Folder, k, StringComparison.OrdinalIgnoreCase))).Where(p => p != null).Select(SubjectOf).ToList();
                    if (sel.Count == 1) return ("SINGLE", Tone.Accent, sel[0].Name.ToUpperInvariant(), string.IsNullOrWhiteSpace(sel[0].Desc) ? sel[0].Key : sel[0].Desc, sel);
                    return ("MULTI · " + sel.Count, Tone.Warn, sel.Count + " PROJECTS", "Added up across the selection. Ctrl or Shift-click a card to add or drop one; Esc clears.", sel);
                default:
                    var all = LabSub == "groups" ? LabItems.Select(SubjectOf).ToList() : _board.Items.Where(OnTab).Select(SubjectOf).ToList();
                    return ("BOARD · " + all.Count, Tone.Dim, "THE WHOLE TAB", "Nothing selected: the whole tab, added up. Click a card for one, Ctrl or Shift-click for several, or pick a group under GROUPS.", all);
            }
        }

        // ------------------------------------------------------------------ the data

        private void EnsureActivity(List<Subject> who)
        {
            foreach (var s in who)
            {
                if (_act.TryGetValue(s.Key, out var have) && DateTime.Now - have.Built < TimeSpan.FromMinutes(15)) continue;
                if (!_actLoading.Add(s.Key)) continue;
                var ss = s;
                Task.Run(() => { try { return ActivityIndex.Get(ss.Repo, ss.Lab, ss.Name); } catch (Exception ex) { Log.Write("activity " + ss.Name + ": " + ex.Message); return null; } })
                    .ContinueWith(t => Dispatcher.BeginInvoke(new Action(() => { _actLoading.Remove(ss.Key); if (t.Result != null) _act[ss.Key] = t.Result; BuildInfoSoon(); })));
            }
        }

        private async void EnsureGitHub()
        {
            if (_ghCal != null || _calLoading) return;
            _calLoading = true; _ghSay = "READING GITHUB...";
            try
            {
                var map = await GitHub.Calendar();
                if (map == null) _ghSay = "GITHUB: NOT SIGNED IN ON THIS PC (SETTINGS → GITHUB)";
                else
                {
                    var start = DateTime.Today.AddDays(-(ActivityData.Days - 1)); var a = new double[ActivityData.Days];
                    for (int i = 0; i < a.Length; i++) a[i] = map.TryGetValue(start.AddDays(i), out var n) ? n : 0;
                    _ghCal = a; _ghSay = null;
                }
            }
            catch (Exception ex) { _ghSay = "GITHUB: " + ex.Message.ToUpperInvariant(); Log.Write("github calendar: " + ex.Message); }
            finally { _calLoading = false; BuildInfoSoon(); }
        }

        private void BuildInfoSoon()
        {
            if (_infoQueued) return; _infoQueued = true;
            Dispatcher.BeginInvoke(new Action(() => { _infoQueued = false; BuildInfo(); }), System.Windows.Threading.DispatcherPriority.Background);
        }

        // ------------------------------------------------------------------ the pane

        private void BuildInfo()
        {
            var (tag, tone, title, sub, who) = Who();
            EnsureActivity(who);
            var layersOn = Prefs.Value.MatrixLayers ?? "cfn";
            if (layersOn.Contains('g')) EnsureGitHub();
            bool mine = Prefs.Value.CommitScope != "all";
            var data = who.Select(s => _act.TryGetValue(s.Key, out var d) ? (s, d) : (s, null)).ToList();
            int loading = data.Count(x => x.Item2 == null);
            double[] Sum(Func<ActivityData, int[]> pick) { var a = new double[ActivityData.Days]; foreach (var (_, d) in data) if (d != null) { var src = pick(d); for (int i = 0; i < a.Length && i < src.Length; i++) a[i] += src[i]; } return a; }
            var commits = Sum(d => mine ? d.Mine : d.All); var files = Sum(d => d.Files); var notes = Sum(d => d.Notes); var syncs = Sum(d => d.Syncs);
            var layers = new[] { commits, files, notes, syncs, layersOn.Contains('g') ? _ghCal : null };
            var on = new[] { layersOn.Contains('c'), layersOn.Contains('f'), layersOn.Contains('n'), layersOn.Contains('s'), layersOn.Contains('g') && _ghCal != null };
            if (!on.Any(x => x)) on[0] = true;

            // the mosaic handle: the last 49 days
            var last = new double[49];
            for (int i = 0; i < 49; i++) { int di = ActivityData.Days - 49 + i; last[i] = commits[di] + files[di] * 0.6 + notes[di] * 3 + syncs[di] * 2; }
            _mosaicData = last; UpdateMosaic();
            if (!PaneShown) return;

            bool right = PaneTall;
            double paneW = _infoHost.ActualWidth > 40 ? _infoHost.ActualWidth : right ? Prefs.Value.InfoWidth : ActualWidth / _uiScale.ScaleX - 46;
            _infoBuiltW = paneW;
            // ---- who
            var colA = new StackPanel { Width = right ? double.NaN : 300, Margin = right ? new Thickness(0, 0, 0, 14) : new Thickness(0, 0, 30, 0) };
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(Deck.Tag(tag, tone));
            head.Children.Add(Cz.Mono("INFO  //  365 DAYS" + (loading > 0 ? "  ·  READING " + loading + "..." : ""), 9, "CzTextFaintBrush").Also(t => { t.Margin = new Thickness(9, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center; }));
            colA.Children.Add(head);
            var tt = Cz.Head("", 21, "CzTextBrush"); tt.Margin = new Thickness(0, 8, 0, 2);
            if (_replay) Decode.Play(tt, title, 0, 0.4); else tt.Text = title;
            colA.Children.Add(tt);
            colA.Children.Add(Para(sub, 12.5).Also(p => { p.Margin = new Thickness(0, 0, 0, 10); p.MaxHeight = 54; }));
            int active = 0, best = 0, run = 0, cur = 0, idle = 0;
            var any = new bool[ActivityData.Days];
            for (int i = 0; i < any.Length; i++) { any[i] = commits[i] + files[i] + notes[i] + syncs[i] > 0; if (any[i]) active++; run = any[i] ? run + 1 : 0; best = Math.Max(best, run); }
            for (int i = any.Length - 1; i >= 0 && any[i]; i--) cur++;
            for (int i = any.Length - 1; i >= 0 && !any[i]; i--) idle++;
            var grid = new UniformGrid { Columns = 3 };
            FrameworkElement Metric(string label, string value, string brush, FrameworkElement extra = null)
            {
                var m = new StackPanel { Margin = new Thickness(0, 0, 12, 10) };
                m.Children.Add(Cz.Text(value, 19, brush, "CzFontMono"));
                var lr = new StackPanel { Orientation = Orientation.Horizontal };
                lr.Children.Add(Cz.Mono(label, 8.5, "CzTextFaintBrush"));
                if (extra != null) lr.Children.Add(extra);
                m.Children.Add(lr);
                return m;
            }
            grid.Children.Add(Metric("COMMITS", ((int)commits.Sum()).ToString(), "CzAccentBrush", ScopeSwitch(mine)));
            grid.Children.Add(Metric("ACTIVE DAYS", active.ToString(), "CzTextBrush"));
            grid.Children.Add(Metric("BEST STREAK", best + "D", "CzSelectBrush"));
            grid.Children.Add(Metric("FILES TOUCHED", ((int)files.Sum()).ToString(), "CzTextBrush"));
            grid.Children.Add(Metric("NOTES", ((int)notes.Sum()).ToString(), "CzWarnBrush"));
            grid.Children.Add(Metric("LAST ACTIVE", idle >= ActivityData.Days ? "—" : idle == 0 ? "TODAY" : idle + "D AGO", cur > 2 ? "CzAccentBrush" : "CzTextDimBrush"));
            colA.Children.Add(grid);

            // ---- the matrix
            var colB = new StackPanel();
            var modes = new WrapPanel();
            foreach (var (id, label) in new[] { ("grid", "GRID"), ("strata", "STRATA"), ("comb", "COMB") })
            {
                var c = new MiniChip(label, null, (Prefs.Value.MatrixMode ?? "grid") == id); var iid = id;
                c.Click = () => { Prefs.Save(p => p.MatrixMode = iid); _replay = true; BuildInfo(); };
                modes.Children.Add(c);
            }
            if (_ghSay != null) modes.Children.Add(Cz.Mono(_ghSay, 9, "CzWarnBrush").Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(6, 0, 0, 5); }));
            colB.Children.Add(modes);
            int weeks = 52;
            // 2.28: as many weeks as the pane's real width holds (it can be dragged wider or narrower)
            if (right) weeks = Math.Clamp((int)((paneW - 34 - 40) / 12), 12, 52);
            else weeks = Math.Clamp((int)((paneW - 34 - 330 - 240 - 40) / 14), 16, 52);
            var mx = new ActivityMatrix { Mode = Prefs.Value.MatrixMode ?? "grid", Weeks = weeks, Cell = right ? 9 : 11, Gap = 3, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 4) };
            mx.Set(layers, on, DateTime.Today.AddDays(-(ActivityData.Days - 1)), _replay);
            colB.Children.Add(mx);
            var chips = new WrapPanel();
            var keys = new[] { 'c', 'f', 'n', 's', 'g' };
            for (int l = 0; l < 5; l++)
            {
                int ll = l; var k = keys[l];
                var c = new MiniChip(l == 4 ? "GITHUB · ACCOUNT" : ActivityMatrix.Names[l], () => ActivityMatrix.ColorOf(ll), layersOn.Contains(k));
                c.ToolTip = l switch { 0 => "COMMITS, " + (mine ? "YOURS (THIS PC'S GIT EMAIL)" : "EVERYONE'S") + ", EVERY BRANCH", 1 => "FILES WRITTEN: THE REPO AND ITS LAB FOLDER", 2 => "DATED LINES IN NOTES.MD", 3 => "SAVES TO ONEDRIVE AND PUSHES, FROM ATLAS'S LOG", _ => "GITHUB'S OWN CALENDAR FOR YOUR WHOLE ACCOUNT (NOT JUST THIS SELECTION)" };
                c.Click = () => { Prefs.Save(p => { var s = p.MatrixLayers ?? "cfn"; p.MatrixLayers = s.Contains(k) ? s.Replace(k.ToString(), "") : s + k; }); _replay = true; BuildInfo(); };
                chips.Children.Add(c);
            }
            colB.Children.Add(chips);

            // ---- share / now
            var colC = new StackPanel { MinWidth = right ? 0 : 200, Margin = right ? new Thickness(0, 12, 0, 0) : new Thickness(30, 0, 0, 0) };
            if (_selection.Now == Selection.Kind.One)
            {
                colC.Children.Add(Cz.Mono("NOW", 9, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(0, 0, 0, 8)));
                int bi = 0; double bv = -1; for (int i = 0; i < ActivityData.Days; i++) { var v = commits[i] + files[i] * 0.6 + notes[i] * 3 + syncs[i] * 2; if (v > bv) { bv = v; bi = i; } }
                double wk = 0, pw = 0; for (int i = 0; i < 7; i++) { int a = ActivityData.Days - 1 - i, b = a - 7; wk += commits[a] + files[a]; pw += commits[b] + files[b]; }
                colC.Children.Add(Bar("CURRENT STREAK", cur + "D", Math.Min(1, cur / 14.0)));
                colC.Children.Add(Bar("THIS WEEK VS LAST", ((int)wk) + " / " + ((int)pw), pw + wk <= 0 ? 0 : wk / Math.Max(wk, pw)));
                colC.Children.Add(Cz.Mono("BUSIEST DAY  " + DateTime.Today.AddDays(bi - (ActivityData.Days - 1)).ToString("MMM d yyyy").ToUpperInvariant(), 9.5, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 4, 0, 0)));
            }
            else
            {
                colC.Children.Add(Cz.Mono("SHARE OF THE WORK", 9, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(0, 0, 0, 8)));
                var shares = data.Where(x => x.Item2 != null).Select(x => (x.s.Name, v: (double)(mine ? x.Item2.Mine : x.Item2.All).Sum() + x.Item2.Files.Sum())).OrderByDescending(x => x.v).ToList();
                double tot = Math.Max(1, shares.Sum(x => x.v));
                foreach (var (n, v) in shares.Take(6)) colC.Children.Add(Bar(n.ToUpperInvariant(), Math.Round(v / tot * 100) + "%", v / tot));
                if (shares.Count > 6) colC.Children.Add(Cz.Mono("+ " + (shares.Count - 6) + " MORE", 9, "CzTextFaintBrush"));
                if (shares.Count == 0) colC.Children.Add(Cz.Mono(loading > 0 ? "READING..." : "NOTHING HERE YET", 9.5, "CzTextFaintBrush"));
            }
            var multi = new CzToggle(_multi, v => { _multi = v; Say(v ? "MULTI-SELECT  //  EVERY CLICK ADDS OR DROPS A CARD" : "MULTI-SELECT OFF"); }, "Multi-select") { Margin = new Thickness(0, 10, 0, 4), ToolTip = "ON: A CLICK ADDS OR DROPS A CARD (LIKE CTRL-CLICK)  //  ESC CLEARS" };
            colC.Children.Add(multi);
            if (_selection.Now != Selection.Kind.None) colC.Children.Add(new CzButton("CLEAR  ·  ESC", () => _selection.Clear(), null, height: 24) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) });

            Panel root;
            if (right) { var sp = new StackPanel(); sp.Children.Add(colA); sp.Children.Add(colB); sp.Children.Add(colC); root = sp; }
            else
            {
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.Children.Add(colA); Grid.SetColumn(colB, 1); g.Children.Add(colB); Grid.SetColumn(colC, 2); g.Children.Add(colC);
                root = g;
            }
            _infoBody.Content = root;
            _replay = false;
        }

        /// <summary>The tiny YOURS / GLOBAL switch beside COMMITS (Aaron: "add a toggle next to it, really tiny").</summary>
        private FrameworkElement ScopeSwitch(bool mine)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 0), Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = "COMMITS: YOURS (THIS PC'S GIT EMAIL) OR GLOBAL (EVERYONE'S)  //  CLICK TO SWITCH" };
            sp.Children.Add(Cz.Mono("YOURS", 7.5, mine ? "CzSelectBrush" : "CzTextFaintBrush"));
            sp.Children.Add(Cz.Mono("|", 7.5, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(3, 0, 3, 0)));
            sp.Children.Add(Cz.Mono("GLOBAL", 7.5, mine ? "CzTextFaintBrush" : "CzSelectBrush"));
            sp.MouseLeftButtonUp += (s, e) => { e.Handled = true; Prefs.Save(p => p.CommitScope = mine ? "all" : "mine"); _replay = true; BuildInfo(); };
            return sp;
        }

        private FrameworkElement Bar(string name, string value, double frac)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            var top = new Grid();
            top.Children.Add(Cz.Mono(name, 9.5, "CzTextBrush"));
            top.Children.Add(Cz.Mono(value, 9.5, "CzSelectBrush").Also(t => t.HorizontalAlignment = HorizontalAlignment.Right));
            sp.Children.Add(top);
            var track = new Grid { Height = 4, Margin = new Thickness(0, 3, 0, 0) };
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, frac), GridUnitType.Star) });
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, 1 - frac), GridUnitType.Star) });
            var bg = new Rectangle(); bg.Fill = Cz.T.Accent.A(0.12).Brush(); Grid.SetColumnSpan(bg, 2); track.Children.Add(bg);
            var fill = new Rectangle(); var b = new LinearGradientBrush(Cz.T.Accent, Cz.T.Select, 0); b.Freeze(); fill.Fill = b; Cz.Glow(fill, Cz.T.Accent, 8, 0.7);
            track.Children.Add(fill);
            sp.Children.Add(track);
            return sp;
        }

        private double[] _mosaicData;
        private void UpdateMosaic() => _mosaic.Set(_mosaicData, PaneDock != "off");

        // ------------------------------------------------------------------ the rim on selected cards

        private void UpdateRims()
        {
            var groupMembers = _selection.Now == Selection.Kind.Group ? new HashSet<LabV2.Item>(LabItems.Where(i => i.Group == _selection.GroupId)) : null;
            foreach (var (p, card) in _cardOf)
            {
                bool on = _selection.Has(p.Folder) || (groupMembers != null && LabItemOf(p) is LabV2.Item it && groupMembers.Contains(it));
                _rims.TryGetValue(card, out var rim);
                if (on && rim == null)
                {
                    var layer = AdornerLayer.GetAdornerLayer(card); if (layer == null) continue;
                    rim = new SelectRim(card); layer.Add(rim); _rims[card] = rim;
                }
                else if (!on && rim != null) { AdornerLayer.GetAdornerLayer(card)?.Remove(rim); _rims.Remove(card); }
            }
        }

        /// <summary>Snapshots: the deck in a layout, the pane docked, and a selection ("none", "one", "many", "group").</summary>
        internal void DeckForSnapshot(string layout, string pane, string sel)
        {
            Prefs.Value.DeckLayout = layout; Prefs.Value.InfoPane = pane;
            _selection.Clear();
            var shown = _board.Items.Where(OnTab).ToList();
            if (sel == "one" && shown.Count > 0) _selection.Click(shown[0].Folder, false);
            if (sel == "many") foreach (var p in shown.Take(3)) _selection.Click(p.Folder, true);
            if (sel == "group" && Groups().FirstOrDefault() is LabGroups.Group g) _selection.PickGroup(g.Id);
            BuildTabBar(); PlaceDeck(); PlaceInfo(); Fit();
        }
    }

    /// <summary>A selected card's rim: the select colour round its chamfer, an inner glow, a small SELECTED mark.</summary>
    public sealed class SelectRim : Adorner
    {
        private double _in;
        public SelectRim(UIElement card) : base(card)
        {
            IsHitTestVisible = false;
            if (Cz.Still) _in = 1;
            else Cz.Tick(this, dt => { _in = Math.Min(1, _in + dt / 0.25); InvalidateVisual(); return _in < 1; }, 60, Pace.Feedback);
        }
        protected override void OnRender(DrawingContext dc)
        {
            var T = Cz.T; double w = AdornedElement.RenderSize.Width, h = AdornedElement.RenderSize.Height; if (w < 8 || h < 8) return;
            var shape = Cz.Chamfer(w, h, T.Cut);
            var c = T.Select; double a = _in;
            if (!T.Light && Visuals.Glow) { var glowPen = new Pen(c.A(0.22 * a).Brush(), 7); glowPen.Freeze(); dc.DrawGeometry(null, glowPen, shape); }
            var inner = new RadialGradientBrush(c.A(0), c.A(0.12 * a)) { RadiusX = 0.75, RadiusY = 0.9 }; inner.Freeze();
            dc.PushClip(shape); dc.DrawRectangle(inner, null, new Rect(0, 0, w, h)); dc.Pop();
            var p = new Pen(c.A(a).Brush(), 1.6); p.Freeze();
            dc.DrawGeometry(null, p, shape);
            var ft = Deck.Text(this, "SELECTED", 8.5, c.A(a));
            dc.DrawRectangle(T.Bg0.A(0.85).Brush(), null, new Rect(w - ft.Width - 26, h - 15, ft.Width + 10, 12));
            dc.DrawText(ft, new Point(w - ft.Width - 21, h - 15));
        }
    }
}
