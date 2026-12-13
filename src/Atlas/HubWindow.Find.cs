using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Atlas.Cabinet;
using Atlas.Find;
using Atlas.Index;
using Atlas.Lab;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// SEARCH EVERYTHING (2.28, Aaron 2026-12-13: "search through everything ... sections of results"). Typing in the header
    /// box still filters the cards; Enter (or Ctrl+Shift+F for ADVANCED) opens the results over the centre:
    ///   PROJECTS — every project (cards and Lab projects) by name, description, type, branch;
    ///   FILES &amp; FOLDERS — names, fuzzy, in every place (the Lab, the repos, the Codex, the Warehouse), grouped by project;
    ///   INSIDE FILES — words inside notes, docs and lists (code files folded away under each project until asked for), and
    ///   PDF / Office documents through the Windows index;
    ///   TAGGED — files Windows knows tags for (the Warehouse's photos), fuzzy, with thumbnails.
    /// Syntax: words AND, a OR b, -word, "a phrase", tag:x, ext:md, in:codex. Never opens a cloud-only file.
    /// </summary>
    public sealed partial class HubWindow
    {
        private Grid _findLayer; private StackPanel _findBody, _findTop; private TextBlock _findHint, _findStatus;
        private Border _advHost; private bool _findOpen; private string _findTab;
        private TextBox _advAll, _advAny, _advNone, _advPhrase;
        private Catalog _cat; private Task _catTask;
        private readonly TextCache _texts = new TextCache();
        private List<Tagged> _tagged; private DateTime _taggedAt; private Task _taggedTask;
        private CancellationTokenSource _srchCts;
        private DispatcherTimer _findTimer;
        private string _findSection = "all";
        private readonly HashSet<string> _findMore = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int _findRun;

        private sealed class ProjHit { public string Key = "", Name = "", Desc = "", Kind = "", Folder = "", Branch; public Color? Color; public double Score; public Project P; public LabV2.Item Lab; }
        private sealed class Results
        {
            public Query Q; public List<ProjHit> Projects = new List<ProjHit>(); public Found F = new Found(); public List<Tagged> Tags = new List<Tagged>();
            public List<(string path, string name, long size, DateTime modified, Root root)> Docs = new List<(string, string, long, DateTime, Root)>();
            public bool InsideDone, TagsDone, DocsDone; public string Note;
        }
        private Results _res;

        private Grid MakeFindLayer()
        {
            _findLayer = new Grid { Visibility = Visibility.Collapsed, Margin = new Thickness(28, 4, 18, 8) };
            _findLayer.Children.Add(new Glass { Cut = 12, Solid = true, Brackets = true });
            var dock = new DockPanel { Margin = new Thickness(22, 16, 10, 10), LastChildFill = true };
            _findTop = new StackPanel { Margin = new Thickness(0, 0, 12, 6) }; DockPanel.SetDock(_findTop, Dock.Top); dock.Children.Add(_findTop);
            _findBody = new StackPanel { Margin = new Thickness(0, 0, 12, 20) };
            var sv = new ScrollViewer { Content = _findBody, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
            dock.Children.Add(sv);
            _findLayer.Children.Add(dock);
            _findTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) };
            _findTimer.Tick += (s, e) => { _findTimer.Stop(); if (_findOpen) RunFind(); };
            return _findLayer;
        }

        private void InitFind()
        {
            // the hint inside the header box: Enter searches everything
            if (_search.Parent is Grid sp)
            {
                sp.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                _findHint = Cz.Mono("⏎ EVERYTHING", 9, "CzAccentBrush");
                _findHint.VerticalAlignment = VerticalAlignment.Center; _findHint.Margin = new Thickness(6, 0, 0, 0); _findHint.Opacity = 0.85;
                _findHint.Cursor = Cursors.Hand; _findHint.ToolTip = "SEARCH EVERYTHING  //  PROJECTS · FILES · WHAT'S INSIDE · TAGS  (ENTER · CTRL+SHIFT+F: ADVANCED)";
                _findHint.MouseLeftButtonUp += (s, e) => { e.Handled = true; OpenFind(); };
                Grid.SetColumn(_findHint, 2); sp.Children.Add(_findHint);
                _findHint.Visibility = Visibility.Collapsed;
            }
            _search.TextChanged += (s, e) =>
            {
                if (_findHint != null) _findHint.Visibility = !_findOpen && _search.Text.Trim().Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                if (_findOpen) { _findTimer.Stop(); _findTimer.Start(); }
            };
            _search.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { e.Handled = true; if (_findOpen) RunFind(); else OpenFind(); }
                else if (e.Key == Key.Down && _findOpen) { e.Handled = true; FocusFirstHit(); }
            };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.F && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)) { e.Handled = true; OpenFind(advanced: true); }
            };
            // the catalogue warms up quietly a little after start, so the first search is quick
            Loaded += (s, e) => { if (!Prefs.Offline) Dispatcher.BeginInvoke(new Action(async () => { await Task.Delay(12000); EnsureCatalog(); }), DispatcherPriority.ApplicationIdle); };
            // 2.28: a copy of the settings at each start when they've changed (Settings → BACKUP & CACHE)
            Loaded += (s, e) => { if (!Prefs.Offline) Task.Run(async () => { await Task.Delay(20000); try { var f = Storage.SaveSettingsCopy(); if (f != null) Log.Write("settings copied: " + System.IO.Path.GetFileName(f)); } catch (Exception ex) { Log.Write("settings copy: " + ex.Message); } }); };
        }

        // ------------------------------------------------------------------ open / close

        private void OpenFind(bool advanced = false)
        {
            if (advanced) Prefs.Save(p => p.FindAdvanced = true);
            _findTab = Tab;
            if (!_findOpen)
            {
                _findOpen = true; _findLayer.Visibility = Visibility.Visible;
                if (!Cz.Still)
                {
                    var tt = new TranslateTransform(0, 16); _findLayer.RenderTransform = tt;
                    tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                    _findLayer.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
                }
            }
            if (_findHint != null) _findHint.Visibility = Visibility.Collapsed;
            BuildFindTop();
            RunFind();
            if (advanced && _advAll != null) _advAll.Focus(); else { _search.Focus(); _search.CaretIndex = _search.Text.Length; }
        }

        private bool FindOpen => _findOpen;

        private void CloseFind()
        {
            if (!_findOpen) return;
            _findOpen = false; _srchCts?.Cancel();
            _findLayer.Visibility = Visibility.Collapsed;
            if (_findHint != null) _findHint.Visibility = _search.Text.Trim().Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // ------------------------------------------------------------------ the bar: title, sections, ADVANCED

        private void BuildFindTop()
        {
            _findTop.Children.Clear();
            var row = new DockPanel { LastChildFill = true };
            var close = new CzIconButton("", CloseFind, "CLOSE  //  ESC  (THE CARDS KEEP THE FILTER)", 28, 12);
            DockPanel.SetDock(close, Dock.Right); row.Children.Add(close);
            var adv = new MiniChip("ADVANCED", null, Prefs.Value.FindAdvanced, 22, 9.5) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            adv.Click = () => { Prefs.Save(p => p.FindAdvanced = !p.FindAdvanced); adv.On = Prefs.Value.FindAdvanced; _advHost.Visibility = Prefs.Value.FindAdvanced ? Visibility.Visible : Visibility.Collapsed; if (!Prefs.Value.FindAdvanced) { foreach (var b in new[] { _advAll, _advAny, _advNone, _advPhrase }) b.Text = ""; } };
            DockPanel.SetDock(adv, Dock.Right); row.Children.Add(adv);
            var title = new StackPanel { Orientation = Orientation.Horizontal };
            title.Children.Add(Deck.Tag("SRCH·00", Tone.Select));
            var h = Cz.Head("", 20, "CzTextBrush"); h.Margin = new Thickness(12, 0, 0, 0); h.VerticalAlignment = VerticalAlignment.Center;
            Decode.Play(h, "SEARCH EVERYTHING", 0, 0.45);
            title.Children.Add(h);
            _findStatus = Cz.Mono("", 9.5, "CzTextFaintBrush"); _findStatus.Margin = new Thickness(14, 4, 0, 0); _findStatus.VerticalAlignment = VerticalAlignment.Center;
            title.Children.Add(_findStatus);
            row.Children.Add(title);
            _findTop.Children.Add(row);
            _findTop.Children.Add(new MicroRuler("SCAN · NAMES · WORDS · TAGS · INDEX  //  AND · OR · NOT · \"PHRASE\" · TAG: · EXT: · IN:", Tone.Select, 120) { Margin = new Thickness(0, 6, 0, 8), HorizontalAlignment = HorizontalAlignment.Left });
            _advHost = new Border { Child = BuildAdvanced(), Visibility = Prefs.Value.FindAdvanced ? Visibility.Visible : Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 8) };
            _findTop.Children.Add(_advHost);
            _findTop.Children.Add(new Border { Name = "sections" });
        }

        private FrameworkElement BuildAdvanced()
        {
            var g = new Grid();
            for (int i = 0; i < 4; i++) g.ColumnDefinitions.Add(new ColumnDefinition());
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            (TextBox box, FrameworkElement el) Box(int col, string label, Tone tone, string hint, string tip)
            {
                var sp = new StackPanel { Margin = new Thickness(0, 0, col < 3 ? 10 : 0, 0) };
                var cap = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 5) };
                cap.Children.Add(new Rectangle { Width = 7, Height = 7, Fill = Cz.ToneColor(tone).Brush(), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center });
                cap.Children.Add(Cz.Mono(label, 9.5, Cz.ToneBrush(tone)));
                sp.Children.Add(cap);
                var (row, box) = Field(hint, "", 34);
                row.Margin = new Thickness(0); row.ToolTip = tip;
                box.TextChanged += (s, e) => { _findTimer.Stop(); _findTimer.Start(); };
                box.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; RunFind(); } };
                sp.Children.Add(row);
                Grid.SetColumn(sp, col); g.Children.Add(sp);
                return (box, sp);
            }
            _advAll = Box(0, "ALL OF THESE  //  AND", Tone.Accent, "moss leaf", "EVERY WORD MUST MATCH").box;
            _advAny = Box(1, "ANY OF THESE  //  OR", Tone.Select, "sunshine cloud", "AT LEAST ONE MUST MATCH").box;
            _advNone = Box(2, "NONE OF THESE  //  NOT", Tone.Danger, "draft", "NO RESULT HOLDS ANY OF THESE").box;
            _advPhrase = Box(3, "EXACT PHRASE", Tone.Warn, "as written", "THESE WORDS, IN THIS ORDER").box;
            // places and options
            var opts = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            opts.Children.Add(Cz.Mono("PLACES", 9, "CzTextFaintBrush").Also(t => { t.Margin = new Thickness(0, 4, 10, 0); }));
            foreach (var (id, label) in new[] { ("catalyzer", "CATALYZER · LAB + REPOS"), ("codex", "CODEX"), ("warehouse", "WAREHOUSE") })
            {
                var iid = id;
                var c = new MiniChip(label, () => Cz.T.Accent, PlaceOn(id), 20, 9);
                c.Click = () => { Prefs.Save(p => { var set = new HashSet<string>((p.FindPlaces ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)); if (!set.Remove(iid)) set.Add(iid); if (set.Count == 0) set.Add(iid); p.FindPlaces = string.Join(",", set); }); c.On = PlaceOn(iid); RunFind(); };
                opts.Children.Add(c);
            }
            opts.Children.Add(Cz.Mono("OPTIONS", 9, "CzTextFaintBrush").Also(t => { t.Margin = new Thickness(16, 4, 10, 0); }));
            void Opt(string label, Func<bool> get, Action flip, string tip)
            {
                var c = new MiniChip(label, () => Cz.T.Select, get(), 20, 9) { ToolTip = tip };
                c.Click = () => { flip(); c.On = get(); RunFind(); };
                opts.Children.Add(c);
            }
            Opt("FUZZY", () => Prefs.Value.FindFuzzy, () => Prefs.Save(p => p.FindFuzzy = !p.FindFuzzy), "TYPOS AND NEAR SPELLINGS MATCH NAMES, PROJECTS AND TAGS  (WORDS INSIDE FILES ARE ALWAYS EXACT)");
            Opt("CODE FILES", () => Prefs.Value.FindCode, () => Prefs.Save(p => p.FindCode = !p.FindCode), "LOOK INSIDE CODE TOO  (SHOWN FOLDED UNDER EACH PROJECT)");
            Opt("WINDOWS INDEX", () => Prefs.Value.FindIndex, () => Prefs.Save(p => p.FindIndex = !p.FindIndex), "TAGS, TITLES, AND WORDS INSIDE PDF / OFFICE FILES, FROM WINDOWS SEARCH");
            Grid.SetRow(opts, 1); Grid.SetColumnSpan(opts, 4); g.Children.Add(opts);
            var help = Cz.Mono("IN THE BOX:  moss leaf  = BOTH   ·   moss OR leaf   ·   -draft   ·   \"exact words\"   ·   tag:sunshine   ·   ext:md,pdf   ·   in:codex / warehouse / lab / code", 9, "CzTextFaintBrush");
            help.Margin = new Thickness(0, 6, 0, 0); help.TextWrapping = TextWrapping.Wrap;
            Grid.SetRow(help, 2); Grid.SetColumnSpan(help, 4); g.Children.Add(help);
            return g;
        }

        private static bool PlaceOn(string id) => string.IsNullOrEmpty(Prefs.Value.FindPlaces) || Prefs.Value.FindPlaces.Split(',').Contains(id);

        // ------------------------------------------------------------------ where search reads

        private (List<Root> roots, List<Owner> owners) FindRoots()
        {
            var roots = new List<Root>(); var owners = new List<Owner>();
            void R(string name, string path, PlaceKind k, string key = null, string pname = null) { if (!string.IsNullOrEmpty(path)) roots.Add(new Root { Name = name, Path = path, Kind = k, ProjectKey = key, ProjectName = pname }); }
            foreach (var p in _board.Items) { R(p.Name, p.Folder, PlaceKind.Project, p.Folder, p.Name); }
            try { R("CODE ON THIS PC", ProjectsRoot, PlaceKind.Code); } catch { }
            try { R("THE LAB", LabNow.Local(), PlaceKind.Lab); } catch { }
            foreach (var (pl, name) in new[] { (Locations.Place.Ideas, "IDEAS"), (Locations.Place.Notes, "NOTES"), (Locations.Place.Lists, "LISTS"), (Locations.Place.Files, "CODEX FILES") })
                try { R(name, PlacePath(pl), PlaceKind.Codex); } catch { }
            try { R("THE WAREHOUSE", WarehousePath, PlaceKind.Warehouse); } catch { }
            foreach (var it in LabItems.Where(i => !string.IsNullOrEmpty(i.Folder)))
            {
                var p = _board.Items.FirstOrDefault(x => LabItemOf(x) == it);
                owners.Add(new Owner { Path = it.Folder, Key = p?.Folder ?? it.Folder, Name = it.Name });
            }
            // a folder listed twice (the Codex folder as FILES and as IDEAS' parent) is read once
            roots = roots.GroupBy(r => r.Path.TrimEnd('\\'), StringComparer.OrdinalIgnoreCase).Select(g => g.OrderBy(r => r.Kind == PlaceKind.Code ? 1 : 0).First()).ToList();
            return (roots, owners);
        }

        private void EnsureCatalog(bool force = false)
        {
            if (_catTask != null && !_catTask.IsCompleted) return;
            if (!force && _cat != null && DateTime.Now - _cat.Built < TimeSpan.FromMinutes(3)) return;
            var (roots, owners) = FindRoots();
            bool first = _cat == null;
            _catTask = Task.Run(() =>
            {
                try
                {
                    var c = Catalog.Build(roots, owners);
                    Log.Write("search catalogue: " + c.Entries.Count + " entries in " + (int)c.Took.TotalMilliseconds + " ms");
                    Dispatcher.BeginInvoke(new Action(() => { _cat = c; if (_findOpen) RunFind(); }));
                }
                catch (Exception ex) { Log.Write("search catalogue: " + ex.Message); }
            });
            if (Prefs.Value.FindIndex && (_tagged == null || DateTime.Now - _taggedAt > TimeSpan.FromMinutes(10)) && (_taggedTask == null || _taggedTask.IsCompleted))
            {
                var tagRoots = roots.Where(r => r.Kind != PlaceKind.Code && r.Kind != PlaceKind.Project).ToList();
                _taggedTask = Task.Run(() =>
                {
                    var t = WinIndex.TaggedUnder(tagRoots);
                    Log.Write("search tags: " + t.Count + " tagged files" + (WinIndex.LastError != null ? " (" + WinIndex.LastError + ")" : ""));
                    Dispatcher.BeginInvoke(new Action(() => { _tagged = t; _taggedAt = DateTime.Now; if (_findOpen) RunFind(); }));
                });
            }
        }

        // ------------------------------------------------------------------ run

        private Query FindQuery()
        {
            var q = Query.Parse(_search.Text);
            if (Prefs.Value.FindAdvanced && _advAll != null) q.AddBoxes(_advAll.Text, _advAny.Text, _advNone.Text, _advPhrase.Text);
            q.Fuzzy = Prefs.Value.FindFuzzy;
            if (q.Ins.Count == 0 && !string.IsNullOrEmpty(Prefs.Value.FindPlaces) && Prefs.Value.FindPlaces.Split(',').Length < 3)
                foreach (var p in Prefs.Value.FindPlaces.Split(',', StringSplitOptions.RemoveEmptyEntries)) q.Ins.Add(p);
            return q;
        }

        private void RunFind()
        {
            if (!_findOpen) return;
            _srchCts?.Cancel();
            var cts = _srchCts = new CancellationTokenSource(); var ct = cts.Token;
            int run = ++_findRun;
            var q = FindQuery();
            var res = new Results { Q = q };
            _res = res;
            if (q.Empty) { res.Note = "Type in the search box up top. Words all have to match; ADVANCED has OR, NOT and phrases."; res.InsideDone = res.TagsDone = res.DocsDone = true; RenderFind(); return; }
            EnsureCatalog();
            res.Projects = FindProjects(q);
            bool codeWanted = Prefs.Value.FindCode;
            var cat = _cat;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (cat == null) { res.Note = "READING EVERY PLACE FOR THE FIRST TIME...  (A FEW SECONDS; AFTER THAT IT'S INSTANT)"; }
            else
            {
                try { res.F.Names = Finder.Names(cat, q, 2000, ct); } catch (OperationCanceledException) { return; }
                res.F.NamesTook = sw.Elapsed;
            }
            // tags: from the Windows index's catalogue, matched here (fuzzy)
            if (Prefs.Value.FindIndex && _tagged != null)
            {
                foreach (var t in _tagged) { if (q.Ins.Count > 0 && !InPlace(q, t.Place)) continue; if (q.Exts.Count > 0 && !q.Exts.Contains(System.IO.Path.GetExtension(t.Name))) continue; if (t.Rate(q) > 0) res.Tags.Add(t); }
                res.Tags = res.Tags.OrderByDescending(t => t.Score).ThenByDescending(t => t.Modified).Take(400).ToList();
            }
            res.TagsDone = !Prefs.Value.FindIndex || _tagged != null;
            RenderFind();
            if (cat == null) return;
            // what's inside: our own reading, and the Windows index for documents we can't read
            Task.Run(() =>
            {
                var sw2 = System.Diagnostics.Stopwatch.StartNew();
                List<TextHit> inside;
                try { inside = Finder.Inside(cat, q, _texts, res.F, codeWanted, 1500, ct); } catch (OperationCanceledException) { return; }
                res.F.InsideTook = sw2.Elapsed;
                Dispatcher.BeginInvoke(new Action(() => { if (run != _findRun) return; res.F.Inside = inside; res.InsideDone = true; RenderFind(); }));
            }, ct);
            if (Prefs.Value.FindIndex && q.Tags.Count == 0)
            {
                var (roots, _) = FindRoots();
                var rs = roots.Where(r => q.Ins.Count == 0 || InPlace(q, r.Kind)).ToList();
                Task.Run(() =>
                {
                    List<(string, string, long, DateTime, Root)> docs;
                    try { docs = WinIndex.Words(rs, q, 300, ct); } catch (OperationCanceledException) { return; }
                    Dispatcher.BeginInvoke(new Action(() => { if (run != _findRun) return; res.Docs = docs.Where(d => q.Exts.Count == 0 || q.Exts.Contains(System.IO.Path.GetExtension(d.Item1))).GroupBy(d => d.Item1, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList(); res.DocsDone = true; RenderFind(); }));
                }, ct);
            }
            else res.DocsDone = true;
        }

        private static bool InPlace(Query q, PlaceKind k) => Finder.InPlace(q, new Entry { Place = k });

        private List<ProjHit> FindProjects(Query q)
        {
            var list = new List<ProjHit>();
            if (q.Tags.Count > 0 && q.All.Count + q.Any.Count + q.Phrases.Count == 0) return list;
            var seen = new HashSet<LabV2.Item>();
            foreach (var p in _board.Items)
            {
                var it = LabItemOf(p); if (it != null) seen.Add(it);
                var hay = new[] { p.Name, p.Description ?? "", it?.Type ?? "software", p.Git?.Branch ?? "", it != null ? GroupName(it.Group) ?? "" : "" };
                var s = q.Rate((t, fz) => Math.Max(Fuzzy.Score(t, hay[0], fz, letters: true) * 1.4, hay.Skip(1).Max(h => Fuzzy.Score(t, h, fz))));
                if (s > 0) list.Add(new ProjHit { Key = p.Folder, Name = p.Name, Desc = p.Description ?? "", Kind = (it?.Type ?? "software").ToUpperInvariant(), Folder = p.Folder, Branch = p.Git?.Branch, Color = Prefs.Hex(Prefs.ColorsFor(p.Folder)?.Primary) ?? p.Accent, Score = s, P = p, Lab = it });
            }
            foreach (var it in LabItems.Where(i => !seen.Contains(i)))
            {
                var hay = new[] { it.Name, it.Description ?? "", it.Type ?? "", GroupName(it.Group) ?? "" };
                var s = q.Rate((t, fz) => Math.Max(Fuzzy.Score(t, hay[0], fz, letters: true) * 1.4, hay.Skip(1).Max(h => Fuzzy.Score(t, h, fz))));
                if (s > 0) list.Add(new ProjHit { Key = it.Folder, Name = it.Name, Desc = it.Description ?? "", Kind = (it.Type ?? "").ToUpperInvariant(), Folder = it.Folder, Score = s, Lab = it });
            }
            return list.OrderByDescending(h => h.Score).ToList();
        }

        // ------------------------------------------------------------------ render

        private void RenderFind()
        {
            var r = _res; if (r == null || _findBody == null) return;
            var q = r.Q; var terms = q.Positive.ToArray();
            var f = r.F;
            int names = f.Names.Count, inside = f.Inside.Count + r.Docs.Count, tags = r.Tags.Count, projs = r.Projects.Count;
            // status line
            var bits = new List<string>();
            if (!q.Empty) bits.Add(q.Text.ToUpperInvariant());
            if (_cat != null) bits.Add(_cat.Entries.Count.ToString("N0") + " IN THE CATALOGUE");
            if (f.Scanned > 0) bits.Add(f.Scanned.ToString("N0") + " FILES READ" + (f.InsideTook.TotalMilliseconds > 0 ? " IN " + (int)f.InsideTook.TotalMilliseconds + " MS" : ""));
            if (f.SkippedCloud > 0) bits.Add(f.SkippedCloud + " ONLINE-ONLY SKIPPED");
            if (!r.InsideDone || !r.DocsDone || !r.TagsDone) bits.Add("READING...");
            if (_findStatus != null) _findStatus.Text = string.Join("  ·  ", bits);
            // the sections bar (also the counts)
            if (_findTop.Children.OfType<Border>().LastOrDefault() is Border secHost && secHost.Name == "sections")
            {
                var wp = new WrapPanel { Margin = new Thickness(0, 2, 0, 4) };
                foreach (var (id, label, n) in new[] { ("all", "ALL", projs + names + inside + tags), ("projects", "PROJECTS", projs), ("names", "FILES & FOLDERS", names), ("inside", "INSIDE FILES", inside), ("tags", "TAGGED", tags) })
                {
                    var iid = id;
                    var c = new MiniChip(label + "  " + (n > 999 ? "999+" : n.ToString()), id == "all" ? null : () => SecColor(iid), _findSection == id, 24, 10);
                    c.Click = () => { _findSection = iid; RenderFind(); };
                    wp.Children.Add(c);
                }
                secHost.Child = wp;
            }
            _findBody.Children.Clear();
            if (r.Note != null) _findBody.Children.Add(Para(r.Note, 13, "CzTextFaintBrush").Also(p => p.Margin = new Thickness(0, 10, 0, 10)));
            bool All(string s) => _findSection == "all" || _findSection == s;
            if (All("projects") && projs > 0) Section("PROJECTS", "projects", projs, ProjectTiles(r.Projects, terms));
            if (All("names") && names > 0) Section("FILES & FOLDERS", "names", names, NameGroups(f.Names, terms));
            if (All("inside") && (inside > 0 || !r.InsideDone)) Section("INSIDE FILES", "inside", inside, InsideGroups(r, terms), busy: !r.InsideDone || !r.DocsDone);
            if (All("tags") && (tags > 0 || !r.TagsDone)) Section("TAGGED", "tags", tags, TagTiles(r.Tags, terms), busy: !r.TagsDone);
            if (r.InsideDone && r.DocsDone && r.TagsDone && _cat != null && projs + names + inside + tags == 0 && !q.Empty)
            {
                var none = new StackPanel { Margin = new Thickness(0, 30, 0, 0) };
                none.Children.Add(Cz.Head("NOTHING MATCHES", 18, "CzTextDimBrush"));
                none.Children.Add(Para(q.Fuzzy ? "Not even close. Try fewer words, OR between them, or check the places in ADVANCED." : "Try FUZZY in ADVANCED: it lets near spellings match.", 13, "CzTextFaintBrush"));
                _findBody.Children.Add(none);
            }
        }

        private static Color SecColor(string id) => id switch { "projects" => Cz.T.Accent, "names" => Cz.T.Select, "inside" => Cz.T.Warn, _ => Cz.T.Ok };

        private void Section(string title, string id, int n, FrameworkElement body, bool busy = false)
        {
            var head = new DockPanel { Margin = new Thickness(0, 16, 0, 8), LastChildFill = true };
            var tone = id switch { "projects" => Tone.Accent, "names" => Tone.Select, "inside" => Tone.Warn, _ => Tone.Ok };
            var tag = Deck.Tag(id switch { "projects" => "PRJ·01", "names" => "NAM·02", "inside" => "TXT·03", _ => "TAG·04" }, tone); DockPanel.SetDock(tag, Dock.Left); head.Children.Add(tag);
            var t = Cz.Head(title, 13, Cz.ToneBrush(tone)); t.Margin = new Thickness(10, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(t, Dock.Left); head.Children.Add(t);
            var cnt = Cz.Mono("  //  " + n.ToString("N0") + (busy ? "  ·  READING..." : ""), 9.5, "CzTextFaintBrush"); cnt.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(cnt, Dock.Left); head.Children.Add(cnt);
            var line = new Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            var c = Cz.ToneColor(tone); var b = new LinearGradientBrush(c.A(0.5), c.A(0), 0); b.Freeze(); line.Fill = b;
            head.Children.Add(line);
            _findBody.Children.Add(head);
            _findBody.Children.Add(body);
        }

        /// <summary>Text with every term lit (accent, bold).</summary>
        private static TextBlock Lit(string text, string[] terms, double size, string brush, string font = "CzFontUi")
        {
            var tb = new TextBlock { FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis };
            tb.SetResourceReference(TextBlock.ForegroundProperty, brush);
            tb.SetResourceReference(TextBlock.FontFamilyProperty, font);
            text ??= "";
            var marks = new bool[text.Length];
            foreach (var t in terms)
            {
                if (t.Length == 0) continue;
                int i = 0;
                while ((i = text.IndexOf(t, i, StringComparison.OrdinalIgnoreCase)) >= 0) { for (int k = i; k < i + t.Length && k < marks.Length; k++) marks[k] = true; i += t.Length; }
            }
            int a = 0;
            while (a < text.Length)
            {
                int b2 = a; bool on = marks[a];
                while (b2 < text.Length && marks[b2] == on) b2++;
                var run = new Run(text.Substring(a, b2 - a));
                if (on) { run.SetResourceReference(TextElement.ForegroundProperty, "CzAccentBrush"); run.FontWeight = FontWeights.Bold; run.Background = Cz.T.Accent.A(0.14).Brush(); }
                tb.Inlines.Add(run);
                a = b2;
            }
            return tb;
        }

        private FrameworkElement ProjectTiles(List<ProjHit> hits, string[] terms)
        {
            var wp = new WrapPanel();
            string key = "p";
            int show = _findMore.Contains(key) ? hits.Count : Math.Min(hits.Count, 8);
            foreach (var h in hits.Take(show))
            {
                var g = new Grid { Width = 300, Height = 96, Margin = new Thickness(0, 0, 10, 10), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                var glass = new Glass { Cut = 9, Tint = h.Color, Brackets = false }; g.Children.Add(glass);
                var sp = new StackPanel { Margin = new Thickness(14, 10, 12, 8) };
                var top = new StackPanel { Orientation = Orientation.Horizontal };
                top.Children.Add(Lit(h.Name.ToUpperInvariant(), terms, 15, "CzTextBrush", "CzFontHead"));
                sp.Children.Add(top);
                sp.Children.Add(Cz.Mono(h.Kind + (h.P != null ? "  ·  CARD" : "  ·  LAB") + (h.Branch != null ? "  ·  " + h.Branch.ToUpperInvariant() : ""), 8.5, "CzAccentBrush").Also(t => t.Margin = new Thickness(0, 2, 0, 4)));
                var d = Lit(h.Desc, terms, 11.5, "CzTextDimBrush"); d.TextWrapping = TextWrapping.Wrap; d.MaxHeight = 32; d.TextTrimming = TextTrimming.WordEllipsis;
                sp.Children.Add(d);
                g.Children.Add(sp);
                g.MouseEnter += (s, e) => { glass.Lit = 1; };
                g.MouseLeave += (s, e) => { glass.Lit = 0; };
                var hh = h;
                g.MouseLeftButtonUp += (s, e) => { e.Handled = true; GoToProject(hh); };
                g.MouseRightButtonUp += (s, e) => { e.Handled = true; HitMenu(g, hh.Folder, true); };
                g.ToolTip = h.Folder;
                wp.Children.Add(g);
            }
            if (hits.Count > show) wp.Children.Add(More(key, hits.Count - show));
            return wp;
        }

        private void GoToProject(ProjHit h)
        {
            CloseFind();
            if (h.P != null)
            {
                _search.Text = "";
                Prefs.Save(x => { x.Tab = "lab"; x.LabSub = "all"; }); BuildTabBar(); RebuildButtons(); Filter();
                _selection.Click(h.P.Folder, false);
                if (_cardOf.TryGetValue(h.P, out var card)) Dispatcher.BeginInvoke(new Action(() => card.BringIntoView()), DispatcherPriority.Background);
                Say("SELECTED  " + h.Name.ToUpperInvariant());
            }
            else if (h.Lab != null) OpenLabFolder(h.Lab);
        }

        private FrameworkElement More(string key, int n)
        {
            var c = new MiniChip("+ " + n.ToString("N0") + " MORE", null, false, 22, 9.5) { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 6) };
            c.Click = () => { _findMore.Add(key); RenderFind(); };
            return c;
        }

        private static string Where(Entry e) => (e.ProjectName ?? e.RootName ?? "").ToUpperInvariant();
        private static string PlaceTag(PlaceKind k) => k switch { PlaceKind.Codex => "CODEX", PlaceKind.Warehouse => "WAREHOUSE", PlaceKind.Lab => "LAB", PlaceKind.Code => "CODE", _ => "REPO" };
        private static Tone PlaceTone(PlaceKind k) => k switch { PlaceKind.Codex => Tone.Select, PlaceKind.Warehouse => Tone.Ok, PlaceKind.Lab => Tone.Accent, _ => Tone.Warn };

        private FrameworkElement GroupHead(string name, PlaceKind kind, string right, Action toggle = null, bool open = true)
        {
            var row = new DockPanel { Margin = new Thickness(0, 8, 0, 3), LastChildFill = true, Background = Brushes.Transparent };
            var tag = Deck.Tag(PlaceTag(kind), PlaceTone(kind)); DockPanel.SetDock(tag, Dock.Left); row.Children.Add(tag);
            var t = Cz.Mono(name, 10.5, "CzTextBrush"); t.Margin = new Thickness(8, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(t, Dock.Left); row.Children.Add(t);
            var rr = Cz.Mono(right, 9, "CzTextFaintBrush"); rr.Margin = new Thickness(10, 0, 0, 0); rr.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(rr);
            return row;
        }

        private static string Glyph(Entry e) => e.Kind switch { FileKind.Folder => "", FileKind.Code => "", FileKind.Image => "", FileKind.Office => "", FileKind.Doc => "", _ => "" };

        private FrameworkElement Row(string glyph, string name, string sub, string right, string[] terms, string path, bool dir, double indent = 0, bool cloud = false)
        {
            var g = new Grid { Background = Brushes.Transparent, Margin = new Thickness(indent, 0, 0, 0), Cursor = Cursors.Hand, MinHeight = 26, Focusable = true, FocusVisualStyle = null };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 120 });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var hover = new Rectangle { Opacity = 0 }; hover.Fill = Cz.T.Select.A(0.10).Brush(); Grid.SetColumnSpan(hover, 4); g.Children.Add(hover);
            var ic = Cz.Icon(glyph, 12, dir ? "CzAccentBrush" : "CzTextDimBrush"); ic.VerticalAlignment = VerticalAlignment.Center; ic.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(ic);
            var n = Lit(name, terms, 13, "CzTextBrush"); n.VerticalAlignment = VerticalAlignment.Center; n.Margin = new Thickness(4, 0, 12, 0); Grid.SetColumn(n, 1); g.Children.Add(n);
            var s = Lit(sub, terms, 10, "CzTextFaintBrush", "CzFontMono"); s.VerticalAlignment = VerticalAlignment.Center; s.Margin = new Thickness(0, 0, 12, 0); Grid.SetColumn(s, 2); g.Children.Add(s);
            var r = Cz.Mono((cloud ? "☁ " : "") + right, 9.5, "CzTextFaintBrush"); r.VerticalAlignment = VerticalAlignment.Center; r.Margin = new Thickness(0, 0, 6, 0); Grid.SetColumn(r, 3); g.Children.Add(r);
            g.MouseEnter += (a, b) => hover.Opacity = 1; g.MouseLeave += (a, b) => hover.Opacity = g.IsKeyboardFocused ? 1 : 0;
            g.GotKeyboardFocus += (a, b) => hover.Opacity = 1; g.LostKeyboardFocus += (a, b) => hover.Opacity = 0;
            g.MouseLeftButtonUp += (a, b) => { b.Handled = true; OpenHit(path, dir); };
            g.MouseRightButtonUp += (a, b) => { b.Handled = true; HitMenu(g, path, dir); };
            g.KeyDown += (a, b) => { if (b.Key == Key.Enter) { b.Handled = true; OpenHit(path, dir); } else if (b.Key is Key.Down or Key.Up) { b.Handled = true; g.MoveFocus(new TraversalRequest(b.Key == Key.Down ? FocusNavigationDirection.Next : FocusNavigationDirection.Previous)); } };
            g.ToolTip = path;
            return g;
        }

        private void FocusFirstHit()
        {
            var first = FindRows(_findBody).FirstOrDefault();
            first?.Focus();
        }
        private static IEnumerable<Grid> FindRows(DependencyObject d)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
            {
                var c = VisualTreeHelper.GetChild(d, i);
                if (c is Grid g && g.Focusable) yield return g;
                foreach (var x in FindRows(c)) yield return x;
            }
        }

        private void OpenHit(string path, bool dir)
        {
            if (dir) { Launch.Shell("explorer.exe", "\"" + path + "\""); return; }
            if (OpensInside(path)) { OpenDoc(path); return; }
            Launch.Shell(path, null);
        }

        private void HitMenu(UIElement anchor, string path, bool dir)
        {
            var items = new List<CzMenu.Item>
            {
                new CzMenu.Item { Text = dir ? "Open folder" : OpensInside(path) ? "Open in Atlas" : "Open", Glyph = dir ? "" : "", Click = () => OpenHit(path, dir) },
            };
            if (!dir)
            {
                if (OpensInside(path)) items.Add(new CzMenu.Item { Text = "Open in its Windows app", Glyph = "", Click = () => Launch.Shell(path, null) });
                items.Add(new CzMenu.Item { Text = "Show in its folder", Glyph = "", Click = () => Launch.Shell("explorer.exe", "/select,\"" + path + "\"") });
            }
            items.Add(new CzMenu.Item { Text = "Copy path", Glyph = "", Click = () => { try { Clipboard.SetText(path); Say("COPIED  " + path.ToUpperInvariant()); } catch { } } });
            new CzMenu().Show(anchor, System.IO.Path.GetFileName(path.TrimEnd('\\')).ToUpperInvariant(), items);
        }

        private static string Rel(Entry e, string full)
        {
            var dir = System.IO.Path.GetDirectoryName(full) ?? "";
            int i = dir.IndexOf(e.ProjectName ?? "\u0001", StringComparison.OrdinalIgnoreCase);
            if (i >= 0) return dir.Substring(i);
            var parts = dir.Split('\\');
            return parts.Length > 3 ? "…\\" + string.Join("\\", parts.Skip(parts.Length - 3)) : dir;
        }

        private static string When(DateTime d) => d == DateTime.MinValue ? "" : Cz.Ago(d.ToUniversalTime()).ToUpperInvariant();

        private FrameworkElement NameGroups(List<NameHit> hits, string[] terms)
        {
            var sp = new StackPanel();
            int groupsShown = 0;
            foreach (var grp in hits.GroupBy(h => (h.E.Place, Where(h.E))).OrderByDescending(g => g.Max(h => h.Score)).ThenByDescending(g => g.Count()))
            {
                if (groupsShown++ >= 14 && !_findMore.Contains("n*")) { sp.Children.Add(More("n*", hits.Count - sp.Children.Count)); break; }
                var list = grp.ToList();
                int folders = list.Count(h => h.E.IsDir);
                sp.Children.Add(GroupHead(grp.Key.Item2, grp.Key.Place, list.Count + " MATCH" + (list.Count == 1 ? "" : "ES") + (folders > 0 ? "  ·  " + folders + " FOLDER" + (folders == 1 ? "" : "S") : "")));
                string key = "n:" + grp.Key.Item2;
                int show = _findMore.Contains(key) ? list.Count : Math.Min(6, list.Count);
                foreach (var h in list.Take(show))
                    sp.Children.Add(Row(Glyph(h.E), h.E.Name, Rel(h.E, h.E.Path), h.E.IsDir ? "FOLDER" : AtlasIndex.Size(h.E.Size) + "  ·  " + When(h.E.Modified), terms, h.E.Path, h.E.IsDir, cloud: h.E.CloudOnly));
                if (list.Count > show) sp.Children.Add(More(key, list.Count - show).Also(m => ((FrameworkElement)m).Margin = new Thickness(26, 2, 0, 4)));
            }
            return sp;
        }

        private FrameworkElement InsideGroups(Results r, string[] terms)
        {
            var sp = new StackPanel();
            var hits = r.F.Inside;
            var groups = hits.GroupBy(h => (h.E.Place, Where(h.E))).OrderByDescending(g => g.Count(h => h.E.Kind == FileKind.Doc)).ThenByDescending(g => g.Count()).ToList();
            int gi = 0;
            foreach (var grp in groups)
            {
                if (gi++ >= 14 && !_findMore.Contains("i*")) { sp.Children.Add(More("i*", groups.Count - 14)); break; }
                var docs = grp.Where(h => h.E.Kind != FileKind.Code).ToList();
                var code = grp.Where(h => h.E.Kind == FileKind.Code).ToList();
                sp.Children.Add(GroupHead(grp.Key.Item2, grp.Key.Place, docs.Count + " DOC" + (docs.Count == 1 ? "" : "S") + (code.Count > 0 ? "  ·  " + code.Count + " CODE FILE" + (code.Count == 1 ? "" : "S") : "")));
                string key = "i:" + grp.Key.Item2;
                int show = _findMore.Contains(key) ? docs.Count : Math.Min(5, docs.Count);
                foreach (var h in docs.Take(show)) sp.Children.Add(TextHitRow(h, terms, 0));
                if (docs.Count > show) sp.Children.Add(More(key, docs.Count - show).Also(m => ((FrameworkElement)m).Margin = new Thickness(26, 2, 0, 4)));
                if (code.Count > 0)
                {
                    // code is folded away: hardly anyone looks for words in code (Aaron) — one click shows it
                    string ck = "c:" + grp.Key.Item2;
                    bool open = _findMore.Contains(ck) || r.Q.Exts.Count > 0 || r.Q.Ins.Contains("code");
                    var fold = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(26, 4, 0, 4), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                    fold.Children.Add(Cz.Icon(open ? "" : "", 9, "CzWarnBrush").Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 8, 0); }));
                    fold.Children.Add(Cz.Mono("CODE  ·  " + code.Sum(c => c.Count) + " LINES IN " + code.Count + " FILE" + (code.Count == 1 ? "" : "S") + (open ? "" : "  ·  CLICK TO SHOW"), 9.5, "CzWarnBrush"));
                    fold.MouseLeftButtonUp += (s, e) => { e.Handled = true; if (!_findMore.Remove(ck)) _findMore.Add(ck); RenderFind(); };
                    sp.Children.Add(fold);
                    if (open)
                    {
                        string mk = "cm:" + grp.Key.Item2;
                        int cs = _findMore.Contains(mk) ? code.Count : Math.Min(8, code.Count);
                        foreach (var h in code.Take(cs)) sp.Children.Add(TextHitRow(h, terms, 22));
                        if (code.Count > cs) sp.Children.Add(More(mk, code.Count - cs).Also(m => ((FrameworkElement)m).Margin = new Thickness(48, 2, 0, 4)));
                    }
                }
            }
            if (r.Docs.Count > 0)
            {
                sp.Children.Add(GroupHead("PDF · OFFICE  //  FROM THE WINDOWS INDEX", PlaceKind.Codex, r.Docs.Count + " DOCUMENT" + (r.Docs.Count == 1 ? "" : "S")));
                int show = _findMore.Contains("w") ? r.Docs.Count : Math.Min(8, r.Docs.Count);
                foreach (var d in r.Docs.Take(show))
                {
                    var e = new Entry { Path = d.path, Name = d.name, ProjectName = d.root.ProjectName, RootName = d.root.Name, Kind = FileKind.Office };
                    sp.Children.Add(Row("", d.name, d.root.Name + "  ·  " + Rel(e, d.path), AtlasIndex.Size(d.size) + "  ·  " + When(d.modified), terms, d.path, false));
                }
                if (r.Docs.Count > show) sp.Children.Add(More("w", r.Docs.Count - show));
            }
            else if (Prefs.Value.FindIndex && WinIndex.LastError != null && r.DocsDone)
                sp.Children.Add(Cz.Mono("WINDOWS INDEX: " + WinIndex.LastError.ToUpperInvariant(), 9, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(0, 8, 0, 0)));
            if (!r.InsideDone) sp.Children.Add(Cz.Mono("READING FILES...", 10, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(0, 6, 0, 0)));
            return sp;
        }

        private FrameworkElement TextHitRow(TextHit h, string[] terms, double indent)
        {
            var sp = new StackPanel { Margin = new Thickness(indent, 0, 0, 4) };
            sp.Children.Add(Row(Glyph(h.E), h.E.Name, Rel(h.E, h.E.Path), h.Count + " LINE" + (h.Count == 1 ? "" : "S") + "  ·  " + When(h.E.Modified), terms, h.E.Path, false));
            foreach (var l in h.Lines)
            {
                var g = new Grid { Margin = new Thickness(30, 0, 0, 1) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) }); g.ColumnDefinitions.Add(new ColumnDefinition());
                g.Children.Add(Cz.Mono(l.No.ToString(), 9.5, "CzTextFaintBrush").Also(t => { t.HorizontalAlignment = HorizontalAlignment.Right; t.Margin = new Thickness(0, 1, 10, 0); }));
                var tx = Lit(l.Text, terms, 11.5, "CzTextDimBrush", h.E.Kind == FileKind.Code ? "CzFontMono" : "CzFontUi"); Grid.SetColumn(tx, 1); g.Children.Add(tx);
                var rail = new Rectangle { Width = 1, HorizontalAlignment = HorizontalAlignment.Right, Fill = Cz.T.Line.Brush() };
                g.Children.Add(rail);
                sp.Children.Add(g);
            }
            return sp;
        }

        private FrameworkElement TagTiles(List<Tagged> hits, string[] terms)
        {
            var wp = new WrapPanel();
            int show = _findMore.Contains("t") ? Math.Min(hits.Count, 400) : Math.Min(hits.Count, 24);
            foreach (var t in hits.Take(show))
            {
                var g = new Grid { Width = 178, Margin = new Thickness(0, 0, 10, 12), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                var sp = new StackPanel();
                var frame = new Grid { Height = 118, ClipToBounds = true };
                frame.Children.Add(new Rectangle { Fill = Cz.T.Bg1.A(0.85).Brush(), Stroke = Cz.T.Line.Brush(), StrokeThickness = 1 });
                var img = new Image { Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                frame.Children.Add(img);
                bool cloud = false;
                try { cloud = File.Exists(t.Path) && Catalog.IsCloudOnly(File.GetAttributes(t.Path)); } catch { }
                if (cloud) frame.Children.Add(Cz.Mono("☁", 11, "CzTextFaintBrush").Also(x => { x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top; x.Margin = new Thickness(0, 4, 6, 0); }));
                var path = t.Path;
                ShellThumb.Get(path, 192, cloud, bmp => Dispatcher.BeginInvoke(new Action(() => { if (bmp != null) { img.Source = bmp; if (!Cz.Still) img.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(250))); } })));
                sp.Children.Add(frame);
                var name = Lit(t.Name, terms, 11.5, "CzTextBrush"); name.Margin = new Thickness(2, 5, 2, 3); sp.Children.Add(name);
                var tags = new WrapPanel { Margin = new Thickness(0, 0, 0, 0) };
                foreach (var tag in t.Tags.OrderByDescending(x => t.MatchedTags.Contains(x)).Take(7))
                {
                    bool hit = t.MatchedTags.Contains(tag);
                    var b = new Border { Padding = new Thickness(5, 1, 5, 1), Margin = new Thickness(0, 0, 4, 4), BorderThickness = new Thickness(1), BorderBrush = (hit ? Cz.T.Accent : Cz.T.Line).Brush(), Background = (hit ? Cz.T.Accent.A(0.16) : Cz.T.Bg1.A(0.6)).Brush() };
                    b.Child = Cz.Mono(tag.ToLowerInvariant(), 8.5, hit ? "CzAccentBrush" : "CzTextFaintBrush");
                    tags.Children.Add(b);
                }
                if (!string.IsNullOrEmpty(t.Title) && t.Tags.Length == 0) tags.Children.Add(Lit(t.Title, terms, 10, "CzTextDimBrush"));
                sp.Children.Add(tags);
                g.Children.Add(sp);
                g.ToolTip = t.Path + (t.Tags.Length > 0 ? "\nTAGS: " + string.Join(", ", t.Tags) : "");
                g.MouseLeftButtonUp += (s, e) => { e.Handled = true; Launch.Shell(path, null); };
                g.MouseRightButtonUp += (s, e) => { e.Handled = true; HitMenu(g, path, false); };
                g.MouseEnter += (s, e) => frame.Children.OfType<Rectangle>().First().Stroke = Cz.T.Select.Brush();
                g.MouseLeave += (s, e) => frame.Children.OfType<Rectangle>().First().Stroke = Cz.T.Line.Brush();
                wp.Children.Add(g);
            }
            if (hits.Count > show) wp.Children.Add(More("t", hits.Count - show));
            if (hits.Count == 0)
            {
                var why = !Prefs.Value.FindIndex ? "WINDOWS INDEX IS OFF (ADVANCED)" : _tagged == null ? "ASKING WINDOWS FOR TAGS..." : WinIndex.LastError != null ? "WINDOWS INDEX: " + WinIndex.LastError.ToUpperInvariant() : _tagged.Count + " TAGGED FILES KNOWN, NONE MATCH";
                wp.Children.Add(Cz.Mono(why, 9.5, "CzTextFaintBrush"));
            }
            return wp;
        }

        // ------------------------------------------------------------------ snapshots

        internal void FindForSnapshot(string text, bool advanced)
        {
            Prefs.Value.FindAdvanced = advanced;
            _search.Text = text;
            if (_findOpen) { BuildFindTop(); RunFind(); } else OpenFind();
        }
    }
}
