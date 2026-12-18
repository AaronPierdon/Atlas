using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Atlas.Sdk;
using Atlas.Weaver;

namespace Atlas
{
    /// <summary>Story Weaver's big views: CHRONOS (the timeline), SCAENAE (the manuscript), SYNDESMOS (the web).</summary>
    public sealed partial class HubWindow
    {
        // ------------------------------------------------------------------ CHRONOS

        private FrameworkElement ChronosPane()
        {
            var m = _wm;
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star) });
            var view = WvTip(new ChronosView { M = m, Lanes = Prefs.Value.WeaverLanes ?? "era", Open = WvOpen }, "THE TIMELINE  //  WHEEL ZOOMS WHERE THE MOUSE IS · DRAG PANS · CLICK A STAR TO OPEN IT · DOUBLE-CLICK THE SKY FOR A NEW EVENT THERE");
            ToolTipService.SetInitialShowDelay(view, 1500);
            view.NewAt = t => WvNew(Kind.Event, null, fill: e => { e.Set("when", t.ToString(CultureInfo.InvariantCulture)); if (m.Config.EraAt(t) is Era er) e.Set("era", er.Name); });
            root.Children.Add(WvPageHead("CHRONOS", "THE TIMELINE  ·  " + m.Of(Kind.Event).Count() + " EVENTS  ·  CLOCK: " + (m.Config.Clock ?? "year").ToUpperInvariant(),
                new CzButton("ERAS", ErasDialog, "\uE787", height: 30, tip: "THE AGES OF THE WORLD: BANDS ON THE TIMELINE"),
                new CzButton("FIT", () => view.Fit(), "\uE9A6", height: 30, tip: "SHOW ALL OF TIME"),
                new CzButton("NEW EVENT", () => WvNew(Kind.Event, null), "\uE710", primary: true, height: 30)));
            var lanes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 10) };
            lanes.Children.Add(Cz.Mono("LANES  ", 9.5, "CzTextDimBrush").Also(t => t.VerticalAlignment = VerticalAlignment.Center));
            void Lanes()
            {
                while (lanes.Children.Count > 1) lanes.Children.RemoveAt(1);
                foreach (var (id, label) in new[] { ("era", "ONE SKY"), ("personae", "A LANE PER LIFE"), ("loci", "A LANE PER PLACE") })
                    lanes.Children.Add(new CzButton(label, () => { view.Lanes = id; Prefs.Save(x => x.WeaverLanes = id); Lanes(); view.InvalidateVisual(); }, null, primary: view.Lanes == id, height: 26, tip: id switch { "era" => "EVERY EVENT ON ONE SKY", "personae" => "A LANE PER PERSONA OR ORDER: A LIFE READS LEFT TO RIGHT; AN EVENT THEY SHARE IS THREADED ACROSS", _ => "A LANE PER PLACE: WHAT HAPPENED WHERE" }) { Margin = new Thickness(6, 0, 0, 0) });
                lanes.Children.Add(Cz.Mono("     WHEEL ZOOMS  ·  DRAG PANS  ·  DOUBLE-CLICK THE SKY FOR A NEW EVENT THERE", 9, "CzTextFaintBrush").Also(t => t.VerticalAlignment = VerticalAlignment.Center));
            }
            Lanes();
            Grid.SetRow(lanes, 1); root.Children.Add(lanes);
            var frame = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            frame.Children.Add(new Glass { Cut = 12, Brackets = true, Tint = Wv.KindColor(Kind.Event) });
            view.Margin = new Thickness(6, 8, 6, 6);
            frame.Children.Add(view);
            Grid.SetRow(frame, 2); root.Children.Add(frame);
            // the list under it: every event in order, as a table to read
            var list = new StackPanel();
            foreach (var e in m.Timeline())
            {
                var r = new Grid { Margin = new Thickness(0, 0, 0, 4), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
                r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
                r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
                r.ColumnDefinitions.Add(new ColumnDefinition());
                r.Children.Add(Cz.Mono(ChronosView.Fmt(e.Num("when", 0)) + (e.Num("span", 0) > 0 ? " +" + ChronosView.Fmt(e.Num("span", 0)) : ""), 10, "CzTextDimBrush"));
                var dot = new StarDot(m.Find(e.List("who").FirstOrDefault(), Kind.Persona, Kind.Ordo) is Entry p ? Wv.Of(p) : Wv.Of(e), 2.5 + e.Num("weight", 50) / 40) { Width = 16, Height = 16 };
                Grid.SetColumn(dot, 1); r.Children.Add(dot);
                var n = Cz.Text(e.Name, 12.5); Grid.SetColumn(n, 2); r.Children.Add(n);
                var who = Cz.Mono(string.Join(" · ", e.List("who").Concat(e.List("where").Select(x => "@" + x))).ToUpperInvariant(), 9, "CzTextFaintBrush"); who.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(who, 3); r.Children.Add(who);
                r.MouseLeftButtonUp += (s, a) => WvOpen(e);
                WvTip(r, e.Name.ToUpperInvariant() + "  ·  " + ChronosView.Fmt(e.Num("when", 0)) + (m.Config.EraAt(e.Num("when", 0)) is Era er2 ? "  ·  " + er2.Name.ToUpperInvariant() : "") + "\n" + e.Blurb + "\n\nCLICK TO OPEN");
                list.Children.Add(r);
            }
            if (list.Children.Count == 0) list.Children.Add(Para("NO EVENTS YET", 11.5, "CzTextFaintBrush"));
            var listPanel = WvPanel("IN ORDER", m.Config.Eras.Count + " ERAS", WvScroll(list), Wv.KindColor(Kind.Event));
            Grid.SetRow(listPanel, 3); root.Children.Add(listPanel);
            return root;
        }

        /// <summary>The eras: named spans of the clock, drawn as bands.</summary>
        private void ErasDialog()
        {
            var m = _wm;
            var d = Dialog("The eras of " + m.Title, 860, () => _dialogEsc?.Invoke()); _dialogEsc = d.Close;
            d.Body.Children.Add(Para("Each era is a span on the story's clock (" + (m.Config.Clock ?? "year") + "). Events take the era they fall in."));
            var rows = new StackPanel(); d.Body.Children.Add(rows);
            var edits = new List<(TextBox name, TextBox from, TextBox to)>();
            void Add(Era e)
            {
                var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
                g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
                var (r1, n) = Field("Name (The Age of Glass)", e?.Name ?? "", 34); r1.Margin = new Thickness(0, 0, 8, 0);
                var (r2, f) = Field("From", e != null ? ChronosView.Fmt(e.From).Replace(",", "") : "", 34); r2.Margin = new Thickness(0, 0, 8, 0); Grid.SetColumn(r2, 1);
                var (r3, t) = Field("To", e != null ? ChronosView.Fmt(e.To).Replace(",", "") : "", 34); r3.Margin = new Thickness(0); Grid.SetColumn(r3, 2);
                g.Children.Add(r1); g.Children.Add(r2); g.Children.Add(r3);
                rows.Children.Add(g); edits.Add((n, f, t));
            }
            foreach (var e in m.Config.Eras.OrderBy(x => x.From)) Add(e);
            Add(null);
            d.Buttons.Children.Add(Btn("ANOTHER", () => Add(null), "\uE710"));
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("SAVE", () =>
            {
                var list = new List<Era>(); int i = 0;
                foreach (var (n, f, t) in edits)
                {
                    if (n.Text.Trim() == "") continue;
                    double.TryParse(f.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var a);
                    double.TryParse(t.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var b);
                    var old = m.Config.Eras.FirstOrDefault(x => x.Name == n.Text.Trim());
                    list.Add(new Era { Name = n.Text.Trim(), From = Math.Min(a, b), To = Math.Max(a, b), Color = old?.Color ?? Wv.Hex(Wv.Cycle(i)) }); i++;
                }
                m.Config.Eras = list.OrderBy(x => x.From).ToList();
                try { m.Config.Save(m.Root); } catch (Exception ex) { Say("COULDN'T SAVE: " + ex.Message); }
                d.Close(); WvGo(_wvView, _wvEntry, false);
            }, primary: true));
        }

        // ------------------------------------------------------------------ SCAENAE: the manuscript

        private Entry _wvBook;

        private FrameworkElement ScaenaeView(Entry book)
        {
            var m = _wm;
            var books = m.Books();
            book ??= _wvBook != null && books.Contains(_wvBook) ? _wvBook : books.FirstOrDefault();
            _wvBook = book;
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.Children.Add(WvPageHead("SCAENAE", "THE MANUSCRIPT  ·  BOOKS · CHAPTERS · SCENES",
                new CzButton("BOOK", () => WvNew(Kind.Book, null, fill: b => b.Set("number", (books.Count + 1).ToString())), "\uE710", height: 30, tip: "A NEW BOOK"),
                new CzButton("CHAPTER", () => NewChapter(book), "\uE710", height: 30, tip: "A NEW CHAPTER IN THIS BOOK"),
                new CzButton("SCENE", () => NewScene(book, null), "\uE710", primary: true, height: 30, tip: "A NEW SCENE AT THE END OF THIS BOOK")));
            var cols = new Grid();
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            cols.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetRow(cols, 1); root.Children.Add(cols);

            // the shelf: every book
            var shelf = new StackPanel();
            int bi = 0;
            foreach (var b in books)
            {
                var c = Prefs.Hex(b.Get("color")) ?? Wv.Cycle(bi); bi++;
                var g = new Grid { Height = 64, Margin = new Thickness(0, 0, 0, 8), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                var glass = new Glass { Cut = 8, Tint = c, Lit = b == book ? 0.9 : 0, Brackets = b == book };
                g.Children.Add(glass);
                var sp = new StackPanel { Margin = new Thickness(14, 9, 10, 6) };
                sp.Children.Add(Cz.Mono(b.Num("number", 0) > 0 ? "BOOK " + b.Num("number") : "BOOK", 9, "CzTextFaintBrush"));
                sp.Children.Add(Cz.Text(b.Name, 13.5, b == book ? "CzSelectBrush" : "CzTextBrush", "CzFontHead", FontWeights.SemiBold));
                sp.Children.Add(Cz.Mono(m.WordsOf(b).ToString("#,0") + " WORDS  ·  " + (b.Get("status") ?? "seed").ToUpperInvariant(), 8.5, "CzTextDimBrush"));
                g.Children.Add(sp);
                g.MouseEnter += (s, a) => { if (b != book) glass.Lit = 0.5; };
                g.MouseLeave += (s, a) => { if (b != book) glass.Lit = 0; };
                g.MouseLeftButtonUp += (s, a) => { _wvBook = b; WvGo("scaenae", null, false); };
                WvTip(g, b.Name.ToUpperInvariant() + "  //  " + (b.Text("Logline").Trim() == "" ? "SHOW THIS BOOK'S CHAPTERS AND SCENES" : b.Text("Logline").Trim()));
                shelf.Children.Add(g);
            }
            var loose = m.Chapters(null).Count + m.Scenes(null).Count;
            if (loose > 0) shelf.Children.Add(Para(loose + " CHAPTERS / SCENES BELONG TO NO BOOK  //  FIND THEM IN THE LIST BELOW THE BOOK", 10, "CzTextFaintBrush"));
            if (books.Count == 0) shelf.Children.Add(Para("NO BOOKS YET  //  + BOOK", 11, "CzTextFaintBrush"));
            cols.Children.Add(WvScroll(shelf));

            // the book: its tension line, then its chapters with their scenes
            var page = new StackPanel();
            if (book == null)
            {
                page.Children.Add(Para("Start with a book: its logline and synopsis, then chapters and scenes. Every scene has its beats and its draft (the prose), its cast, place and tension, and the Muse and the Chorus can draft with you.", 13, "CzTextDimBrush"));
            }
            else
            {
                var bc = Prefs.Hex(book.Get("color")) ?? Wv.Cycle(books.IndexOf(book));
                var head = new StackPanel();
                var log = Cz.Text(string.IsNullOrWhiteSpace(book.Text("Logline")) ? "No logline yet." : book.Text("Logline").Trim(), 14, string.IsNullOrWhiteSpace(book.Text("Logline")) ? "CzTextFaintBrush" : "CzTextBrush");
                log.TextWrapping = TextWrapping.Wrap; log.TextTrimming = TextTrimming.None; head.Children.Add(log);
                var tl = new TensionLine { Tint = bc, Open = WvOpen, Margin = new Thickness(0, 10, 0, 0), ToolTip = "THE BOOK'S TENSION: A STAR PER SCENE IN READING ORDER, HIGH = TIGHT. CLICK A STAR TO OPEN THE SCENE; SET TENSION IN EACH SCENE.", Points = m.ScenesOf(book).Select(s => (s, s.Num("tension", 50), m.Find(s.Get("chapter"), Kind.Chapter)?.Name ?? "")).ToList() };
                head.Children.Add(tl);
                page.Children.Add(WvPanel(book.Name, (book.Get("status") ?? "seed") + "  ·  " + m.Chapters(book).Count + " chapters  ·  " + m.ScenesOf(book).Count + " scenes  ·  " + m.WordsOf(book).ToString("#,0") + " words" + (book.Num("target", 0) > 0 ? " of " + book.Num("target", 0).ToString("#,0") : ""),
                    head, bc, right: new CzButton("OPEN THE BOOK", () => WvOpen(book), "\uE8A5", height: 24)));
                foreach (var ch in m.Chapters(book)) page.Children.Add(ChapterPanel(ch, book, bc));
                if (m.Chapters(book).Count == 0) page.Children.Add(Para("NO CHAPTERS YET  //  + CHAPTER", 11, "CzTextFaintBrush"));
            }
            var orphans = m.Scenes(null);
            if (orphans.Count > 0)
            {
                var w = new WrapPanel();
                foreach (var s in orphans) w.Children.Add(SceneCard(s, Cz.T.TextDim));
                page.Children.Add(WvPanel("SCENES IN NO CHAPTER", "GIVE THEM A CHAPTER IN THEIR SCENE PANEL", w));
            }
            var ps = WvScroll(page); Grid.SetColumn(ps, 2); cols.Children.Add(ps);
            return root;
        }

        private FrameworkElement ChapterPanel(Entry ch, Entry book, Color c)
        {
            var m = _wm;
            var body = new StackPanel();
            var syn = ch.Text("Synopsis").Trim();
            if (syn != "") { var t = Cz.Text(syn, 12.5, "CzTextDimBrush"); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; t.Margin = new Thickness(0, 0, 0, 10); t.MaxHeight = 60; body.Children.Add(t); }
            var w = new WrapPanel();
            foreach (var s in m.Scenes(ch)) w.Children.Add(SceneCard(s, c));
            var add = new CzButton("+ SCENE", () => NewScene(book, ch), null, height: 26) { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0) };
            w.Children.Add(add);
            body.Children.Add(w);
            var words = m.Scenes(ch).Sum(s => Mythos.CountWords(s.Text("Draft")));
            return WvPanel((ch.Num("number", 0) > 0 ? ch.Num("number") + "  ·  " : "") + ch.Name, (ch.Get("pov") is string p && p != "" ? "POV " + p + "  ·  " : "") + words.ToString("#,0") + " words", body, c,
                right: new CzButton(null, () => WvOpen(ch), "\uE70F", height: 24, tip: "OPEN THE CHAPTER"));
        }

        /// <summary>A scene on the board: its name, POV and place, a status light, words drafted, its tension as a bar.</summary>
        private FrameworkElement SceneCard(Entry s, Color c)
        {
            var g = new Grid { Width = 210, Height = 86, Margin = new Thickness(0, 0, 10, 10), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            var glass = new Glass { Cut = 7, Tint = c, Brackets = false }; g.Children.Add(glass);
            var sp = new StackPanel { Margin = new Thickness(12, 8, 10, 6) };
            var top = new DockPanel();
            var status = (s.Get("status") ?? "seed").ToLowerInvariant();
            var led = new Led(status is "done" or "polish" ? Cz.T.Ok : status is "draft" or "revise" ? Cz.T.Select : Cz.T.TextFaint, 7) { Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = status.ToUpperInvariant() };
            DockPanel.SetDock(led, Dock.Left); top.Children.Add(led);
            top.Children.Add(Cz.Text((s.Num("number", 0) > 0 ? s.Num("number") + ". " : "") + s.Name, 12.5, "CzTextBrush", "CzFontHead", FontWeights.SemiBold));
            sp.Children.Add(top);
            sp.Children.Add(Cz.Mono(string.Join("  ·  ", new[] { s.Get("pov"), s.Get("where") }.Where(x => !string.IsNullOrWhiteSpace(x))).ToUpperInvariant(), 8.5, "CzTextFaintBrush"));
            sp.Children.Add(Cz.Mono(Mythos.CountWords(s.Text("Draft")).ToString("#,0") + " WORDS" + (s.Get("mood") is string md && md != "" ? "  ·  " + md.ToUpperInvariant() : ""), 8.5, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 2, 0, 4)));
            sp.Children.Add(new WSlider(s.Num("tension", 0), null) { Tint = c, IsHitTestVisible = false, Height = 10 });
            g.Children.Add(sp);
            g.MouseEnter += (a, b) => glass.Lit = 0.7; g.MouseLeave += (a, b) => glass.Lit = 0;
            g.MouseLeftButtonUp += (a, b) => WvOpen(s);
            WvTip(g, s.Name.ToUpperInvariant() + "  ·  " + status.ToUpperInvariant() + "\nPOV " + (s.Get("pov") ?? "—") + "  ·  " + (s.Get("where") ?? "nowhere yet") + "  ·  TENSION " + (s.Get("tension") ?? "—") + "\n" + (s.Text("Beats").Trim() is string bt && bt != "" ? bt : "No beats yet.") + "\n\nCLICK TO WRITE IT");
            return g;
        }

        private void NewChapter(Entry book)
        {
            if (book == null) { Say("MAKE A BOOK FIRST"); return; }
            int n = _wm.Chapters(book).Count + 1;
            WvNew(Kind.Chapter, "Chapter " + n + (book.Num("number", 0) > 0 ? " (Book " + book.Num("number") + ")" : ""), fill: c => { c.Set("book", book.Name); c.Set("number", n.ToString()); c.Set("status", "seed"); });
        }

        private void NewScene(Entry book, Entry chapter)
        {
            if (chapter == null && book != null) chapter = _wm.Chapters(book).LastOrDefault();
            if (chapter == null) { if (book == null) { Say("MAKE A BOOK FIRST"); return; } NewChapter(book); return; }
            int n = _wm.Scenes(chapter).Count + 1;
            WvNew(Kind.Scene, null, fill: s => { s.Set("chapter", chapter.Name); s.Set("number", n.ToString()); s.Set("status", "seed"); s.Set("tension", "50"); if (chapter.Get("pov") is string p && p != "") s.Set("pov", p); });
        }

        // ------------------------------------------------------------------ SYNDESMOS: the web of bonds

        private FrameworkElement SyndesmosView()
        {
            var m = _wm;
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            var bonds = m.Of(Kind.Persona).Sum(p => p.Bonds().Count);
            root.Children.Add(WvPageHead("SYNDESMOS", "WHO IS BOUND TO WHOM  ·  " + bonds + " BONDS",
                new CzButton("ON THE SKY", () => WvGo("astrolabe", null), "\uE81E", height: 30, tip: "THE WEB AS A 3D SKY (ASTROLABE → WEB)")));
            var cols = new Grid();
            cols.ColumnDefinitions.Add(new ColumnDefinition());
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });
            Grid.SetRow(cols, 1); root.Children.Add(cols);
            var web = WvTip(new WebMatrix { M = m, Open = WvOpen, Margin = new Thickness(6) }, "ROWS BOND TO COLUMNS: A CELL GLOWS IN THE BOND'S COLOUR, BRIGHTER WHEN STRONGER; A RING COUNTS THE SCENES THEY SHARE. HOVER A CELL TO READ BOTH SIDES; CLICK A NAME TO OPEN IT.");
            ToolTipService.SetInitialShowDelay(web, 2000);
            web.Refresh();
            var frame = new Grid();
            frame.Children.Add(new Glass { Cut = 12, Brackets = true, Tint = Cz.T.Select });
            frame.Children.Add(WvScroll(web).Also(s => { s.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto; s.Margin = new Thickness(10); }));
            cols.Children.Add(frame);
            // the strongest ties, read out; and the lonely ones
            var side = new StackPanel();
            var ties = m.Of(Kind.Persona).SelectMany(p => p.Bonds().Select(b => (p, b))).OrderByDescending(x => x.b.Strength).Take(14).ToList();
            var tl = new StackPanel();
            foreach (var (p, b) in ties)
            {
                var r = new DockPanel { Margin = new Thickness(0, 0, 0, 6), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                var st = Cz.Mono(b.Strength.ToString(), 9.5, "CzTextDimBrush"); DockPanel.SetDock(st, Dock.Right); r.Children.Add(st);
                var dot = new StarDot(Wv.Bond(b.Type), 3) { Width = 14, Height = 14, Margin = new Thickness(0, 0, 6, 0) }; DockPanel.SetDock(dot, Dock.Left); r.Children.Add(dot);
                r.Children.Add(Cz.Text(p.Name + "  →  " + b.Type + "  →  " + b.To, 12));
                r.MouseLeftButtonUp += (s, a) => WvOpen(p);
                WvTip(r, p.Name.ToUpperInvariant() + " IS " + b.Type.ToUpperInvariant() + " TO " + b.To.ToUpperInvariant() + " (" + b.Strength + ")  //  CLICK TO OPEN " + p.Name.ToUpperInvariant());
                tl.Children.Add(r);
            }
            if (ties.Count == 0) tl.Children.Add(Para("NO BONDS YET  //  A PERSONA'S WEB PANEL ADDS THEM (OR THE DEMIURGE DOES)", 11, "CzTextFaintBrush"));
            side.Children.Add(WvPanel("THE STRONGEST TIES", null, tl, Cz.T.Select));
            var lonely = m.Of(Kind.Persona).Where(p => p.Bonds().Count == 0 && !m.Of(Kind.Persona).Any(o => o.Bonds().Any(b => b.To.Trim().ToLowerInvariant() == p.Key))).ToList();
            if (lonely.Count > 0)
            {
                var lw = new WrapPanel();
                foreach (var p in lonely) { var c = new Chip(24) { Margin = new Thickness(0, 0, 6, 6), Click = _ => WvOpen(p) }; c.Set(p.Name.ToUpperInvariant(), Tone.Warn, false, "NO ONE IS BOUND TO THEM YET"); lw.Children.Add(c); }
                side.Children.Add(WvPanel("UNBOUND", "NO TIES EITHER WAY", lw, Cz.T.Warn));
            }
            var sc = WvScroll(side); Grid.SetColumn(sc, 2); cols.Children.Add(sc);
            return root;
        }
    }
}
