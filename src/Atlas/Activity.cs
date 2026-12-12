using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Atlas
{
    /// <summary>
    /// A project's activity over the last 365 days (chunk S, R79; contract docs/design/DECK.md D6), day 0 = 364 days ago,
    /// day 364 = today. Five counts a day:
    ///   Mine   commits by this PC's git user.email (every branch)        All     every commit, anyone's
    ///   Files  files written that day (repo work tree + its Lab folder)  Notes   dated lines in its NOTES.md files
    ///   Syncs  saves to OneDrive and pushes for it, from Atlas's own log
    /// Nothing here touches the UI; <see cref="Get"/> caches a build in %LOCALAPPDATA%\Atlas\activity for 15 minutes.
    /// </summary>
    public sealed class ActivityData
    {
        public const int Days = 365;
        public string Start { get; set; }   // yyyy-MM-dd of day 0
        public DateTime Built { get; set; }
        public int[] Mine { get; set; } = new int[Days];
        public int[] All { get; set; } = new int[Days];
        public int[] Files { get; set; } = new int[Days];
        public int[] Notes { get; set; } = new int[Days];
        public int[] Syncs { get; set; } = new int[Days];
        public DateTime StartDate => DateTime.ParseExact(Start, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public static class ActivityIndex
    {
        public static readonly string[] SkipDirs = { ".git", "bin", "obj", "_devSpace", "node_modules", ".vs", "packages", "⌬ Catalyzer", "_Catalyzer", ".gradle", "build", ".idea" };
        public const int MaxFiles = 40000;
        private static readonly Regex NoteLine = new Regex(@"^\s*-\s*(\d{4}-\d{2}-\d{2})\b", RegexOptions.Compiled);
        private static string CacheDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Atlas", "activity");

        public static ActivityData Empty(DateTime today) => new ActivityData { Start = today.Date.AddDays(-(ActivityData.Days - 1)).ToString("yyyy-MM-dd"), Built = DateTime.Now };

        private static int Index(ActivityData d, DateTime day) { var i = (int)(day.Date - d.StartDate).TotalDays; return i >= 0 && i < ActivityData.Days ? i : -1; }

        /// <summary>`git log --format=%ad%x09%ae --date=short` lines: every commit into All, yours (by email, any case) into Mine too.</summary>
        public static void AddCommits(ActivityData d, string log, string myEmail)
        {
            foreach (var raw in (log ?? "").Split('\n'))
            {
                var parts = raw.Trim().Split('\t');
                if (parts.Length == 0 || !DateTime.TryParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) continue;
                int i = Index(d, day); if (i < 0) continue;
                d.All[i]++;
                if (!string.IsNullOrEmpty(myEmail) && parts.Length > 1 && string.Equals(parts[1].Trim(), myEmail.Trim(), StringComparison.OrdinalIgnoreCase)) d.Mine[i]++;
            }
        }

        /// <summary>Last-write dates under a folder (skipping build output, .git, scratch and Atlas's own folders), at most
        /// <see cref="MaxFiles"/> files.</summary>
        public static void AddFiles(ActivityData d, string folder)
        {
            if (folder == null || !Directory.Exists(folder)) return;
            var start = d.StartDate; int seen = 0;
            var stack = new Stack<string>(); stack.Push(folder);
            while (stack.Count > 0 && seen < MaxFiles)
            {
                var dir = stack.Pop();
                try
                {
                    foreach (var sub in Directory.EnumerateDirectories(dir))
                    {
                        var n = Path.GetFileName(sub);
                        if (SkipDirs.Contains(n, StringComparer.OrdinalIgnoreCase)) continue;
                        try { if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) continue; } catch { continue; }
                        stack.Push(sub);
                    }
                    foreach (var f in Directory.EnumerateFiles(dir))
                    {
                        if (++seen > MaxFiles) break;
                        DateTime w; try { w = File.GetLastWriteTime(f); } catch { continue; }
                        if (w < start) continue;
                        int i = Index(d, w); if (i >= 0) d.Files[i]++;
                    }
                }
                catch { }
            }
        }

        /// <summary>NOTES lines that start with their date: `- 2026-12-12 09:34 — the note`.</summary>
        public static void AddNotes(ActivityData d, string text)
        {
            foreach (var line in (text ?? "").Split('\n'))
            {
                var m = NoteLine.Match(line); if (!m.Success) continue;
                if (DateTime.TryParseExact(m.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) { int i = Index(d, day); if (i >= 0) d.Notes[i]++; }
            }
        }

        /// <summary>Atlas's log: `2026-12-12 09:27:49.777  Atlas git: SAVED TO ONEDRIVE (911 KB)` and pushes, for this name.</summary>
        public static void AddSyncs(ActivityData d, IEnumerable<string> logLines, string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            var a = "  " + name + " git: "; var b = "  " + name + " notes: ";
            foreach (var line in logLines ?? Enumerable.Empty<string>())
            {
                if (line.Length < 12) continue;
                if (line.IndexOf(a, StringComparison.OrdinalIgnoreCase) < 0 && line.IndexOf(b, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (line.IndexOf("SAVED TO ONEDRIVE", StringComparison.OrdinalIgnoreCase) < 0 && line.IndexOf("PUSHED", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!DateTime.TryParseExact(line.Substring(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) continue;
                int i = Index(d, day); if (i >= 0) d.Syncs[i]++;
            }
        }

        /// <summary>Build it from scratch: <paramref name="repo"/> (a git work tree, or null), <paramref name="lab"/> (its Lab
        /// folder, or null), the card's name (for the log).</summary>
        public static ActivityData Build(string repo, string lab, string name, DateTime today, IEnumerable<string> logLines = null)
        {
            var d = Empty(today);
            if (repo != null && Directory.Exists(Path.Combine(repo, ".git")))
            {
                var email = Git(repo, "config user.email");
                AddCommits(d, Git(repo, "log --all --since=" + d.Start + " --format=%ad%x09%ae --date=short"), email);
                AddFiles(d, repo);
                foreach (var n in new[] { Path.Combine(repo, "docs", "NOTES.md"), Path.Combine(repo, "NOTES.md") }) if (File.Exists(n)) try { AddNotes(d, File.ReadAllText(n)); } catch { }
            }
            if (lab != null && Directory.Exists(lab) && !string.Equals(lab, repo, StringComparison.OrdinalIgnoreCase))
            {
                AddFiles(d, lab);
                var n = Path.Combine(lab, "NOTES.md"); if (File.Exists(n)) try { AddNotes(d, File.ReadAllText(n)); } catch { }
            }
            AddSyncs(d, logLines ?? LogLines(), name);
            d.Built = DateTime.Now;
            return d;
        }

        /// <summary>The cached build when it's under 15 minutes old (and from today), else a fresh one, saved.</summary>
        public static ActivityData Get(string repo, string lab, string name, bool fresh = false)
        {
            var key = Hash((repo ?? "") + "|" + (lab ?? ""));
            var f = Path.Combine(CacheDir, key + ".json");
            if (!fresh)
                try
                {
                    if (File.Exists(f))
                    {
                        var c = JsonSerializer.Deserialize<ActivityData>(File.ReadAllText(f));
                        if (c != null && c.Built.Date == DateTime.Today && DateTime.Now - c.Built < TimeSpan.FromMinutes(15) && c.Mine?.Length == ActivityData.Days) return c;
                    }
                }
                catch { }
            var d = Build(repo, lab, name, DateTime.Today);
            try { Directory.CreateDirectory(CacheDir); File.WriteAllText(f, JsonSerializer.Serialize(d)); } catch (Exception ex) { Log.Write("activity cache: " + ex.Message); }
            return d;
        }

        private static string Hash(string s) { using var h = System.Security.Cryptography.SHA1.Create(); return Convert.ToHexString(h.ComputeHash(Encoding.UTF8.GetBytes(s.ToLowerInvariant()))).Substring(0, 16).ToLowerInvariant(); }

        private static List<string> LogLines()
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Atlas");
            var l = new List<string>();
            foreach (var n in new[] { "log.txt.old", "log.txt" })
                try { var p = Path.Combine(dir, n); if (File.Exists(p)) using (var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (var r = new StreamReader(fs)) { string x; while ((x = r.ReadLine()) != null) l.Add(x); } } catch { }
            return l;
        }

        private static string Git(string dir, string args)
        {
            try
            {
                var psi = new ProcessStartInfo("git", "-C \"" + dir + "\" " + args) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8 };
                psi.Environment["GIT_TERMINAL_PROMPT"] = "0";
                using var p = Process.Start(psi);
                var o = p.StandardOutput.ReadToEndAsync(); p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(60000)) { try { p.Kill(true); } catch { } return ""; }
                return o.Result.Trim();
            }
            catch { return ""; }
        }
    }

    /// <summary>
    /// What's selected on the board (DECK.md D4): nothing, one card, several, or a group. Click = that one alone;
    /// additive (Ctrl, Shift or MULTI-SELECT) = add or drop it, never empty by dropping the last; a group replaces cards.
    /// Kept by folder, so a rescan keeps it.
    /// </summary>
    public sealed class Selection
    {
        public enum Kind { None, One, Many, Group }
        private readonly List<string> _keys = new List<string>();
        public IReadOnlyList<string> Keys => _keys;
        public string GroupId { get; private set; }
        public Kind Now => GroupId != null ? Kind.Group : _keys.Count == 0 ? Kind.None : _keys.Count == 1 ? Kind.One : Kind.Many;
        public event Action Changed;
        public bool Has(string key) => GroupId == null && _keys.Any(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));

        public void Click(string key, bool additive)
        {
            if (GroupId != null) { GroupId = null; _keys.Clear(); }
            if (!additive) { _keys.Clear(); _keys.Add(key); }
            else if (Has(key)) { if (_keys.Count > 1) _keys.RemoveAll(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase)); }
            else _keys.Add(key);
            Changed?.Invoke();
        }
        public void PickGroup(string id) { _keys.Clear(); GroupId = id; Changed?.Invoke(); }
        public void Clear() { if (Now == Kind.None) return; _keys.Clear(); GroupId = null; Changed?.Invoke(); }
        /// <summary>After a rescan: drop keys that are gone (silently when nothing changed).</summary>
        public void Keep(Func<string, bool> exists) { int n = _keys.RemoveAll(k => !exists(k)); if (n > 0) Changed?.Invoke(); }
    }
}
