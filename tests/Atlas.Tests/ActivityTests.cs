using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Atlas.Tests
{
    /// <summary>The activity index (chunk S, R79) and the selection rules (D4).</summary>
    public class ActivityTests : IDisposable
    {
        private readonly string _tmp = Path.Combine(Path.GetTempPath(), "activity-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        public ActivityTests() { Directory.CreateDirectory(_tmp); }
        public void Dispose() { try { Directory.Delete(_tmp, true); } catch { } }
        private static readonly DateTime Today = new DateTime(2026, 12, 12);

        [Fact]
        public void DaysRunFromAYearAgoToToday()
        {
            var d = ActivityIndex.Empty(Today);
            Assert.Equal("2025-12-13", d.Start);
            Assert.Equal(365, d.Mine.Length);
        }

        [Fact]
        public void CommitsCountForEveryoneAndForYouByEmail()
        {
            var d = ActivityIndex.Empty(Today);
            ActivityIndex.AddCommits(d, "2026-12-12\tme@example.com\n2026-12-12\tsomeone@example.com\n2026-12-11\tME@example.com\n2020-01-01\tme@example.com\nnot a line", "me@example.com");
            Assert.Equal(2, d.All[364]); Assert.Equal(1, d.Mine[364]);
            Assert.Equal(1, d.All[363]); Assert.Equal(1, d.Mine[363]);
            Assert.Equal(3, d.All.Sum());   // the 2020 one is outside the year
        }

        [Fact]
        public void NotesCountByTheirDateAndSyncsByTheLog()
        {
            var d = ActivityIndex.Empty(Today);
            ActivityIndex.AddNotes(d, "# NOTES\n- 2026-12-12 09:34 — one\n- 2026-12-12 10:00 — two\n  - 2026-12-01 — nested\nplain line 2026-12-12\n");
            Assert.Equal(2, d.Notes[364]); Assert.Equal(1, d.Notes.Sum() - 2);
            ActivityIndex.AddSyncs(d, new[]
            {
                "2026-12-12 09:27:49.777  Atlas git: SAVED TO ONEDRIVE (911 KB)",
                "2026-12-12 09:35:54.913  Atlas notes: NOTES COMMITTED  //  AUTO-SYNCED: SAVED TO ONEDRIVE (898 KB)",
                "2026-12-12 09:40:00.000  Atlas_Android git: SAVED TO ONEDRIVE (6 KB)",   // another card
                "2026-12-12 09:41:00.000  Atlas git: FETCHED",                            // not a sync
            }, "Atlas");
            Assert.Equal(2, d.Syncs[364]); Assert.Equal(2, d.Syncs.Sum());
        }

        [Fact]
        public void FilesCountByLastWriteAndSkipBuildOutput()
        {
            var d = ActivityIndex.Empty(DateTime.Today);
            File.WriteAllText(Path.Combine(_tmp, "a.txt"), "a");
            var old = Path.Combine(_tmp, "old.txt"); File.WriteAllText(old, "o"); File.SetLastWriteTime(old, DateTime.Today.AddYears(-2));
            Directory.CreateDirectory(Path.Combine(_tmp, "bin")); File.WriteAllText(Path.Combine(_tmp, "bin", "x.dll"), "x");
            Directory.CreateDirectory(Path.Combine(_tmp, "⌬ Catalyzer")); File.WriteAllText(Path.Combine(_tmp, "⌬ Catalyzer", "p.bundle"), "b");
            Directory.CreateDirectory(Path.Combine(_tmp, "Songs")); File.WriteAllText(Path.Combine(_tmp, "Songs", "s.wav"), "s");
            ActivityIndex.AddFiles(d, _tmp);
            Assert.Equal(2, d.Files[364]); Assert.Equal(2, d.Files.Sum());
        }

        [Fact]
        public void ARealRepoBuilds()
        {
            TestGit.Run(_tmp, "init -q");
            TestGit.Run(_tmp, "config user.email me@example.com"); TestGit.Run(_tmp, "config user.name Me");
            File.WriteAllText(Path.Combine(_tmp, "f.txt"), "1"); TestGit.Run(_tmp, "add -A"); TestGit.Run(_tmp, "commit -q -m one");
            Directory.CreateDirectory(Path.Combine(_tmp, "docs")); File.WriteAllText(Path.Combine(_tmp, "docs", "NOTES.md"), "- " + DateTime.Today.ToString("yyyy-MM-dd") + " 10:00 — hi\n");
            var d = ActivityIndex.Build(_tmp, null, "X", DateTime.Today, Array.Empty<string>());
            Assert.Equal(1, d.Mine[364]); Assert.Equal(1, d.All[364]);
            Assert.Equal(1, d.Notes[364]);
            Assert.True(d.Files[364] >= 2);
        }

        [Fact]
        public void SelectionRules()
        {
            var s = new Selection(); int fired = 0; s.Changed += () => fired++;
            Assert.Equal(Selection.Kind.None, s.Now);
            s.Click("A", false); Assert.Equal(Selection.Kind.One, s.Now);
            s.Click("B", false); Assert.Equal(new[] { "B" }, s.Keys);                    // a plain click replaces
            s.Click("c", true); Assert.Equal(Selection.Kind.Many, s.Now);               // additive adds
            s.Click("C", true); Assert.Equal(new[] { "B" }, s.Keys);                    // and drops (any case)
            s.Click("B", true); Assert.Equal(new[] { "B" }, s.Keys);                    // never empty by dropping the last
            s.PickGroup("g1"); Assert.Equal(Selection.Kind.Group, s.Now); Assert.False(s.Has("B"));
            s.Click("A", true); Assert.Null(s.GroupId); Assert.Equal(new[] { "A" }, s.Keys);   // a card after a group starts over
            s.Click("B", true); s.Keep(k => k == "B"); Assert.Equal(new[] { "B" }, s.Keys);  // a rescan drops what's gone
            s.Clear(); Assert.Equal(Selection.Kind.None, s.Now);
            Assert.True(fired >= 9);
        }
    }
}
