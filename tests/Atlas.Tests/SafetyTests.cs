using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Atlas.Lab;
using Xunit;
using GitRepo = Atlas.Repo;

namespace Atlas.Tests
{
    /// <summary>2.25.1, the safety pass (Aaron, 2026-12-12: "make sure nothing can go wrong... can it silently never
    /// update"): OneDrive's history file is never replaced blind, GitHub's mirror falling behind and a failed check both
    /// show, a conflict copy with work in it is reported, and note backups outlive a project on the board.</summary>
    [Collection("LabSettings")]
    public class SafetyTests : IDisposable
    {
        private readonly string _tmp = Path.Combine(Path.GetTempPath(), "safety-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        public SafetyTests() { Directory.CreateDirectory(_tmp); }
        public void Dispose() { try { foreach (var f in Directory.GetFiles(_tmp, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal); Directory.Delete(_tmp, true); } catch { } }
        private static string Git(string dir, string args) => TestGit.Run(dir, args);
        private string Bundle => Path.Combine(_tmp, "OneDrive", "Synth", "⌬ Catalyzer", "Synth.bundle");

        private string NewRepo(string pc)
        {
            var d = Path.Combine(_tmp, pc, "Synth"); Directory.CreateDirectory(d);
            Git(Path.GetDirectoryName(d), "init -q -b main \"" + d + "\"");
            Git(d, "config user.email t@example.com"); Git(d, "config user.name T");
            File.WriteAllText(Path.Combine(d, "a.txt"), "1"); Git(d, "add -A"); Git(d, "commit -q -m one");
            return d;
        }

        [Fact]
        public async Task AnUnreadableOneDriveCopyIsNeverReplaced()
        {
            var pc = NewRepo("PC");
            Directory.CreateDirectory(Path.GetDirectoryName(Bundle));
            File.WriteAllText(Bundle, "half a file, still arriving from the other PC");
            var r = await Vault.BackupTo(pc, Path.GetDirectoryName(Bundle), "Synth");
            Assert.False(r.Ok);
            Assert.Contains("NOTHING WAS REPLACED", r.Say);
            Assert.Equal("half a file, still arriving from the other PC", File.ReadAllText(Bundle));
        }

        [Fact]
        public async Task AConflictCopyWithWorkInItIsReported()
        {
            var pc = NewRepo("PC");
            var dir = Path.GetDirectoryName(Bundle);
            Assert.True((await Vault.BackupTo(pc, dir, "Synth")).Ok);
            var laptop = NewRepo("Laptop");   // another history: a commit this PC hasn't got (not just the same first one again)
            File.WriteAllText(Path.Combine(laptop, "a.txt"), "laptop"); Git(laptop, "commit -q -am laptop");
            Git(laptop, "bundle create -q \"" + Path.Combine(dir, "Synth-LAPTOP.bundle") + "\" --branches");
            var r = await Vault.BackupTo(pc, dir, "Synth");
            Assert.True(r.Ok);
            Assert.Contains("SECOND COPY", r.Say);
        }

        [Fact]
        public async Task GitHubBehindAndAFailedCheckShow()
        {
            var pc = NewRepo("PC");
            var hub = Path.Combine(_tmp, "github", "Synth.git"); Directory.CreateDirectory(hub); Git(hub, "init -q --bare -b main");
            Git(pc, "remote add origin \"" + hub + "\""); Git(pc, "push -q -u origin main");
            Assert.True((await Vault.AdoptBundle(pc, Bundle)).ok);
            // a commit saved to OneDrive while GitHub refused it: GitHub's mirror is behind, and it says so
            File.WriteAllText(Path.Combine(pc, "a.txt"), "2"); Git(pc, "commit -q -am two");
            Assert.True((await Vault.Push(pc)).ok);
            var s = new GitRepo(pc).Read(fetch: true);
            Assert.True(s.OnVault);
            Assert.Equal(1, s.MirrorAhead);
            Assert.Null(s.FetchFailed);
            // GitHub goes away: the check fails, and that's in the state (not a quiet "in step")
            Git(pc, "remote set-url origin \"" + Path.Combine(_tmp, "nowhere.git") + "\"");
            Assert.NotNull(new GitRepo(pc).Read(fetch: true).FetchFailed);
        }

        [Fact]
        public void NoteBackupsOutliveAProjectByNinetyDays()
        {
            var dir = Path.Combine(NotesCache.Root, "safety-test-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(dir);
            try
            {
                File.WriteAllText(Path.Combine(dir, "project.txt"), Path.Combine(_tmp, "Gone"));
                File.WriteAllText(Path.Combine(dir, "2026-01-01_00-00-00_seen.md"), "- a note");
                bool Keep(string f) => !f.StartsWith(_tmp, StringComparison.OrdinalIgnoreCase);
                var now = DateTime.Now;
                NotesCache.Purge(Keep, now);                              // first seen gone: marked, kept
                Assert.True(Directory.Exists(dir)); Assert.True(File.Exists(Path.Combine(dir, "left.txt")));
                NotesCache.Purge(Keep, now.AddDays(89));                  // still inside the grace
                Assert.True(Directory.Exists(dir));
                NotesCache.Purge(f => true, now.AddDays(50));             // it came back: unmarked
                Assert.False(File.Exists(Path.Combine(dir, "left.txt")));
                NotesCache.Purge(Keep, now.AddDays(60));                  // gone again: a fresh 90 days
                NotesCache.Purge(Keep, now.AddDays(120));
                Assert.True(Directory.Exists(dir));
                NotesCache.Purge(Keep, now.AddDays(151));                 // past it: removed
                Assert.False(Directory.Exists(dir));
            }
            finally { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { } }
        }
    }
}
