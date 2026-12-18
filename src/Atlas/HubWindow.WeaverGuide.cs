using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Atlas.Sdk;
using Atlas.Weaver;

namespace Atlas
{
    /// <summary>
    /// Story Weaver's GUIDE (F1, or GUIDE in its header): what every page and word means, and how to use it in a minute.
    /// The same words feed the hover tips, so the guide and the tips never disagree.
    /// </summary>
    public sealed partial class HubWindow
    {
        // ------------------------------------------------------------------ the words

        /// <summary>Each page of the rail: its plain name and what it's for.</summary>
        internal static readonly Dictionary<string, string> WvViewHelp = new Dictionary<string, string>
        {
            ["cosmos"] = "COSMOS — your worlds. Every Literature project in The Lab is a world; one not woven yet asks first, then gets a Mythos folder.",
            ["atrium"] = "ATRIUM — the entrance hall. The world at a glance: its pitch, how much is in it, each book's words and tension, a strip of the timeline, what the story turns around, what you touched last, and the generators' state.",
            ["persona"] = "PERSONAE (Latin: masks, characters) — the people and beings. Looks, mind, mood, voice, history, and bonds to others.",
            ["ordo"] = "ORDINES (Latin: orders) — factions, houses, species, cults, crews. Their creed, structure, ways and stances toward each other.",
            ["locus"] = "LOCI (Latin: places) — realms, planets, moons, cities, sites. A place can sit within another; biome, climate, gravity, who holds it.",
            ["relic"] = "RELICS — objects that matter: artefacts, ships, weapons, minerals, forces. Who holds them, where they are, what they do.",
            ["chronos"] = "CHRONOS (Greek: time) — the timeline. Eras as bands, events as stars sized by their weight; one sky, or a lane per life or per place.",
            ["scaenae"] = "SCAENAE (Latin: scenes) — the manuscript. Books, their chapters, their scenes: beats, the draft itself, cast, place, tension.",
            ["syndesmos"] = "SYNDESMOS (Greek: binding together) — who is bound to whom: every persona against every other, coloured by the bond, lit by its strength.",
            ["astrolabe"] = "ASTROLABE (the old star-taker) — the whole world as a 3D sky. Places are star systems, the rest orbit where they belong, nebulae gather where much happens.",
            ["scripta"] = "SCRIPTA (Latin: writings) — notes, lists, questions, research, quotes; and tables (CSV, they open in Lattice).",
            ["mythos"] = "MYTHOS — the compendium bible: the whole world compiled into one document. EXPORT writes it to the project's Exports folder.",
        };

        /// <summary>The Moirai (the Greek Fates, who spin, measure and cut the thread) and their names.</summary>
        internal static readonly (string word, string means)[] WvWords =
        {
            ("MYTHOS", "The world of one story: the Mythos folder in a Literature project, every entry a Markdown note."),
            ("ENTRY", "One thing in the world: a persona, an order, a place, a relic, an event, a book, chapter or scene, or a note."),
            ("THE GIST", "An entry's line or two at the top: what you'd say if someone asked \"who's that?\"."),
            ("SECTION", "A long part of an entry (Essence, Voice, Draft...): a ## heading in its file, a Glyph page here. + SECTION adds your own."),
            ("THREADS", "Links between entries: what this one points at (→), what points at it (←), both ways (⇄)."),
            ("BOND", "A tie between two personae or orders: its kind (ally, rival, love, enemy...) and strength 0–100. One-way; MIRROR writes the other side."),
            ("ERA", "A named span of the story's clock (CHRONOS → ERAS). Events take the era they fall in."),
            ("CLOCK", "What a number on the timeline means: year, cycle, existence... (ATRIUM → EDIT)."),
            ("TENSION", "How tight a scene is, 0–100. A book's scenes in order draw its tension line."),
            ("CANON", "How much of the world a generator reads first: none, what the entry touches, or the whole world."),
            ("MOIRAI", "The generators, named for the Fates who spin the thread of a life. They run on free models: Ollama on this PC, or an online OpenAI-compatible server."),
            ("DEMIURGE", "(Greek: the maker of the world) Forges personae: a new NPC from a prompt, or a profile filled in — looks, mind, moods, voice, history, bonds."),
            ("CHORUS", "(The voices of Greek drama) Writes dialogue: your cast talking in character and in mood, through a situation or a scene's beats."),
            ("MUSE", "Writes prose for any section: describes a place, drafts a scene from its beats, deepens a history."),
            ("ONOMASTES", "(Greek: the name-giver) Names: Greek, Latin and star-born, offline at once, the model's on ASK."),
            ("WEAVE", "On a section: the Muse writes it. On a Literature card: open its world."),
        };

