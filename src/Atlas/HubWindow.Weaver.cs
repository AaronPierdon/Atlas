using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Atlas.Lab;
using Atlas.Sdk;
using Atlas.Weaver;

namespace Atlas
{
    /// <summary>
    /// STORY WEAVER (2.29): a place to write. A Literature project's story world (its Mythos: personae, orders, places,
    /// relics, the timeline, books, chapters and scenes, notes) as one living compendium inside Atlas. Every long text
    /// is a Glyph page; the Moirai generate on free models with their own settings; the Astrolabe shows the world as a
    /// sky. The layer covers the tab area like an open document; Esc steps back, CLOSE returns to the tab.
    /// </summary>
    public sealed partial class HubWindow
    {
        private Grid _wv;
        private Mythos _wm;
        private string _wvView = "cosmos";
        private Entry _wvEntry;
        private ContentControl _wvMain;
        private StackPanel _wvRail;
        private TextBlock _wvTitle, _wvSub, _wvStats, _wvSaved;
        private readonly Stack<(string view, Entry e)> _wvBack = new Stack<(string, Entry)>();
        private DispatcherTimer _wvTimer;
        private bool _wvPending, _wvForce;
        private Astrolabe _astro;

        private bool WeaverOpen => _wv != null && _wv.Visibility == Visibility.Visible;

        private Grid MakeWeaverLayer() => _wv = new Grid { Visibility = Visibility.Collapsed };

        private void InitWeaver()
        {
            WText.Factory = () => PluginHost.I?.EditorFor("weave.md")?.Create?.Invoke();
            WText.Look = ed => ed.SetLook(() => Col("CzTextBrush"), () => Col("CzAccentBrush"), () => Col("CzSelectBrush"), () => Col("CzTextFaintBrush"));
            Moirai.Key = () => Prefs.Value.WeaverKey;
            // a Literature project's card: straight into its world
            PluginHost.I?.AddAction(new ProjectAction
            {
                Id = "weave", Label = "WEAVE", Glyph = "\uE70F", Order = -4, Tip = "STORY WEAVER  //  ITS WORLD: PERSONAE, PLACES, TIMELINE, BOOKS",
                AppliesTo = p => LabItemOf(p)?.Type == "literature",
                Run = p => { if (LabItemOf(p) is LabV2.Item it) OpenWeaver(it.Folder); },
            });
        }

        // ------------------------------------------------------------------ open / close

        /// <summary>Open the Weaver: on a project's world, or (null) on the worlds you have.</summary>
        internal void OpenWeaver(string projectFolder)
        {
            if (!CloseDoc()) return;
            BuildWeaverShell();
            if (projectFolder != null)
            {
                if (!Mythos.Exists(projectFolder)) { WeaveNew(projectFolder); return; }
                LoadWorld(projectFolder);
                WvGo(Prefs.Value.WeaverView is string v && v != "cosmos" ? v : "atrium", null, remember: false);
            }
            else if (_wm != null) WvGo(_wvView == "entry" ? "atrium" : _wvView, null, remember: false);
            else WvGo("cosmos", null, remember: false);
            _wv.Visibility = Visibility.Visible;
            PlaceInfo();
            if (!Prefs.Value.WeaverGuided) { Prefs.Save(x => x.WeaverGuided = true); Dispatcher.BeginInvoke(new Action(WeaverGuide), DispatcherPriority.Background); }
            if (!Cz.Still)
            {
                _wv.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
                var tt = new TranslateTransform(0, 18); _wv.RenderTransform = tt;
                tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(18, 0, TimeSpan.FromMilliseconds(320)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            }
        }

        internal void CloseWeaver()
        {
            if (!WeaverOpen) return;
            WvFlush(); WvCloseTexts();
            _astro?.Sleep();
            _wv.Visibility = Visibility.Collapsed;
            PlaceInfo();
        }

        private void LoadWorld(string folder)
        {
            WvFlush(); WvCloseTexts();
            _wm = Mythos.Load(folder);
            _wvBack.Clear(); _wvEntry = null;
            if (!folder.StartsWith(System.IO.Path.GetTempPath(), StringComparison.OrdinalIgnoreCase) && !folder.Contains("_devSpace")) Prefs.Save(x => x.WeaverLast = folder);   // snapshots never become "the last world"
            WvHead();
            BuildRail();
        }

        /// <summary>A project with no Mythos yet: say what weaving it makes, then make it.</summary>
        private void WeaveNew(string folder)
        {
            var name = System.IO.Path.GetFileName(folder.TrimEnd('\\'));
            var d = Dialog("Weave " + name + "?", 720, () => _dialogEsc = null);
            d.Body.Children.Add(Para("Story Weaver keeps a world in a Mythos folder inside the project: Personae, Ordines, Loci, Relics, Chronos, Scaenae and Scripta, each entry a Markdown note you can open anywhere. Nothing else in the project changes."));
            d.Body.Children.Add(Para(Mythos.RootOf(folder), 11.5, "CzTextFaintBrush"));
            d.Buttons.Children.Add(Btn("NOT NOW", () => { d.Close(); if (_wm == null) WvGo("cosmos", null, false); }));
            d.Buttons.Children.Add(Btn("WEAVE IT", () =>
            {
                d.Close();
                try
                {
                    var m = Mythos.Load(folder); m.EnsureFolders();
                    LoadWorld(folder);
                    WvGo("atrium", null, false);
                    _wv.Visibility = Visibility.Visible;
                    Say("WOVEN  //  " + name);
                }
                catch (Exception ex) { Say("COULDN'T MAKE ITS MYTHOS: " + ex.Message); }
            }, "\uE70F", primary: true));
            _wv.Visibility = Visibility.Visible;
            PlaceInfo();
            if (_wm == null) WvGo("cosmos", null, false);
        }

        // ------------------------------------------------------------------ the shell: header, rail, stage

        private void BuildWeaverShell()
        {
            if (_wv.Children.Count > 0) return;
            _wv.Children.Add(new Nebula());
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(226) });
            g.ColumnDefinitions.Add(new ColumnDefinition());

            // header: the crest, the world's name, what's in it; tools on the right
            var head = new Grid { Margin = new Thickness(26, 10, 22, 8) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var crest = WvTip(new Crest { Width = 46, Height = 46, Margin = new Thickness(0, 0, 14, 0), IsHitTestVisible = true, Cursor = Cursors.Hand }, "STORY WEAVER  //  CLICK FOR THE GUIDE");
            crest.MouseLeftButtonUp += (s, e) => WeaverGuide();
            head.Children.Add(crest);
            var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _wvSub = Cz.Mono("STORY WEAVER", 9.5, "CzAccentBrush");
            names.Children.Add(_wvSub);
            _wvTitle = Cz.Text("", 22, "CzTextBrush", "CzFontHead", FontWeights.SemiBold);
            names.Children.Add(_wvTitle);
            _wvStats = Cz.Mono("", 9.5, "CzTextFaintBrush");
            names.Children.Add(_wvStats);
            WvTip(_wvTitle, "THE WORLD YOU'RE IN  //  COSMOS (BOTTOM OF THE RAIL) SWITCHES WORLDS");
            WvTip(_wvStats, "WHAT'S IN THIS WORLD, AND EVERY WORD WRITTEN IN IT");
            Grid.SetColumn(names, 1); head.Children.Add(names);
            var tools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _wvSaved = Cz.Mono("", 9.5, "CzTextFaintBrush"); _wvSaved.VerticalAlignment = VerticalAlignment.Center; _wvSaved.Margin = new Thickness(0, 0, 14, 0);
            tools.Children.Add(WvTip(_wvSaved, "EVERYTHING SAVES BY ITSELF A MOMENT AFTER YOU STOP TYPING  //  CTRL+S SAVES NOW"));
            tools.Children.Add(new CzButton("GUIDE", WeaverGuide, "\uE897", height: 28, tip: "WHAT EVERY PANE AND WORD IS, AND HOW TO USE IT  //  F1") { Margin = new Thickness(0, 0, 6, 0) });
            tools.Children.Add(new CzButton("FIND", () => WvFind(), "\uE721", height: 28, tip: "ANY ENTRY BY NAME  //  CTRL+K") { Margin = new Thickness(0, 0, 6, 0) });
            tools.Children.Add(new CzButton("MOIRAI", () => MoiraiSettings(null), "\uE945", height: 28, tip: "THE GENERATORS: MODELS AND SETTINGS") { Margin = new Thickness(0, 0, 6, 0) });
            tools.Children.Add(new CzButton("FOLDER", () => { if (_wm == null) return; if (_wvEntry?.Path != null) Launch.Shell("explorer.exe", "/select,\"" + _wvEntry.Path + "\""); else Launch.Shell("explorer.exe", "\"" + _wm.Root + "\""); }, "\uE838", height: 28, tip: "THE MYTHOS FOLDER") { Margin = new Thickness(0, 0, 6, 0) });
            tools.Children.Add(new CzButton("CLOSE", CloseWeaver, "\uE711", primary: true, height: 28, tip: "BACK TO THE TAB  //  EVERYTHING IS SAVED AS YOU GO"));
            Grid.SetColumn(tools, 2); head.Children.Add(tools);
            Grid.SetColumnSpan(head, 2); g.Children.Add(head);
            var line = new Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, Opacity = 0.7, Margin = new Thickness(26, 0, 22, 0), IsHitTestVisible = false };
            line.SetResourceReference(Shape.FillProperty, "CzLineBrush"); Grid.SetColumnSpan(line, 2); g.Children.Add(line);

