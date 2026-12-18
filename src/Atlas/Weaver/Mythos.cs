using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Atlas.Weaver
{
    /// <summary>What a Mythos entry is. Each kind has its own folder in the project's <c>Mythos\</c>.</summary>
    public enum Kind { Persona, Ordo, Locus, Relic, Event, Book, Chapter, Scene, Scrap }

    /// <summary>How a field is edited.</summary>
    public enum FieldType { Text, Choice, Number, Slider, Ref, Refs, Bonds, Color, Image }

    public sealed class FieldDef
    {
        public string Key, Label, Group;
        public FieldType Type;
        public string[] Options = Array.Empty<string>();
        /// <summary>For Ref / Refs: which kinds it points at.</summary>
        public Kind[] To = Array.Empty<Kind>();
        public double Min, Max = 100;
        public string Tip;
        public FieldDef(string key, string label, FieldType type, string group = "") { Key = key; Label = label; Type = type; Group = group; }
    }

    /// <summary>
    /// Story Weaver's shape of a story world (2.29). Plain files are the truth: every entry is a Markdown note with YAML
    /// front matter (the short fields) and <c>## sections</c> (the long text, each edited in its own Glyph box), in a
    /// folder per kind under the Literature project's <c>Mythos\</c>. References are by name, so the files read well on
    /// their own; renaming an entry rewrites the names that point at it.
    /// </summary>
    public static class Schema
    {
        public static readonly Kind[] All = (Kind[])Enum.GetValues(typeof(Kind));

        public static string Folder(Kind k) => k switch
        {
            Kind.Persona => "Personae", Kind.Ordo => "Ordines", Kind.Locus => "Loci", Kind.Relic => "Relics",
            Kind.Event => "Chronos", Kind.Book or Kind.Chapter or Kind.Scene => "Scaenae", _ => "Scripta",
        };
        public static string Id(Kind k) => k.ToString().ToLowerInvariant();
        public static Kind? Parse(string s) => Enum.TryParse<Kind>(s ?? "", true, out var k) ? k : (Kind?)null;

        /// <summary>The section's Latin / Greek title and its plain words.</summary>
        public static (string title, string plain) Names(Kind k) => k switch
        {
            Kind.Persona => ("PERSONAE", "CHARACTERS"), Kind.Ordo => ("ORDINES", "FACTIONS & ORDERS"),
            Kind.Locus => ("LOCI", "WORLDS & PLACES"), Kind.Relic => ("RELICS", "OBJECTS & ARTEFACTS"),
            Kind.Event => ("CHRONOS", "THE TIMELINE"), Kind.Book => ("LIBRI", "BOOKS"), Kind.Chapter => ("CAPITA", "CHAPTERS"),
            Kind.Scene => ("SCAENAE", "SCENES"), _ => ("SCRIPTA", "NOTES & LISTS"),
        };
        public static string Singular(Kind k) => k switch
        {
            Kind.Persona => "persona", Kind.Ordo => "order", Kind.Locus => "place", Kind.Relic => "relic", Kind.Event => "event",
            Kind.Book => "book", Kind.Chapter => "chapter", Kind.Scene => "scene", _ => "note",
        };
        /// <summary>A Segoe Fluent glyph for the kind.</summary>
        public static string Glyph(Kind k) => k switch
        {
            Kind.Persona => "\uE77B", Kind.Ordo => "\uE902", Kind.Locus => "\uE909", Kind.Relic => "\uE734",
            Kind.Event => "\uE823", Kind.Book => "\uE82D", Kind.Chapter => "\uE8A5", Kind.Scene => "\uE714", _ => "\uE70B",
        };

        public static readonly string[] Roles = { "protagonist", "deuteragonist", "antagonist", "ally", "mentor", "foil", "love", "npc", "mystery" };
        public static readonly string[] Moods = { "serene", "content", "curious", "playful", "wary", "melancholy", "grieving", "restless", "irritable", "furious", "afraid", "zealous", "cold", "hopeful", "ecstatic" };
        public static readonly string[] Bonds = { "kin", "ally", "friend", "love", "mentor", "student", "rival", "enemy", "master", "servant", "creator", "mystery" };
        public static readonly string[] LocusKinds = { "realm", "galaxy", "star", "planet", "moon", "station", "continent", "region", "city", "site", "void", "dimension" };
        public static readonly string[] Biomes = { "temperate", "forest", "jungle", "desert", "ocean", "archipelago", "tundra", "ice", "volcanic", "crystal", "gas giant", "barren", "urban", "subterranean", "orbital", "void", "ethereal" };
        public static readonly string[] Status = { "seed", "outline", "draft", "revise", "polish", "done" };

        private static readonly Dictionary<Kind, List<FieldDef>> _fields = new Dictionary<Kind, List<FieldDef>>
        {
            [Kind.Persona] = new List<FieldDef>
            {
                new FieldDef("epithet", "Epithet", FieldType.Text, "who") { Tip = "The Wanderer, Keeper of the SAR..." },
                new FieldDef("role", "Role", FieldType.Choice, "who") { Options = Roles },
                new FieldDef("species", "Species", FieldType.Text, "who"),
                new FieldDef("age", "Age", FieldType.Text, "who"),
                new FieldDef("ordo", "Order", FieldType.Ref, "who") { To = new[] { Kind.Ordo } },
                new FieldDef("home", "Home", FieldType.Ref, "who") { To = new[] { Kind.Locus } },
                new FieldDef("height", "Height", FieldType.Text, "looks"),
                new FieldDef("build", "Build", FieldType.Text, "looks"),
                new FieldDef("eyes", "Eyes", FieldType.Text, "looks"),
                new FieldDef("hair", "Hair", FieldType.Text, "looks"),
                new FieldDef("skin", "Skin", FieldType.Text, "looks"),
                new FieldDef("marks", "Marks", FieldType.Text, "looks") { Tip = "Scars, tattoos, implants, aura" },
                new FieldDef("attire", "Attire", FieldType.Text, "looks"),
                new FieldDef("portrait", "Portrait", FieldType.Image, "looks"),
                new FieldDef("mood", "Mood now", FieldType.Choice, "mind") { Options = Moods },
                new FieldDef("volatility", "Volatility", FieldType.Slider, "mind") { Tip = "How fast the mood swings" },
                new FieldDef("openness", "Openness", FieldType.Slider, "mind"),
                new FieldDef("discipline", "Discipline", FieldType.Slider, "mind"),
                new FieldDef("warmth", "Warmth", FieldType.Slider, "mind"),
                new FieldDef("boldness", "Boldness", FieldType.Slider, "mind"),
                new FieldDef("honesty", "Honesty", FieldType.Slider, "mind"),
                new FieldDef("bonds", "Bonds", FieldType.Bonds, "web") { To = new[] { Kind.Persona, Kind.Ordo } },
                new FieldDef("color", "Star colour", FieldType.Color, "web"),
            },
            [Kind.Ordo] = new List<FieldDef>
            {
                new FieldDef("epithet", "Motto", FieldType.Text, "who"),
                new FieldDef("form", "Form", FieldType.Choice, "who") { Options = new[] { "empire", "order", "guild", "cult", "house", "tribe", "machine", "species", "crew", "council" } },
                new FieldDef("seat", "Seat", FieldType.Ref, "who") { To = new[] { Kind.Locus } },
                new FieldDef("leader", "Leader", FieldType.Ref, "who") { To = new[] { Kind.Persona } },
                new FieldDef("power", "Power", FieldType.Slider, "who"),
                new FieldDef("bonds", "Stances", FieldType.Bonds, "web") { To = new[] { Kind.Ordo } },
                new FieldDef("color", "Star colour", FieldType.Color, "web"),
            },
            [Kind.Locus] = new List<FieldDef>
            {
                new FieldDef("type", "Kind", FieldType.Choice, "where") { Options = LocusKinds },
                new FieldDef("within", "Within", FieldType.Ref, "where") { To = new[] { Kind.Locus } },
                new FieldDef("biome", "Biome", FieldType.Choice, "where") { Options = Biomes },
                new FieldDef("climate", "Climate", FieldType.Text, "where"),
                new FieldDef("gravity", "Gravity", FieldType.Text, "where"),
                new FieldDef("population", "Population", FieldType.Text, "where"),
                new FieldDef("ordo", "Held by", FieldType.Ref, "where") { To = new[] { Kind.Ordo } },
                new FieldDef("danger", "Danger", FieldType.Slider, "where"),
                new FieldDef("image", "Image", FieldType.Image, "where"),
                new FieldDef("color", "Star colour", FieldType.Color, "web"),
            },
            [Kind.Relic] = new List<FieldDef>
            {
                new FieldDef("type", "Kind", FieldType.Text, "what") { Tip = "Weapon, artefact, ship, machine, book..." },
                new FieldDef("owner", "Held by", FieldType.Ref, "what") { To = new[] { Kind.Persona, Kind.Ordo } },
                new FieldDef("where", "Kept at", FieldType.Ref, "what") { To = new[] { Kind.Locus } },
                new FieldDef("power", "Power", FieldType.Slider, "what"),
                new FieldDef("image", "Image", FieldType.Image, "what"),
                new FieldDef("color", "Star colour", FieldType.Color, "web"),
            },
            [Kind.Event] = new List<FieldDef>
            {
                new FieldDef("when", "When", FieldType.Number, "when") { Min = -1e9, Max = 1e9, Tip = "A number on the story's own clock (a year, a day...)" },
                new FieldDef("span", "Lasts", FieldType.Number, "when") { Min = 0, Max = 1e9, Tip = "How long, on the same clock (0 = a moment)" },
                new FieldDef("era", "Era", FieldType.Choice, "when"),
                new FieldDef("weight", "Weight", FieldType.Slider, "when") { Tip = "How much it matters to the story" },
                new FieldDef("who", "Who", FieldType.Refs, "web") { To = new[] { Kind.Persona, Kind.Ordo } },
                new FieldDef("where", "Where", FieldType.Refs, "web") { To = new[] { Kind.Locus } },
                new FieldDef("what", "What", FieldType.Refs, "web") { To = new[] { Kind.Relic } },
                new FieldDef("book", "In book", FieldType.Ref, "web") { To = new[] { Kind.Book } },
            },
            [Kind.Book] = new List<FieldDef>
            {
                new FieldDef("number", "Number", FieldType.Number, "book") { Min = 0, Max = 99 },
                new FieldDef("status", "Status", FieldType.Choice, "book") { Options = Status },
                new FieldDef("pov", "Point of view", FieldType.Ref, "book") { To = new[] { Kind.Persona } },
                new FieldDef("target", "Target words", FieldType.Number, "book") { Min = 0, Max = 1e7 },
                new FieldDef("color", "Colour", FieldType.Color, "book"),
            },
            [Kind.Chapter] = new List<FieldDef>
            {
                new FieldDef("book", "Book", FieldType.Ref, "chapter") { To = new[] { Kind.Book } },
                new FieldDef("number", "Number", FieldType.Number, "chapter") { Min = 0, Max = 999 },
                new FieldDef("status", "Status", FieldType.Choice, "chapter") { Options = Status },
                new FieldDef("pov", "Point of view", FieldType.Ref, "chapter") { To = new[] { Kind.Persona } },
            },
            [Kind.Scene] = new List<FieldDef>
            {
                new FieldDef("chapter", "Chapter", FieldType.Ref, "scene") { To = new[] { Kind.Chapter } },
                new FieldDef("number", "Number", FieldType.Number, "scene") { Min = 0, Max = 999 },
                new FieldDef("status", "Status", FieldType.Choice, "scene") { Options = Status },
                new FieldDef("pov", "Point of view", FieldType.Ref, "scene") { To = new[] { Kind.Persona } },
                new FieldDef("where", "Where", FieldType.Ref, "scene") { To = new[] { Kind.Locus } },
                new FieldDef("when", "When (event)", FieldType.Ref, "scene") { To = new[] { Kind.Event } },
                new FieldDef("who", "Cast", FieldType.Refs, "scene") { To = new[] { Kind.Persona } },
                new FieldDef("tension", "Tension", FieldType.Slider, "scene") { Tip = "Drawn as the book's tension line" },
                new FieldDef("mood", "Mood", FieldType.Choice, "scene") { Options = Moods },
            },
            [Kind.Scrap] = new List<FieldDef>
            {
                new FieldDef("type", "Kind", FieldType.Choice, "note") { Options = new[] { "note", "list", "idea", "research", "question", "quote" } },
                new FieldDef("about", "About", FieldType.Refs, "note") { To = new[] { Kind.Persona, Kind.Ordo, Kind.Locus, Kind.Relic, Kind.Event, Kind.Book, Kind.Scene } },
            },
        };

        public static IReadOnlyList<FieldDef> Fields(Kind k) => _fields[k];
        public static FieldDef Field(Kind k, string key) => _fields[k].FirstOrDefault(f => f.Key == key);

        /// <summary>The sections a new entry starts with (each one a Glyph box; more can be added).</summary>
        public static string[] Sections(Kind k) => k switch
        {
            Kind.Persona => new[] { "Essence", "Appearance", "Behaviour", "Voice", "Desires & Fears", "History", "Arc" },
            Kind.Ordo => new[] { "Creed", "Structure", "Ways", "History" },
            Kind.Locus => new[] { "Overview", "Land & Sky", "Peoples", "History", "Secrets" },
            Kind.Relic => new[] { "Description", "Powers", "History" },
            Kind.Event => new[] { "What Happens", "Consequences" },
            Kind.Book => new[] { "Logline", "Synopsis", "Themes" },
            Kind.Chapter => new[] { "Synopsis", "Beats" },
            Kind.Scene => new[] { "Beats", "Draft" },
            _ => new[] { "Text" },
        };
    }

    /// <summary>A bond from one entry to another: "Jakk:rival:70".</summary>
    public sealed class Bond
    {
        public string To = "", Type = "ally"; public int Strength = 50;
        public static Bond Parse(string s)
        {
            var p = (s ?? "").Split(':');
            var b = new Bond { To = p[0].Trim() };
            if (p.Length > 1 && p[1].Trim() != "") b.Type = p[1].Trim().ToLowerInvariant();
            if (p.Length > 2 && int.TryParse(p[2].Trim(), out var n)) b.Strength = Math.Clamp(n, 0, 100);
            return b;
        }
        public override string ToString() => To + ":" + Type + ":" + Strength;
    }

    /// <summary>A long text part of an entry (a <c>## heading</c> in the file).</summary>
    public sealed class Section { public string Title = ""; public string Text = ""; }

    /// <summary>One entry: a Markdown note.</summary>
    public sealed class Entry
    {
        public string Path;
        public Kind Kind;
        /// <summary>Front matter in file order (kind and name included).</summary>
        public readonly List<KeyValuePair<string, string>> Fields = new List<KeyValuePair<string, string>>();
        /// <summary>Text above the first section (a one-paragraph summary).</summary>
        public string Lead = "";
        public readonly List<Section> Sections = new List<Section>();
        public DateTime Changed;

        public string Name { get => Get("name") ?? System.IO.Path.GetFileNameWithoutExtension(Path ?? "") ?? ""; set => Set("name", value); }
        public string Key => (Name ?? "").Trim().ToLowerInvariant();

        public string Get(string key)
        {
            foreach (var kv in Fields) if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)) return kv.Value;
            return null;
        }
        public void Set(string key, string value)
        {
            for (int i = 0; i < Fields.Count; i++)
                if (string.Equals(Fields[i].Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    if (string.IsNullOrWhiteSpace(value) && key != "name" && key != "kind") Fields.RemoveAt(i);
                    else Fields[i] = new KeyValuePair<string, string>(key, value);
                    return;
                }
            if (!string.IsNullOrWhiteSpace(value)) Fields.Add(new KeyValuePair<string, string>(key, value));
        }
        public double Num(string key, double fallback = double.NaN) => double.TryParse(Get(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : fallback;
        public List<string> List(string key) => Mythos.ParseList(Get(key));
        public void SetList(string key, IEnumerable<string> items) => Set(key, Mythos.FormatList(items));
        public List<Bond> Bonds() => List("bonds").Select(Bond.Parse).Where(b => b.To != "").ToList();
        public void SetBonds(IEnumerable<Bond> bonds) => SetList("bonds", bonds.Select(b => b.ToString()));

        public Section Section(string title) => Sections.FirstOrDefault(s => string.Equals(s.Title, title, StringComparison.OrdinalIgnoreCase));
        public string Text(string title) => Section(title)?.Text ?? "";
        public void SetText(string title, string text)
        {
            var s = Section(title);
            if (s == null) Sections.Add(s = new Section { Title = title });
            s.Text = text ?? "";
        }

        /// <summary>All words in it (lead and sections), for counts.</summary>
        public int Words => Mythos.CountWords(Lead) + Sections.Sum(s => Mythos.CountWords(s.Text));
        /// <summary>A line to show under the name: the epithet, else the lead's first sentence.</summary>
        public string Blurb
        {
            get
            {
                var ep = Get("epithet"); if (!string.IsNullOrWhiteSpace(ep)) return ep;
                var t = (Lead ?? "").Trim();
                if (t == "") t = Sections.Select(s => s.Text.Trim()).FirstOrDefault(x => x != "") ?? "";
                t = string.Join(" ", t.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim().TrimStart('#', '-', '*', '>', ' ')));
                return t.Length > 220 ? t.Substring(0, 217).TrimEnd() + "..." : t;
            }
        }
    }

    /// <summary>A project's whole story world: every entry, read from its <c>Mythos\</c> folder.</summary>
    public sealed class Mythos
    {
        public const string FolderName = "Mythos";
        public string Root;          // ...\<Project>\Mythos
        public string Project;       // ...\<Project>
        public string Title;
        public readonly List<Entry> Entries = new List<Entry>();
        public WeaverConfig Config = new WeaverConfig();

        public static string RootOf(string projectFolder) => System.IO.Path.Combine(projectFolder, FolderName);
        public static bool Exists(string projectFolder) => projectFolder != null && Directory.Exists(RootOf(projectFolder));

        public IEnumerable<Entry> Of(Kind k) => Entries.Where(e => e.Kind == k);
        public IEnumerable<Entry> Of(params Kind[] ks) => Entries.Where(e => ks.Contains(e.Kind));
        public Entry Find(string name, params Kind[] kinds)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            var key = name.Trim().ToLowerInvariant();
            return Entries.FirstOrDefault(e => e.Key == key && (kinds.Length == 0 || kinds.Contains(e.Kind)))
                ?? Entries.FirstOrDefault(e => (kinds.Length == 0 || kinds.Contains(e.Kind)) && e.List("aliases").Any(a => a.Trim().ToLowerInvariant() == key));
        }

        // ------------------------------------------------------------------ reading

        /// <summary>Read a Mythos (an empty one when the folder isn't there yet).</summary>
        public static Mythos Load(string projectFolder)
        {
            var m = new Mythos { Project = projectFolder, Root = RootOf(projectFolder), Title = System.IO.Path.GetFileName(projectFolder.TrimEnd('\\', '/')) };
            m.Config = WeaverConfig.Load(m.Root);
            if (!Directory.Exists(m.Root)) return m;
            foreach (var folder in Schema.All.Select(Schema.Folder).Distinct())
            {
                var dir = System.IO.Path.Combine(m.Root, folder);
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.EnumerateFiles(dir, "*.md", SearchOption.AllDirectories))
                {
                    if (f.Contains(Path.DirectorySeparatorChar + "⌬")) continue;
                    try { var e = ReadEntry(f, folder); if (e != null) m.Entries.Add(e); } catch { }
                }
            }
            return m;
        }

        public static Entry ReadEntry(string path, string folder = null)
        {
            var text = File.ReadAllText(path, Encoding.UTF8);
            var e = Parse(text);
            e.Path = path;
            e.Changed = File.GetLastWriteTimeUtc(path);
            if (e.Get("name") == null) e.Fields.Insert(0, new KeyValuePair<string, string>("name", System.IO.Path.GetFileNameWithoutExtension(path)));
            if (e.Get("kind") == null)
            {
                folder ??= System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(path));
                e.Kind = Schema.All.FirstOrDefault(k => Schema.Folder(k).Equals(folder, StringComparison.OrdinalIgnoreCase));
                if (folder.Equals("Scaenae", StringComparison.OrdinalIgnoreCase)) e.Kind = Kind.Scene;
            }
            return e;
        }

        /// <summary>A note's text as an entry (front matter, lead, ## sections).</summary>
        public static Entry Parse(string text)
        {
            var e = new Entry();
            text = (text ?? "").Replace("\r\n", "\n");
            string body = text;
            if (text.StartsWith("---\n"))
            {
                int end = text.IndexOf("\n---", 3, StringComparison.Ordinal);
                if (end > 0)
                {
                    foreach (var line in text.Substring(4, end - 4).Split('\n'))
                    {
                        int i = line.IndexOf(':');
                        if (i <= 0 || line.StartsWith(" ") || line.StartsWith("#")) continue;
                        e.Fields.Add(new KeyValuePair<string, string>(line.Substring(0, i).Trim(), Unquote(line.Substring(i + 1).Trim())));
                    }
                    int bs = text.IndexOf('\n', end + 4);
                    body = bs < 0 ? "" : text.Substring(bs + 1);
                }
            }
            e.Kind = Schema.Parse(e.Get("kind")) ?? Kind.Scrap;
            // ## sections (### and deeper stay inside a section); "# Name" at the top is the title, not text
            var lead = new StringBuilder(); Section cur = null; bool fence = false;
            foreach (var raw in body.Split('\n'))
            {
                var line = raw;
                if (line.TrimStart().StartsWith("```")) fence = !fence;
                if (!fence && line.StartsWith("## ") && !line.StartsWith("###"))
                {
                    cur = new Section { Title = line.Substring(3).Trim() };
                    e.Sections.Add(cur); continue;
                }
                if (cur == null)
                {
                    if (!fence && lead.ToString().Trim().Length == 0 && line.StartsWith("# ")) { lead.Clear(); continue; }
                    lead.Append(line).Append('\n');
                }
                else cur.Text += line + "\n";
            }
            e.Lead = lead.ToString().Trim('\n');
            foreach (var s in e.Sections) s.Text = s.Text.Trim('\n');
            return e;
        }

        // ------------------------------------------------------------------ writing

        public static string Format(Entry e)
        {
            var sb = new StringBuilder("---\n");
            bool hasKind = false;
            foreach (var kv in e.Fields)
            {
                if (kv.Key == "kind") hasKind = true;
                sb.Append(kv.Key).Append(": ").Append(Quote(kv.Value)).Append('\n');
            }
            if (!hasKind) sb.Insert(4, "kind: " + Schema.Id(e.Kind) + "\n");
            sb.Append("---\n\n# ").Append(e.Name).Append("\n\n");
            if (!string.IsNullOrWhiteSpace(e.Lead)) sb.Append(e.Lead.Trim('\n')).Append("\n\n");
            foreach (var s in e.Sections)
            {
                sb.Append("## ").Append(s.Title).Append("\n\n");
                if (!string.IsNullOrWhiteSpace(s.Text)) sb.Append(s.Text.Trim('\n')).Append("\n\n");
            }
            return sb.ToString().TrimEnd('\n') + "\n";
        }

        /// <summary>Write an entry back (atomically: a .part beside it, then swapped in). Never deletes.</summary>
        public void Save(Entry e)
        {
            if (e.Path == null) e.Path = FreePath(e.Kind, e.Name);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(e.Path));
            var part = e.Path + ".part";
            File.WriteAllText(part, Format(e), new UTF8Encoding(false));
            if (File.Exists(e.Path)) File.Replace(part, e.Path, null); else File.Move(part, e.Path);
            e.Changed = File.GetLastWriteTimeUtc(e.Path);
            if (!Entries.Contains(e)) Entries.Add(e);
        }

        public string FreePath(Kind k, string name)
        {
            var dir = System.IO.Path.Combine(Root, Schema.Folder(k));
            var baseName = Cabinet.CabinetFiles.SafeName(string.IsNullOrWhiteSpace(name) ? "Untitled" : name);
            var p = System.IO.Path.Combine(dir, baseName + ".md");
            for (int i = 2; File.Exists(p); i++) p = System.IO.Path.Combine(dir, baseName + " " + i + ".md");
            return p;
        }

        /// <summary>A new entry with its kind's fields and empty sections (not saved yet).</summary>
        public Entry Create(Kind k, string name)
        {
            var e = new Entry { Kind = k };
            e.Fields.Add(new KeyValuePair<string, string>("kind", Schema.Id(k)));
            e.Fields.Add(new KeyValuePair<string, string>("name", Unique(name, k)));
            e.Fields.Add(new KeyValuePair<string, string>("created", DateTime.Now.ToString("yyyy-MM-dd")));
            foreach (var s in Schema.Sections(k)) e.Sections.Add(new Section { Title = s });
            return e;
        }

        private string Unique(string name, Kind k)
        {
            name = string.IsNullOrWhiteSpace(name) ? "New " + Schema.Singular(k) : name.Trim();
            var n = name;
            for (int i = 2; Find(n) != null; i++) n = name + " " + i;
            return n;
        }

        /// <summary>Rename an entry (and its file), rewriting every reference to the old name. Returns the entries changed.</summary>
        public List<Entry> Rename(Entry e, string newName)
        {
            var changed = new List<Entry>();
            newName = (newName ?? "").Trim();
            var old = e.Name;
            if (newName == "" || newName == old) return changed;
            if (Find(newName) is Entry other && other != e) newName = Unique(newName, e.Kind);
            e.Name = newName;
            // the file follows the name (moved, never copied and deleted)
            if (e.Path != null && File.Exists(e.Path))
            {
                var dest = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(e.Path), Cabinet.CabinetFiles.SafeName(newName) + ".md");
                if (!File.Exists(dest)) { File.Move(e.Path, dest); e.Path = dest; }
            }
            Save(e); changed.Add(e);
            foreach (var x in Entries)
            {
                bool hit = false;
                foreach (var f in Schema.Fields(x.Kind))
                {
                    var v = x.Get(f.Key); if (string.IsNullOrEmpty(v)) continue;
                    if (f.Type == FieldType.Ref && v.Equals(old, StringComparison.OrdinalIgnoreCase)) { x.Set(f.Key, newName); hit = true; }
                    else if (f.Type == FieldType.Refs)
                    {
                        var l = x.List(f.Key); bool any = false;
                        for (int i = 0; i < l.Count; i++) if (l[i].Equals(old, StringComparison.OrdinalIgnoreCase)) { l[i] = newName; any = true; }
                        if (any) { x.SetList(f.Key, l); hit = true; }
                    }
                    else if (f.Type == FieldType.Bonds)
                    {
                        var l = x.Bonds(); bool any = false;
                        foreach (var b in l) if (b.To.Equals(old, StringComparison.OrdinalIgnoreCase)) { b.To = newName; any = true; }
                        if (any) { x.SetBonds(l); hit = true; }
                    }
                }
                if (hit && x != e) { Save(x); changed.Add(x); }
            }
            return changed;
        }

        // ------------------------------------------------------------------ links

        /// <summary>Everything that points at an entry (and how), for its threads panel.</summary>
        public List<(Entry from, string how)> Backlinks(Entry e)
        {
            var list = new List<(Entry, string)>();
            foreach (var x in Entries)
            {
                if (x == e) continue;
                foreach (var f in Schema.Fields(x.Kind))
                {
                    if (f.Type == FieldType.Ref && e.Key == (x.Get(f.Key) ?? "").Trim().ToLowerInvariant()) list.Add((x, f.Label));
                    else if (f.Type == FieldType.Refs && x.List(f.Key).Any(n => n.Trim().ToLowerInvariant() == e.Key)) list.Add((x, f.Label));
                    else if (f.Type == FieldType.Bonds) foreach (var b in x.Bonds()) if (b.To.Trim().ToLowerInvariant() == e.Key) list.Add((x, b.Type));
                }
            }
            return list;
        }

        /// <summary>Everything an entry points at.</summary>
        public List<(Entry to, string how)> Links(Entry e)
        {
            var list = new List<(Entry, string)>();
            foreach (var f in Schema.Fields(e.Kind))
            {
                if (f.Type == FieldType.Ref && Find(e.Get(f.Key), f.To) is Entry t) list.Add((t, f.Label));
                else if (f.Type == FieldType.Refs) foreach (var n in e.List(f.Key)) { if (Find(n, f.To) is Entry t2) list.Add((t2, f.Label)); }
                else if (f.Type == FieldType.Bonds) foreach (var b in e.Bonds()) { if (Find(b.To, f.To) is Entry t3) list.Add((t3, b.Type)); }
            }
            return list;
        }

        /// <summary>Every edge in the world, once per direction (from, to, how, strength 0..1).</summary>
        public List<(Entry a, Entry b, string how, double w)> Edges()
        {
            var list = new List<(Entry, Entry, string, double)>();
            foreach (var e in Entries)
                foreach (var f in Schema.Fields(e.Kind))
                {
                    if (f.Type == FieldType.Ref && Find(e.Get(f.Key), f.To) is Entry t) list.Add((e, t, f.Key, 0.5));
                    else if (f.Type == FieldType.Refs) foreach (var n in e.List(f.Key)) { if (Find(n, f.To) is Entry t2) list.Add((e, t2, f.Key, 0.5)); }
                    else if (f.Type == FieldType.Bonds) foreach (var b in e.Bonds()) { if (Find(b.To, f.To) is Entry t3) list.Add((e, t3, b.Type, b.Strength / 100.0)); }
                }
            return list;
        }

        /// <summary>How many scenes two personae share.</summary>
        public int Shared(Entry a, Entry b) => Of(Kind.Scene).Count(s =>
        {
            var cast = s.List("who").Select(n => n.Trim().ToLowerInvariant()).ToList();
            var pov = (s.Get("pov") ?? "").Trim().ToLowerInvariant(); if (pov != "") cast.Add(pov);
            return cast.Contains(a.Key) && cast.Contains(b.Key);
        });

        // ------------------------------------------------------------------ the story's order

        public List<Entry> Books() => Of(Kind.Book).OrderBy(b => b.Num("number", 999)).ThenBy(b => b.Name).ToList();
        public List<Entry> Chapters(Entry book) => Of(Kind.Chapter).Where(c => book == null ? Find(c.Get("book"), Kind.Book) == null : (c.Get("book") ?? "").Trim().ToLowerInvariant() == book.Key)
            .OrderBy(c => c.Num("number", 999)).ThenBy(c => c.Name).ToList();
        public List<Entry> Scenes(Entry chapter) => Of(Kind.Scene).Where(s => chapter == null ? Find(s.Get("chapter"), Kind.Chapter) == null : (s.Get("chapter") ?? "").Trim().ToLowerInvariant() == chapter.Key)
            .OrderBy(s => s.Num("number", 999)).ThenBy(s => s.Name).ToList();
        /// <summary>A book's scenes in reading order.</summary>
        public List<Entry> ScenesOf(Entry book) => Chapters(book).SelectMany(Scenes).ToList();
        public int WordsOf(Entry book) => ScenesOf(book).Sum(s => CountWords(s.Text("Draft")));

        public List<Entry> Timeline() => Of(Kind.Event).OrderBy(e => e.Num("when", 0)).ThenBy(e => e.Name).ToList();

        // ------------------------------------------------------------------ helpers

        public static List<string> ParseList(string v)
        {
            v = (v ?? "").Trim();
            if (v == "") return new List<string>();
            if (v.StartsWith("[") && v.EndsWith("]")) v = v.Substring(1, v.Length - 2);
            var list = new List<string>(); var cur = new StringBuilder(); bool q = false;
            foreach (var c in v)
            {
                if (c == '"') { q = !q; continue; }
                if (c == ',' && !q) { if (cur.ToString().Trim() != "") list.Add(cur.ToString().Trim()); cur.Clear(); continue; }
                cur.Append(c);
            }
            if (cur.ToString().Trim() != "") list.Add(cur.ToString().Trim());
            return list;
        }
        public static string FormatList(IEnumerable<string> items)
        {
            var l = (items ?? Enumerable.Empty<string>()).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToList();
            if (l.Count == 0) return null;
            return "[" + string.Join(", ", l.Select(s => s.IndexOfAny(new[] { ',', '[', ']', '#' }) >= 0 ? "\"" + s.Replace("\"", "'") + "\"" : s)) + "]";
        }

        private static string Quote(string v)
        {
            v ??= "";
            v = v.Replace("\r", " ").Replace("\n", " ");
            if (v.StartsWith("[") && v.EndsWith("]")) return v;
            bool plain = v != "" && v.IndexOfAny(new[] { ':', '#', '"', '\'', '{', '}', '&', '*', '!', '|', '>', '%', '@', '`' }) < 0 && !v.StartsWith(" ") && !v.EndsWith(" ") && !v.StartsWith("-")
                && v.ToLowerInvariant() is not ("yes" or "no" or "true" or "false" or "null" or "~");
            return plain ? v : "\"" + v.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }
        private static string Unquote(string v)
        {
            if (v.Length >= 2 && v.StartsWith("\"") && v.EndsWith("\"")) return v.Substring(1, v.Length - 2).Replace("\\\"", "\"").Replace("\\\\", "\\");
            if (v.Length >= 2 && v.StartsWith("'") && v.EndsWith("'")) return v.Substring(1, v.Length - 2).Replace("''", "'");
            return v;
        }

        public static int CountWords(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            int n = 0; bool w = false;
            foreach (var c in s) { bool l = char.IsLetterOrDigit(c) || c == '\''; if (l && !w) n++; w = l; }
            return n;
        }

        /// <summary>Make the folders (Personae, Loci...) and the settings file. Nothing is overwritten.</summary>
        public void EnsureFolders()
        {
            foreach (var f in Schema.All.Select(Schema.Folder).Distinct()) Directory.CreateDirectory(System.IO.Path.Combine(Root, f));
            if (!File.Exists(WeaverConfig.PathIn(Root))) Config.Save(Root);
            var readme = System.IO.Path.Combine(Root, "README.md");
            if (!File.Exists(readme))
                File.WriteAllText(readme, "# " + Title + " — Mythos\n\nThe story world, kept by Atlas's Story Weaver. Every entry is a Markdown note: the short facts in its front matter, the long text in `## sections`.\n\n" +
                    "- **Personae** — characters · **Ordines** — factions and orders · **Loci** — worlds and places · **Relics** — objects\n" +
                    "- **Chronos** — the timeline's events · **Scaenae** — books, chapters and scenes · **Scripta** — notes, lists, tables\n" +
                    "- `⌬ Weaver\\weaver.json` — eras, the map's layout and the generators' settings\n", new UTF8Encoding(false));
        }
    }
}