        /// <summary>A field's meaning, for its hover tip.</summary>
        internal static string WvFieldHelp(Kind k, FieldDef f)
        {
            string say = f.Key switch
            {
                "epithet" => k == Kind.Ordo ? "Their motto or the words they live by." : "What they're called behind their back or in songs: the Listener, the Last Archive.",
                "role" => "Their part in the story: protagonist, antagonist, mentor, foil, love, npc... It sizes their star on the Astrolabe.",
                "species" => "Human, machine, Moarian... whatever they are.",
                "age" => "In years, or in words (\"ancient\", \"teen at the start\").",
                "ordo" => k == Kind.Locus ? "The order that holds this place." : "The order, faction or people they belong to.",
                "home" => "Where they live or come from. Their star orbits it on the Astrolabe.",
                "height" or "build" or "eyes" or "hair" or "skin" or "attire" => "How they look: a few exact words beat a paragraph.",
                "marks" => "Scars, tattoos, implants, an aura: what you'd notice second.",
                "portrait" => "A picture of them. It's copied into the Mythos's Images folder; the original stays where it is.",
                "image" => "A picture. It's copied into the Mythos's Images folder; the original stays where it is.",
                "mood" => k == Kind.Scene ? "The scene's mood: the Chorus and the Muse write to it." : "How they feel right now. The Chorus speaks them in this mood; the card shows it.",
                "volatility" => "How fast their mood swings: 0 = a rock, 100 = a storm.",
                "openness" => "Curious and open to the new (100), or closed and traditional (0).",
                "discipline" => "Careful, controlled, reliable (100), or impulsive and messy (0).",
                "warmth" => "Kind and trusting (100), or cold and guarded (0).",
                "boldness" => "Reckless courage (100), or caution and fear (0).",
                "honesty" => "Says what's true (100), or lies when it serves (0).",
                "bonds" => "Ties to others: kind and strength. One-way: MIRROR writes the other side. They draw SYNDESMOS and the sky's threads.",
                "color" => "Its star's colour on the Astrolabe and its glow here. KIND'S follows the theme.",
                "form" => "What kind of group: empire, order, guild, cult, house, tribe, machine, species, crew, council.",
                "seat" => "Where the order rules from. Its star sits there on the Astrolabe.",
                "leader" => "Who leads it.",
                "power" => "How strong it is in the world, 0–100.",
                "type" => k switch { Kind.Locus => "What kind of place: realm, planet, moon, station, city, site, void...", Kind.Scrap => "What kind of note: note, list, idea, research, question, quote.", _ => "What it is: weapon, artefact, ship, machine, mineral, force..." },
                "within" => "The place it lies inside. Places nest: a realm holds a galaxy holds a planet holds a city.",
                "biome" => "Its land and sky in one word: desert, ocean, crystal, void...",
                "climate" or "gravity" or "population" => "A short fact about the place.",
                "danger" => "How dangerous it is to be there, 0–100.",
                "owner" => "Who holds it.",
                "where" => k == Kind.Event ? "Where it happens (one or more places)." : k == Kind.Scene ? "Where the scene takes place." : "Where it is kept.",
                "when" => k == Kind.Event ? "When it happens, on the story's clock (a number: year, cycle, existence...). Decimals are fine." : "The event this scene shows, on the timeline.",
                "span" => "How long it lasts, on the same clock (0 = a moment). It draws as a bar.",
                "era" => "The era it falls in (CHRONOS → ERAS to name them).",
                "weight" => "How much it matters, 0–100: the size of its star on the timeline and the sky.",
                "who" => k == Kind.Scene ? "Who is in the scene (the Chorus speaks them)." : "Who takes part.",
                "what" => "Which relics are involved.",
                "book" => "The book it belongs to.",
                "number" => "Its place in order (1, 2, 3...).",
                "status" => "How far along: seed, outline, draft, revise, polish, done. The scene's light shows it.",
                "pov" => "Whose eyes we see through.",
                "target" => "How many words you're aiming for. The Atrium shows the progress.",
                "chapter" => "The chapter it belongs to.",
                "tension" => "How tight the scene is, 0–100. Scenes in order draw the book's tension line.",
                "about" => "What this note is about: links it to those entries.",
                _ => f.Tip ?? f.Label,
            };
            return f.Label.ToUpperInvariant() + "  //  " + say + (f.Tip != null && !say.Contains(f.Tip) ? "  (" + f.Tip + ")" : "");
        }

