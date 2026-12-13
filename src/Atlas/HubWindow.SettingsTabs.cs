using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Atlas.Cabinet;
using Atlas.Find;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// The Settings window (2.28, Aaron 2026-12-13: "a proper settings window with sections"): a tab rail on the left,
    /// one section of settings at a time on the right. Inside the main window, so the UI size slider scales it too.
    /// GRAPHICS has the size sliders; LOCATIONS shows each place as a card; SEARCH, what search knows; BACKUP &amp; CACHE
    /// measures what Atlas keeps, clears caches, retires old backups past a date and keeps copies of the settings.
    /// </summary>
    public sealed partial class HubWindow
    {
        private string _setTab = "general";
        private StackPanel _setRail; private TextBlock _setTitle, _setSub; private Border _setTag;

        private static readonly (string id, string label, string glyph, string code, string sub)[] SetTabs =
        {
            ("general", "GENERAL", "", "GEN·01", "Starting, closing, the tray, GitHub sign-in, notes."),
            ("graphics", "GRAPHICS", "", "GFX·02", "How big everything is, how much moves and glows, the theme."),
            ("places", "LOCATIONS", "", "LOC·03", "Where the Lab, the Codex, the Warehouse and your code live."),
            ("lab", "LAB & GITHUB", "", "LAB·04", "OneDrive, GitHub, and the Atlas agent that works while the app is closed."),
            ("search", "SEARCH", "", "SRC·05", "What SEARCH EVERYTHING reads, and how."),
            ("storage", "BACKUP & CACHE", "", "STO·06", "What Atlas keeps on disk: caches, backups, copies of these settings."),
            ("connect", "CONNECTIONS", "", "CON·07", "Google Tasks and the local AI."),
            ("plugins", "PLUGINS", "", "PLG·08", "What extends Atlas."),
            ("about", "ABOUT", "", "ABT·09", "Version, logs, the settings file."),
        };

        private void BuildSettingsShell()
        {
            var veil = new Rectangle { Fill = Brushes.Black, Opacity = 0.55 };
            veil.MouseLeftButtonDown += (s, e) => Drawer(false);
            _drawerHost.Children.Add(veil);
            var panel = new Grid { Margin = new Thickness(34, 26, 34, 26), MaxWidth = 1360, MaxHeight = 980, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = _setScale };
            var glass = new Glass { Cut = 18, Solid = true }; Grid.SetColumnSpan(glass, 2); panel.Children.Add(glass);
            panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(236) });
            panel.ColumnDefinitions.Add(new ColumnDefinition());
            // the rail
            var rail = new DockPanel { Margin = new Thickness(18, 22, 8, 18), LastChildFill = true };
            var brand = new StackPanel { Margin = new Thickness(6, 0, 0, 16) };
            brand.Children.Add(Cz.Mono("SYS·CFG  //  ATLAS", 9, "CzAccentBrush"));
            brand.Children.Add(Cz.Head("SETTINGS", 22, "CzTextBrush").Also(t => t.Margin = new Thickness(0, 4, 0, 0)));
            brand.Children.Add(new MicroRuler("0.1.1.2.3.5.8.13.21.34.55.89", Tone.Accent, 90) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) });
            DockPanel.SetDock(brand, Dock.Top); rail.Children.Add(brand);
            var ver = Cz.Mono("V" + (PluginHost.I?.AppVersion ?? "?") + "  //  " + Environment.MachineName.ToUpperInvariant(), 8.5, "CzTextFaintBrush"); ver.Margin = new Thickness(6, 10, 0, 0);
            DockPanel.SetDock(ver, Dock.Bottom); rail.Children.Add(ver);
            _setRail = new StackPanel();
            rail.Children.Add(new ScrollViewer { Content = _setRail, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
            panel.Children.Add(rail);
            var sep = new Rectangle { Width = 1, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 24, 0, 24) };
            var sb = new LinearGradientBrush(Cz.T.Accent.A(0), Cz.T.Accent.A(0), 90); sb.GradientStops.Clear(); sb.GradientStops.Add(new GradientStop(Cz.T.Accent.A(0), 0)); sb.GradientStops.Add(new GradientStop(Cz.T.Accent.A(0.5), 0.5)); sb.GradientStops.Add(new GradientStop(Cz.T.Accent.A(0), 1)); sep.Fill = sb;
            panel.Children.Add(sep);
            // the page
            var page = new DockPanel { Margin = new Thickness(30, 22, 18, 14), LastChildFill = true }; Grid.SetColumn(page, 1);
            var head = new DockPanel { Margin = new Thickness(0, 0, 12, 4), LastChildFill = true };
            var x = new CzIconButton("", () => Drawer(false), "CLOSE  //  ESC"); DockPanel.SetDock(x, Dock.Right); head.Children.Add(x);
            var hs = new StackPanel();
            var line1 = new StackPanel { Orientation = Orientation.Horizontal };
            _setTag = new Border { VerticalAlignment = VerticalAlignment.Center };
            line1.Children.Add(_setTag);
            _setTitle = Cz.Head("", 24, "CzTextBrush"); _setTitle.Margin = new Thickness(12, 0, 0, 0); _setTitle.VerticalAlignment = VerticalAlignment.Center;
            line1.Children.Add(_setTitle);
            hs.Children.Add(line1);
            _setSub = Cz.Text("", 12.5, "CzTextFaintBrush"); _setSub.Margin = new Thickness(0, 6, 0, 0);
            hs.Children.Add(_setSub);
            head.Children.Add(hs);
            DockPanel.SetDock(head, Dock.Top); page.Children.Add(head);
            _drawerBody.Margin = new Thickness(0, 0, 22, 30); _drawerBody.MaxWidth = 960; _drawerBody.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(new ScrollViewer { Content = _drawerBody, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
            panel.Children.Add(page);
            Cz.Glow(panel, Cz.T.Accent, 30, 0.3);
            _drawerHost.Children.Add(panel);
        }
        private readonly ScaleTransform _setScale = new ScaleTransform(1, 1);

        internal void OpenSettings(string tab) { _setTab = tab; Drawer(true); }

        /// <summary>The rail and the page's header for the current tab.</summary>
        private void BuildSetRail()
        {
            _setRail.Children.Clear();
            foreach (var t in SetTabs)
            {
                bool on = t.id == _setTab; var id = t.id;
                var g = new Grid { Height = 40, Margin = new Thickness(0, 0, 0, 4), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                var bg = new Rectangle { Fill = (on ? Cz.T.Accent.A(0.14) : Cz.T.Accent.A(0)).Brush(), RadiusX = 2, RadiusY = 2 };
                g.Children.Add(bg);
                if (on) { var bar = new Rectangle { Width = 3, HorizontalAlignment = HorizontalAlignment.Left, Fill = Cz.T.Accent.Brush() }; Cz.Glow(bar, Cz.T.Accent, 10, 0.9); g.Children.Add(bar); }
                var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
                sp.Children.Add(Cz.Icon(t.glyph, 14, on ? "CzAccentBrush" : "CzTextDimBrush").Also(i => { i.Width = 22; i.VerticalAlignment = VerticalAlignment.Center; }));
                sp.Children.Add(Cz.Head(t.label, 12.5, on ? "CzTextBrush" : "CzTextDimBrush").Also(h => { h.Margin = new Thickness(8, 0, 0, 0); h.VerticalAlignment = VerticalAlignment.Center; }));
                g.Children.Add(sp);
                g.Children.Add(Cz.Mono(t.code, 8, on ? "CzAccentBrush" : "CzTextFaintBrush").Also(c => { c.HorizontalAlignment = HorizontalAlignment.Right; c.VerticalAlignment = VerticalAlignment.Center; c.Margin = new Thickness(0, 0, 8, 0); }));
                g.MouseEnter += (s, e) => { if (!on) bg.Fill = Cz.T.Accent.A(0.07).Brush(); };
                g.MouseLeave += (s, e) => { if (!on) bg.Fill = Brushes.Transparent; };
                g.MouseLeftButtonUp += (s, e) => { e.Handled = true; _setTab = id; BuildSettings(); };
                _setRail.Children.Add(g);
            }
            var cur = SetTabs.First(t => t.id == _setTab);
            _setTag.Child = Deck.Tag(cur.code, Tone.Accent);
            Decode.Play(_setTitle, cur.label, 0, 0.35);
            _setSub.Text = cur.sub;
        }

        // ------------------------------------------------------------------ GRAPHICS: the sizes

        private void GraphicsTop(StackPanel b)
        {
            b.Children.Add(Section("Size", Math.Round(Prefs.Value.UiScale * 100) + "% UI  //  " + Math.Round(Prefs.Value.CardScale * 100) + "% CARDS"));
            b.Children.Add(Note("UI SIZE zooms everything in the window, text included (Ctrl + plus / minus, Ctrl+0 for 100%). CARD SIZE zooms only the cards (Ctrl + the mouse wheel over them). The two sliders in the header are the same settings."));
            void Bar(string label, double min, double max, Func<double> get, Action<double> set, double[] presets)
            {
                var row = new Grid { Margin = new Thickness(0, 6, 0, 4) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) }); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Children.Add(Cz.Mono(label, 10, "CzTextDimBrush").Also(t => t.VerticalAlignment = VerticalAlignment.Center));
                var sl = new CzSlider(min, max, get()) { Margin = new Thickness(0, 0, 14, 0) };
                sl.Changed = v => { set(v); };
                sl.Done = () => Prefs.Save(null);
                Grid.SetColumn(sl, 1); row.Children.Add(sl);
                var ps = new StackPanel { Orientation = Orientation.Horizontal }; Grid.SetColumn(ps, 2);
                foreach (var p in presets) { var pv = p; ps.Children.Add(new MiniChip(Math.Round(p * 100) + "%", null, Math.Abs(get() - p) < 0.01, 22, 9) { Margin = new Thickness(0, 0, 5, 0) }.Also(c => c.Click = () => { set(pv); Prefs.Save(null); BuildSettings(); })); }
                row.Children.Add(ps);
                b.Children.Add(row);
            }
            Bar("UI SIZE", 0.8, 1.35, () => Prefs.Value.UiScale, v => { Prefs.Value.UiScale = v; ApplyScale(); _tune?.InvalidateVisual(); }, new[] { 0.9, 1.0, 1.1, 1.25 });
            Bar("CARD SIZE", 0.7, 1.5, () => Prefs.Value.CardScale, v => { Prefs.Value.CardScale = v; ApplyScale(); _tune?.InvalidateVisual(); }, new[] { 0.8, 1.0, 1.2 });
            b.Children.Add(Note("On a computer with no graphics card (a file server, a remote session), pick STATIC below: nothing animates, nothing glows, and Atlas costs almost nothing while it sits open."));
        }

        // ------------------------------------------------------------------ LOCATIONS: each place as a card

        private void PlacesTop(StackPanel b)
        {
            b.Children.Add(Section("Where everything lives", "OPEN · CHANGE BELOW"));
            var places = new List<(string name, string code, string glyph, string path, string what, Tone tone)>
            {
                ("THE LAB", "CATALYZER", "", SafePath(() => LabNow.Local()), "Every project's own folder (notes, art, docs). In OneDrive.", Tone.Accent),
                ("SOURCE FOLDER", "SOFTWARE", "", SafePath(() => ProjectsRoot), "Where code lives: each software project's repo. Never in OneDrive.", Tone.Warn),
                ("IDEAS", "CODEX", "", SafePath(() => PlacePath(Locations.Place.Ideas)), "Quick ideas, one file each.", Tone.Select),
                ("NOTES", "CODEX", "", SafePath(() => PlacePath(Locations.Place.Notes)), "Notes and pages (Glyph opens them).", Tone.Select),
                ("LISTS", "CODEX", "", SafePath(() => PlacePath(Locations.Place.Lists)), "Lists and tables (Lattice opens the CSVs).", Tone.Select),
                ("CODEX FILES", "CODEX", "", SafePath(() => PlacePath(Locations.Place.Files)), "Everything else in the Codex.", Tone.Select),
                ("THE WAREHOUSE", "WAREHOUSE", "", SafePath(() => WarehousePath), "Media: photos, video, music. Tagged files show up in search.", Tone.Ok),
            };
            var wp = new WrapPanel();
            var od = Environment.GetEnvironmentVariable("OneDrive") ?? "";
            foreach (var p in places)
            {
                bool exists = !string.IsNullOrEmpty(p.path) && Directory.Exists(p.path);
                bool inOd = od.Length > 0 && p.path != null && p.path.StartsWith(od, StringComparison.OrdinalIgnoreCase);
                var c = Cz.ToneColor(p.tone);
                var g = new Grid { Width = 452, Height = 124, Margin = new Thickness(0, 0, 12, 12) };
                var glass = new Glass { Cut = 10, Tint = c, Brackets = true }; g.Children.Add(glass);
                var dock = new DockPanel { Margin = new Thickness(16, 14, 14, 10), LastChildFill = true };
                // the place's mark: a glyph in a ring
                var mark = new Grid { Width = 56, Height = 56, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 14, 0) };
                mark.Children.Add(new Ellipse { Stroke = c.A(0.7).Brush(), StrokeThickness = 1.5 });
                mark.Children.Add(new Ellipse { Stroke = c.A(0.3).Brush(), StrokeThickness = 1, Margin = new Thickness(6), StrokeDashArray = new DoubleCollection { 2, 3 } });
                mark.Children.Add(Cz.Icon(p.glyph, 20, Cz.ToneBrush(p.tone)).Also(i => { i.HorizontalAlignment = HorizontalAlignment.Center; i.VerticalAlignment = VerticalAlignment.Center; }));
                if (Visuals.Glow) Cz.Glow(mark, c, 12, 0.6);
                DockPanel.SetDock(mark, Dock.Left); dock.Children.Add(mark);
                var sp = new StackPanel();
                var top = new StackPanel { Orientation = Orientation.Horizontal };
                top.Children.Add(Cz.Head(p.name, 15, "CzTextBrush"));
                top.Children.Add(Deck.Tag(p.code, p.tone).Also(t => ((FrameworkElement)t).Margin = new Thickness(10, 0, 0, 0)));
                sp.Children.Add(top);
                sp.Children.Add(Cz.Mono(string.IsNullOrEmpty(p.path) ? "NOT SET" : p.path, 9.5, exists ? "CzTextDimBrush" : "CzDangerBrush").Also(t => { t.TextTrimming = TextTrimming.CharacterEllipsis; t.Margin = new Thickness(0, 5, 0, 3); t.ToolTip = p.path; }));
                sp.Children.Add(Cz.Text(p.what, 11, "CzTextFaintBrush").Also(t => t.TextTrimming = TextTrimming.WordEllipsis));
                var chips = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
                chips.Children.Add(new MiniChip(exists ? "FOUND" : "MISSING", () => exists ? Cz.T.Ok : Cz.T.Danger, true, 18, 8.5));
                chips.Children.Add(new MiniChip(inOd ? "ONEDRIVE" : "THIS PC", null, false, 18, 8.5));
                var size = PlaceSize(p.path);
                if (size != null) chips.Children.Add(new MiniChip(size, null, false, 18, 8.5));
                var path = p.path;
                if (exists) chips.Children.Add(new MiniChip("OPEN ↗", () => Cz.T.Select, false, 18, 8.5).Also(m => m.Click = () => Launch.Shell("explorer.exe", "\"" + path + "\"")));
                sp.Children.Add(chips);
                dock.Children.Add(sp);
                g.Children.Add(dock);
                g.MouseEnter += (s, e) => glass.Lit = 1; g.MouseLeave += (s, e) => glass.Lit = 0;
                wp.Children.Add(g);
            }
            b.Children.Add(wp);
        }

        private static string SafePath(Func<string> f) { try { return f(); } catch { return null; } }

        /// <summary>A place's files and size, from search's catalogue when it has read the place (never a fresh walk here).</summary>
        private string PlaceSize(string path)
        {
            if (_cat == null || string.IsNullOrEmpty(path)) return null;
            var p = path.TrimEnd('\\') + "\\";
            int n = 0; long bytes = 0;
            foreach (var e in _cat.Entries) if (!e.IsDir && e.Path.StartsWith(p, StringComparison.OrdinalIgnoreCase)) { n++; bytes += e.Size; }
            return n == 0 ? null : n.ToString("N0") + " FILES  ·  " + Storage.Size(bytes);
        }

        // ------------------------------------------------------------------ SEARCH

        private void SearchTab(StackPanel b)
        {
            b.Children.Add(Section("What search knows", _cat != null ? "BUILT " + Cz.Ago(_cat.Built.ToUniversalTime()).ToUpperInvariant() : "NOT YET READ"));
            var stats = new WrapPanel();
            void Stat(string fig, string label) { var s = new StackPanel { Margin = new Thickness(0, 0, 36, 8) }; s.Children.Add(Cz.Head(fig, 22, "CzAccentBrush")); s.Children.Add(Cz.Mono(label, 9, "CzTextFaintBrush")); stats.Children.Add(s); }
            Stat(_cat?.Entries.Count.ToString("N0") ?? "—", "FILES & FOLDERS");
            Stat(_cat != null ? (int)_cat.Took.TotalMilliseconds + " MS" : "—", "TO READ THEM ALL");
            Stat(_tagged?.Count.ToString("N0") ?? "—", "TAGGED (WINDOWS INDEX)");
            Stat(_texts.Count.ToString("N0"), "TEXTS IN MEMORY");
            Stat(Storage.Size(_texts.Chars * 2), "MEMORY");
            b.Children.Add(stats);
            var row = new WrapPanel();
            row.Children.Add(new CzButton("READ EVERYTHING AGAIN", () => { _cat = null; EnsureCatalog(true); Say("SEARCH  //  READING EVERY PLACE AGAIN"); }, "") { Margin = new Thickness(0, 0, 8, 8) });
            row.Children.Add(new CzButton("FORGET THE TEXTS", () => { _texts.Clear(); BuildSettings(); Say("SEARCH  //  TEXTS FORGOTTEN (READ AGAIN AS NEEDED)"); }, "") { Margin = new Thickness(0, 0, 8, 8) });
            row.Children.Add(new CzButton("SEARCH NOW", () => { Drawer(false); OpenFind(); }, "") { Margin = new Thickness(0, 0, 8, 8) });
            b.Children.Add(row);
            b.Children.Add(Note("Search reads names everywhere (the Lab, your repos, the Codex, the Warehouse), skipping bin, obj, .git, node_modules and every _devSpace. It reads inside text files up to 2 MB that are on this PC: a file that's online-only in OneDrive is never opened (that would download it). PDFs, Word, Excel and PowerPoint come from the Windows index, as do tags."));
            b.Children.Add(Section("How it matches"));
            b.Children.Add(new CzToggle(Prefs.Value.FindFuzzy, on => Prefs.Save(p => p.FindFuzzy = on), "Fuzzy names, projects and tags") { Margin = new Thickness(0, 4, 0, 4), ToolTip = "A TYPO OR TWO STILL MATCHES (CATERPILLER → CATERPILLAR). WORDS INSIDE FILES ARE ALWAYS EXACT." });
            b.Children.Add(new CzToggle(Prefs.Value.FindCode, on => Prefs.Save(p => p.FindCode = on), "Look inside code files") { Margin = new Thickness(0, 4, 0, 4), ToolTip = "SHOWN FOLDED UNDER EACH PROJECT" });
            b.Children.Add(new CzToggle(Prefs.Value.FindIndex, on => Prefs.Save(p => p.FindIndex = on), "Ask the Windows index (tags, PDF and Office words)") { Margin = new Thickness(0, 4, 0, 4) });
            b.Children.Add(Note("In the box: words all match  ·  a OR b  ·  -word excludes  ·  \"exact words\"  ·  tag:sunshine  ·  ext:md,pdf  ·  in:codex / warehouse / lab / code. Enter searches; Ctrl+Shift+F opens ADVANCED. Folders Windows doesn't index (Indexing Options in Windows) have no tags here."));
            if (WinIndex.LastError != null) b.Children.Add(Cz.Mono("WINDOWS INDEX: " + WinIndex.LastError.ToUpperInvariant(), 9.5, "CzWarnBrush"));
        }

        // ------------------------------------------------------------------ BACKUP & CACHE

        private void StorageTab(StackPanel b)
        {
            // the meters first, empty, then filled when the numbers are in (measuring walks folders: off the UI thread)
            var meters = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            var rings = new[] { new HoloRing { Tone = Tone.Accent }, new HoloRing { Tone = Tone.Select }, new HoloRing { Tone = Tone.Warn }, new HoloRing { Tone = Tone.Ok } };
            foreach (var r in rings) { r.Margin = new Thickness(0, 0, 26, 10); meters.Children.Add(r); }
            rings[0].Set(0, "…", "BACKUPS"); rings[1].Set(0, "…", "CACHE"); rings[2].Set(0, "…", "SCRATCH"); rings[3].Set(0, "…", "DISK");
            b.Children.Add(meters);
            var bars = new MonthBars { Margin = new Thickness(0, 4, 0, 6) };
            b.Children.Add(Cz.Mono("BACKUPS MADE  //  LAST 12 MONTHS", 9.5, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 6, 0, 2)));
            b.Children.Add(bars);
            var cacheHost = new StackPanel(); var backupHost = new StackPanel(); var setHost = new StackPanel();
            b.Children.Add(Section("Cache", "REBUILT ON THEIR OWN"));
            b.Children.Add(cacheHost);
            b.Children.Add(Section("Backups", "ROTATION BELOW  //  RETIRE OLD ONES HERE"));
            b.Children.Add(backupHost);
            b.Children.Add(Section("These settings", "COPIES KEPT"));
            b.Children.Add(setHost);
            cacheHost.Children.Add(Cz.Mono("MEASURING...", 10, "CzTextFaintBrush"));
            long scratch = _devSize.Values.Sum(); int scratchN = _devSize.Count;
            var sources = BackupSources();
            Task.Run(() =>
            {
                var caches = Storage.Caches();
                var copies = sources.Select(s => (s, c: SafeCopies(s))).ToList();
                DriveInfo drive = null; try { drive = new DriveInfo(System.IO.Path.GetPathRoot(Storage.LocalFolder)); } catch { }
                var setCopies = Storage.SettingsCopies();
                return (caches, copies, drive, setCopies);
            }).ContinueWith(t =>
            {
                if (!_drawerOpen || _setTab != "storage" || t.IsFaulted) return;
                var (caches, copies, drive, setCopies) = t.Result;
                long cache = caches.Sum(c => c.Bytes), backups = copies.Sum(x => x.c.Sum(c => c.Bytes)), total = Math.Max(1, cache + backups + scratch);
                rings[0].Set(backups / (double)total, Storage.Size(backups), "BACKUPS", copies.Sum(x => x.c.Count) + " COPIES");
                rings[1].Set(cache / (double)total, Storage.Size(cache), "CACHE", caches.Sum(c => c.Files) + " FILES");
                rings[2].Set(scratch / (double)total, Storage.Size(scratch), "SCRATCH", scratchN + " _DEVSPACE");
                if (drive != null && drive.IsReady) rings[3].Set(1 - drive.AvailableFreeSpace / (double)drive.TotalSize, Storage.Size(drive.AvailableFreeSpace), "DISK " + drive.Name.TrimEnd('\\'), "FREE OF " + Storage.Size(drive.TotalSize));
                var kinds = new[] { "writing", "history", "projects", "warehouse" };
                var rows = kinds.Select(k => Storage.ByMonth(copies.Where(x => x.s.Kind == k).SelectMany(x => x.c), DateTime.Now)).ToArray();
                bars.Set(rows, new[] { Cz.T.Select, Cz.T.Accent, Cz.T.Warn, Cz.T.Ok }, new[] { "IDEAS · NOTES · LISTS", "GIT HISTORY", "LAB PROJECTS", "WAREHOUSE" }, DateTime.Now);
                FillCaches(cacheHost, caches);
                FillBackups(backupHost, copies);
                FillSettingsCopies(setHost, setCopies);
            }, TaskScheduler.FromCurrentSynchronizationContext());
            // the rotation (each kind's rules) stays where it was, below
            b.Children.Add(Section("Backup rotation", Prefs.Value.BackupCleanUp ? "ON A ROTATION" : "ON A ROTATION  //  CLEAN-UP PREVIEW"));
        }

        private static List<Rotation.Copy> SafeCopies(Backups.Source s) { try { return Backups.Copies(s); } catch { return new List<Rotation.Copy>(); } }

        private FrameworkElement StoreRow(string name, string what, string right, params FrameworkElement[] buttons)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 6), MinHeight = 46 };
            g.Children.Add(new Rectangle { Fill = Cz.T.Bg1.A(0.5).Brush(), Stroke = Cz.T.Line.Brush(), StrokeThickness = 1 });
            var dock = new DockPanel { Margin = new Thickness(14, 7, 8, 7), LastChildFill = true };
            var bs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var bt in buttons) { bt.Margin = new Thickness(6, 0, 0, 0); bs.Children.Add(bt); }
            DockPanel.SetDock(bs, Dock.Right); dock.Children.Add(bs);
            var r = Cz.Head(right, 13, "CzAccentBrush"); r.VerticalAlignment = VerticalAlignment.Center; r.Margin = new Thickness(12, 0, 6, 0); DockPanel.SetDock(r, Dock.Right); dock.Children.Add(r);
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(Cz.Mono(name, 10.5, "CzTextBrush"));
            sp.Children.Add(Cz.Text(what, 11, "CzTextFaintBrush").Also(t => { t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 2, 0, 0); }));
            dock.Children.Add(sp);
            g.Children.Add(dock);
            return g;
        }

        private static CzButton Small(string label, Action click, string glyph = null, string tip = null) => new CzButton(label, click, glyph, height: 26, tip: tip);

        /// <summary>A button that asks once: the first click arms it ("SURE?"), a second within 4 seconds does it.</summary>
        private static CzButton Sure(string label, Action act, string glyph)
        {
            CzButton btn = null; DateTime armed = DateTime.MinValue;
            btn = new CzButton(label, () =>
            {
                if (DateTime.Now - armed < TimeSpan.FromSeconds(4)) { armed = DateTime.MinValue; act(); return; }
                armed = DateTime.Now; btn.ToolTip = "CLICK AGAIN TO " + label;
                if (btn.Children.OfType<StackPanel>().SelectMany(p => p.Children.OfType<TextBlock>()).LastOrDefault() is TextBlock tb) { var was = tb.Text; tb.Text = "SURE? AGAIN"; var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(4) }; t.Tick += (s, e) => { t.Stop(); tb.Text = was; }; t.Start(); }
            }, glyph, height: 26);
            return btn;
        }

        private void FillCaches(StackPanel host, List<Storage.Bucket> caches)
        {
            host.Children.Clear();
            foreach (var c in caches)
            {
                var cc = c;
                var btns = new List<FrameworkElement>();
                var dir = c.Id == "logs" ? Storage.LocalFolder : c.Path;
                if (Directory.Exists(dir)) btns.Add(Small("OPEN", () => Launch.Shell("explorer.exe", "\"" + dir + "\""), ""));
                if (c.Clearable && c.Bytes > 0) btns.Add(Sure("CLEAR", () => { var (n, by) = Storage.Clear(cc); Say("CLEARED " + cc.Name + "  //  " + n + " FILE" + (n == 1 ? "" : "S") + ", " + Storage.Size(by)); BuildSettings(); }, ""));
                else if (!c.Clearable) btns.Add(Cz.Mono(c.Why ?? "", 8.5, "CzTextFaintBrush").Also(t => t.VerticalAlignment = VerticalAlignment.Center));
                host.Children.Add(StoreRow(c.Name + "  ·  " + c.Files + " FILE" + (c.Files == 1 ? "" : "S"), c.What, Storage.Size(c.Bytes), btns.ToArray()));
            }
            host.Children.Add(StoreRow("SEARCH MEMORY  ·  " + _texts.Count.ToString("N0") + " TEXTS", "Text search keeps the files it read in memory while they're unchanged. Not on disk.", Storage.Size(_texts.Chars * 2),
                Small("FORGET", () => { _texts.Clear(); BuildSettings(); }, "")));
            long scratch = _devSize.Values.Sum();
            host.Children.Add(StoreRow("SCRATCH  ·  " + _devSize.Count + " _DEVSPACE FOLDERS", "Each repo's scratch pad (never committed, never in OneDrive). Clean one up from its card: right-click its DEV badge.", Storage.Size(scratch)));
        }

        private void FillBackups(StackPanel host, List<(Backups.Source s, List<Rotation.Copy> c)> copies)
        {
            host.Children.Clear();
            foreach (var grp in copies.Where(x => x.c.Count > 0).GroupBy(x => x.s.Kind))
            {
                var label = BackupKinds.FirstOrDefault(k => k.kind == grp.Key).label ?? grp.Key;
                long bytes = grp.Sum(x => x.c.Sum(c => c.Bytes)); int n = grp.Sum(x => x.c.Count);
                var oldest = grp.SelectMany(x => x.c).Min(c => c.When); var newest = grp.SelectMany(x => x.c).Max(c => c.When);
                var first = grp.First().s.Into;
                host.Children.Add(StoreRow(label.ToUpperInvariant() + "  ·  " + n + " COPIES IN " + grp.Count() + " PLACE" + (grp.Count() == 1 ? "" : "S"),
                    "Oldest " + oldest.ToString("yyyy-MM-dd") + ", newest " + newest.ToString("yyyy-MM-dd HH:mm") + ".  " + string.Join(", ", grp.Select(x => x.s.Name).Take(6)) + (grp.Count() > 6 ? "…" : ""),
                    Storage.Size(bytes), Small("OPEN", () => Launch.Shell("explorer.exe", "\"" + first + "\""), "", first)));
            }
            if (host.Children.Count == 0) host.Children.Add(Note("No backups yet. They start a few minutes after Atlas does (rotation below)."));
            // retire old copies past a date
            var row = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            row.Children.Add(Cz.Mono("RETIRE COPIES OLDER THAN", 10, "CzTextDimBrush").Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 10, 6); }));
            foreach (var (months, lab) in new[] { (1, "1 MONTH"), (2, "2 MONTHS"), (3, "3 MONTHS"), (6, "6 MONTHS"), (12, "1 YEAR") })
            {
                var m = months;
                row.Children.Add(new MiniChip(lab, () => Cz.T.Warn, false, 24, 9.5).Also(c => c.Click = () => RetireBackups(copies, m)));
            }
            host.Children.Add(row);
            host.Children.Add(Note("Shows what would go first. The newest copy of everything is always kept, however old, and retired copies go to the Recycle Bin (OneDrive's for copies in OneDrive), not straight away."));
        }

        private void RetireBackups(List<(Backups.Source s, List<Rotation.Copy> c)> copies, int months)
        {
            var cutoff = DateTime.Now.AddMonths(-months);
            var plan = copies.Select(x => (x.s, go: Storage.OlderThan(x.c, cutoff))).Where(x => x.go.Count > 0).ToList();
            var d = Dialog("Retire backups older than " + (months == 12 ? "a year" : months + " month" + (months == 1 ? "" : "s")), 680);
            int n = plan.Sum(x => x.go.Count); long bytes = plan.Sum(x => x.go.Sum(c => c.Bytes));
            if (n == 0)
            {
                d.Body.Children.Add(Para("Nothing that old (besides the newest copy of each, which always stays)."));
                d.Buttons.Children.Add(Btn("OK", d.Close, primary: true));
                return;
            }
            d.Body.Children.Add(Para(n + " cop" + (n == 1 ? "y" : "ies") + ", " + Storage.Size(bytes) + ", made before " + cutoff.ToString("yyyy-MM-dd") + ". They go to the Recycle Bin. The newest copy of each stays."));
            foreach (var (s, go) in plan.Take(14))
                d.Body.Children.Add(Cz.Mono((s.Kind + "  //  " + s.Name + "  //  " + go.Count + " (" + Storage.Size(go.Sum(c => c.Bytes)) + "), " + go.Min(c => c.When).ToString("yyyy-MM-dd") + " → " + go.Max(c => c.When).ToString("yyyy-MM-dd")).ToUpperInvariant(), 9.5, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 3, 0, 0)));
            if (plan.Count > 14) d.Body.Children.Add(Cz.Mono("…AND " + (plan.Count - 14) + " MORE PLACES", 9.5, "CzTextFaintBrush"));
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("MOVE " + n + " TO THE RECYCLE BIN", async () =>
            {
                d.Close();
                var files = plan.SelectMany(x => x.go.Select(c => (x.s, c))).ToList();
                int done = await Task.Run(() => files.Count(f => System.IO.Path.GetDirectoryName(f.c.Path)?.Equals(f.s.Into, StringComparison.OrdinalIgnoreCase) == true && Storage.ToRecycleBin(f.c.Path)));
                Log.Write("retired " + done + " backup(s) older than " + cutoff.ToString("yyyy-MM-dd") + " to the Recycle Bin", show: true);
                if (_drawerOpen) BuildSettings();
            }, "", primary: true));
        }

        private void FillSettingsCopies(StackPanel host, List<Storage.SettingsCopy> copies)
        {
            host.Children.Clear();
            host.Children.Add(Note("Atlas keeps a copy of its settings each time they change at start (the last 30), in %APPDATA%\\Atlas\\⧌ Backups. SAVE AS puts one anywhere (OneDrive, a USB stick); RESTORE puts one back and restarts Atlas."));
            var row = new WrapPanel();
            row.Children.Add(new CzButton("SAVE A COPY NOW", () => { try { var f = Storage.SaveSettingsCopy(force: true); Say("SETTINGS COPIED  //  " + System.IO.Path.GetFileName(f)); } catch (Exception ex) { Log.Write("settings copy: " + ex.Message, show: true); } BuildSettings(); }, "", primary: true) { Margin = new Thickness(0, 0, 8, 8) });
            row.Children.Add(new CzButton("SAVE AS…", () =>
            {
                var dlg = new Microsoft.Win32.SaveFileDialog { FileName = "Atlas settings " + DateTime.Now.ToString("yyyy-MM-dd") + ".json", Filter = "Atlas settings|*.json" };
                if (dlg.ShowDialog(this) == true) try { Storage.SaveSettingsCopy(dlg.FileName); Say("SETTINGS SAVED  //  " + dlg.FileName.ToUpperInvariant()); } catch (Exception ex) { Log.Write("settings save: " + ex.Message, show: true); }
            }, "") { Margin = new Thickness(0, 0, 8, 8) });
            row.Children.Add(new CzButton("RESTORE…", () =>
            {
                var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Atlas settings|*.json", InitialDirectory = Directory.Exists(Storage.SettingsBackups) ? Storage.SettingsBackups : Prefs.Folder };
                if (dlg.ShowDialog(this) == true) RestoreSettings(dlg.FileName);
            }, "") { Margin = new Thickness(0, 0, 8, 8) });
            row.Children.Add(new CzButton("OPEN FOLDER", () => { Directory.CreateDirectory(Storage.SettingsBackups); Launch.Shell("explorer.exe", "\"" + Storage.SettingsBackups + "\""); }, "") { Margin = new Thickness(0, 0, 8, 8) });
            host.Children.Add(row);
            foreach (var c in copies.Take(6))
            {
                var cp = c.Path;
                host.Children.Add(StoreRow(c.When.ToString("yyyy-MM-dd  HH:mm"), System.IO.Path.GetFileName(c.Path), Storage.Size(c.Bytes), Small("RESTORE", () => RestoreSettings(cp), "")));
            }
        }

        private void RestoreSettings(string file)
        {
            var v = Storage.ReadSettings(file, out var why);
            var d = Dialog("Restore settings", 600);
            if (v == null) { d.Body.Children.Add(Para("That file isn't Atlas settings (" + why + "). Nothing changed.")); d.Buttons.Children.Add(Btn("OK", d.Close, primary: true)); return; }
            d.Body.Children.Add(Para("Put back the settings from " + System.IO.Path.GetFileName(file) + " and restart Atlas? Today's settings are copied first, so this can be undone the same way."));
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("RESTORE AND RESTART", () =>
            {
                d.Close();
                try { Storage.SaveSettingsCopy(force: true); } catch { }
                Prefs.Restore(v);
                Log.Write("settings restored from " + file);
                Restart();
            }, "", primary: true));
        }
    }

    /// <summary>A horizontal slider in Atlas's look: a track, the lit part, a diamond thumb, the value at the end.</summary>
    public sealed class CzSlider : FrameworkElement
    {
        private readonly double _min, _max; private double _v; private bool _drag, _hot;
        public Action<double> Changed; public Action Done;
        public CzSlider(double min, double max, double value) { _min = min; _max = max; _v = value; Height = 30; Cursor = Cursors.Hand; ThemeService.I.Changed += InvalidateVisual; }
        private double Left => 6; private double Right => ActualWidth - 58;
        private void At(Point p) { double k = Math.Clamp((p.X - Left) / Math.Max(1, Right - Left), 0, 1); var v = Math.Round((_min + k * (_max - _min)) * 100) / 100; if (Math.Abs(v - _v) > 0.001) { _v = v; Changed?.Invoke(v); InvalidateVisual(); } }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { _drag = true; CaptureMouse(); At(e.GetPosition(this)); e.Handled = true; }
        protected override void OnMouseMove(MouseEventArgs e) { if (_drag) At(e.GetPosition(this)); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!_drag) return; _drag = false; ReleaseMouseCapture(); Done?.Invoke(); }
        protected override void OnMouseEnter(MouseEventArgs e) { _hot = true; InvalidateVisual(); }
        protected override void OnMouseLeave(MouseEventArgs e) { _hot = false; InvalidateVisual(); }
        protected override void OnMouseWheel(MouseWheelEventArgs e) { _v = Math.Clamp(Math.Round((_v + Math.Sign(e.Delta) * 0.05) * 100) / 100, _min, _max); Changed?.Invoke(_v); Done?.Invoke(); InvalidateVisual(); e.Handled = true; }
        protected override void OnRender(DrawingContext dc)
        {
            var T = Cz.T; double y = ActualHeight / 2, k = (_v - _min) / (_max - _min), x = Left + k * (Right - Left);
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
            dc.DrawRectangle(T.Line.Brush(), null, new Rect(Left, y - 1.5, Right - Left, 3));
            for (int i = 0; i <= 10; i++) { double tx = Left + (Right - Left) * i / 10; dc.DrawRectangle(T.Line.A(i % 5 == 0 ? 1 : 0.6).Brush(), null, new Rect(tx - 0.5, y + 5, 1, i % 5 == 0 ? 6 : 3)); }
            var lit = new LinearGradientBrush(T.Accent.A(0.3), T.Accent, 0); lit.Freeze();
            dc.DrawRectangle(lit, null, new Rect(Left, y - 1.5, Math.Max(0, x - Left), 3));
            if (Visuals.Glow && !T.Light) dc.DrawEllipse(T.Accent.A(_hot || _drag ? 0.35 : 0.18).Brush(), null, new Point(x, y), 11, 11);
            var d = new StreamGeometry(); using (var c = d.Open()) { c.BeginFigure(new Point(x, y - 8), true, true); c.LineTo(new Point(x + 7, y), true, false); c.LineTo(new Point(x, y + 8), true, false); c.LineTo(new Point(x - 7, y), true, false); } d.Freeze();
            dc.DrawGeometry((_drag ? T.Select : T.Accent).Brush(), new Pen(T.Bg0.Brush(), 1.5), d);
            var ff = TryFindResource("CzFontMono") as FontFamily ?? new FontFamily("Consolas");
            var ft = new FormattedText(Math.Round(_v * 100) + "%", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(ff, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 12, T.Text.Brush(), VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(ft, new Point(ActualWidth - ft.Width - 4, y - ft.Height / 2));
        }
    }
}
