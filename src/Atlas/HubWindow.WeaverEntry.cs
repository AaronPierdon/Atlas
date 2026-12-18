using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Atlas.Sdk;
using Atlas.Weaver;

namespace Atlas
{
    /// <summary>
    /// Story Weaver: one entry open. Its name, its short facts (grouped: who, looks, mind, web...), then its sections, each
    /// a Glyph page; on the right its threads (what it points at, what points at it) and the Moirai, who write with it.
    /// Everything saves as you go.
    /// </summary>
    public sealed partial class HubWindow
    {
        private StackPanel _wvGenOut;
        private CancellationTokenSource _wvGenCts;

        private FrameworkElement EntryView(Entry e)
        {
            var m = _wm; var T = Cz.T; var tint = Wv.Of(e);
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360) });

            var main = new StackPanel();
            // the name, big; its kind; back
            var top = new DockPanel { Margin = new Thickness(4, 0, 0, 6) };
            var back = new CzButton(null, WvBackStep, "\uE72B", height: 30, tip: "BACK  //  ESC") { Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(back, Dock.Left); top.Children.Add(back);
            var kindChip = new Chip(24) { VerticalAlignment = VerticalAlignment.Center, Click = _ => WvGo(RailOf(e.Kind), null) };
            kindChip.Set(Schema.Names(e.Kind).title + "  ·  " + Schema.Singular(e.Kind).ToUpperInvariant(), Tone.Accent, false, "ALL " + Schema.Names(e.Kind).plain);
            DockPanel.SetDock(kindChip, Dock.Right); top.Children.Add(kindChip);
            var (nrow, nbox) = WvLine(e.Name, "Name", 26, 50, "CzFontHead");
            nbox.FontWeight = FontWeights.SemiBold;
            nbox.Foreground = tint.Mix(T.Text, 0.55).Brush();
            WvTip(nrow, "ITS NAME  //  RENAME IT HERE (ENTER): ITS FILE AND EVERY REFERENCE TO IT FOLLOW");
            nbox.LostKeyboardFocus += (s, a) => RenameEntry(e, nbox.Text);
            nbox.KeyDown += (s, a) => { if (a.Key == Key.Enter) { RenameEntry(e, nbox.Text); Keyboard.ClearFocus(); } };
            top.Children.Add(nrow);
            main.Children.Add(top);

            // a line that says what it is (the lead), as a Glyph page
            var leadFrame = TextFrame(e.Lead, e, "lead", 84, tint, out _wvLead, "THE GIST  //  A LINE OR TWO", null, WvSectionHelp("lead"));
            main.Children.Add(leadFrame);

            // the facts, grouped into panels that flow
            var groups = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            foreach (var grp in Schema.Fields(e.Kind).GroupBy(f => f.Group))
                groups.Children.Add(FieldGroup(e, grp.Key, grp.ToList(), tint));
            main.Children.Add(groups);

            // the sections
            foreach (var sec in e.Sections.ToList()) main.Children.Add(SectionBox(e, sec, tint));
            var addSec = new CzButton("+ SECTION", () => AddSection(e), "\uE710", height: 28, tip: "ANOTHER PART OF THIS ENTRY (A ## HEADING IN ITS FILE)") { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 30) };
            main.Children.Add(addSec);
            var left = WvScroll(main);
            grid.Children.Add(left);

            // the right: the Moirai and the threads
            var side = new StackPanel();
            side.Children.Add(MoiraiPanel(e, tint));
            _wvGenOut = new StackPanel();
            side.Children.Add(_wvGenOut);
            side.Children.Add(ThreadsPanel(e));
            var info = new StackPanel();
            info.Children.Add(Cz.Mono(e.Words.ToString("#,0") + " WORDS  ·  CHANGED " + Cz.Ago(e.Changed), 9.5, "CzTextDimBrush"));
            var path = Cz.Mono(e.Path ?? "", 9, "CzTextFaintBrush"); path.TextWrapping = TextWrapping.Wrap; path.Margin = new Thickness(0, 4, 0, 8);
            info.Children.Add(path);
            var fileRow = new WrapPanel();
            fileRow.Children.Add(new CzButton("OPEN IN GLYPH", () => { WvFlush(); if (e.Path != null) OpenDoc(e.Path); }, "\uE8A5", height: 26, tip: "THE WHOLE NOTE, AS ITS FILE") { Margin = new Thickness(0, 0, 6, 6) });
            fileRow.Children.Add(new CzButton("ON THE SKY", () => { WvFlush(); WvGo("astrolabe", null); _astro?.Focus(Astrolabe.IdOf(e)); }, "\uE81E", height: 26) { Margin = new Thickness(0, 0, 6, 6) });
            fileRow.Children.Add(new CzButton("RELOAD", WvReload, "\uE72C", height: 26, tip: "READ IT AGAIN FROM DISK (CHANGED ELSEWHERE)") { Margin = new Thickness(0, 0, 6, 6) });
            info.Children.Add(fileRow);
            side.Children.Add(WvPanel("THE FILE", null, info, tip: "WHERE THIS ENTRY LIVES: A MARKDOWN NOTE YOU CAN OPEN ANYWHERE"));
            var sideScroll = WvScroll(side); Grid.SetColumn(sideScroll, 2);
            grid.Children.Add(sideScroll);
            if (_wvSaved != null) { _wvSaved.Text = "✓  SAVED"; _wvSaved.SetResourceReference(TextBlock.ForegroundProperty, "CzTextFaintBrush"); }
            return grid;
        }

        private void RenameEntry(Entry e, string name)
        {
            name = (name ?? "").Trim();
            if (name == "" || name == e.Name) return;
            WvFlush();
            try
            {
                var changed = _wm.Rename(e, name);
                Say("RENAMED  //  " + e.Name.ToUpperInvariant() + (changed.Count > 1 ? "  ·  " + (changed.Count - 1) + " REFERENCES FOLLOWED" : ""));
                WvHead();
            }
            catch (Exception ex) { Say("COULDN'T RENAME: " + ex.Message); }
        }

        /// <summary>A framed Glyph box with a title row (and an optional ✦ that asks the Muse for this text).</summary>
        private Grid TextFrame(string text, Entry e, string section, double height, Color tint, out WText box, string title, Action weave, string help = null)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(height) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            var head = new DockPanel { Margin = new Thickness(2, 0, 0, 4) };
            if (weave != null)
            {
                var w = new CzButton("WEAVE", weave, "\uE945", height: 22, tip: "THE MUSE WRITES THIS (WITH THE WORLD AS CANON)  //  NOTHING CHANGES UNTIL YOU ACCEPT");
                DockPanel.SetDock(w, Dock.Right); head.Children.Add(w);
            }
            var words = Cz.Mono(Mythos.CountWords(text) + " W", 9, "CzTextFaintBrush"); words.Margin = new Thickness(0, 0, 10, 0); words.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(words, Dock.Right); head.Children.Add(words);
            var t = Cz.Mono(title.ToUpperInvariant(), 10, "CzAccentBrush"); t.Foreground = tint.Mix(Cz.T.Text, 0.3).Brush(); t.VerticalAlignment = VerticalAlignment.Center;
            help ??= WvSectionHelp(title);
            WvTip(t, help + "\n\nA Glyph page: lists, tables and pictures work; the tool bar shows while you write. Drag the line under the box to resize it.");
            WvTip(words, "WORDS IN IT WHEN OPENED (UPDATES ON SAVE)");
            head.Children.Add(t);
            g.Children.Add(head);
            var frame = new Grid();
            frame.Children.Add(new Glass { Cut = 9, Tint = tint, Brackets = false });
            WvTip(frame, help); ToolTipService.SetInitialShowDelay(frame, 1600); ToolTipService.SetShowsToolTipOnKeyboardFocus(frame, false);
            var wt = new WText(text, e.Path ?? System.IO.Path.Combine(_wm.Root, "entry.md"), compact: true);
            wt.Changed += () => { WvTouch(); };
            var host = new ContentControl { Content = wt.View, Margin = new Thickness(8, 4, 6, 4), Focusable = false };
            frame.Children.Add(host);
            Grid.SetRow(frame, 1); g.Children.Add(frame);
            // drag the bottom edge to make it taller
            var grip = WvTip(new Rectangle { Height = 6, Cursor = Cursors.SizeNS, Fill = Brushes.Transparent, Margin = new Thickness(40, 0, 40, 0) }, "DRAG TO MAKE THE BOX TALLER OR SHORTER");
            var gripLine = new Rectangle { Height = 2, Width = 46, IsHitTestVisible = false, Opacity = 0.5 }; gripLine.SetResourceReference(Shape.FillProperty, "CzLineBrush");
            Grid.SetRow(grip, 2); Grid.SetRow(gripLine, 2); g.Children.Add(gripLine); g.Children.Add(grip);
            double startH = 0, startY = 0;
            grip.MouseLeftButtonDown += (s, a) => { startH = g.RowDefinitions[1].ActualHeight; startY = a.GetPosition(g).Y; grip.CaptureMouse(); a.Handled = true; };
            grip.MouseMove += (s, a) => { if (grip.IsMouseCaptured) g.RowDefinitions[1].Height = new GridLength(Math.Clamp(startH + a.GetPosition(g).Y - startY, 60, 1600)); };
            grip.MouseLeftButtonUp += (s, a) => grip.ReleaseMouseCapture();
            wt.Changed += () => words.Text = "●";
            box = wt;
            return g;
        }

        private FrameworkElement SectionBox(Entry e, Section sec, Color tint)
        {
            var text = sec.Text ?? "";
            int lines = text.Split('\n').Sum(l => 1 + l.Length / 95);
            lines += (text.Length - text.Replace("![", "").Length) / 2 * 16;   // a picture is about sixteen lines tall
            double h = sec.Title == "Draft" ? Math.Clamp(lines * 22 + 90, 460, 1100) : Math.Clamp(lines * 22 + 56, 130, 520);
            string title = sec.Title;
            var frame = TextFrame(text, e, title, h, tint, out var box, title, () => MuseSection(e, title));
            _wvBoxes.Add((title, box));
            return frame;
        }

        private void AddSection(Entry e)
        {
            var d = Dialog("A new section", 700, () => _dialogEsc?.Invoke()); _dialogEsc = d.Close;
            var sugg = new[] { "Secrets", "Relationships", "Quotes", "Timeline", "Inventory", "Abilities", "Wounds", "Notes", "Research", "Open Questions" }.Where(x => e.Section(x) == null);
            var (row, box) = Field("Its title"); d.Body.Children.Add(row);
            var wrap = new WrapPanel();
            foreach (var s in sugg) { var c = new Chip(26) { Margin = new Thickness(0, 0, 8, 8), Click = _ => box.Text = s }; c.Set(s.ToUpperInvariant(), Tone.Dim, false, null); wrap.Children.Add(c); }
            d.Body.Children.Add(wrap);
            void Go()
            {
                var t = box.Text.Trim(); if (t == "" || e.Section(t) != null) { d.Close(); return; }
                WvFlush(); e.Sections.Add(new Section { Title = t }); _wvPending = true; WvFlush();
                d.Close(); WvGo("entry", e, false);
            }
            box.KeyDown += (s, a) => { if (a.Key == Key.Enter) Go(); };
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("ADD", Go, primary: true));
            Dispatcher.BeginInvoke(new Action(() => box.Focus()), DispatcherPriority.Input);
        }

        // ------------------------------------------------------------------ the facts

        private static string GroupTitle(Kind k, string g) => g switch
        {
            "who" => k == Kind.Persona ? "IDENTITY" : "WHO", "looks" => "LOOKS", "mind" => "MIND  ·  BEHAVIOUR PROFILE", "web" => "THE WEB", "where" => "THE PLACE",
            "what" => "THE THING", "when" => "WHEN", "book" => "THE BOOK", "chapter" => "THE CHAPTER", "scene" => "THE SCENE", "note" => "THE NOTE", _ => g.ToUpperInvariant(),
        };

        private FrameworkElement FieldGroup(Entry e, string group, List<FieldDef> fields, Color tint)
        {
            var body = new StackPanel();
            double width = group is "mind" or "web" or "scene" or "when" ? 470 : 360;
            if (group == "mind" && e.Kind == Kind.Persona)
            {
                var radar = new Radar { Height = 200, Tint = tint, Margin = new Thickness(0, 0, 0, 6) };
                void Shape() => radar.Axes = new[] { "openness", "discipline", "warmth", "boldness", "honesty", "volatility" }.Select(k => (k, e.Num(k, 50))).ToArray();
                Shape();
                body.Children.Add(radar);
                foreach (var f in fields) body.Children.Add(FieldRow(e, f, tint, () => { Shape(); radar.InvalidateVisual(); }));
            }
            else foreach (var f in fields) body.Children.Add(FieldRow(e, f, tint, null));
            var p = WvPanel(GroupTitle(e.Kind, group), null, body, tint, new Thickness(0, 0, 12, 12), tip: group switch
            {
                "who" => "WHO OR WHAT IT IS, AND WHERE IT BELONGS", "looks" => "HOW THEY LOOK: SHORT, EXACT WORDS", "mind" => "THE BEHAVIOUR PROFILE: SIX TRAITS (0–100) DRAWN AS A RADAR, AND THE MOOD NOW. THE CHORUS AND DEMIURGE READ THEM.",
                "web" => "ITS TIES: BONDS TO OTHERS, AND ITS STAR'S COLOUR ON THE ASTROLABE", "when" => "WHEN IT HAPPENS ON THE STORY'S CLOCK, AND HOW MUCH IT MATTERS", "scene" => "THE SCENE'S PLACE IN THE BOOK, ITS CAST, WHERE AND WHEN, AND ITS TENSION",
                _ => "ITS SHORT FACTS (THEY LIVE IN THE FILE'S FRONT MATTER)",
            });
            p.Width = width; p.VerticalAlignment = VerticalAlignment.Top;
            return p;
        }

        /// <summary>One fact: a label on the left, its editor on the right.</summary>
        private FrameworkElement FieldRow(Entry e, FieldDef f, Color tint, Action changed)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 6), MinHeight = 28 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            var label = Cz.Mono(f.Label.ToUpperInvariant(), 9.5, "CzTextDimBrush"); label.VerticalAlignment = f.Type is FieldType.Bonds or FieldType.Refs or FieldType.Image ? VerticalAlignment.Top : VerticalAlignment.Center; label.Margin = new Thickness(0, 6, 6, 0);
            var help = WvFieldHelp(e.Kind, f);
            WvTip(label, help);
            row.Children.Add(label);
            FrameworkElement ed = f.Type switch
            {
                FieldType.Text => TextEd(e, f, changed),
                FieldType.Number => TextEd(e, f, changed, number: true),
                FieldType.Choice => ChoiceEd(e, f, changed),
                FieldType.Slider => SliderEd(e, f, tint, changed),
                FieldType.Ref => RefEd(e, f, changed),
                FieldType.Refs => RefsEd(e, f, changed),
                FieldType.Bonds => BondsEd(e, f, changed),
                FieldType.Color => ColorEd(e, f, changed),
                FieldType.Image => ImageEd(e, f, changed),
                _ => TextEd(e, f, changed),
            };
            if (ed.ToolTip == null && f.Type is FieldType.Text or FieldType.Number or FieldType.Slider) WvTip(ed, help);
            Grid.SetColumn(ed, 1); row.Children.Add(ed);
            return row;
        }

        private void SetField(Entry e, string key, string value, Action changed)
        {
            e.Set(key, value);
            WvTouch(); changed?.Invoke();
        }

        private FrameworkElement TextEd(Entry e, FieldDef f, Action changed, bool number = false)
        {
            var v = e.Get(f.Key) ?? "";
            var (row, box) = WvLine(v, f.Tip ?? "", 12.5, 30);
            box.LostKeyboardFocus += (s, a) =>
            {
                var t = box.Text.Trim();
                if (number && t != "" && !double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) { box.Text = e.Get(f.Key) ?? ""; Say(f.Label.ToUpperInvariant() + " TAKES A NUMBER"); return; }
                if (t != (e.Get(f.Key) ?? "")) SetField(e, f.Key, t, changed);
            };
            box.KeyDown += (s, a) => { if (a.Key == Key.Enter) Keyboard.ClearFocus(); };
            return row;
        }

        private FrameworkElement ChoiceEd(Entry e, FieldDef f, Action changed)
        {
            var opts = f.Key == "era" ? _wm.Config.Eras.Select(x => x.Name).ToArray() : f.Options;
            var cur = e.Get(f.Key);
            var b = new CzButton(string.IsNullOrWhiteSpace(cur) ? "—" : cur.ToUpperInvariant(), null, "\uE70D", height: 28, tip: "CLICK TO CHOOSE  //  " + WvFieldHelp(e.Kind, f)) { HorizontalAlignment = HorizontalAlignment.Left };
            b.Click = () =>
            {
                var items = opts.Select(o => new CzMenu.Item { Text = o.ToUpperInvariant(), Check = string.Equals(o, e.Get(f.Key), StringComparison.OrdinalIgnoreCase), Click = () => { SetField(e, f.Key, o, changed); b.SetLabel(o.ToUpperInvariant()); } }).ToList();
                items.Add(new CzMenu.Item { Separator = true });
                items.Add(new CzMenu.Item { Text = "CLEAR", Click = () => { SetField(e, f.Key, null, changed); b.SetLabel("—"); } });
                if (f.Key == "era") items.Add(new CzMenu.Item { Text = "EDIT THE ERAS...", Click = () => ErasDialog() });
                new CzMenu().Show(b, f.Label.ToUpperInvariant(), items);
            };
            return b;
        }

        private FrameworkElement SliderEd(Entry e, FieldDef f, Color tint, Action changed)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            double v = e.Num(f.Key, double.NaN);
            var num = Cz.Mono(double.IsNaN(v) ? "—" : ((int)v).ToString(), 10, "CzTextDimBrush"); num.HorizontalAlignment = HorizontalAlignment.Right; num.VerticalAlignment = VerticalAlignment.Center;
            var s = new WSlider(double.IsNaN(v) ? 50 : v, null) { Tint = tint, VerticalAlignment = VerticalAlignment.Center, Opacity = double.IsNaN(v) ? 0.45 : 1, ToolTip = f.Tip };
            s.Changed = n => { s.Opacity = 1; num.Text = n.ToString(); SetField(e, f.Key, n.ToString(), changed); };
            g.Children.Add(s); Grid.SetColumn(num, 1); g.Children.Add(num);
            return g;
        }

        private FrameworkElement RefEd(Entry e, FieldDef f, Action changed)
        {
            var wrap = new WrapPanel();
            void Fill()
            {
                wrap.Children.Clear();
                var name = e.Get(f.Key);
                var target = _wm.Find(name, f.To);
                if (!string.IsNullOrWhiteSpace(name))
                {
                    var c = new Chip(26) { Margin = new Thickness(0, 0, 6, 0) };
                    c.Set(name.ToUpperInvariant(), target != null ? KindTone(target.Kind) : Tone.Faint, false, target != null ? "OPEN  //  RIGHT-CLICK TO CHANGE" : "NOT IN THE WORLD YET  //  CLICK TO MAKE IT");
                    c.Click = _ => { if (target != null) WvOpen(target); else { var n = WvNew(f.To[0], name, open: false); if (n != null) WvOpen(n); } };
                    c.RightClick = _ => Pick();
                    wrap.Children.Add(c);
                }
                wrap.Children.Add(new CzButton(string.IsNullOrWhiteSpace(name) ? "CHOOSE" : null, Pick, string.IsNullOrWhiteSpace(name) ? "\uE710" : "\uE70F", height: 26, tip: "PICK " + string.Join(" OR ", f.To.Select(Schema.Singular)).ToUpperInvariant()));
            }
            void Pick() => WvPick(f.Label, _wm.Of(f.To).Where(x => x != e), x => { SetField(e, f.Key, x.Name, changed); Fill(); }, f.To[0], () => { SetField(e, f.Key, null, changed); Fill(); });
            Fill();
            return wrap;
        }

        private static Tone KindTone(Kind k) => k switch { Kind.Persona => Tone.Accent, Kind.Locus => Tone.Select, Kind.Ordo => Tone.Warn, Kind.Relic => Tone.Ok, Kind.Event => Tone.Danger, _ => Tone.Dim };

        private FrameworkElement RefsEd(Entry e, FieldDef f, Action changed)
        {
            var wrap = new WrapPanel();
            void Fill()
            {
                wrap.Children.Clear();
                foreach (var name in e.List(f.Key))
                {
                    var target = _wm.Find(name, f.To);
                    var c = new Chip(24) { Margin = new Thickness(0, 0, 6, 6) };
                    c.Set(name.ToUpperInvariant(), target != null ? KindTone(target.Kind) : Tone.Faint, false, "OPEN  //  RIGHT-CLICK TO TAKE IT OFF");
                    c.Click = _ => { if (target != null) WvOpen(target); };
                    c.RightClick = _ => { SetFieldList(e, f.Key, e.List(f.Key).Where(x => !x.Equals(name, StringComparison.OrdinalIgnoreCase)), changed); Fill(); };
                    wrap.Children.Add(c);
                }
                wrap.Children.Add(new CzButton(null, () => WvPick(f.Label, _wm.Of(f.To).Where(x => x != e && !e.List(f.Key).Any(n => n.Equals(x.Name, StringComparison.OrdinalIgnoreCase))),
                    x => { var l = e.List(f.Key); l.Add(x.Name); SetFieldList(e, f.Key, l, changed); Fill(); }, f.To[0]), "\uE710", height: 24, tip: "ADD") { Margin = new Thickness(0, 0, 0, 6) });
            }
            Fill();
            return wrap;
        }

        private void SetFieldList(Entry e, string key, IEnumerable<string> items, Action changed) { e.SetList(key, items); WvTouch(); changed?.Invoke(); }

        /// <summary>Bonds: who to, what kind, how strong. A bond is one-way (rivals can see it differently); MIRROR writes
        /// the other side too.</summary>
        private FrameworkElement BondsEd(Entry e, FieldDef f, Action changed)
        {
            var sp = new StackPanel();
            void Fill()
            {
                sp.Children.Clear();
                var bonds = e.Bonds();
                foreach (var b in bonds)
                {
                    var target = _wm.Find(b.To, f.To);
                    var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(118) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
                    row.ColumnDefinitions.Add(new ColumnDefinition());
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var c = new Chip(24); c.Set(b.To.ToUpperInvariant(), target != null ? KindTone(target.Kind) : Tone.Faint, false, "OPEN");
                    c.Click = _ => { if (target != null) WvOpen(target); };
                    row.Children.Add(c);
                    var type = new CzButton(b.Type.ToUpperInvariant(), null, null, height: 24) { Margin = new Thickness(6, 0, 6, 0) };
                    var bb = b;
                    type.Click = () => new CzMenu().Show(type, "BOND", Schema.Bonds.Select(t => new CzMenu.Item { Text = t.ToUpperInvariant(), Check = t == bb.Type, Click = () => { bb.Type = t; SaveBonds(); } }));
                    Grid.SetColumn(type, 1); row.Children.Add(type);
                    var s = new WSlider(b.Strength, n => { bb.Strength = n; SaveBonds(); }) { Tint = Wv.Bond(b.Type), VerticalAlignment = VerticalAlignment.Center, ToolTip = "HOW STRONG" };
                    Grid.SetColumn(s, 2); row.Children.Add(s);
                    var tools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 0) };
                    if (target != null && !target.Bonds().Any(x => x.To.Equals(e.Name, StringComparison.OrdinalIgnoreCase)))
                        tools.Children.Add(new CzButton(null, () => { var l = target.Bonds(); l.Add(new Bond { To = e.Name, Type = Mirror(bb.Type), Strength = bb.Strength }); target.SetBonds(l); WvSaveOther(target); Fill(); Say("MIRRORED  //  " + target.Name.ToUpperInvariant()); }, "\uE8EE", height: 24, tip: "MIRROR: WRITE THE BOND ON " + b.To.ToUpperInvariant() + "'S SIDE TOO"));
                    tools.Children.Add(new CzButton(null, () => { bonds.Remove(bb); SaveBonds(); }, "\uE711", height: 24, tip: "CUT THIS BOND"));
                    Grid.SetColumn(tools, 3); row.Children.Add(tools);
                    sp.Children.Add(row);
                    void SaveBonds() { e.SetBonds(bonds); WvTouch(); changed?.Invoke(); Fill(); }
                }
                sp.Children.Add(new CzButton("ADD A BOND", () => WvPick("Bond with", _wm.Of(f.To).Where(x => x != e && !e.Bonds().Any(b => b.To.Equals(x.Name, StringComparison.OrdinalIgnoreCase))),
                    x => { var l = e.Bonds(); l.Add(new Bond { To = x.Name, Type = "ally", Strength = 50 }); e.SetBonds(l); WvTouch(); changed?.Invoke(); Fill(); }, f.To[0]), "\uE710", height: 26) { HorizontalAlignment = HorizontalAlignment.Left });
            }
            Fill();
            return sp;
        }

        private static string Mirror(string t) => t switch { "mentor" => "student", "student" => "mentor", "master" => "servant", "servant" => "master", "creator" => "mystery", _ => t };

        private FrameworkElement ColorEd(Entry e, FieldDef f, Action changed)
        {
            var T = Cz.T; var wrap = new WrapPanel();
            var swatches = new[] { T.Accent, T.Select, T.Warn, T.Ok, T.Danger, T.Text, T.Accent.Mix(T.Select, 0.5), T.Warn.Mix(T.Danger, 0.5), T.Select.Mix(T.Danger, 0.5) };
            foreach (var c in swatches)
            {
                var hex = Wv.Hex(c);
                var dot = new Grid { Width = 24, Height = 24, Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = hex, Margin = new Thickness(0, 0, 4, 4) };
                dot.Children.Add(new StarDot(c, string.Equals(e.Get(f.Key), hex, StringComparison.OrdinalIgnoreCase) ? 6 : 4));
                dot.MouseLeftButtonUp += (s, a) => { SetField(e, f.Key, hex, changed); Say("ITS STAR IS " + hex); };
                wrap.Children.Add(dot);
            }
            wrap.Children.Add(new CzButton("KIND'S", () => SetField(e, f.Key, null, changed), null, height: 24, tip: "THE COLOUR OF ITS KIND (FOLLOWS THE THEME)"));
            return wrap;
        }

        private FrameworkElement ImageEd(Entry e, FieldDef f, Action changed)
        {
            var sp = new StackPanel();
            void Fill()
            {
                sp.Children.Clear();
                var rel = e.Get(f.Key);
                var full = rel == null ? null : System.IO.Path.IsPathRooted(rel) ? rel : System.IO.Path.Combine(_wm.Root, rel);
                if (full != null && File.Exists(full))
                {
                    try
                    {
                        var bmp = new BitmapImage(); bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.DecodePixelWidth = 320; bmp.UriSource = new Uri(full); bmp.EndInit(); bmp.Freeze();
                        var img = new Image { Source = bmp, MaxHeight = 220, HorizontalAlignment = HorizontalAlignment.Left, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 0, 6), Cursor = Cursors.Hand };
                        img.MouseLeftButtonUp += (s, a) => Launch.Shell(full, null);
                        sp.Children.Add(img);
                    }
                    catch { }
                }
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(new CzButton(rel == null ? "CHOOSE A PICTURE" : "CHANGE", () => PickImage(e, f, () => { changed?.Invoke(); Fill(); }), "\uEB9F", height: 26) { Margin = new Thickness(0, 0, 6, 0) });
                if (rel != null) row.Children.Add(new CzButton(null, () => { SetField(e, f.Key, null, changed); Fill(); }, "\uE711", height: 26, tip: "TAKE IT OFF (THE PICTURE STAYS IN IMAGES)"));
                sp.Children.Add(row);
            }
            Fill();
            return sp;
        }

        /// <summary>A picture for an entry: copied into the Mythos's Images folder (never moved, never overwriting), linked by its path there.</summary>
        private void PickImage(Entry e, FieldDef f, Action done)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = "A picture for " + e.Name, Filter = "Pictures|*.png;*.jpg;*.jpeg;*.webp;*.gif;*.bmp" };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                var dir = System.IO.Path.Combine(_wm.Root, "Images"); Directory.CreateDirectory(dir);
                string dest = dlg.FileName;
                if (!dest.StartsWith(_wm.Root, StringComparison.OrdinalIgnoreCase))
                {
                    var name = System.IO.Path.GetFileNameWithoutExtension(dlg.FileName); var ext = System.IO.Path.GetExtension(dlg.FileName);
                    dest = System.IO.Path.Combine(dir, name + ext);
                    for (int i = 2; File.Exists(dest); i++) dest = System.IO.Path.Combine(dir, name + " " + i + ext);
                    File.Copy(dlg.FileName, dest);
                }
                var rel = System.IO.Path.GetRelativePath(_wm.Root, dest).Replace('\\', '/');
                e.Set(f.Key, rel); WvTouch(); done();
            }
            catch (Exception ex) { Say("COULDN'T BRING THE PICTURE IN: " + ex.Message); }
        }

        // ------------------------------------------------------------------ threads

        private FrameworkElement ThreadsPanel(Entry e)
        {
            var sp = new StackPanel();
            var outs = _wm.Links(e); var ins = _wm.Backlinks(e);
            void Row((Entry x, string how) t, bool? incoming)
            {
                var r = new DockPanel { Margin = new Thickness(0, 0, 0, 5), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                var how = Cz.Mono((incoming == null ? "⇄ " : incoming == true ? "← " : "→ ") + t.how.ToUpperInvariant(), 9, "CzTextFaintBrush"); how.Width = 112; how.ToolTip = t.how.ToUpperInvariant(); DockPanel.SetDock(how, Dock.Left); r.Children.Add(how);
                var dot = new StarDot(Wv.Of(t.x), 3) { Width = 14, Height = 14, Margin = new Thickness(0, 0, 6, 0) }; DockPanel.SetDock(dot, Dock.Left); r.Children.Add(dot);
                var kind = Cz.Mono(Schema.Singular(t.x.Kind).ToUpperInvariant(), 8.5, "CzTextFaintBrush"); kind.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(kind, Dock.Right); r.Children.Add(kind);
                var n = Cz.Text(t.x.Name, 12.5); r.Children.Add(n);
                r.MouseEnter += (s, a) => n.SetResourceReference(TextBlock.ForegroundProperty, "CzSelectBrush");
                r.MouseLeave += (s, a) => n.SetResourceReference(TextBlock.ForegroundProperty, "CzTextBrush");
                r.MouseLeftButtonUp += (s, a) => WvOpen(t.x);
                WvTip(r, (incoming == null ? "BOTH WAYS" : incoming == true ? "IT POINTS HERE" : "THIS POINTS AT IT") + "  ·  " + t.how.ToUpperInvariant() + "\n" + t.x.Name.ToUpperInvariant() + ": " + t.x.Blurb + "\n\nCLICK TO OPEN");
                sp.Children.Add(r);
            }
            // one row per entry, every way it's tied (POV · CAST, RIVAL ⇄)
            foreach (var g in outs.Select(t => (t.to, t.how, inc: false)).Concat(ins.Select(t => (to: t.from, t.how, inc: true))).GroupBy(t => t.to).OrderBy(g => g.Key.Kind).ThenBy(g => g.Key.Name))
            {
                bool both = g.Any(x => x.inc) && g.Any(x => !x.inc);
                var how = string.Join(" · ", g.Select(x => x.how.ToLowerInvariant()).Distinct());
                Row((g.Key, how), both ? (bool?)null : g.First().inc);
            }
            if (e.Kind == Kind.Persona)
            {
                var scenes = _wm.Of(Kind.Scene).Where(s => s.List("who").Any(n => n.Trim().ToLowerInvariant() == e.Key) || (s.Get("pov") ?? "").Trim().ToLowerInvariant() == e.Key).ToList();
                if (scenes.Count > 0) sp.Children.Add(Cz.Mono("IN " + scenes.Count + " SCENES  ·  POV IN " + scenes.Count(s => (s.Get("pov") ?? "").Trim().ToLowerInvariant() == e.Key), 9.5, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 6, 0, 0)));
            }
            if (sp.Children.Count == 0) sp.Children.Add(Para("NO THREADS YET  //  LINK IT TO A PLACE, A PERSONA, AN EVENT", 11, "CzTextFaintBrush"));
            return WvPanel("THREADS", outs.Count + " OUT  ·  " + ins.Count + " IN", sp, Cz.T.Select, tip: "EVERY LINK: → WHAT THIS POINTS AT  ·  ← WHAT POINTS HERE  ·  ⇄ BOTH");
        }

        // ------------------------------------------------------------------ the Moirai, beside an entry

        private FrameworkElement MoiraiPanel(Entry e, Color tint)
        {
            var sp = new StackPanel();
            void Gen(string gen, string label, string tip, Action go)
            {
                var r = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                var set = new CzButton(null, () => MoiraiSettings(gen), "\uE713", height: 28, tip: Moirai.NameOf(gen) + "'S SETTINGS"); DockPanel.SetDock(set, Dock.Right); set.Margin = new Thickness(6, 0, 0, 0); r.Children.Add(set);
                r.Children.Add(new CzButton(label, go, "\uE945", height: 28, tip: tip) { HorizontalAlignment = HorizontalAlignment.Stretch });
                sp.Children.Add(r);
            }
            switch (e.Kind)
            {
                case Kind.Persona:
                    Gen("demiurge", "DEMIURGE  ·  FORGE THE PROFILE", "FILLS WHAT'S EMPTY: LOOKS, MIND, VOICE, HISTORY, BONDS (FROM THE WORLD)", () => DemiurgeFill(e, false));
                    Gen("chorus", "CHORUS  ·  HEAR THEM TALK", "DIALOGUE WITH OTHERS, IN CHARACTER AND IN MOOD", () => ChorusDialog(new List<Entry> { e }, null, null));
                    break;
                case Kind.Scene:
                    Gen("muse", "MUSE  ·  DRAFT FROM THE BEATS", "THE SCENE AS PROSE, FROM ITS BEATS, CAST AND PLACE", () => MuseSection(e, "Draft"));
                    Gen("chorus", "CHORUS  ·  THIS SCENE'S DIALOGUE", "THE CAST TALKS THROUGH THE BEATS", () => ChorusDialog(e.List("who").Select(n => _wm.Find(n, Kind.Persona)).Where(x => x != null).ToList(), _wm.Find(e.Get("where"), Kind.Locus), e));
                    break;
                case Kind.Locus:
                    Gen("muse", "MUSE  ·  DESCRIBE THE PLACE", "LAND, SKY, PEOPLES", () => MuseSection(e, e.Section("Land & Sky") != null ? "Land & Sky" : e.Sections.FirstOrDefault()?.Title ?? "Overview"));
                    Gen("demiurge", "DEMIURGE  ·  WHO LIVES HERE", "A NEW PERSONA WHO BELONGS TO THIS PLACE", () => DemiurgeNew(home: e));
                    break;
                case Kind.Ordo:
                    Gen("demiurge", "DEMIURGE  ·  A MEMBER", "A NEW PERSONA OF THIS ORDER", () => DemiurgeNew(ordo: e));
                    Gen("muse", "MUSE  ·  ITS CREED", "WHAT THEY BELIEVE AND HOW THEY ACT", () => MuseSection(e, e.Sections.FirstOrDefault()?.Title ?? "Creed"));
                    break;
                default:
                    var first = e.Sections.FirstOrDefault(s => s.Text.Trim() == "")?.Title ?? e.Sections.FirstOrDefault()?.Title ?? "Text";
                    Gen("muse", "MUSE  ·  WRITE " + first.ToUpperInvariant(), "THE FIRST EMPTY SECTION, FROM THE WORLD", () => MuseSection(e, first));
                    break;
            }
            Gen("onomastes", "ONOMASTES  ·  NAMES", "NEW NAMES FOR IT (OFFLINE ONES AT ONCE, THE MODEL'S AFTER)", () => NamesDialog(e.Kind, e));
            return WvPanel("MOIRAI", "THEY WRITE WITH YOU", sp, Cz.T.Warn, tip: "THE GENERATORS FOR THIS KIND OF ENTRY. THEY READ THE WORLD AS CANON; NOTHING CHANGES UNTIL YOU ACCEPT. ⚙ = EACH ONE'S SETTINGS.");
        }

        /// <summary>Run a generator: the output shows beside the entry (thinking, then the text), with its own buttons.</summary>
        private async Task<string> RunGen(string gen, string system, string user, bool json, string what)
        {
            _wvGenCts?.Cancel();
            var cts = _wvGenCts = new CancellationTokenSource();
            var s = _wm.Config.For(gen);
            ShowGen(gen, what, null, null, busy: true);
            try
            {
                var text = await Task.Run(() => Moirai.Ask(s, system, user, json, cts.Token));
                if (cts.IsCancellationRequested) return null;
                return text;
            }
            catch (OperationCanceledException) { return null; }
            catch (Exception ex)
            {
                if (cts.IsCancellationRequested) return null;
                ShowGen(gen, what, "THE MODEL DIDN'T ANSWER: " + ex.Message, null, busy: false, error: true);
                return null;
            }
        }

        /// <summary>The output card: what it made, and what to do with it.</summary>
        private void ShowGen(string gen, string what, string text, List<(string label, Action act, bool primary)> actions, bool busy = false, bool error = false)
        {
            if (_wvGenOut == null) return;
            _wvGenOut.Children.Clear();
            var sp = new StackPanel();
            if (busy)
            {
                var line = Cz.Mono("", 10.5, "CzWarnBrush"); Decode.Play(line, "THE " + Moirai.NameOf(gen) + " IS WEAVING...", 0, 0.6);
                sp.Children.Add(line);
                sp.Children.Add(new Loom { Height = 22, Margin = new Thickness(0, 8, 0, 6) });
                sp.Children.Add(new CzButton("STOP", () => { _wvGenCts?.Cancel(); _wvGenOut.Children.Clear(); }, "\uE71A", height: 26) { HorizontalAlignment = HorizontalAlignment.Left });
            }
            else
            {
                var t = Cz.Text(text ?? "", 12.5, error ? "CzWarnBrush" : "CzTextBrush"); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None;
                WvTip(t, error ? "WHAT WENT WRONG  //  ⚙ ON THE GENERATOR TO PICK ANOTHER MODEL" : "WHAT IT WROTE  //  NOTHING IS SAVED UNTIL YOU PICK A BUTTON BELOW");
                var box = new ScrollViewer { Content = t, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
                sp.Children.Add(box);
                var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
                foreach (var (label, act, primary) in actions ?? new List<(string, Action, bool)>())
                    row.Children.Add(new CzButton(label, () => { act(); }, null, primary: primary, height: 28) { Margin = new Thickness(0, 0, 6, 6) });
                row.Children.Add(new CzButton("COPY", () => { try { Clipboard.SetText(text ?? ""); Say("COPIED"); } catch { } }, "\uE8C8", height: 28) { Margin = new Thickness(0, 0, 6, 6) });
                row.Children.Add(new CzButton("DISCARD", () => _wvGenOut.Children.Clear(), "\uE711", height: 28) { Margin = new Thickness(0, 0, 6, 6) });
                sp.Children.Add(row);
            }
            _wvGenOut.Children.Add(WvPanel(Moirai.NameOf(gen), what, sp, error ? Cz.T.Danger : Cz.T.Warn));
        }

        /// <summary>DEMIURGE on an entry: a profile from the model, laid on (empty fields only, or everything on REPLACE).</summary>
        private async void DemiurgeFill(Entry e, bool overwrite, string ask = null)
        {
            WvFlush();
            var s = _wm.Config.For("demiurge");
            var json = await RunGen("demiurge", Moirai.DemiurgeSystem(s), Moirai.DemiurgeUser(_wm, e, s, ask), true, e.Name.ToUpperInvariant());
            if (json == null || _wvEntry != e) return;
            try
            {
                var preview = Moirai.Pretty(json);
                var probe = Mythos.Parse(Mythos.Format(e)); probe.Path = e.Path;
                var changes = Moirai.ApplyPersona(_wm, probe, json, overwrite);
                var lines = string.Join("\n", changes.Select(c => "· " + c.ToUpperInvariant()));
                ShowGen("demiurge", e.Name.ToUpperInvariant(), (changes.Count == 0 ? "NOTHING NEW (EVERYTHING IS FILLED IN)  //  REPLACE OVERWRITES\n\n" : "WOULD FILL:\n" + lines + "\n\n") + preview, new List<(string, Action, bool)>
                {
                    ("ACCEPT", () => { Moirai.ApplyPersona(_wm, e, json, false); _wvPending = true; WvFlush(); WvGo("entry", e, false); Say("FORGED  //  " + e.Name.ToUpperInvariant()); }, true),
                    ("REPLACE ALL", () => { Moirai.ApplyPersona(_wm, e, json, true); _wvPending = true; WvFlush(); WvGo("entry", e, false); }, false),
                    ("AGAIN", () => DemiurgeFill(e, overwrite, ask), false),
                });
            }
            catch (Exception ex) { ShowGen("demiurge", e.Name.ToUpperInvariant(), "THE MODEL'S ANSWER WASN'T A PROFILE (" + ex.Message + ")\n\n" + json, new List<(string, Action, bool)> { ("AGAIN", () => DemiurgeFill(e, overwrite, ask), true) }, error: true); }
        }

        /// <summary>DEMIURGE: a new persona, optionally from a place or an order, with a prompt for what you want.</summary>
        private void DemiurgeNew(Entry home = null, Entry ordo = null)
        {
            var d = Dialog("Demiurge  ·  a new persona", 860, () => _dialogEsc?.Invoke()); _dialogEsc = d.Close;
            d.Body.Children.Add(Para("Describe who you need, or leave it empty and let the world decide. The Demiurge reads the world as canon and fills every part of the profile: identity, looks, mind and moods, voice, history and bonds."));
            var (r1, ask) = Field("a smuggler who owes the SAR a debt; quiet, funny, afraid of open sky", "", 64);
            ask.TextWrapping = TextWrapping.Wrap; ask.AcceptsReturn = true; ask.VerticalContentAlignment = VerticalAlignment.Top; ask.Margin = new Thickness(14, 8, 12, 8);
            d.Body.Children.Add(r1);
            var roleRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) }; string role = null;
            foreach (var r in Schema.Roles)
            {
                var c = new Chip(24) { Margin = new Thickness(0, 0, 6, 6) }; c.Set(r.ToUpperInvariant(), Tone.Dim, false, null);
                c.Click = x => { role = role == r ? null : r; foreach (Chip o in roleRow.Children) o.Set(((string)o.Tag).ToUpperInvariant(), (string)o.Tag == role ? Tone.Select : Tone.Dim, false, null); };
                c.Tag = r; roleRow.Children.Add(c);
            }
            d.Body.Children.Add(Caption("Role (optional)")); d.Body.Children.Add(roleRow);
            if (home != null) d.Body.Children.Add(Para("HOME: " + home.Name.ToUpperInvariant(), 11, "CzTextDimBrush"));
            if (ordo != null) d.Body.Children.Add(Para("ORDER: " + ordo.Name.ToUpperInvariant(), 11, "CzTextDimBrush"));
            d.Buttons.Children.Add(Btn("SETTINGS", () => { d.Close(); MoiraiSettings("demiurge"); }, "\uE713"));
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("FORGE", () =>
            {
                d.Close();
                var e = WvNew(Kind.Persona, null, open: false, fill: x =>
                {
                    if (role != null) x.Set("role", role);
                    if (home != null) x.Set("home", home.Name);
                    if (ordo != null) x.Set("ordo", ordo.Name);
                });
                if (e == null) return;
                WvOpen(e);
                var words = ask.Text.Trim() + (role != null ? " Role: " + role + "." : "") + (home != null ? " They live in " + home.Name + "." : "") + (ordo != null ? " They belong to " + ordo.Name + "." : "");
                ForgeNew(e, words);
            }, "\uE945", primary: true));
            Dispatcher.BeginInvoke(new Action(() => ask.Focus()), DispatcherPriority.Input);
        }

        /// <summary>A just-made persona: the profile goes straight on (there's nothing to keep), the name too.</summary>
        private async void ForgeNew(Entry e, string ask)
        {
            var s = _wm.Config.For("demiurge");
            var json = await RunGen("demiurge", Moirai.DemiurgeSystem(s), Moirai.DemiurgeUser(_wm, e, s, ask), true, "A NEW PERSONA");
            if (json == null) return;
            try
            {
                var oldName = e.Name;
                var changes = Moirai.ApplyPersona(_wm, e, json, true);
                var newName = e.Name;
                if (newName != oldName) { e.Name = oldName; _wm.Save(e); _wm.Rename(e, newName); }
                else _wm.Save(e);
                if (_wvEntry == e || _wvView == "entry") WvGo("entry", e, false);
                Say("FORGED  //  " + e.Name.ToUpperInvariant() + "  ·  " + changes.Count + " PARTS");
            }
            catch (Exception ex) { ShowGen("demiurge", "A NEW PERSONA", "THE MODEL'S ANSWER WASN'T A PROFILE (" + ex.Message + ")\n\n" + json, new List<(string, Action, bool)> { ("AGAIN", () => ForgeNew(e, ask), true) }, error: true); }
        }

        /// <summary>MUSE: one section, written with the world as canon.</summary>
        private async void MuseSection(Entry e, string section, string ask = null)
        {
            WvFlush();
            var s = _wm.Config.For("muse");
            var text = await RunGen("muse", Moirai.MuseSystem(s), Moirai.MuseUser(_wm, e, section, ask, s), false, section.ToUpperInvariant());
            if (text == null || _wvEntry != e) return;
            ShowGen("muse", section.ToUpperInvariant(), text, new List<(string, Action, bool)>
            {
                ("REPLACE", () => { WvFlush(); e.SetText(section, text); _wvPending = true; WvFlush(); WvGo("entry", e, false); }, true),
                ("APPEND", () => { WvFlush(); var cur = e.Text(section).TrimEnd(); e.SetText(section, (cur == "" ? "" : cur + "\n\n") + text); _wvPending = true; WvFlush(); WvGo("entry", e, false); }, false),
                ("AGAIN", () => MuseSection(e, section, ask), false),
            });
        }

        /// <summary>CHORUS: pick the cast, the place, the situation and the mood; dialogue comes back to keep in a scene or a note.</summary>
        private void ChorusDialog(List<Entry> cast, Entry place, Entry scene)
        {
            cast = cast.Where(x => x != null).Distinct().ToList();
            var d = Dialog("Chorus  ·  dialogue", 900, () => _dialogEsc?.Invoke()); _dialogEsc = d.Close;
            var castWrap = new WrapPanel();
            void FillCast()
            {
                castWrap.Children.Clear();
                foreach (var c in cast.ToList())
                {
                    var chip = new Chip(26) { Margin = new Thickness(0, 0, 6, 6) }; chip.Set(c.Name.ToUpperInvariant() + (c.Get("mood") is string md && md != "" ? "  ·  " + md.ToUpperInvariant() : ""), Tone.Accent, false, "RIGHT-CLICK TO TAKE THEM OUT");
                    chip.RightClick = _ => { cast.Remove(c); FillCast(); };
                    castWrap.Children.Add(chip);
                }
                castWrap.Children.Add(new CzButton("ADD", () => { _dialogEsc = null; PickInto(); }, "\uE710", height: 26));
            }
            void PickInto()
            {
                // a picker over the dialog would replace it: keep the cast and come back
                var keepPlace = place; var keepScene = scene;
                d.Close();
                WvPick("Who else speaks?", _wm.Of(Kind.Persona).Where(x => !cast.Contains(x)), x => { cast.Add(x); ChorusDialog(cast, keepPlace, keepScene); });
            }
            FillCast();
            d.Body.Children.Add(Caption("The voices")); d.Body.Children.Add(castWrap);
            d.Body.Children.Add(Caption("Where" + (place != null ? ": " + place.Name : " (optional, a place's name)")));
            var (r0, where) = Field("The Glass Sea, a bar on Hollow Moon...", place?.Name ?? ""); d.Body.Children.Add(r0);
            d.Body.Children.Add(Caption("The situation"));
            var (r1, sit) = Field(scene != null ? "(the scene's beats are used)" : "They meet after the battle; one of them knows who betrayed the fleet", "", 64);
            sit.TextWrapping = TextWrapping.Wrap; sit.AcceptsReturn = true; sit.VerticalContentAlignment = VerticalAlignment.Top; sit.Margin = new Thickness(14, 8, 12, 8);
            d.Body.Children.Add(r1);
            var moodRow = new WrapPanel(); string mood = scene?.Get("mood");
            foreach (var mo in new[] { "tense", "tender", "hostile", "playful", "grieving", "conspiratorial", "formal", "desperate", "flirtatious", "cold" })
            {
                var c = new Chip(24) { Margin = new Thickness(0, 0, 6, 6), Tag = mo }; c.Set(mo.ToUpperInvariant(), mo == mood ? Tone.Select : Tone.Dim, false, null);
                c.Click = x => { mood = mood == mo ? null : mo; foreach (Chip o in moodRow.Children) o.Set(((string)o.Tag).ToUpperInvariant(), (string)o.Tag == mood ? Tone.Select : Tone.Dim, false, null); };
                moodRow.Children.Add(c);
            }
            d.Body.Children.Add(Caption("Mood of the exchange")); d.Body.Children.Add(moodRow);
            d.Buttons.Children.Add(Btn("SETTINGS", () => { d.Close(); MoiraiSettings("chorus"); }, "\uE713"));
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("SPEAK", async () =>
            {
                if (cast.Count == 0) { Say("PICK AT LEAST ONE VOICE"); return; }
                d.Close();
                var pl = place ?? _wm.Find(where.Text.Trim(), Kind.Locus);
                var s = _wm.Config.For("chorus");
                var host = _wvEntry;
                var text = await RunGen("chorus", Moirai.ChorusSystem(s), Moirai.ChorusUser(_wm, cast, pl, sit.Text, mood, scene, s), false, string.Join(" · ", cast.Select(c => c.Name)).ToUpperInvariant());
                if (text == null || _wvEntry != host) return;
                var acts = new List<(string, Action, bool)>();
                if (scene != null) acts.Add(("ADD TO THE DRAFT", () => { WvFlush(); var cur = scene.Text("Draft").TrimEnd(); scene.SetText("Draft", (cur == "" ? "" : cur + "\n\n") + text); WvSaveOther(scene); if (_wvEntry == scene) WvGo("entry", scene, false); }, true));
                acts.Add(("KEEP AS A NOTE", () =>
                {
                    var n = WvNew(Kind.Scrap, "Dialogue · " + string.Join(", ", cast.Select(c => c.Name)), open: false, fill: x => { x.Set("type", "quote"); x.SetList("about", cast.Select(c => c.Name)); x.SetText("Text", text); });
                    if (n != null) Say("KEPT IN SCRIPTA  //  " + n.Name.ToUpperInvariant());
                }, scene == null));
                acts.Add(("AGAIN", () => ChorusDialog(cast, place, scene), false));
                ShowGen("chorus", string.Join(" · ", cast.Select(c => c.Name)).ToUpperInvariant(), text, acts);
                if (_wvGenOut == null || _wvView != "entry") { var dd = Dialog("Chorus", 900, () => _dialogEsc?.Invoke()); _dialogEsc = dd.Close; dd.Body.Children.Add(Para(text, 13, "CzTextBrush")); dd.Buttons.Children.Add(Btn("CLOSE", dd.Close, primary: true)); }
            }, "\uE945", primary: true));
        }

        /// <summary>ONOMASTES: names, offline at once (Greek, Latin, star-born), the model's on ASK THE MODEL.</summary>
        private void NamesDialog(Kind k, Entry rename)
        {
            var d = Dialog("Onomastes  ·  names for a " + Schema.Singular(k), 860, () => _dialogEsc?.Invoke()); _dialogEsc = d.Close;
            var (r1, hint) = Field("What it's like (optional): a cold northern moon, a gentle healer...", ""); d.Body.Children.Add(r1);
            var wrap = new WrapPanel(); d.Body.Children.Add(wrap);
            void Show(IEnumerable<(string name, string feel)> names)
            {
                wrap.Children.Clear();
                foreach (var (name, feel) in names)
                {
                    var c = new Chip(28) { Margin = new Thickness(0, 0, 8, 8) };
                    c.Set(name.ToUpperInvariant() + "  ·  " + feel.ToUpperInvariant(), Tone.Accent, false, rename != null ? "RENAME " + rename.Name.ToUpperInvariant() + " TO THIS" : "MAKE A NEW " + Schema.Singular(k).ToUpperInvariant() + " WITH THIS NAME");
                    c.Click = _ => { d.Close(); if (rename != null) { RenameEntry(rename, name); WvGo("entry", rename, false); } else WvNew(k, name); };
                    wrap.Children.Add(c);
                }
            }
            Show(Names.Make(k, 14));
            d.Buttons.Children.Add(Btn("MORE", () => Show(Names.Make(k, 14)), "\uE72C"));
            d.Buttons.Children.Add(Btn("ASK THE MODEL", async () =>
            {
                var s = _wm.Config.For("onomastes");
                wrap.Children.Clear(); wrap.Children.Add(new Loom { Height = 22, Width = 260 });
                try
                {
                    var text = await Task.Run(() => Moirai.Ask(s, Moirai.NamesSystem(s), Moirai.NamesUser(_wm, k, hint.Text, s), false, CancellationToken.None));
                    Show(text.Split('\n').Select(l => l.Trim().TrimStart('-', '*', '•', ' ')).Where(l => l != "").Select(l =>
                    {
                        var i = l.IndexOf(" — ", StringComparison.Ordinal); if (i < 0) i = l.IndexOf(" - ", StringComparison.Ordinal);
                        return i > 0 ? (l.Substring(0, i).Trim().Trim('*'), l.Substring(i + 3).Trim()) : (l.Trim('*'), "the model's");
                    }).Where(x => x.Item1.Length is > 1 and < 40).Take(20).ToList());
                }
                catch (Exception ex) { wrap.Children.Clear(); wrap.Children.Add(Para("THE MODEL DIDN'T ANSWER: " + ex.Message, 12, "CzWarnBrush")); }
            }, "\uE945"));
            d.Buttons.Children.Add(Btn("CLOSE", d.Close, primary: true));
        }

        // ------------------------------------------------------------------ the generators' settings

        private void MoiraiSettings(string only)
        {
            if (_wm == null) { Say("OPEN A WORLD FIRST: EACH WORLD KEEPS ITS OWN GENERATOR SETTINGS"); return; }
            var d = Dialog("Moirai  ·  the generators", 980, () => _dialogEsc?.Invoke()); _dialogEsc = d.Close;
            d.Body.Children.Add(Para("Free models. LOCAL runs on this PC through Ollama (nothing leaves it). ONLINE is any OpenAI-compatible server: OpenRouter's free models (the default), Groq, LM Studio or a llama.cpp server. Each world keeps these in its Mythos (⌬ Weaver\\weaver.json); the online key stays in Atlas's own settings."));
            var edits = new List<Action>();
            foreach (var g in Moirai.Gens.Where(x => only == null || x.id == only))
            {
                var s = _wm.Config.For(g.id).Copy();
                var body = new StackPanel();
                body.Children.Add(Para(g.does, 11, "CzTextFaintBrush"));
                var prov = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
                CzButton bl = null, bo = null;
                var (er, ep) = Field("Endpoint (empty = the default)", s.Endpoint ?? ""); er.Margin = new Thickness(0, 0, 0, 6);
                var (mr, model) = Field("Model (empty = the default)", s.Model ?? ""); mr.Margin = new Thickness(0, 0, 0, 6);
                var models = new WrapPanel();
                void Prov(string p)
                {
                    s.Provider = p;
                    prov.Children.Clear();
                    bl = new CzButton("LOCAL  ·  OLLAMA", () => Prov("local"), "\uE977", primary: p == "local", height: 28) { Margin = new Thickness(0, 0, 6, 0) };
                    bo = new CzButton("ONLINE  ·  OPENAI-COMPATIBLE", () => Prov("openai"), "\uE774", primary: p == "openai", height: 28);
                    prov.Children.Add(bl); prov.Children.Add(bo);
                    models.Children.Clear();
                    var sugg = p == "local" ? new[] { Cabinet.LocalAi.Model, "qwen3:8b", "llama3.2:3b", "gemma3:4b", "mistral-nemo" } : new[] { "meta-llama/llama-3.3-70b-instruct:free", "deepseek/deepseek-chat-v3-0324:free", "google/gemma-3-27b-it:free", "mistralai/mistral-small-3.1-24b-instruct:free" };
                    foreach (var mname in sugg.Distinct()) { var c = new Chip(22) { Margin = new Thickness(0, 0, 6, 6) }; c.Set(mname.ToUpperInvariant(), Tone.Dim, false, "USE THIS MODEL"); c.Click = _ => model.Text = mname; models.Children.Add(c); }
                    if (p == "local") _ = LocalModels(models, model);
                }
                Prov(s.Provider);
                body.Children.Add(prov);
                body.Children.Add(er); body.Children.Add(mr); body.Children.Add(models);
                var grid = new Grid { Margin = new Thickness(0, 6, 0, 0) };
                grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) }); grid.ColumnDefinitions.Add(new ColumnDefinition());
                var l = new StackPanel(); var r = new StackPanel(); Grid.SetColumn(r, 2); grid.Children.Add(l); grid.Children.Add(r);
                FrameworkElement Knob(string label, double v, double min, double max, Func<double, string> fmt, Action<double> set, string tip)
                {
                    var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 8), ToolTip = tip };
                    var t = Cz.Mono(label + "  " + fmt(v), 9.5, "CzTextDimBrush"); sp.Children.Add(t);
                    var sl = new WSlider((v - min) / (max - min) * 100, null) { Margin = new Thickness(0, 4, 0, 0) };
                    sl.Changed = n => { var val = min + (max - min) * n / 100; set(val); t.Text = label + "  " + fmt(val); };
                    sp.Children.Add(sl); return sp;
                }
                l.Children.Add(Knob("TEMPERATURE", s.Temperature, 0, 2, v => v.ToString("0.00"), v => s.Temperature = Math.Round(v, 2), "LOW = STEADY, HIGH = WILD"));
                l.Children.Add(Knob("TOP P", s.TopP, 0.1, 1, v => v.ToString("0.00"), v => s.TopP = Math.Round(v, 2), "HOW WIDE THE WORD CHOICE IS"));
                r.Children.Add(Knob("MAX TOKENS", s.MaxTokens, 100, 4000, v => ((int)v).ToString(), v => s.MaxTokens = (int)v, "HOW LONG IT MAY WRITE"));
                if (g.id != "demiurge") r.Children.Add(Knob(g.id == "chorus" ? "LINES" : g.id == "onomastes" ? "NAMES" : "PARAGRAPHS", s.Length, 1, g.id == "chorus" ? 60 : 20, v => ((int)v).ToString(), v => s.Length = (int)Math.Round(v), null));
                body.Children.Add(grid);
                var canon = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 8) };
                canon.Children.Add(Cz.Mono("CANON  ", 9.5, "CzTextDimBrush").Also(t => t.VerticalAlignment = VerticalAlignment.Center));
                void Canon()
                {
                    while (canon.Children.Count > 1) canon.Children.RemoveAt(1);
                    foreach (var (id, label) in new[] { ("none", "NONE"), ("linked", "WHAT IT TOUCHES"), ("all", "THE WHOLE WORLD") })
                        canon.Children.Add(new CzButton(label, () => { s.Canon = id; Canon(); }, null, primary: s.Canon == id, height: 26) { Margin = new Thickness(6, 0, 0, 0) });
                }
                Canon(); body.Children.Add(canon);
                var (sr, style) = Field("Style: lyrical and mythic, terse noir, dry wit...", s.Style ?? ""); body.Children.Add(sr);
                edits.Add(() =>
                {
                    s.Endpoint = string.IsNullOrWhiteSpace(ep.Text) ? null : ep.Text.Trim();
                    s.Model = string.IsNullOrWhiteSpace(model.Text) ? null : model.Text.Trim();
                    s.Style = style.Text.Trim();
                    _wm.Config.Gen[g.id] = s;
                });
                d.Body.Children.Add(WvPanel(g.name, null, body, Cz.T.Warn));
            }
            // the online key (pasted by you; kept in %APPDATA%\Atlas\settings.json, never in the Mythos)
            var keyRow = new StackPanel();
            keyRow.Children.Add(Para("ONLINE KEY  //  " + (string.IsNullOrWhiteSpace(Prefs.Value.WeaverKey) ? "NONE SET" : "SET (ENDS …" + Prefs.Value.WeaverKey[^Math.Min(4, Prefs.Value.WeaverKey.Length)..] + ")"), 11, "CzTextDimBrush"));
            var pw = new PasswordBox { Height = 32, Background = Brushes.Transparent, BorderThickness = new Thickness(1), Padding = new Thickness(8, 6, 8, 4) };
            pw.SetResourceReference(Control.ForegroundProperty, "CzTextBrush"); pw.SetResourceReference(Control.BorderBrushProperty, "CzLineBrush");
            keyRow.Children.Add(pw);
            keyRow.Children.Add(Para("Paste a key here only for an online server that needs one. Local models need none.", 10.5, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(0, 6, 0, 0)));
            d.Body.Children.Add(WvPanel("THE ONLINE KEY", null, keyRow));
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("SAVE", () =>
            {
                foreach (var a in edits) a();
                if (pw.Password.Trim() != "") Prefs.Save(x => x.WeaverKey = pw.Password.Trim());
                try { _wm.Config.Save(_wm.Root); Say("THE MOIRAI ARE SET"); } catch (Exception ex) { Say("COULDN'T SAVE: " + ex.Message); }
                d.Close();
                if (_wvView == "atrium") WvGo("atrium", null, false);
            }, primary: true));
        }

        private async Task LocalModels(WrapPanel into, TextBox model)
        {
            try
            {
                var st = await Cabinet.LocalAi.Check();
                foreach (var mname in st.Models)
                {
                    if (into.Children.OfType<Chip>().Any(c => (c.ToolTip as string) == "ON THIS PC" && (string)c.Tag == mname)) continue;
                    var c = new Chip(22) { Margin = new Thickness(0, 0, 6, 6), Tag = mname }; c.Set(mname.ToUpperInvariant() + "  ✓", Tone.Ok, false, "ON THIS PC"); c.Click = _ => model.Text = mname;
                    into.Children.Insert(0, c);
                }
            }
            catch { }
        }
    }
}