        /// <summary>A section's purpose, for the tip on its box.</summary>
        internal static string WvSectionHelp(string title) => (title ?? "").ToLowerInvariant() switch
        {
            "lead" => "THE GIST  //  a line or two: who or what this is, at a glance. It's the blurb on its card and the first thing the generators read.",
            "essence" => "ESSENCE  //  who they are in two sentences: a want, a wound, a contradiction.",
            "appearance" => "APPEARANCE  //  what a stranger sees, then what they notice second.",
            "behaviour" => "BEHAVIOUR  //  habits and tells; how each mood shows; what sets them off. The Chorus reads it.",
            "voice" => "VOICE  //  how they speak: rhythm, words, tics, and a few sample lines. The Chorus reads it.",
            "desires & fears" => "DESIRES & FEARS  //  what they want, what they'd never admit, what they dread.",
            "history" => "HISTORY  //  what happened before the story, and what the world remembers.",
            "arc" => "ARC  //  how they change across the story, step by step.",
            "beats" => "BEATS  //  what happens in the scene, as a short list. MUSE → DRAFT FROM THE BEATS writes the prose from it.",
            "draft" => "DRAFT  //  the scene itself: the manuscript. Its words count toward the book.",
            "synopsis" => "SYNOPSIS  //  what happens, in a paragraph.",
            "logline" => "LOGLINE  //  the whole thing in a sentence or two.",
            "themes" => "THEMES  //  what it's really about.",
            "creed" => "CREED  //  what they believe and fight for.",
            "structure" => "STRUCTURE  //  who answers to whom.",
            "ways" => "WAYS  //  how they live, work, love, fight.",
            "overview" => "OVERVIEW  //  the place at a glance.",
            "land & sky" => "LAND & SKY  //  terrain, weather, light, what grows and moves there.",
            "peoples" => "PEOPLES  //  who lives here and how.",
            "secrets" => "SECRETS  //  what the place hides.",
            "description" => "DESCRIPTION  //  what it looks like and what it's made of.",
            "powers" => "POWERS  //  what it does, and what it costs.",
            "what happens" => "WHAT HAPPENS  //  the event itself.",
            "consequences" => "CONSEQUENCES  //  what changes because of it.",
            "text" => "TEXT  //  the note itself: lists, tables and pictures all work here.",
            _ => (title ?? "").ToUpperInvariant() + "  //  your own section: a ## heading in the entry's file.",
        };

        /// <summary>Tips appear a moment after the mouse settles, and stay long enough to read.</summary>
        internal static T WvTip<T>(T e, string tip) where T : FrameworkElement
        {
            if (string.IsNullOrWhiteSpace(tip)) return e;
            e.ToolTip = new TextBlock { Text = tip, TextWrapping = TextWrapping.Wrap, MaxWidth = 420 };
            ToolTipService.SetInitialShowDelay(e, 450);
            ToolTipService.SetShowDuration(e, 20000);
            return e;
        }

