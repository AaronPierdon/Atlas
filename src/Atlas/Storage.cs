using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Atlas.Cabinet;

namespace Atlas
{
    /// <summary>
    /// Settings → BACKUP &amp; CACHE (2.28): what Atlas keeps on disk, measured; what's safe to clear; old backups past a
    /// retention date; copies of settings.json. Never deletes the newest backup of anything, and everything it removes goes
    /// to the Recycle Bin (OneDrive's own bin for files in OneDrive).
    /// </summary>
    public static class Storage
    {
        public static string LocalFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Atlas");
        public static string SettingsBackups => Path.Combine(Prefs.Folder, "⧌ Backups");

        public sealed class Bucket
        {
            public string Id = "", Name = "", What = "", Path = "";
            public bool IsFile, Clearable;
            public long Bytes; public int Files;
            public string Why;   // why it can't be cleared here
        }

        /// <summary>Atlas's caches in %LOCALAPPDATA%\Atlas: rebuilt on their own when cleared, or kept with a reason.</summary>
        public static List<Bucket> Caches()
        {
            var l = new List<Bucket>
            {
                new Bucket { Id = "activity", Name = "ACTIVITY INDEX", What = "The info pane's 365 days per project. Rebuilt from git and the files the next time it's needed.", Path = System.IO.Path.Combine(LocalFolder, "activity"), Clearable = true },
                new Bucket { Id = "installs", Name = "INSTALL LOGS", What = "The last log of each app installed or updated from APPS.", Path = System.IO.Path.Combine(LocalFolder, "installs"), Clearable = true },
                new Bucket { Id = "logs", Name = "LOGS", What = "Atlas's own log, the agent's and the updater's. Cleared, they start again empty.", Path = LocalFolder, Clearable = true },
                new Bucket { Id = "notes", Name = "NOTES BACKUPS", What = "Every version of each project's NOTES.md Atlas has seen.", Path = NotesCache.Root, Clearable = false, Why = "KEPT TO ITS CAP (GENERAL)" },
                new Bucket { Id = "inbox", Name = "REMOTE INBOX", What = "The working copy of the inbox the phone writes to.", Path = Lab.RemoteInbox.Cache, Clearable = false, Why = "IN USE" },
            };
            foreach (var b in l)
            {
                if (b.Id == "logs")
                {
                    foreach (var f in LogFiles()) { try { var fi = new FileInfo(f); b.Bytes += fi.Length; b.Files++; } catch { } }
                    continue;
                }
                (b.Bytes, b.Files) = SizeOf(b.Path);
            }
            return l;
        }

        private static IEnumerable<string> LogFiles() =>
            new[] { "log.txt", "agent-log.txt", "update.log", "test-log.txt" }.Select(n => System.IO.Path.Combine(LocalFolder, n)).Where(File.Exists);

        /// <summary>Clears one cache. Logs are emptied, not deleted (Atlas is writing one); folders lose their files.</summary>
        public static (int files, long bytes) Clear(Bucket b)
        {
            if (!b.Clearable) return (0, 0);
            int n = 0; long bytes = 0;
            if (b.Id == "logs")
            {
                foreach (var f in LogFiles()) { try { var len = new FileInfo(f).Length; File.WriteAllText(f, ""); n++; bytes += len; } catch { } }
                return (n, bytes);
            }
            if (!Directory.Exists(b.Path)) return (0, 0);
            foreach (var f in Directory.EnumerateFiles(b.Path, "*", SearchOption.AllDirectories).ToList())
                try { var len = new FileInfo(f).Length; File.Delete(f); n++; bytes += len; } catch { }
            return (n, bytes);
        }

