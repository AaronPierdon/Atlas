using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Atlas.Lab;
using Xunit;

namespace Atlas.Tests
{
    /// <summary>Quick rename of a Lab project (R76 part 1, 2026-12-18): title, Lab folder, history file, the repo's
    /// catalyzer.json name and its vault remote; the id never changes; a clash changes nothing.</summary>
    [Collection("LabSettings")]
    public class LabRenameTests : IDisposable
    {
        private readonly string _tmp = Path.Combine(Path.GetTempPath(), "labren-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        private string Lab => Path.Combine(_tmp, "OneDrive", "The Lab");
        private string Src => Path.Combine(_tmp, "repos");
        public LabRenameTests() { Directory.CreateDirectory(Lab); Directory.CreateDirectory(Src); }
        public void Dispose() { try { foreach (var f in Directory.GetFiles(_tmp, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal); Directory.Delete(_tmp, true); } catch { } }

        private static string Git(string dir, string args) => TestGit.Run(dir, args);

        [Fact]
        public async Task RenamesALiteratureProject()
        {
            var r = LabV2.NewProject(Lab, "Eternia", "literature", "six books");
            Assert.True(r.Ok, r.Say);
            var id = r.Item.Id;
            string from = null, to = null;
            var x = await LabRename.Rename(r.Item, "Symbion: The Saga", null, (a, b) => { from = a; to = b; });
            Assert.True(x.Ok, x.Say);
            var moved = Path.Combine(Path.GetDirectoryName(r.Item.Folder)!, "Symbion- The Saga");
            Assert.Equal(moved, x.NewFolder);
            Assert.True(Directory.Exists(moved));
            var again = LabV2.Read(moved);
            Assert.Equal("Symbion: The Saga", again.Name);                  // the title keeps its colon
            Assert.Equal(id, again.Id);                                     // the id never changes
            Assert.Equal(moved, to);                                        // settings told to follow
            Assert.Single(LabV2.Scan(Lab));
        }

        [Fact]
        public async Task AClashChangesNothing()
        {
            var a = LabV2.NewProject(Lab, "Alpha", "literature", "");
            var b = LabV2.NewProject(Lab, "Beta", "literature", "");
            var x = await LabRename.Rename(a.Item, "Beta", null);
            Assert.False(x.Ok);
            Assert.True(Directory.Exists(a.Item.Folder));
            Assert.Equal("Alpha", LabV2.Read(a.Item.Folder).Name);
            Assert.Empty(x.Done);
            Assert.False((await LabRename.Rename(a.Item, "  ", null)).Ok);
        }

        [Fact]
        public async Task RenamesACodeProjectAndItsVault()
        {
            var repo = Path.Combine(Src, "Galaxy");
            Directory.CreateDirectory(repo);
            Git(Src, "init -q -b main \"" + repo + "\"");
            File.WriteAllText(Path.Combine(repo, "README.md"), "# Galaxy");
            File.WriteAllText(Path.Combine(repo, "catalyzer.json"), "{\n  \"name\": \"Galaxy\",\n  \"accent\": \"#1BF28C\"\n}\n");
            Git(repo, "add -A"); Git(repo, "commit -q -m first");
            var r = await LabV2.AddRepo(repo, Lab);
            Assert.True(r.Ok, r.Say);
            Assert.True(File.Exists(r.Item.Bundle));
            var x = await LabRename.Rename(r.Item, "Symbion", repo);
            Assert.True(x.Ok, x.Say);
            Assert.EndsWith("Symbion", x.NewFolder);
            var it = LabV2.Read(x.NewFolder);
            Assert.Equal("Symbion", it.Name);
            Assert.Equal("Galaxy", it.Repo);                                   // the source folder keeps its name
            Assert.True(File.Exists(it.Bundle));                               // Symbion.bundle
            Assert.EndsWith("Symbion.bundle", it.Bundle);
            var manifest = File.ReadAllText(Path.Combine(repo, "catalyzer.json"));
            Assert.Contains("\"Symbion\"", manifest);
            Assert.Contains("#1BF28C", manifest);                              // other keys kept
            Assert.Equal(it.Bundle, Git(repo, "remote get-url vault").Trim(), ignoreCase: true);
        }
    }
}