        // ------------------------------------------------------------------ the guide

        private void WeaverGuide()
        {
            var d = Dialog("Story Weaver  ·  the guide", 1160, () => _dialogEsc?.Invoke()); _dialogEsc = d.Close;
            var T = Cz.T;
            d.Body.Children.Add(Para("A place to write. Each world lives in its project's Mythos folder as plain Markdown notes, and everything saves as you go. Hover over anything here for what it does.", 13.5, "CzTextBrush"));

            // how to, in a minute
            var how = new StackPanel();
            foreach (var (n, step) in new[]
            {
                ("1", "Open a world: COSMOS lists every Literature project. One that isn't woven asks first, then makes its Mythos folder."),
                ("2", "Set the pitch: ATRIUM → EDIT. Logline, genre, and the clock (what a timeline number means)."),
                ("3", "Fill the world: NEW PERSONA, PLACE, ORDER... or DEMIURGE NPC to have one forged from a prompt. Link things with the chips (+ to add, right-click to change)."),
                ("4", "Write: SCAENAE → BOOK, CHAPTER, SCENE. In a scene, list the BEATS, then write the DRAFT, or let MUSE draft from the beats."),
                ("5", "See it: CHRONOS for time, SYNDESMOS for bonds, ASTROLABE for the whole sky, MYTHOS for the bible."),
                ("6", "Ask the Moirai: every section has WEAVE; every entry has its generators on the right, each with ⚙ settings. Nothing changes until you ACCEPT."),
            })
            {
                var r = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
                var num = Cz.Text(n, 17, "CzAccentBrush", "CzFontHead", FontWeights.SemiBold); num.Width = 26; num.VerticalAlignment = VerticalAlignment.Top;
                DockPanel.SetDock(num, Dock.Left); r.Children.Add(num);
                var t = Cz.Text(step, 12.5, "CzTextBrush"); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; r.Children.Add(t);
                how.Children.Add(r);
            }
            d.Body.Children.Add(WvPanel("HOW TO", "IN A MINUTE", how, T.Accent));

            var cols = new Grid();
            cols.ColumnDefinitions.Add(new ColumnDefinition()); cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); cols.ColumnDefinitions.Add(new ColumnDefinition());
            var left = new StackPanel(); var right = new StackPanel(); Grid.SetColumn(right, 2); cols.Children.Add(left); cols.Children.Add(right);