        /// <summary>A folder's size (its files' lengths; nothing is opened, so cloud-only files aren't downloaded).</summary>
        public static (long bytes, int files) SizeOf(string dir)
        {
            long b = 0; int n = 0;
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return (0, 0);
            try
            {
                foreach (var f in new DirectoryInfo(dir).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }))
                { b += f.Length; n++; }
            }
            catch { }
            return (b, n);
        }

        // ------------------------------------------------------------------ backups past a date

        /// <summary>
        /// The copies older than <paramref name="cutoff"/>, never the newest copy of a source (so every source keeps at
        /// least one, however old).
        /// </summary>
        public static List<Rotation.Copy> OlderThan(IEnumerable<Rotation.Copy> copies, DateTime cutoff)
        {
            var all = copies.OrderByDescending(c => c.When).ToList();
            return all.Skip(1).Where(c => c.When < cutoff).ToList();
        }

        /// <summary>Bytes of copies made in each of the last 12 months (index 11 = this month).</summary>
        public static long[] ByMonth(IEnumerable<Rotation.Copy> copies, DateTime now)
        {
            var m = new long[12];
            var first = new DateTime(now.Year, now.Month, 1).AddMonths(-11);
            foreach (var c in copies)
            {
                if (c.When < first) continue;
                int i = (c.When.Year - first.Year) * 12 + c.When.Month - first.Month;
                if (i >= 0 && i < 12) m[i] += c.Bytes;
            }
            return m;
        }

        public static bool ToRecycleBin(string path)
        {
            try { Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); return true; }
            catch (Exception ex) { Log.Write("recycle " + System.IO.Path.GetFileName(path) + ": " + ex.Message); return false; }
        }

        // ------------------------------------------------------------------ settings copies

        public sealed class SettingsCopy { public string Path = ""; public DateTime When; public long Bytes; }

        public static List<SettingsCopy> SettingsCopies()
        {
            if (!Directory.Exists(SettingsBackups)) return new List<SettingsCopy>();
            return Directory.GetFiles(SettingsBackups, "settings *.json").Select(f => new FileInfo(f)).Select(f => new SettingsCopy { Path = f.FullName, When = f.LastWriteTime, Bytes = f.Length }).OrderByDescending(c => c.When).ToList();
        }

        /// <summary>
        /// Copies settings.json into %APPDATA%\Atlas\⧌ Backups (or <paramref name="to"/>) when it differs from the newest
        /// copy, keeping the last <paramref name="keep"/>. Null when nothing needed saving.
        /// </summary>
        public static string SaveSettingsCopy(string to = null, int keep = 30, bool force = false)
        {
            if (Prefs.Offline) return null;
            var src = System.IO.Path.Combine(Prefs.Folder, "settings.json");
            if (!File.Exists(src)) return null;
            var text = File.ReadAllText(src);
            if (to != null) { File.WriteAllText(to, text); return to; }
            Directory.CreateDirectory(SettingsBackups);
            var copies = SettingsCopies();
            if (!force && copies.Count > 0) { try { if (File.ReadAllText(copies[0].Path) == text) return null; } catch { } }
            var file = System.IO.Path.Combine(SettingsBackups, "settings " + DateTime.Now.ToString("yyyy-MM-dd HHmmss") + ".json");
            File.WriteAllText(file, text);
            foreach (var old in SettingsCopies().Skip(keep)) try { File.Delete(old.Path); } catch { }
            return file;
        }

        /// <summary>Reads a settings copy; null (and why) when it isn't Atlas settings.</summary>
        public static PrefsData ReadSettings(string file, out string why)
        {
            why = null;
            try
            {
                var v = JsonSerializer.Deserialize<PrefsData>(File.ReadAllText(file), new JsonSerializerOptions { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
                if (v == null || v.Roots == null) { why = "not Atlas settings"; return null; }
                return v;
            }
            catch (Exception ex) { why = ex.Message; return null; }
        }

        public static string Size(long b) => b >= 1L << 30 ? (b / (double)(1L << 30)).ToString("0.0") + " GB" : b >= 1L << 20 ? (b / (double)(1L << 20)).ToString("0.0") + " MB" : b >= 1024 ? (b / 1024.0).ToString("0") + " KB" : b + " B";
    }
}