            // the rail: every part of the world, with its count
            _wvRail = new StackPanel { Margin = new Thickness(18, 14, 8, 14) };
            var railScroll = new ScrollViewer { Content = _wvRail, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
            Grid.SetRow(railScroll, 1); g.Children.Add(railScroll);

            _wvMain = new ContentControl { Focusable = false, Margin = new Thickness(6, 10, 18, 10) };
            Grid.SetRow(_wvMain, 1); Grid.SetColumn(_wvMain, 1); g.Children.Add(_wvMain);
            _wv.Children.Add(g);

            _wvTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.6) };
            _wvTimer.Tick += (s, e) => { _wvTimer.Stop(); WvFlush(); };
            _wv.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control) { WvFind(); e.Handled = true; }
                else if (e.Key == Key.F1 && !DialogOpen) { WeaverGuide(); e.Handled = true; }
                else if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control) { WvFlush(); e.Handled = true; }
                else if (e.Key == Key.Escape && !(Keyboard.FocusedElement is TextBox) && !DialogOpen) { WvBackStep(); e.Handled = true; }
            };
            _wv.MouseUp += (s, e) => { if (e.ChangedButton == MouseButton.XButton1) { WvBackStep(); e.Handled = true; } };
        }

        private void WvHead()
        {
            if (_wvTitle == null) return;
            if (_wm == null) { _wvSub.Text = "STORY WEAVER"; Decode.Play(_wvTitle, "COSMOS", 0, 0.4); _wvStats.Text = "YOUR WORLDS  //  EVERY LITERATURE PROJECT IN THE LAB"; return; }
            _wvSub.Text = "STORY WEAVER  //  " + (string.IsNullOrWhiteSpace(_wm.Config.Genre) ? "MYTHOS" : _wm.Config.Genre.ToUpperInvariant());
            var t = _wm.Title.ToUpperInvariant(); if (_wvTitle.Text != t) Decode.Play(_wvTitle, t, 0, 0.45);
            int words = _wm.Entries.Sum(e => e.Words);
            _wvStats.Text = string.Join("  ·  ", new[] { (Kind.Persona, "PERSONAE"), (Kind.Locus, "LOCI"), (Kind.Event, "EVENTS"), (Kind.Scene, "SCENES") }
                .Select(k => _wm.Of(k.Item1).Count() + " " + k.Item2)) + "  ·  " + words.ToString("#,0") + " WORDS";
        }

        private static readonly (string id, string latin, string plain, string glyph, Kind? kind)[] Rail =
        {
            ("atrium", "ATRIUM", "THE WORLD AT A GLANCE", "\uE80F", null),
            ("persona", "PERSONAE", "CHARACTERS", "\uE77B", Kind.Persona),
            ("ordo", "ORDINES", "FACTIONS & ORDERS", "\uE902", Kind.Ordo),
            ("locus", "LOCI", "WORLDS & PLACES", "\uE909", Kind.Locus),
            ("relic", "RELICS", "OBJECTS", "\uE734", Kind.Relic),
            ("chronos", "CHRONOS", "THE TIMELINE", "\uE823", Kind.Event),
            ("scaenae", "SCAENAE", "BOOKS · CHAPTERS · SCENES", "\uE82D", Kind.Scene),
            ("syndesmos", "SYNDESMOS", "WHO IS BOUND TO WHOM", "\uE8EB", null),
            ("astrolabe", "ASTROLABE", "THE WORLD AS A SKY", "\uE81E", null),
            ("scripta", "SCRIPTA", "NOTES · LISTS · TABLES", "\uE70B", Kind.Scrap),
            ("mythos", "MYTHOS", "THE COMPENDIUM BIBLE", "\uE736", null),
        };

        private void BuildRail()
        {
            if (_wvRail == null) return;
            _wvRail.Children.Clear();
            if (_wm == null)
            {
                _wvRail.Children.Add(RailItem("cosmos", "COSMOS", "YOUR WORLDS", "\uE909", null, true));
                return;
            }
            foreach (var r in Rail)
            {
                int? n = r.kind is Kind k ? (k == Kind.Scene ? _wm.Of(Kind.Book, Kind.Chapter, Kind.Scene).Count() : _wm.Of(k).Count()) : (int?)null;
                bool on = _wvView == r.id || (_wvView == "entry" && _wvEntry != null && RailOf(_wvEntry.Kind) == r.id);
                _wvRail.Children.Add(RailItem(r.id, r.latin, r.plain, r.glyph, n, on));
                if (r.id == "atrium" || r.id == "scaenae" || r.id == "astrolabe") _wvRail.Children.Add(new Rectangle { Height = 1, Margin = new Thickness(10, 8, 10, 8), Opacity = 0.5 }.Also(x => x.SetResourceReference(Shape.FillProperty, "CzLineBrush")));
            }
            _wvRail.Children.Add(new Rectangle { Height = 1, Margin = new Thickness(10, 8, 10, 8), Opacity = 0.5 }.Also(x => x.SetResourceReference(Shape.FillProperty, "CzLineBrush")));
            _wvRail.Children.Add(RailItem("cosmos", "COSMOS", "ANOTHER WORLD", "\uE8AB", null, _wvView == "cosmos"));
        }

        private static string RailOf(Kind k) => k switch
        {
            Kind.Persona => "persona", Kind.Ordo => "ordo", Kind.Locus => "locus", Kind.Relic => "relic", Kind.Event => "chronos",
            Kind.Book or Kind.Chapter or Kind.Scene => "scaenae", _ => "scripta",
        };

        private FrameworkElement RailItem(string id, string latin, string plain, string glyph, int? count, bool on)
        {
            var g = new Grid { Height = 46, Margin = new Thickness(0, 0, 0, 4), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            var glass = new Glass { Cut = 7, Brackets = on, Lit = on ? 0.8 : 0, Tint = on ? Cz.T.Select : (Color?)null };
            g.Children.Add(glass);
            var bar = new Rectangle { Width = 2, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 9, 0, 9), Visibility = on ? Visibility.Visible : Visibility.Collapsed };
            bar.SetResourceReference(Shape.FillProperty, "CzSelectBrush"); if (on) Cz.Glow(bar, Cz.T.Select, 10, 0.9);
            g.Children.Add(bar);
            var row = new Grid { Margin = new Thickness(12, 0, 10, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(Cz.Icon(glyph, 14, on ? "CzSelectBrush" : "CzAccentBrush"));
            var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            names.Children.Add(Cz.Text(latin, 12.5, on ? "CzSelectBrush" : "CzTextBrush", "CzFontHead", FontWeights.SemiBold));
            names.Children.Add(Cz.Mono(plain, 8.5, "CzTextFaintBrush"));
            Grid.SetColumn(names, 1); row.Children.Add(names);
            if (count is int n) { var c = Cz.Mono(n.ToString(), 10, n > 0 ? "CzTextDimBrush" : "CzTextFaintBrush"); c.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(c, 2); row.Children.Add(c); }
            g.Children.Add(row);
            g.MouseEnter += (s, e) => { if (!on) glass.Lit = 0.5; };
            g.MouseLeave += (s, e) => { if (!on) glass.Lit = 0; };
            g.MouseLeftButtonUp += (s, e) => { e.Handled = true; _wvFilter = ""; WvGo(id, null); };
            WvTip(g, (WvViewHelp.TryGetValue(id, out var help) ? help : latin + " — " + plain) + (count is int cnt ? "\n\n" + cnt + " IN THIS WORLD" : ""));
            return g;
        }

        // ------------------------------------------------------------------ going places

        /// <summary>Show a part of the world (or an entry: view "entry").</summary>
        private void WvGo(string view, Entry e, bool remember = true)
        {
            WvFlush(); WvCloseTexts();
            if (remember && _wv.Visibility == Visibility.Visible && (_wvView != view || _wvEntry != e)) _wvBack.Push((_wvView, _wvEntry));
            if (_wm == null && view != "cosmos") view = "cosmos";
            _wvView = view; _wvEntry = view == "entry" ? e : null;
            if (view != "entry" && view != "cosmos") Prefs.Save(x => x.WeaverView = view);
            WvHead(); BuildRail();
            FrameworkElement content;
            try
            {
                content = view switch
                {
                    "cosmos" => CosmosView(),
                    "atrium" => AtriumView(),
                    "persona" => KindView(Kind.Persona),
                    "ordo" => KindView(Kind.Ordo),
                    "locus" => KindView(Kind.Locus),
                    "relic" => KindView(Kind.Relic),
                    "chronos" => ChronosPane(),
                    "scaenae" => ScaenaeView(null),
                    "syndesmos" => SyndesmosView(),
                    "astrolabe" => AstrolabeView(null),
                    "scripta" => KindView(Kind.Scrap),
                    "mythos" => BibleView(),
                    "entry" => EntryView(e),
                    _ => AtriumView(),
                };
            }
            catch (Exception ex) { Log.Write(ex); content = Para("SOMETHING WENT WRONG HERE: " + ex.Message, 13, "CzWarnBrush"); }
            if (view != "astrolabe") _astro?.Sleep();
            _wvMain.Content = content;
            if (!Cz.Still && view != "astrolabe")
            {
                content.Opacity = 0; var tt = new TranslateTransform(14, 0); content.RenderTransform = tt;
                content.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
                tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            }
        }

        private void WvOpen(Entry e) { if (e != null) WvGo("entry", e); }

        private void WvBackStep()
        {
            if (_wvBack.Count == 0) { if (_wvView != "atrium" && _wm != null) WvGo("atrium", null, false); else CloseWeaver(); return; }
            var (v, e) = _wvBack.Pop();
            if (v == "entry" && (e == null || !_wm.Entries.Contains(e))) v = RailOf(e?.Kind ?? Kind.Scrap);
            WvGo(v, e, remember: false);
        }

        /// <summary>Reload the world from disk (another app changed a file) and show the same place.</summary>
        private void WvReload()
        {
            if (_wm == null) return;
            var path = _wvEntry?.Path; var view = _wvView;
            WvFlush(); WvCloseTexts();
            _wm = Mythos.Load(_wm.Project);
            var e = path != null ? _wm.Entries.FirstOrDefault(x => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase)) : null;
            WvGo(view == "entry" && e == null ? "atrium" : view, e, false);
        }

        // ------------------------------------------------------------------ saving: as you go

        private readonly List<(string section, WText box)> _wvBoxes = new List<(string, WText)>();
        private WText _wvLead;
        private readonly List<WText> _wvExtra = new List<WText>();

        private void WvTouch()
        {
            if (_wvEntry == null) return;
            _wvPending = true; _wvTimer.Stop(); _wvTimer.Start();
            if (_wvSaved != null) { _wvSaved.Text = "●  WRITING"; _wvSaved.SetResourceReference(TextBlock.ForegroundProperty, "CzWarnBrush"); }
        }

        /// <summary>Write the open entry if anything changed (fields at once, text from its boxes).</summary>
        private void WvFlush()
        {
            _wvTimer?.Stop();
            if (_wm == null || _wvEntry == null) return;
            bool textDirty = (_wvLead?.Dirty ?? false) || _wvBoxes.Any(b => b.box.Dirty);
            if (!_wvPending && !textDirty) return;
            try
            {
                // changed on disk since we read it (another editor, a sync): don't overwrite it unseen
                if (_wvEntry.Path != null && File.Exists(_wvEntry.Path) && File.GetLastWriteTimeUtc(_wvEntry.Path) > _wvEntry.Changed.AddSeconds(2) && !_wvForce)
                {
                    _wvForce = true;
                    if (_wvSaved != null) { _wvSaved.Text = "CHANGED ON DISK  //  RELOAD (RIGHT) OR KEEP TYPING TO OVERWRITE IT"; _wvSaved.SetResourceReference(TextBlock.ForegroundProperty, "CzWarnBrush"); }
                    Say("THIS ENTRY CHANGED ON DISK  //  RELOAD TO READ IT, OR SAVE AGAIN TO KEEP YOURS");
                    return;
                }
                _wvForce = false;
                if (_wvLead != null) _wvEntry.Lead = _wvLead.Text;
                foreach (var (sec, box) in _wvBoxes) _wvEntry.SetText(sec, box.Text);
                _wm.Save(_wvEntry);
                _wvLead?.Saved(); foreach (var b in _wvBoxes) b.box.Saved();
                _wvPending = false;
                if (_wvSaved != null) { _wvSaved.Text = "✓  SAVED " + DateTime.Now.ToString("HH:mm"); _wvSaved.SetResourceReference(TextBlock.ForegroundProperty, "CzTextFaintBrush"); }
            }
            catch (Exception ex)
            {
                Log.Write("weaver save: " + ex.Message);
                if (_wvSaved != null) { _wvSaved.Text = "COULDN'T SAVE: " + ex.Message.ToUpperInvariant(); _wvSaved.SetResourceReference(TextBlock.ForegroundProperty, "CzDangerBrush"); }
            }
        }

        private void WvCloseTexts()
        {
            foreach (var b in _wvBoxes) b.box.Close();
            _wvLead?.Close();
            foreach (var x in _wvExtra) x.Close();
            _wvBoxes.Clear(); _wvExtra.Clear(); _wvLead = null;
        }

        /// <summary>Save an entry that isn't the open one (a new bond, a renamed reference...).</summary>
        private void WvSaveOther(Entry e) { try { _wm.Save(e); } catch (Exception ex) { Say("COULDN'T SAVE " + e.Name + ": " + ex.Message); } }

        // ------------------------------------------------------------------ shared pieces

        /// <summary>A titled glass panel.</summary>
        private static Grid WvPanel(string title, string note, UIElement body, Color? tint = null, Thickness? margin = null, FrameworkElement right = null, string tip = null)
        {
            var g = new Grid { Margin = margin ?? new Thickness(0, 0, 0, 14) };
            g.Children.Add(new Glass { Cut = 10, Tint = tint, Brackets = true });
            var sp = new StackPanel { Margin = new Thickness(18, 12, 16, 14) };
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            if (right != null) { DockPanel.SetDock(right, Dock.Right); head.Children.Add(right); }
            var t = Cz.Mono(title.ToUpperInvariant(), 10, "CzAccentBrush");
            if (tint is Color c) t.Foreground = c.Mix(Cz.T.Text, 0.2).Brush();
            if (tip != null) WvTip(t, tip);
            head.Children.Add(t);
            if (note != null) { var n = Cz.Mono("  //  " + note.ToUpperInvariant(), 9, "CzTextFaintBrush"); head.Children.Add(n); }
            sp.Children.Add(head);
            sp.Children.Add(body);
            g.Children.Add(sp);
            return g;
        }

        /// <summary>A page's top: the Latin title, its plain words, and the page's tools.</summary>
        private static FrameworkElement WvPageHead(string latin, string plain, params FrameworkElement[] tools)
        {
            var g = new DockPanel { Margin = new Thickness(4, 0, 0, 14) };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var t in tools.Reverse()) { t.Margin = new Thickness(6, 0, 0, 0); DockPanel.SetDock(t, Dock.Right); g.Children.Add(t); }
            var h = Cz.Text("", 24, "CzTextBrush", "CzFontHead", FontWeights.SemiBold); Decode.Play(h, latin, 0, 0.35);
            WvTip(h, WvViewHelp.Values.FirstOrDefault(v => v.StartsWith(latin + " ", StringComparison.Ordinal)) ?? plain);
            sp.Children.Add(h);
            var p = Cz.Mono("  //  " + plain, 10, "CzTextFaintBrush"); p.VerticalAlignment = VerticalAlignment.Bottom; p.Margin = new Thickness(8, 0, 0, 6);
            sp.Children.Add(p);
            g.Children.Add(sp);
            return g;
        }

        private static ScrollViewer WvScroll(UIElement c) => new ScrollViewer { Content = c, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, Padding = new Thickness(0, 0, 8, 0) };

        /// <summary>A one-line text box in the Weaver's look (a chamfered frame, lit when focused).</summary>
        private static (Grid row, TextBox box) WvLine(string value, string hint, double size = 13, double height = 32, string font = "CzFontUi")
        {
            var (row, box) = Field(hint, value, height);
            row.Margin = new Thickness(0);
            box.FontSize = size; box.SetResourceReference(Control.FontFamilyProperty, font);
            box.Margin = new Thickness(10, 0, 8, 0);
            return (row, box);
        }

        /// <summary>Pick one entry (or more) from a list with a filter box: a slide-up like every Atlas question.</summary>
        private void WvPick(string title, IEnumerable<Entry> candidates, Action<Entry> picked, Kind? newKind = null, Action none = null)
        {
            var list = candidates.OrderBy(x => x.Kind).ThenBy(x => x.Name).ToList();
            var d = Dialog(title, 760, () => _dialogEsc?.Invoke());
            _dialogEsc = d.Close;
            var (row, box) = Field("Type to filter" + (newKind != null ? ", or a new name" : ""));
            d.Body.Children.Add(row);
            var wrap = new WrapPanel();
            d.Body.Children.Add(wrap);
            void Fill()
            {
                wrap.Children.Clear();
                var q = box.Text.Trim().ToLowerInvariant();
                foreach (var x in list.Where(x => q == "" || x.Name.ToLowerInvariant().Contains(q)).Take(80))
                {
                    var c = new Chip(28) { Margin = new Thickness(0, 0, 8, 8), Click = _ => { d.Close(); picked(x); } };
                    c.Set(x.Name.ToUpperInvariant() + "  ·  " + Schema.Singular(x.Kind).ToUpperInvariant(), Tone.Accent, false, x.Blurb);
                    wrap.Children.Add(c);
                }
                if (wrap.Children.Count == 0 && newKind == null) wrap.Children.Add(Para("NOTHING BY THAT NAME", 12, "CzTextFaintBrush"));
            }
            box.TextChanged += (s, e) => Fill();
            box.KeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter) return;
                var q = box.Text.Trim();
                var hit = list.FirstOrDefault(x => x.Name.Equals(q, StringComparison.OrdinalIgnoreCase)) ?? list.FirstOrDefault(x => q != "" && x.Name.ToLowerInvariant().Contains(q.ToLowerInvariant()));
                if (hit != null) { d.Close(); picked(hit); }
                else if (newKind is Kind k && q != "") { d.Close(); picked(WvNew(k, q, open: false)); }
            };
            Fill();
            if (none != null) d.Buttons.Children.Add(Btn("NONE", () => { d.Close(); none(); }));
            if (newKind is Kind nk) d.Buttons.Children.Add(Btn("+ NEW " + Schema.Singular(nk).ToUpperInvariant(), () => { d.Close(); picked(WvNew(nk, box.Text.Trim(), open: false)); }, "\uE710"));
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            Dispatcher.BeginInvoke(new Action(() => box.Focus()), DispatcherPriority.Input);
        }

        /// <summary>A new entry, saved at once (so others can point at it), and opened unless asked not to.</summary>
        private Entry WvNew(Kind k, string name, bool open = true, Action<Entry> fill = null)
        {
            if (_wm == null) return null;
            try { _wm.EnsureFolders(); } catch { }
            var e = _wm.Create(k, name);
            fill?.Invoke(e);
            try { _wm.Save(e); } catch (Exception ex) { Say("COULDN'T MAKE IT: " + ex.Message); return null; }
            if (open) WvOpen(e); else { WvHead(); BuildRail(); }
            return e;
        }

        private void WvFind() => WvPick("Find in " + (_wm?.Title ?? "the world"), _wm?.Entries ?? new List<Entry>(), WvOpen);

        /// <summary>A small labelled number: the Atrium's counters.</summary>
        private FrameworkElement Counter(string label, int n, Color c, Action click)
        {
            var g = new Grid { Width = 128, Height = 84, Margin = new Thickness(0, 0, 12, 12), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            var glass = new Glass { Cut = 8, Tint = c }; g.Children.Add(glass);
            var sp = new StackPanel { Margin = new Thickness(14, 10, 10, 8) };
            var num = Cz.Text(n.ToString("#,0"), 26, "CzTextBrush", "CzFontHead", FontWeights.SemiBold); num.Foreground = c.Mix(Cz.T.Text, 0.25).Brush();
            if (Visuals.Glow) Cz.Glow(num, c, 12, 0.55);
            sp.Children.Add(num);
            sp.Children.Add(Cz.Mono(label, 9, "CzTextDimBrush"));
            g.Children.Add(sp);
            g.MouseEnter += (s, e) => glass.Lit = 0.8; g.MouseLeave += (s, e) => glass.Lit = 0;
            g.MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); };
            WvTip(g, n.ToString("#,0") + "  " + label + "  //  CLICK TO SEE THEM");
            return g;
        }

        // ------------------------------------------------------------------ COSMOS: your worlds

        private FrameworkElement CosmosView()
        {
            var sp = new StackPanel();
            sp.Children.Add(WvPageHead("COSMOS", "EVERY LITERATURE PROJECT IN THE LAB IS A WORLD",
                new CzButton("NEW WORLD", () => AddProject("literature"), "\uE710", primary: true, height: 30, tip: "A NEW LITERATURE PROJECT IN THE LAB, THEN WEAVE IT")));
            var wrap = new WrapPanel();
            var items = LabItems.Where(i => i.Type == "literature").OrderByDescending(i => Mythos.Exists(i.Folder)).ThenBy(i => i.Name).ToList();
            if (_wm != null && !items.Any(i => string.Equals(i.Folder, _wm.Project, StringComparison.OrdinalIgnoreCase)))
                items.Insert(0, new LabV2.Item { Name = _wm.Title, Folder = _wm.Project, Type = "literature" });
            foreach (var it in items)
            {
                bool woven = Mythos.Exists(it.Folder);
                string facts = "NOT WOVEN YET  //  CLICK TO WEAVE";
                string blurb = "A Literature project. Weave it to give it a Mythos: its people, places, time and books.";
                if (woven)
                {
                    try
                    {
                        var m = Mythos.Load(it.Folder);
                        facts = m.Of(Kind.Persona).Count() + " PERSONAE  ·  " + m.Of(Kind.Locus).Count() + " LOCI  ·  " + m.Of(Kind.Event).Count() + " EVENTS  ·  " + m.Entries.Sum(x => x.Words).ToString("#,0") + " WORDS";
                        blurb = string.IsNullOrWhiteSpace(m.Config.Logline) ? "A woven world." : m.Config.Logline;
                    }
                    catch { }
                }
                var fake = new Entry { Kind = Kind.Locus }; fake.Set("name", it.Name); fake.Set("epithet", blurb);
                var folder = it.Folder;
                wrap.Children.Add(WvTip(new EntryCard(fake, facts, () => { if (Mythos.Exists(folder)) { LoadWorld(folder); WvGo("atrium", null, false); } else WeaveNew(folder); }, 360, 150),
                    it.Name.ToUpperInvariant() + "  //  " + (woven ? "OPEN THIS WORLD" : "NOT WOVEN YET: CLICK TO GIVE IT A MYTHOS (ASKS FIRST)") + "\n" + folder));
            }
            if (items.Count == 0) sp.Children.Add(Para("NO LITERATURE PROJECTS IN THE LAB YET  //  NEW WORLD MAKES ONE (THE LAB'S ADD PROJECT, AS LITERATURE)", 12, "CzTextFaintBrush"));
            sp.Children.Add(wrap);
            return WvScroll(sp);
        }

        // ------------------------------------------------------------------ ATRIUM: the world at a glance

        private FrameworkElement AtriumView()
        {
            var m = _wm; var T = Cz.T;
            var root = new StackPanel();
            // the pitch
            var pitch = new StackPanel();
            var logline = Cz.Text(string.IsNullOrWhiteSpace(m.Config.Logline) ? "No logline yet. What is this world, in two sentences?" : m.Config.Logline, 16, string.IsNullOrWhiteSpace(m.Config.Logline) ? "CzTextFaintBrush" : "CzTextBrush");
            logline.TextWrapping = TextWrapping.Wrap; logline.TextTrimming = TextTrimming.None; logline.MaxWidth = 1100; logline.HorizontalAlignment = HorizontalAlignment.Left;
            pitch.Children.Add(WvTip(logline, "THE LOGLINE: THE WORLD IN TWO SENTENCES  //  EDIT CHANGES IT, WITH THE GENRE AND THE CLOCK. THE GENERATORS READ IT FIRST."));
            var pitchEdit = new CzButton("EDIT", () => EditPitch(), "\uE70F", height: 24) { HorizontalAlignment = HorizontalAlignment.Right };
            root.Children.Add(WvPanel("THE WORLD", (string.IsNullOrWhiteSpace(m.Config.Genre) ? "GENRE NOT SET" : m.Config.Genre) + "  ·  CLOCK: " + (m.Config.Clock ?? "year"), pitch, T.Accent, right: pitchEdit));
            // the counters
            var counters = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            foreach (var r in Rail.Where(x => x.kind != null))
            {
                var k = r.kind.Value;
                int n = k == Kind.Scene ? m.Of(Kind.Scene).Count() : m.Of(k).Count();
                counters.Children.Add(Counter(r.latin, n, Wv.KindColor(k), () => WvGo(r.id, null)));
            }
            counters.Children.Add(Counter("THREADS", m.Edges().Count, T.Select.Mix(T.Accent, 0.5), () => WvGo("astrolabe", null)));
            root.Children.Add(counters);

            var cols = new Grid();
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            var left = new StackPanel(); var right = new StackPanel();
            Grid.SetColumn(right, 2); cols.Children.Add(left); cols.Children.Add(right);

            // writing: each book's words and tension, and where you left off
            var books = m.Books();
            var writing = new StackPanel();
            var lastScene = m.Of(Kind.Scene).OrderByDescending(s => s.Changed).FirstOrDefault();
            if (lastScene != null)
                writing.Children.Add(new CzButton("CONTINUE WRITING  ·  " + lastScene.Name.ToUpperInvariant(), () => WvOpen(lastScene), "\uE70F", primary: true, height: 32) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12) });
            if (books.Count == 0) writing.Children.Add(Para("NO BOOKS YET  //  SCAENAE → + BOOK STARTS THE MANUSCRIPT", 11.5, "CzTextFaintBrush"));
            int bi = 0;
            foreach (var b in books)
            {
                var c = Wv.Of(b).Equals(T.Text) ? Wv.Cycle(bi) : Wv.Of(b); bi++;
                int words = m.WordsOf(b), target = (int)b.Num("target", 0);
                var row = new Grid { Margin = new Thickness(0, 0, 0, 10), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
                var nm = new StackPanel();
                nm.Children.Add(Cz.Text((b.Num("number", 0) > 0 ? "BOOK " + b.Num("number") + "  ·  " : "") + b.Name, 13, "CzTextBrush", "CzFontHead", FontWeights.SemiBold));
                nm.Children.Add(Cz.Mono((b.Get("status") ?? "seed").ToUpperInvariant() + "  ·  " + m.Chapters(b).Count + " CHAPTERS  ·  " + m.ScenesOf(b).Count + " SCENES", 9, "CzTextFaintBrush"));
                row.Children.Add(nm);
                var tl = new TensionLine { Height = 40, Tint = c, Open = WvOpen, Points = m.ScenesOf(b).Select(s => (s, s.Num("tension", 50), m.Find(s.Get("chapter"), Kind.Chapter)?.Name ?? "")).ToList() };
                Grid.SetColumn(tl, 1); row.Children.Add(tl);
                var meter = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
                meter.Children.Add(Cz.Mono(words.ToString("#,0") + (target > 0 ? " / " + target.ToString("#,0") : "") + " WORDS", 9.5, "CzTextDimBrush"));
                if (target > 0) meter.Children.Add(new WSlider(Math.Min(100, 100.0 * words / target), null) { Tint = c, IsHitTestVisible = false, Margin = new Thickness(0, 4, 0, 0) });
                Grid.SetColumn(meter, 2); row.Children.Add(meter);
                row.MouseLeftButtonUp += (s, e) => { if (e.Handled) return; _wvBook = b; WvGo("scaenae", null); };
                WvTip(row, b.Name.ToUpperInvariant() + "  //  ITS TENSION LINE (A STAR PER SCENE: CLICK ONE TO OPEN IT) AND ITS WORDS" + (target > 0 ? " AGAINST ITS TARGET" : "") + "  ·  CLICK THE ROW FOR SCAENAE");
                writing.Children.Add(row);
            }
            left.Children.Add(WvPanel("THE MANUSCRIPT", books.Count + " BOOKS  ·  " + m.Of(Kind.Scene).Sum(s => Mythos.CountWords(s.Text("Draft"))).ToString("#,0") + " WORDS DRAFTED", writing, T.Select));

            // a strip of the timeline
            var strip = WvTip(new ChronosView { M = m, Compact = true, Height = 70, Open = WvOpen, Cursor = Cursors.Hand }, "THE WHOLE TIMELINE IN A STRIP  //  CLICK A STAR TO OPEN THE EVENT, ELSEWHERE FOR CHRONOS");
            strip.MouseLeftButtonUp += (s, e) => { if (!e.Handled) WvGo("chronos", null); };
            left.Children.Add(WvPanel("CHRONOS", m.Of(Kind.Event).Count() + " EVENTS  ·  " + m.Config.Eras.Count + " ERAS", strip, Wv.KindColor(Kind.Event)));

            // the busiest: who and where the story turns around
            var busy = new WrapPanel();
            foreach (var e in m.Of(Kind.Persona, Kind.Locus, Kind.Ordo, Kind.Relic).Select(e => (e, n: m.Backlinks(e).Count + m.Links(e).Count)).OrderByDescending(x => x.n).Take(10))
            {
                var c = new Chip(26) { Margin = new Thickness(0, 0, 8, 8), Click = _ => WvOpen(e.e) };
                c.Set(e.e.Name.ToUpperInvariant() + "  ·  " + e.n, e.e.Kind == Kind.Persona ? Tone.Accent : e.e.Kind == Kind.Locus ? Tone.Select : e.e.Kind == Kind.Ordo ? Tone.Warn : Tone.Ok, false, e.e.Blurb);
                busy.Children.Add(c);
            }
            if (busy.Children.Count == 0) busy.Children.Add(Para("THE WORLD IS EMPTY  //  START WITH A PERSONA OR A PLACE", 11.5, "CzTextFaintBrush"));
            left.Children.Add(WvPanel("GRAVITY", "WHAT THE STORY TURNS AROUND (THE MOST THREADS)", busy, T.Accent));

            // recent
            var recent = new StackPanel();
            foreach (var e in m.Entries.OrderByDescending(x => x.Changed).Take(9))
            {
                var r = new DockPanel { Margin = new Thickness(0, 0, 0, 6), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                var when = Cz.Mono(Cz.Ago(e.Changed), 9, "CzTextFaintBrush"); DockPanel.SetDock(when, Dock.Right); r.Children.Add(when);
                var dot = new StarDot(Wv.Of(e), 3) { Width = 14, Height = 14, Margin = new Thickness(0, 0, 8, 0) }; r.Children.Add(dot);
                r.Children.Add(Cz.Text(e.Name, 12.5));
                r.MouseLeftButtonUp += (s, a) => WvOpen(e);
                WvTip(r, e.Name.ToUpperInvariant() + "  ·  " + Schema.Singular(e.Kind).ToUpperInvariant() + "\n" + e.Blurb);
                recent.Children.Add(r);
            }
            if (recent.Children.Count == 0) recent.Children.Add(Para("NOTHING YET", 11.5, "CzTextFaintBrush"));
            right.Children.Add(WvPanel("LATELY", "WHAT YOU TOUCHED LAST", recent, T.Select));

            // quick make
            var make = new WrapPanel();
            foreach (var k in new[] { Kind.Persona, Kind.Locus, Kind.Ordo, Kind.Relic, Kind.Event, Kind.Scene, Kind.Scrap })
                make.Children.Add(new CzButton(Schema.Singular(k).ToUpperInvariant(), () => WvNew(k, null), Schema.Glyph(k), height: 28) { Margin = new Thickness(0, 0, 6, 6) });
            make.Children.Add(new CzButton("DEMIURGE NPC", () => DemiurgeNew(), "\uE945", primary: true, height: 28, tip: "A NEW PERSONA, FORGED BY THE MODEL FROM YOUR WORLD") { Margin = new Thickness(0, 0, 6, 6) });
            right.Children.Add(WvPanel("MAKE", "A NEW ENTRY", make, T.Ok));

            // the generators' state
            var ai = new StackPanel();
            var aiLine = Cz.Mono("CHECKING THE LOCAL MODEL...", 10, "CzTextDimBrush"); aiLine.TextWrapping = TextWrapping.Wrap;
            ai.Children.Add(aiLine);
            foreach (var g in Moirai.Gens)
            {
                var s = m.Config.For(g.id);
                var r = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
                var set = new CzButton(null, () => MoiraiSettings(g.id), "\uE713", height: 24, tip: "ITS SETTINGS"); DockPanel.SetDock(set, Dock.Right); r.Children.Add(set);
                var nm = new StackPanel();
                nm.Children.Add(Cz.Text(g.name, 12, "CzTextBrush", "CzFontHead", FontWeights.SemiBold));
                nm.Children.Add(Cz.Mono((s.Provider == "openai" ? "ONLINE · " + (s.Model ?? "DEFAULT") : "LOCAL · " + (s.Model ?? Cabinet.LocalAi.Model)).ToUpperInvariant() + "  ·  T " + s.Temperature.ToString("0.0#"), 8.5, "CzTextFaintBrush"));
                r.Children.Add(nm);
                WvTip(nm, g.name + "  //  " + g.does + "\n\nThe model and temperature it uses now. ⚙ opens its settings.");
                ai.Children.Add(r);
            }
            right.Children.Add(WvPanel("MOIRAI", "THE GENERATORS", ai, T.Warn));
            _ = CheckAi(aiLine);

            root.Children.Add(cols);
            return WvScroll(root);
        }

        private async System.Threading.Tasks.Task CheckAi(TextBlock line)
        {
            try
            {
                var st = await Cabinet.LocalAi.Check();
                line.Text = st.HasModel ? "LOCAL MODEL READY  //  " + Cabinet.LocalAi.Model.ToUpperInvariant() + "  ·  " + st.Models.Count + " ON THIS PC" : st.Running ? "OLLAMA RUNS, BUT " + Cabinet.LocalAi.Model.ToUpperInvariant() + " ISN'T PULLED  //  SETTINGS → GENERAL" : "NO LOCAL MODEL  //  OLLAMA ISN'T RUNNING (OR PICK AN ONLINE MODEL IN A GENERATOR'S SETTINGS)";
                line.SetResourceReference(TextBlock.ForegroundProperty, st.HasModel ? "CzOkBrush" : "CzWarnBrush");
            }
            catch { line.Text = "COULDN'T ASK OLLAMA"; }
        }

        private void EditPitch()
        {
            var m = _wm;
            var d = Dialog("The world", 860, () => _dialogEsc?.Invoke()); _dialogEsc = d.Close;
            d.Body.Children.Add(Caption("Logline: the world in two sentences"));
            var (r1, log) = Field("Six books. A man from Earth wakes in another existence...", m.Config.Logline, 64); log.TextWrapping = TextWrapping.Wrap; log.AcceptsReturn = true; log.VerticalContentAlignment = VerticalAlignment.Top; log.Margin = new Thickness(14, 8, 12, 8);
            d.Body.Children.Add(r1);
            d.Body.Children.Add(Caption("Genre"));
            var (r2, genre) = Field("science fantasy, space opera...", m.Config.Genre); d.Body.Children.Add(r2);
            d.Body.Children.Add(Caption("The clock: what a number on the timeline means"));
            var (r3, clock) = Field("year, cycle, day...", m.Config.Clock); d.Body.Children.Add(r3);
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("SAVE", () =>
            {
                m.Config.Logline = log.Text.Trim(); m.Config.Genre = genre.Text.Trim(); m.Config.Clock = string.IsNullOrWhiteSpace(clock.Text) ? "year" : clock.Text.Trim();
                try { m.Config.Save(m.Root); } catch (Exception ex) { Say("COULDN'T SAVE: " + ex.Message); }
                d.Close(); WvGo("atrium", null, false);
            }, primary: true));
        }

        // ------------------------------------------------------------------ a kind's page: cards

        private string _wvFilter = "";
        private string _wvSort = "name";

        private FrameworkElement KindView(Kind k)
        {
            var m = _wm; var (latin, plain) = Schema.Names(k);
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            var tools = new List<FrameworkElement>();
            if (k == Kind.Persona) tools.Add(new CzButton("DEMIURGE NPC", () => DemiurgeNew(), "\uE945", height: 30, tip: "A NEW PERSONA FORGED BY THE MODEL"));
            tools.Add(new CzButton("NAMES", () => NamesDialog(k, null), "\uE8D2", height: 30, tip: "ONOMASTES: GREEK, LATIN AND STAR-BORN NAMES"));
            if (k == Kind.Scrap) tools.Add(new CzButton("TABLE", () => NewTable(), "\uE80A", height: 30, tip: "A NEW TABLE (CSV, OPENS IN LATTICE)"));
            tools.Add(new CzButton("NEW " + Schema.Singular(k).ToUpperInvariant(), () => WvNew(k, null), "\uE710", primary: true, height: 30));
            root.Children.Add(WvPageHead(latin, plain, tools.ToArray()));

            // filter + sort
            var bar = new DockPanel { Margin = new Thickness(4, 0, 0, 14) };
            var (frow, fbox) = WvLine(_wvFilter, "Filter " + latin.ToLowerInvariant() + "...", 13, 32); frow.Width = 300;
            WvTip(frow, "FILTER  //  BY NAME, BLURB OR ANY FACT (TYPE \"RIVAL\", \"DESERT\", \"DRAFT\"...)");
            DockPanel.SetDock(frow, Dock.Left); bar.Children.Add(frow);
            var sorts = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var sortKeys = new List<(string id, string label)> { ("name", "A–Z"), ("recent", "RECENT"), ("threads", "THREADS") };
            if (k == Kind.Persona) sortKeys.Add(("role", "ROLE"));
            if (k == Kind.Locus) sortKeys.Add(("type", "KIND"));
            var wrap = new WrapPanel();
            void Fill()
            {
                wrap.Children.Clear();
                var q = fbox.Text.Trim().ToLowerInvariant(); _wvFilter = fbox.Text;
                var list = m.Of(k).Where(e => q == "" || e.Name.ToLowerInvariant().Contains(q) || e.Blurb.ToLowerInvariant().Contains(q) || e.Fields.Any(f => (f.Value ?? "").ToLowerInvariant().Contains(q)));
                list = _wvSort switch
                {
                    "recent" => list.OrderByDescending(e => e.Changed),
                    "threads" => list.OrderByDescending(e => m.Backlinks(e).Count + m.Links(e).Count),
                    "role" => list.OrderBy(e => Array.IndexOf(Schema.Roles, e.Get("role") ?? "npc") is int i && i >= 0 ? i : 99).ThenBy(e => e.Name),
                    "type" => list.OrderBy(e => e.Get("type") ?? "~").ThenBy(e => e.Name),
                    _ => list.OrderBy(e => e.Name),
                };
                foreach (var e in list) wrap.Children.Add(CardFor(e));
                if (k == Kind.Scrap)
                    foreach (var f in ScriptaFiles().Where(f => q == "" || System.IO.Path.GetFileName(f).ToLowerInvariant().Contains(q)))
                    {
                        var fake = new Entry { Kind = Kind.Scrap }; fake.Set("name", System.IO.Path.GetFileNameWithoutExtension(f));
                        fake.Set("epithet", System.IO.Path.GetExtension(f).ToLowerInvariant() is ".csv" or ".tsv" or ".xlsx" ? "A table. Opens in Lattice." : "A file. Opens in its editor.");
                        var path = f;
                        wrap.Children.Add(new EntryCard(fake, System.IO.Path.GetExtension(f).TrimStart('.').ToUpperInvariant() + "  ·  " + Cz.Ago(File.GetLastWriteTimeUtc(f)), () => OpenDoc(path)));
                    }
                if (wrap.Children.Count == 0)
                    wrap.Children.Add(Para(q == "" ? "NONE YET  //  NEW " + Schema.Singular(k).ToUpperInvariant() + " MAKES THE FIRST" : "NOTHING MATCHES", 12, "CzTextFaintBrush"));
            }
            foreach (var (id, label) in sortKeys)
            {
                var b = new CzButton(label, null, null, primary: _wvSort == id, height: 26, tip: id switch { "name" => "SORT BY NAME", "recent" => "SORT BY WHAT YOU CHANGED LAST", "threads" => "SORT BY HOW CONNECTED (THE MOST THREADS FIRST)", "role" => "SORT BY ROLE: PROTAGONIST FIRST", _ => "SORT BY KIND" }) { Margin = new Thickness(0, 0, 6, 0) };
                b.Click = () => { _wvSort = id; WvGo(_wvView, null, false); };
                sorts.Children.Add(b);
            }
            bar.Children.Add(sorts);
            Grid.SetRow(bar, 1); root.Children.Add(bar);
            fbox.TextChanged += (s, e) => Fill();
            Fill();
            var sc = WvScroll(wrap); Grid.SetRow(sc, 2); root.Children.Add(sc);
            return root;
        }

        /// <summary>An entry's card, with the facts that matter for its kind.</summary>
        private FrameworkElement CardFor(Entry e)
        {
            var m = _wm; string facts; FrameworkElement extra = null;
            switch (e.Kind)
            {
                case Kind.Persona:
                    facts = string.Join("  ·  ", new[] { e.Get("role"), e.Get("species"), e.Get("home") }.Where(x => !string.IsNullOrWhiteSpace(x))).ToUpperInvariant();
                    if (e.Get("mood") is string mood && mood != "") { var c = new Chip(20); c.Set(mood.ToUpperInvariant(), MoodTone(mood), false, "MOOD NOW"); extra = c; }
                    break;
                case Kind.Locus: facts = string.Join("  ·  ", new[] { e.Get("type"), e.Get("biome"), e.Get("within") }.Where(x => !string.IsNullOrWhiteSpace(x))).ToUpperInvariant(); break;
                case Kind.Ordo: facts = string.Join("  ·  ", new[] { e.Get("form"), e.Get("seat"), e.Get("leader") }.Where(x => !string.IsNullOrWhiteSpace(x))).ToUpperInvariant(); break;
                case Kind.Relic: facts = string.Join("  ·  ", new[] { e.Get("type"), e.Get("owner"), e.Get("where") }.Where(x => !string.IsNullOrWhiteSpace(x))).ToUpperInvariant(); break;
                case Kind.Scrap: facts = ((e.Get("type") ?? "note") + "  ·  " + e.Words + " words").ToUpperInvariant(); break;
                default: facts = Schema.Singular(e.Kind).ToUpperInvariant(); break;
            }
            int threads = m.Backlinks(e).Count + m.Links(e).Count;
            if (threads > 0) facts += (facts == "" ? "" : "  ·  ") + threads + " THREADS";
            return WvTip(new EntryCard(e, facts, () => WvOpen(e), extra: extra), e.Name.ToUpperInvariant() + (e.Get("epithet") is string ep && ep != "" ? ", " + ep : "") + "\n" + (e.Lead ?? "").Trim() + "\n\n" + (facts == "" ? "" : facts + "\n") + "CLICK TO OPEN");
        }

        private static Tone MoodTone(string mood) => (mood ?? "").ToLowerInvariant() switch
        {
            "serene" or "content" or "hopeful" or "ecstatic" or "playful" => Tone.Ok,
            "curious" => Tone.Select,
            "wary" or "restless" or "melancholy" or "grieving" or "afraid" => Tone.Warn,
            "irritable" or "furious" or "zealous" or "cold" => Tone.Danger,
            _ => Tone.Dim,
        };

        /// <summary>A new table in Scripta: a CSV with a header row, opened in Lattice.</summary>
        private void NewTable()
        {
            var d = Dialog("New table", 760, () => _dialogEsc?.Invoke()); _dialogEsc = d.Close;
            var (r1, name) = Field("Name (Ranks of the Order, Star charts...)"); d.Body.Children.Add(r1);
            var (r2, cols) = Field("Columns, comma separated", "Name, Kind, Notes"); d.Body.Children.Add(r2);
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("MAKE IT", () =>
            {
                var dir = System.IO.Path.Combine(_wm.Root, "Scripta"); Directory.CreateDirectory(dir);
                var baseName = Cabinet.CabinetFiles.SafeName(string.IsNullOrWhiteSpace(name.Text) ? "Table" : name.Text);
                var p = System.IO.Path.Combine(dir, baseName + ".csv");
                for (int i = 2; File.Exists(p); i++) p = System.IO.Path.Combine(dir, baseName + " " + i + ".csv");
                File.WriteAllText(p, string.Join(",", cols.Text.Split(',').Select(c => c.Trim()).Where(c => c != "")) + "\n", new UTF8Encoding(false));
                d.Close(); OpenDoc(p);
            }, primary: true));
        }

        /// <summary>Tables and other files in Scripta that aren't entries: listed under the cards.</summary>
        private IEnumerable<string> ScriptaFiles()
        {
            var dir = System.IO.Path.Combine(_wm.Root, "Scripta");
            if (!Directory.Exists(dir)) return Enumerable.Empty<string>();
            return Directory.EnumerateFiles(dir).Where(f => !f.EndsWith(".md", StringComparison.OrdinalIgnoreCase) && !f.EndsWith(".part")).OrderBy(f => f);
        }

        // ------------------------------------------------------------------ MYTHOS: the compendium bible

        private FrameworkElement BibleView()
        {
            var md = Bible(_wm);
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.Children.Add(WvPageHead("MYTHOS", "THE WHOLE WORLD IN ONE DOCUMENT  ·  " + Mythos.CountWords(md).ToString("#,0") + " WORDS",
                new CzButton("EXPORT", () => ExportBible(md), "\uEDE1", primary: true, height: 30, tip: "WRITE IT TO THE PROJECT'S EXPORTS FOLDER AND OPEN IT")));
            var text = new WText(md, System.IO.Path.Combine(_wm.Root, "Mythos Bible.md"), compact: false);
            var frame = new Grid();
            frame.Children.Add(new Glass { Cut = 12, Brackets = true });
            var host = new ContentControl { Content = text.View, Margin = new Thickness(14, 10, 10, 10), Focusable = false };
            frame.Children.Add(host);
            Grid.SetRow(frame, 1); root.Children.Add(frame);
            _wvExtra.Add(text);   // closed with the page; never saved back (it's generated)
            return root;
        }

        /// <summary>The whole world as one Markdown document: the pitch, the eras, then every kind, each entry with its
        /// facts as a small table and its sections; the books in reading order at the end.</summary>
        internal static string Bible(Mythos m)
        {
            var sb = new StringBuilder();
            sb.Append("# ").Append(m.Title).Append(" — Mythos\n\n");
            if (!string.IsNullOrWhiteSpace(m.Config.Genre)) sb.Append("*").Append(m.Config.Genre).Append("*\n\n");
            if (!string.IsNullOrWhiteSpace(m.Config.Logline)) sb.Append("> ").Append(m.Config.Logline.Replace("\n", "\n> ")).Append("\n\n");
            sb.Append("*Compiled by Atlas Story Weaver, ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm")).Append(". ")
              .Append(m.Of(Kind.Persona).Count()).Append(" personae, ").Append(m.Of(Kind.Locus).Count()).Append(" places, ").Append(m.Of(Kind.Event).Count()).Append(" events.*\n\n");
            if (m.Config.Eras.Count > 0)
            {
                sb.Append("## Eras\n\n| Era | From | To |\n|---|---|---|\n");
                foreach (var e in m.Config.Eras.OrderBy(x => x.From)) sb.Append("| ").Append(e.Name).Append(" | ").Append(ChronosView.Fmt(e.From)).Append(" | ").Append(ChronosView.Fmt(e.To)).Append(" |\n");
                sb.Append('\n');
            }
            foreach (var k in new[] { Kind.Persona, Kind.Ordo, Kind.Locus, Kind.Relic })
            {
                var list = m.Of(k).OrderBy(x => x.Name).ToList(); if (list.Count == 0) continue;
                var (latin, plain) = Schema.Names(k);
                sb.Append("## ").Append(Cap(latin)).Append(" — ").Append(Cap(plain)).Append("\n\n");
                foreach (var e in list) BibleEntry(sb, m, e);
            }
            var tl = m.Timeline();
            if (tl.Count > 0)
            {
                sb.Append("## Chronos — The Timeline\n\n| When | Event | Era | Who | Where |\n|---|---|---|---|---|\n");
                foreach (var e in tl)
                    sb.Append("| ").Append(ChronosView.Fmt(e.Num("when", 0))).Append(" | **").Append(e.Name).Append("** | ").Append(m.Config.EraAt(e.Num("when", 0))?.Name ?? e.Get("era") ?? "")
                      .Append(" | ").Append(string.Join(", ", e.List("who"))).Append(" | ").Append(string.Join(", ", e.List("where"))).Append(" |\n");
                sb.Append('\n');
                foreach (var e in tl.Where(x => x.Sections.Any(s => s.Text.Trim() != ""))) BibleEntry(sb, m, e);
            }
            var books = m.Books();
            if (books.Count > 0)
            {
                sb.Append("## Libri — The Books\n\n");
                foreach (var b in books)
                {
                    sb.Append("### ").Append(b.Num("number", 0) > 0 ? "Book " + b.Num("number") + ": " : "").Append(b.Name).Append("\n\n");
                    foreach (var s in b.Sections.Where(x => x.Text.Trim() != "")) sb.Append("**").Append(s.Title).Append(".** ").Append(s.Text.Trim()).Append("\n\n");
                    foreach (var c in m.Chapters(b))
                    {
                        sb.Append("#### ").Append(c.Num("number", 0) > 0 ? c.Num("number") + ". " : "").Append(c.Name).Append("\n\n");
                        var syn = c.Text("Synopsis").Trim(); if (syn != "") sb.Append(syn).Append("\n\n");
                        foreach (var s in m.Scenes(c))
                        {
                            sb.Append("- **").Append(s.Name).Append("**");
                            var facts = new[] { s.Get("pov") is string p && p != "" ? "POV " + p : null, s.Get("where"), s.Get("tension") is string t && t != "" ? "tension " + t : null }.Where(x => x != null);
                            if (facts.Any()) sb.Append(" (").Append(string.Join(" · ", facts)).Append(')');
                            var beats = s.Text("Beats").Trim().Replace("\n", " "); if (beats != "") sb.Append(": ").Append(beats.Length > 400 ? beats.Substring(0, 400) + "..." : beats);
                            sb.Append('\n');
                        }
                        sb.Append('\n');
                    }
                }
            }
            var scraps = m.Of(Kind.Scrap).OrderBy(x => x.Name).ToList();
            if (scraps.Count > 0)
            {
                sb.Append("## Scripta — Notes\n\n");
                foreach (var e in scraps) BibleEntry(sb, m, e);
            }
            return sb.ToString();
        }

        private static void BibleEntry(StringBuilder sb, Mythos m, Entry e)
        {
            sb.Append("### ").Append(e.Name);
            if (e.Get("epithet") is string ep && ep != "") sb.Append(" — *").Append(ep).Append('*');
            sb.Append("\n\n");
            var facts = Schema.Fields(e.Kind).Where(f => f.Type is not (FieldType.Image or FieldType.Color or FieldType.Bonds) && f.Key != "epithet" && !string.IsNullOrWhiteSpace(e.Get(f.Key))).ToList();
            // the short facts as one dense line per group (who · looks · mind...), easier to read than a long table
            foreach (var grp in facts.GroupBy(f => f.Group))
                sb.Append(string.Join("  ·  ", grp.Select(f => "**" + f.Label + ":** " + (f.Type == FieldType.Refs ? string.Join(", ", e.List(f.Key)) : e.Get(f.Key))))).Append("\n\n");
            var bonds = e.Bonds();
            if (bonds.Count > 0) sb.Append("**Bonds:** ").Append(string.Join(" · ", bonds.Select(b => b.Type + " of " + b.To + " (" + b.Strength + ")"))).Append("\n\n");
            if (!string.IsNullOrWhiteSpace(e.Lead)) sb.Append(e.Lead.Trim()).Append("\n\n");
            foreach (var s in e.Sections.Where(x => x.Text.Trim() != "" && x.Title != "Draft"))
                sb.Append("**").Append(s.Title).Append("**\n\n").Append(DemoteHeadings(s.Text.Trim())).Append("\n\n");
        }

        private static string DemoteHeadings(string s) => string.Join("\n", s.Split('\n').Select(l => l.StartsWith("#") ? "###" + l : l));
        private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();

        private void ExportBible(string md)
        {
            try
            {
                var dir = System.IO.Path.Combine(_wm.Project, "Exports"); Directory.CreateDirectory(dir);
                var p = System.IO.Path.Combine(dir, Cabinet.CabinetFiles.SafeName(_wm.Title + " Mythos Bible " + DateTime.Now.ToString("yyyy-MM-dd HHmm")) + ".md");
                File.WriteAllText(p, md, new UTF8Encoding(false));
                Say("THE BIBLE  //  " + p);
                OpenDoc(p);
            }
            catch (Exception ex) { Say("COULDN'T EXPORT: " + ex.Message); }
        }

        // ------------------------------------------------------------------ ASTROLABE: the world as a sky

        private FrameworkElement AstrolabeView(Entry focus)
        {
            _astro ??= new Astrolabe { Open = id => { var e = Astrolabe.Resolve(_wm, id); if (e != null) WvOpen(e); } };
            _astro.Show(_wm, focus);
            var g = new Grid();
            g.Children.Add(new Glass { Cut = 12, Brackets = true });
            if (_astro.View.Parent is Border old) old.Child = null;
            var host = new Border { Margin = new Thickness(3), Child = _astro.View, ClipToBounds = true };
            g.Children.Add(host);
            return g;
        }
    }

    /// <summary>The Weaver's mark: a slowly turning astrolabe (rings and a star), lit in the theme's colours.</summary>
    public sealed class Crest : FrameworkElement
    {
        private double _t;
        public Crest() { IsHitTestVisible = false; Cz.Tick(this, dt => { if (Visuals.Level == VisualLevel.Full) { _t += dt; InvalidateVisual(); } return true; }, 30, Pace.Ambient); }
        protected override void OnRender(DrawingContext dc)
        {
            var T = Cz.T; double w = ActualWidth, h = ActualHeight; var c = new Point(w / 2, h / 2); double r = Math.Min(w, h) / 2 - 2;
            var p1 = new Pen(T.Accent.A(0.85).Brush(), 1.4); p1.Freeze();
            var p2 = new Pen(T.Select.A(0.7).Brush(), 1.1); p2.Freeze();
            dc.DrawEllipse(null, p1, c, r, r);
            dc.PushTransform(new RotateTransform(_t * 14, c.X, c.Y));
            dc.DrawEllipse(null, p2, c, r * 0.95, r * 0.38);
            dc.Pop();
            dc.PushTransform(new RotateTransform(-_t * 9 + 60, c.X, c.Y));
            dc.DrawEllipse(null, p2, c, r * 0.95, r * 0.38);
            dc.Pop();
            for (int i = 0; i < 12; i++) { double a = i * Math.PI / 6; dc.DrawLine(p1, new Point(c.X + Math.Cos(a) * r * 0.86, c.Y + Math.Sin(a) * r * 0.86), new Point(c.X + Math.Cos(a) * r, c.Y + Math.Sin(a) * r)); }
            Wv.Star(dc, c, 3.4, T.Accent, 0.6);
            double o = _t * 0.6; Wv.Star(dc, new Point(c.X + Math.Cos(o) * r * 0.95, c.Y + Math.Sin(o) * r * 0.38), 1.8, T.Select);
        }
    }
}