            // the panes
            var panes = new StackPanel();
            foreach (var r in new[] { (id: "cosmos", latin: "COSMOS", plain: "YOUR WORLDS", glyph: "\uE909", kind: (Kind?)null) }.Concat(Rail))
            {
                var help = WvViewHelp.TryGetValue(r.id, out var h) ? h : "";
                var dash = help.IndexOf(" — ", StringComparison.Ordinal);
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8), Cursor = _wm != null || r.id == "cosmos" ? Cursors.Hand : null, Background = Brushes.Transparent };
                var icon = Cz.Icon(r.glyph, 14, "CzAccentBrush"); icon.Width = 26; icon.VerticalAlignment = VerticalAlignment.Top; icon.Margin = new Thickness(0, 2, 0, 0);
                DockPanel.SetDock(icon, Dock.Left); row.Children.Add(icon);
                var sp = new StackPanel();
                sp.Children.Add(Cz.Text(r.latin, 12.5, "CzTextBrush", "CzFontHead", FontWeights.SemiBold));
                var t = Cz.Text(dash > 0 ? help.Substring(dash + 3) : help, 11.5, "CzTextDimBrush"); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None;
                sp.Children.Add(t);
                row.Children.Add(sp);
                var id = r.id;
                row.MouseLeftButtonUp += (s, e) => { if (_wm == null && id != "cosmos") return; d.Close(); WvGo(id, null); };
                WvTip(row, "GO THERE");
                panes.Children.Add(row);
            }
            left.Children.Add(WvPanel("THE PANES", "THE RAIL ON THE LEFT  ·  CLICK ONE TO GO", panes, T.Select));

            // the words
            var words = new StackPanel();
            foreach (var (w, means) in WvWords)
            {
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
                var k = Cz.Mono(w, 10, "CzWarnBrush"); k.Width = 96; k.VerticalAlignment = VerticalAlignment.Top; k.Margin = new Thickness(0, 2, 0, 0);
                DockPanel.SetDock(k, Dock.Left); row.Children.Add(k);
                var t = Cz.Text(means, 11.5, "CzTextDimBrush"); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; row.Children.Add(t);
                words.Children.Add(row);
            }
            right.Children.Add(WvPanel("THE WORDS", "WHAT THE NAMES MEAN", words, T.Warn));

            // an entry's anatomy
            var anat = new StackPanel();
            foreach (var line in new[]
            {
                "TOP: its name (rename it here: every reference follows), its kind, and BACK (Esc).",
                "THE GIST: one or two lines. It's the card's blurb.",
                "PANELS: the short facts, grouped (identity, looks, mind, the web...). Chips link to other entries: click to open, right-click to change, + to add.",
                "SECTIONS: the long text, each a Glyph page (lists, tables, pictures; the tool bar shows while you write). Drag a box's bottom edge to make it taller.",
                "RIGHT: the Moirai for this kind of entry, what they wrote (ACCEPT, APPEND, AGAIN, DISCARD), its THREADS, and THE FILE.",
            })
            {
                var t = Cz.Text("·  " + line, 11.5, "CzTextDimBrush"); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; t.Margin = new Thickness(0, 0, 0, 6);
                anat.Children.Add(t);
            }
            right.Children.Add(WvPanel("AN ENTRY", "WHAT'S ON ITS PAGE", anat, T.Accent));

            // keys
            var keys = new StackPanel();
            foreach (var (k, what) in new[] { ("F1", "this guide"), ("CTRL+K", "find any entry by name"), ("CTRL+S", "save now (it saves by itself anyway)"), ("ESC  ·  MOUSE BACK", "one step back; at the Atrium, close"), ("CHRONOS", "wheel zooms · drag pans · double-click the sky: a new event there"), ("ASTROLABE", "drag turns · right-drag pans · wheel zooms · click a star: its threads · double-click: open it") })
            {
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                var kk = Cz.Mono(k, 10, "CzSelectBrush"); kk.Width = 140; DockPanel.SetDock(kk, Dock.Left); row.Children.Add(kk);
                var t = Cz.Text(what, 11.5, "CzTextDimBrush"); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; row.Children.Add(t);
                keys.Children.Add(row);
            }
            left.Children.Add(WvPanel("KEYS & MOUSE", null, keys, T.Select));

            // graphics
            left.Children.Add(WvPanel("GRAPHICS", "SETTINGS → GRAPHICS", Para("FULL: the nebula drifts, stars twinkle, the sky blooms. BALANCED: glow, less motion. ECO and STATIC: still and plain; the sky draws only when something changes. Made for low-end PCs too.", 11.5), T.Ok));

            d.Body.Children.Add(cols);
            d.Buttons.Children.Add(Btn("THE FILES", () => { d.Close(); OpenWeaverContract(); }, "\uE8A5", tip: "HOW A MYTHOS IS STORED (docs/design/WEAVER.md)"));
            d.Buttons.Children.Add(Btn("GOT IT", d.Close, primary: true));
        }

        /// <summary>The contract, for the curious: the Mythos files explained (from the Atlas repo when it's here).</summary>
        private void OpenWeaverContract()
        {
            var p = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "source", "repos", "Atlas", "docs", "design", "WEAVER.md");
            if (System.IO.File.Exists(p)) OpenDoc(p);
            else if (_wm != null && System.IO.File.Exists(System.IO.Path.Combine(_wm.Root, "README.md"))) OpenDoc(System.IO.Path.Combine(_wm.Root, "README.md"));
            else Say("THE FILES: EVERY ENTRY IS A MARKDOWN NOTE IN THE PROJECT'S MYTHOS FOLDER");
        }
    }
}
