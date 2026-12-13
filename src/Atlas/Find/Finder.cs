using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Atlas.Find
{
    /// <summary>
    /// A search, parsed (2.28). The box's syntax: words must all match (AND); <c>a OR b</c> needs either; <c>-word</c>
    /// excludes; <c>"two words"</c> is a phrase; <c>tag:moss</c> matches tags only; <c>ext:md</c> limits file types;
    /// <c>in:codex</c> / <c>in:warehouse</c> / <c>in:lab</c> / <c>in:code</c> limits places. ADVANCED's boxes add to it.
    /// </summary>
    public sealed class Query
    {
        public readonly List<string> All = new List<string>();      // every one must match
        public readonly List<string> Any = new List<string>();      // at least one must match (when there are any)
        public readonly List<string> None = new List<string>();     // none may match
        public readonly List<string> Phrases = new List<string>();  // exact, in order
        public readonly List<string> Tags = new List<string>();     // tags only
        public readonly HashSet<string> Exts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Ins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool Fuzzy = true;

        public bool Empty => All.Count + Any.Count + Phrases.Count + Tags.Count == 0;
        /// <summary>Everything that can make a hit (for highlighting and snippets).</summary>
        public IEnumerable<string> Positive => All.Concat(Any).Concat(Phrases).Concat(Tags).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase);
        public string Text => string.Join(" ", All.Concat(Phrases.Select(p => "\"" + p + "\"")).Concat(Any.Count > 0 ? new[] { "(" + string.Join(" OR ", Any) + ")" } : Array.Empty<string>()).Concat(Tags.Select(t => "tag:" + t)).Concat(None.Select(n => "-" + n)));

        public static Query Parse(string text)
        {
            var q = new Query();
            q.Add(text);
            return q;
        }

        /// <summary>Adds the box's syntax to this query.</summary>
        public Query Add(string text)
        {
            var toks = Tokens(text ?? "");
            for (int i = 0; i < toks.Count; i++)
            {
                var (t, quoted) = toks[i];
                if (!quoted && t.Equals("OR", StringComparison.Ordinal)) continue;
                bool orNext = i + 1 < toks.Count && !toks[i + 1].quoted && toks[i + 1].t == "OR";
                bool orPrev = i > 0 && !toks[i - 1].quoted && toks[i - 1].t == "OR";
                if (quoted) { (orNext || orPrev ? Any : Phrases).Add(t); continue; }
                if (t.Length > 1 && t[0] == '-') { None.Add(t.Substring(1).Trim('"')); continue; }
                int c = t.IndexOf(':');
                if (c > 1 && c < t.Length - 1)
                {
                    var k = t.Substring(0, c).ToLowerInvariant(); var v = t.Substring(c + 1);
                    if (k == "tag") { Tags.Add(v); continue; }
                    if (k == "ext") { foreach (var e in v.Split(',', StringSplitOptions.RemoveEmptyEntries)) Exts.Add(e.StartsWith(".") ? e : "." + e); continue; }
                    if (k == "in") { foreach (var e in v.Split(',', StringSplitOptions.RemoveEmptyEntries)) Ins.Add(e.ToLowerInvariant()); continue; }
                }
                (orNext || orPrev ? Any : All).Add(t);
            }
            return this;
        }

        /// <summary>ADVANCED's four boxes: all of these, any of these, none of these, an exact phrase.</summary>
        public Query AddBoxes(string all, string any, string none, string phrase)
        {
            foreach (var (t, q) in Tokens(all ?? "")) (q ? Phrases : All).Add(t);
            foreach (var (t, _) in Tokens(any ?? "")) if (t != "OR") Any.Add(t);
            foreach (var (t, _) in Tokens(none ?? "")) None.Add(t.TrimStart('-'));
            if (!string.IsNullOrWhiteSpace(phrase)) Phrases.Add(phrase.Trim().Trim('"'));
            return this;
        }

        private static List<(string t, bool quoted)> Tokens(string s)
        {
            var l = new List<(string, bool)>(); var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch == '"')
                {
                    int j = s.IndexOf('"', i + 1); if (j < 0) j = s.Length;
                    var ph = s.Substring(i + 1, j - i - 1).Trim();
                    if (sb.Length > 0 && sb[sb.Length - 1] == '-') { sb.Length--; Flush(); if (ph.Length > 0) l.Add(("-" + ph, false)); }
                    else { Flush(); if (ph.Length > 0) l.Add((ph, true)); }
                    i = j; continue;
                }
                if (char.IsWhiteSpace(ch)) { Flush(); continue; }
                sb.Append(ch);
            }
            Flush();
            return l;
            void Flush() { if (sb.Length > 0) { l.Add((sb.ToString(), false)); sb.Clear(); } }
        }

        /// <summary>
        /// Whether a thing matches, and how well: <paramref name="score"/> rates one term against it (0 = no). Every ALL
        /// term and phrase must score; one ANY term must when there are any; no NONE term may (exactly, never fuzzily).
        /// </summary>
        public double Rate(Func<string, bool, double> score, bool tagsToo = false)
        {
            if (Empty) return 0;
            double sum = 0;
            foreach (var t in All) { var s = score(t, Fuzzy); if (s <= 0) return 0; sum += s; }
            foreach (var p in Phrases) { var s = score(p, false); if (s <= 0) return 0; sum += s + 0.3; }
            if (Any.Count > 0) { double best = 0; foreach (var t in Any) best = Math.Max(best, score(t, Fuzzy)); if (best <= 0) return 0; sum += best; }
            if (Tags.Count > 0) { if (!tagsToo) return 0; foreach (var t in Tags) { var s = score(t, Fuzzy); if (s <= 0) return 0; sum += s; } }
            foreach (var n in None) if (score(n, false) > 0) return 0;
            return sum;
        }
    }

    /// <summary>Fuzzy matching for names, tags and projects: exact beats a word start beats a typo beats letters in order.</summary>
    public static class Fuzzy
    {
        /// <summary>
        /// How well <paramref name="term"/> matches <paramref name="text"/>: 1.2 a whole word, 1.1 a word's start, 1 inside
        /// a word, 0.75 one typo away from a word (two for long terms), 0.6 a typo'd word start (terms of 5+), 0.4 its letters in order
        /// close together (names only), 0 no.
        /// </summary>
        public static double Score(string term, string text, bool fuzzy, bool letters = false)
        {
            if (string.IsNullOrEmpty(term) || string.IsNullOrEmpty(text)) return 0;
            int at = text.IndexOf(term, StringComparison.OrdinalIgnoreCase);
            if (at >= 0)
            {
                bool start = at == 0 || !char.IsLetterOrDigit(text[at - 1]) || (char.IsUpper(text[at]) && char.IsLower(text[at - 1]));
                int end = at + term.Length;
                bool whole = start && (end >= text.Length || !char.IsLetterOrDigit(text[end]) || (char.IsUpper(text[end]) && char.IsLower(text[end - 1])));
                return whole ? 1.2 : start ? 1.1 : 1.0;
            }
            if (!fuzzy || term.Length < 3) return 0;
            int max = term.Length >= 8 ? 2 : term.Length >= 4 ? 1 : 0;
            double best = 0;
            if (max > 0)
                foreach (var w in Words(text))
                {
                    if (Math.Abs(w.Length - term.Length) <= max && Distance(term, w, max) <= max) return 0.75;
                    if (term.Length >= 5 && w.Length > term.Length && Distance(term, w.Substring(0, term.Length), 1) <= 1) best = Math.Max(best, 0.6);   // a typo while still typing a long word
                }
            if (best > 0) return best;
            if (letters && term.Length >= 3) { var c = InOrder(term, text); if (c > 0) return 0.4 * c; }
            return 0;
        }

        /// <summary>The words of a name: split at anything that isn't a letter or digit, and at camelCase humps.</summary>
        public static IEnumerable<string> Words(string s)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (!char.IsLetterOrDigit(c)) { if (sb.Length > 0) { yield return sb.ToString(); sb.Clear(); } continue; }
                if (sb.Length > 0 && char.IsUpper(c) && char.IsLower(s[i - 1])) { yield return sb.ToString(); sb.Clear(); }
                sb.Append(c);
            }
            if (sb.Length > 0) yield return sb.ToString();
        }

        /// <summary>Optimal string alignment distance (a swap of two letters counts once), stopping past <paramref name="max"/>.</summary>
        public static int Distance(string a, string b, int max)
        {
            a = a.ToLowerInvariant(); b = b.ToLowerInvariant();
            int n = a.Length, m = b.Length;
            if (Math.Abs(n - m) > max) return max + 1;
            var d = new int[n + 1, m + 1];
            for (int i = 0; i <= n; i++) d[i, 0] = i;
            for (int j = 0; j <= m; j++) d[0, j] = j;
            for (int i = 1; i <= n; i++)
            {
                int rowMin = int.MaxValue;
                for (int j = 1; j <= m; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    int v = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) v = Math.Min(v, d[i - 2, j - 2] + 1);
                    d[i, j] = v; rowMin = Math.Min(rowMin, v);
                }
                if (rowMin > max) return max + 1;
            }
            return d[n, m];
        }

        /// <summary>The term's letters in order inside the text: 0 when they aren't, up to 1 when they sit close together.</summary>
        public static double InOrder(string term, string text)
        {
            int ti = 0, first = -1, last = -1;
            for (int i = 0; i < text.Length && ti < term.Length; i++)
                if (char.ToLowerInvariant(text[i]) == char.ToLowerInvariant(term[ti])) { if (first < 0) first = i; last = i; ti++; }
            if (ti < term.Length) return 0;
            double span = last - first + 1;
            double tight = term.Length / span;
            return tight < 0.34 ? 0 : tight;
        }
    }

    /// <summary>Where a file lives, as search shows it.</summary>
    public enum PlaceKind { Project, Lab, Codex, Warehouse, Code }

    /// <summary>A folder search reads: its kind, its name and the project it belongs to (when it's one project's folder).</summary>
    public sealed class Root
    {
        public string Name = "", Path = "", ProjectKey, ProjectName;
        public PlaceKind Kind;
    }

    /// <summary>A folder that belongs to a project (a repo, a Lab project's folder).</summary>
    public sealed class Owner { public string Path = "", Key = "", Name = ""; }

    public enum FileKind { Folder, Doc, Code, Office, Image, Other }

    public sealed class Entry
    {
        public string Path = "", Name = "", RootName = "", ProjectKey, ProjectName;
        public PlaceKind Place;
        public FileKind Kind;
        public bool IsDir, CloudOnly;
        public long Size;
        public DateTime Modified;
        public string Ext => IsDir ? "" : System.IO.Path.GetExtension(Name).ToLowerInvariant();
    }

    /// <summary>Every file and folder in the places search reads (not .git, bin, obj, node_modules...). Built in the background.</summary>
    public sealed class Catalog
    {
        public List<Entry> Entries = new List<Entry>();
        public DateTime Built;
        public TimeSpan Took;
        public int Skipped;

        public static readonly HashSet<string> SkipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".git", ".vs", "bin", "obj", "node_modules", "packages", ".gradle", "build", ".idea", "__pycache__", ".venv", "venv", "dist", ".next", "TestResults" };
        public static readonly HashSet<string> DocExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".md", ".txt", ".csv", ".tsv", ".json", ".yaml", ".yml", ".log", ".ini", ".toml", ".html", ".htm", ".xml", ".rtf", ".markdown", ".org", ".tex" };
        public static readonly HashSet<string> CodeExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".cs", ".xaml", ".csproj", ".props", ".targets", ".sln", ".slnx", ".ps1", ".psm1", ".py", ".js", ".mjs", ".ts", ".tsx", ".jsx", ".kt", ".kts", ".java", ".gradle", ".c", ".cpp", ".cc", ".h", ".hpp", ".go", ".rs", ".sh", ".bat", ".cmd", ".sql", ".css", ".scss", ".lua", ".rb", ".php", ".swift", ".vue", ".svelte", ".hlsl", ".glsl", ".fx", ".gitignore", ".editorconfig", ".resx", ".config", ".manifest" };
        public static readonly HashSet<string> OfficeExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".pdf", ".docx", ".doc", ".xlsx", ".xlsm", ".xls", ".pptx", ".ppt", ".one", ".msg", ".eml", ".odt", ".ods", ".epub" };
        public static readonly HashSet<string> ImageExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".tif", ".tiff", ".webp", ".heic", ".heif", ".raw", ".cr2", ".cr3", ".nef", ".arw", ".dng", ".psd", ".svg", ".ico" };

        public static FileKind KindOf(string ext) =>
            DocExt.Contains(ext) ? FileKind.Doc : CodeExt.Contains(ext) ? FileKind.Code : OfficeExt.Contains(ext) ? FileKind.Office : ImageExt.Contains(ext) ? FileKind.Image : FileKind.Other;

        public static bool IsCloudOnly(FileAttributes a) =>
            (a & (FileAttributes)0x400000) != 0 /* RECALL_ON_DATA_ACCESS */ || (a & (FileAttributes)0x40000) != 0 /* RECALL_ON_OPEN */ || (a & FileAttributes.Offline) != 0;

        /// <summary>Reads every root (a path inside two roots is read once, under the deeper one). Never opens a file.</summary>
        public static Catalog Build(IEnumerable<Root> roots, IEnumerable<Owner> owners, CancellationToken ct = default, int max = 600000)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var cat = new Catalog();
            var rs = roots.Where(r => !string.IsNullOrEmpty(r.Path) && Directory.Exists(r.Path)).Select(r => { r.Path = Trim(r.Path); return r; }).ToList();
            var own = owners.Where(o => !string.IsNullOrEmpty(o.Path)).Select(o => new Owner { Path = Trim(o.Path), Key = o.Key, Name = o.Name }).OrderByDescending(o => o.Path.Length).ToList();
            var rootPaths = new HashSet<string>(rs.Select(r => r.Path), StringComparer.OrdinalIgnoreCase);
            var opts = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System, RecurseSubdirectories = false, ReturnSpecialDirectories = false };
            foreach (var r in rs.OrderBy(r => r.Path.Length))
            {
                var stack = new Stack<string>(); stack.Push(r.Path);
                while (stack.Count > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    if (cat.Entries.Count >= max) { cat.Skipped++; break; }
                    var dir = stack.Pop();
                    try
                    {
                        foreach (var e in new DirectoryInfo(dir).EnumerateFileSystemInfos("*", opts))
                        {
                            bool isDir = e is DirectoryInfo;
                            if (isDir && (SkipDirs.Contains(e.Name) || IsScratch(e.Name) || rootPaths.Contains(e.FullName))) continue;   // a deeper root reads it itself
                            var o = OwnerOf(own, e.FullName);
                            var en = new Entry
                            {
                                Path = e.FullName, Name = e.Name, RootName = r.Name, Place = r.Kind, IsDir = isDir,
                                ProjectKey = o?.Key ?? r.ProjectKey, ProjectName = o?.Name ?? r.ProjectName,
                                Modified = e.LastWriteTime,
                            };
                            if (isDir) { en.Kind = FileKind.Folder; stack.Push(e.FullName); }
                            else { var f = (FileInfo)e; en.Size = f.Length; en.CloudOnly = IsCloudOnly(f.Attributes); en.Kind = KindOf(f.Extension); }
                            cat.Entries.Add(en);
                        }
                    }
                    catch (Exception) { }
                }
            }
            cat.Built = DateTime.Now; cat.Took = sw.Elapsed;
            return cat;
        }

        /// <summary>A repo's scratch folder (_devSpace, or whatever it's renamed to: anything ending in "devSpace"): never
        /// read, it can hold hundreds of GB of build output and game assets.</summary>
        public static bool IsScratch(string name) => name.EndsWith("devSpace", StringComparison.OrdinalIgnoreCase);

        private static string Trim(string p) => p.TrimEnd('\\', '/');

        private static Owner OwnerOf(List<Owner> own, string path)
        {
            foreach (var o in own)
                if (path.Length > o.Path.Length && path.StartsWith(o.Path, StringComparison.OrdinalIgnoreCase) && (path[o.Path.Length] == '\\' || path[o.Path.Length] == '/')) return o;
            return null;
        }
    }

    public sealed class NameHit { public Entry E; public double Score; }

    public sealed class Line { public int No; public string Text = ""; }

    public sealed class TextHit
    {
        public Entry E; public double Score; public int Count;
        public List<Line> Lines = new List<Line>();
    }

    public sealed class Found
    {
        public List<NameHit> Names = new List<NameHit>();
        public List<TextHit> Inside = new List<TextHit>();
        public int Scanned, SkippedCloud, SkippedBig;
        public TimeSpan NamesTook, InsideTook;
    }

    /// <summary>The search itself: names (fuzzy) and what's inside text files (exact words, case ignored).</summary>
    public static class Finder
    {
        public const long TextLimit = 2L << 20;

        public static bool InPlace(Query q, Entry e)
        {
            if (q.Ins.Count == 0) return true;
            string p = e.Place switch { PlaceKind.Codex => "codex", PlaceKind.Warehouse => "warehouse", PlaceKind.Lab => "lab", PlaceKind.Code => "code", _ => "project" };
            return q.Ins.Contains(p) || (p == "project" && (q.Ins.Contains("lab") || q.Ins.Contains("code") || q.Ins.Contains("catalyzer"))) || (p is "lab" or "code" && q.Ins.Contains("catalyzer")) || (e.ProjectName != null && q.Ins.Contains(e.ProjectName.ToLowerInvariant()));
        }

        public static bool ExtOk(Query q, Entry e) => q.Exts.Count == 0 || (!e.IsDir && q.Exts.Contains(e.Ext));

        /// <summary>Files and folders whose names match, best first (then newest).</summary>
        public static List<NameHit> Names(Catalog cat, Query q, int max = 2000, CancellationToken ct = default)
        {
            var hits = new List<NameHit>();
            if (q.Empty || q.Tags.Count > 0 && q.All.Count + q.Any.Count + q.Phrases.Count == 0) return hits;
            foreach (var e in cat.Entries)
            {
                if (!InPlace(q, e) || !ExtOk(q, e)) continue;
                var s = q.Rate((t, fz) => Fuzzy.Score(t, e.Name, fz, letters: true));
                if (s > 0) hits.Add(new NameHit { E = e, Score = s + (e.IsDir ? 0.05 : 0) });
                if ((hits.Count & 1023) == 0) ct.ThrowIfCancellationRequested();
            }
            return hits.OrderByDescending(h => h.Score).ThenByDescending(h => h.E.Modified).Take(max).ToList();
        }

        /// <summary>
        /// Text files whose words match: every ALL word somewhere in the file (not one line), a phrase as written, one ANY
        /// word, no NONE word. Never reads a cloud-only file (that would download it) or one over 2 MB. Up to three lines
        /// shown per file. Reads in parallel; <paramref name="cache"/> keeps texts between searches.
        /// </summary>
        public static List<TextHit> Inside(Catalog cat, Query q, TextCache cache, Found stats, bool code = true, int max = 1500, CancellationToken ct = default)
        {
            var hits = new ConcurrentBag<TextHit>();
            if (q.All.Count + q.Any.Count + q.Phrases.Count == 0) return new List<TextHit>();
            var files = cat.Entries.Where(e => !e.IsDir && (e.Kind == FileKind.Doc || (code && e.Kind == FileKind.Code)) && InPlace(q, e) && ExtOk(q, e)).ToList();
            int scanned = 0, cloud = 0, big = 0;
            var terms = q.Positive.ToArray();
            Parallel.ForEach(files, new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2) }, e =>
            {
                if (e.CloudOnly) { Interlocked.Increment(ref cloud); return; }
                if (e.Size > TextLimit) { Interlocked.Increment(ref big); return; }
                var text = cache.Get(e);
                if (text == null) return;
                Interlocked.Increment(ref scanned);
                var s = q.Rate((t, _) => text.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0);
                if (s <= 0) return;
                var h = new TextHit { E = e, Score = s };
                Snip(text, terms, h);
                hits.Add(h);
            });
            stats.Scanned = scanned; stats.SkippedCloud = cloud; stats.SkippedBig = big;
            return hits.OrderByDescending(h => h.E.Kind == FileKind.Doc).ThenByDescending(h => h.Count).ThenByDescending(h => h.E.Modified).Take(max).ToList();
        }

        /// <summary>Counts the lines that hold a term and keeps the first three (trimmed around the match).</summary>
        public static void Snip(string text, string[] terms, TextHit h, int keep = 3)
        {
            int no = 0, pos = 0;
            while (pos <= text.Length)
            {
                int end = text.IndexOf('\n', pos); if (end < 0) end = text.Length;
                no++;
                var line = text.AsSpan(pos, end - pos);
                int at = -1;
                foreach (var t in terms) { int i = line.IndexOf(t.AsSpan(), StringComparison.OrdinalIgnoreCase); if (i >= 0 && (at < 0 || i < at)) at = i; }
                if (at >= 0)
                {
                    h.Count++;
                    if (h.Lines.Count < keep) h.Lines.Add(new Line { No = no, Text = Around(line.ToString().TrimEnd('\r'), at) });
                }
                pos = end + 1;
            }
        }

        /// <summary>A long line cut to about 160 characters around a match.</summary>
        public static string Around(string line, int at, int width = 160)
        {
            var t = line.Replace('\t', ' ');
            if (t.Length <= width) return t.Trim();
            int s = Math.Max(0, Math.Min(at - 50, t.Length - width));
            return (s > 0 ? "…" : "") + t.Substring(s, Math.Min(width, t.Length - s)).Trim() + (s + width < t.Length ? "…" : "");
        }
    }

    /// <summary>Texts read for search, kept between searches while they're unchanged (about 120 MB at most).</summary>
    public sealed class TextCache
    {
        private readonly ConcurrentDictionary<string, (long len, DateTime at, string text)> _d = new ConcurrentDictionary<string, (long, DateTime, string)>(StringComparer.OrdinalIgnoreCase);
        private long _chars;
        public long Chars => Interlocked.Read(ref _chars);
        public int Count => _d.Count;
        public long Limit = 60_000_000;

        public string Get(Entry e)
        {
            if (_d.TryGetValue(e.Path, out var v) && v.len == e.Size && v.at == e.Modified) return v.text;
            string text;
            try
            {
                using var fs = new FileStream(e.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var r = new StreamReader(fs, Encoding.UTF8, true);
                text = r.ReadToEnd();
            }
            catch { return null; }
            if (text.IndexOf('\0') >= 0) text = "";   // binary under a text name
            if (Interlocked.Read(ref _chars) + text.Length > Limit) { _d.Clear(); Interlocked.Exchange(ref _chars, 0); }
            if (_d.TryGetValue(e.Path, out var old)) Interlocked.Add(ref _chars, -old.text.Length);
            _d[e.Path] = (e.Size, e.Modified, text);
            Interlocked.Add(ref _chars, text.Length);
            return text;
        }

        public void Clear() { _d.Clear(); Interlocked.Exchange(ref _chars, 0); }
    }

    /// <summary>A file Windows has tagged (System.Keywords) or titled, from the Windows Search index.</summary>
    public sealed class Tagged
    {
        public string Path = "", Name = "", Title, Comment, Author;
        public string[] Tags = Array.Empty<string>();
        public long Size; public DateTime Modified;
        public PlaceKind Place; public string RootName = "";
        public double Score;
        public List<string> MatchedTags = new List<string>();

        /// <summary>Rates the query against the tags (and title, comment, author); remembers which tags matched.</summary>
        public double Rate(Query q)
        {
            MatchedTags.Clear();
            double ScoreOf(string t, bool fz)
            {
                double best = 0;
                foreach (var tag in Tags) { var s = Fuzzy.Score(t, tag, fz); if (s > 0) { if (!MatchedTags.Contains(tag)) MatchedTags.Add(tag); best = Math.Max(best, s + 0.1); } }
                foreach (var f in new[] { Title, Comment, Author }) if (!string.IsNullOrEmpty(f)) best = Math.Max(best, Fuzzy.Score(t, f, fz) * 0.8);
                return best;
            }
            var all = new Query { Fuzzy = q.Fuzzy };
            all.All.AddRange(q.All); all.Any.AddRange(q.Any); all.Phrases.AddRange(q.Phrases); all.None.AddRange(q.None); all.Tags.AddRange(q.Tags);
            return Score = all.Rate(ScoreOf, tagsToo: true);
        }
    }
}
