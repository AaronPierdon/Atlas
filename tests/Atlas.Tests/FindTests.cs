using System;
using System.IO;
using System.Linq;
using Atlas.Find;
using Xunit;

namespace Atlas.Tests
{
    /// <summary>SEARCH EVERYTHING (2.28): the box's syntax, fuzzy names, the catalogue, words inside files.</summary>
    public class FindTests : IDisposable
    {
        private readonly string _tmp = Path.Combine(Path.GetTempPath(), "find-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        public FindTests() { Directory.CreateDirectory(_tmp); }
        public void Dispose() { try { Directory.Delete(_tmp, true); } catch { } }

        [Fact]
        public void TheBoxSyntaxParses()
        {
            var q = Query.Parse("moss leaf OR fern -draft \"rustic barn\" tag:sunshine ext:md,pdf in:warehouse");
            Assert.Equal(new[] { "moss" }, q.All);
            Assert.Equal(new[] { "leaf", "fern" }, q.Any);
            Assert.Equal(new[] { "draft" }, q.None);
            Assert.Equal(new[] { "rustic barn" }, q.Phrases);
            Assert.Equal(new[] { "sunshine" }, q.Tags);
            Assert.True(q.Exts.SetEquals(new[] { ".md", ".pdf" }));
            Assert.Contains("warehouse", q.Ins);
        }

        [Fact]
        public void AdvancedBoxesAddToTheQuery()
        {
            var q = Query.Parse("atlas").AddBoxes("road map", "notes handoff", "-archive", "next steps");
            Assert.Equal(new[] { "atlas", "road", "map" }, q.All);
            Assert.Equal(new[] { "notes", "handoff" }, q.Any);
            Assert.Equal(new[] { "archive" }, q.None);
            Assert.Equal(new[] { "next steps" }, q.Phrases);
        }

        [Fact]
        public void AllAnyAndNoneDecide()
        {
            double Rate(string query, string text) => Query.Parse(query).Rate((t, fz) => Fuzzy.Score(t, text, fz));
            Assert.True(Rate("moss leaf", "Moss on a leaf") > 0);
            Assert.Equal(0, Rate("moss leaf", "Moss on a rock"));
            Assert.True(Rate("leaf OR rock", "Moss on a rock") > 0);
            Assert.Equal(0, Rate("moss -rock", "Moss on a rock"));
            Assert.Equal(0, Rate("\"leaf moss\"", "Moss on a leaf"));
            Assert.True(Rate("\"on a leaf\"", "Moss on a leaf") > 0);
        }

        [Fact]
        public void FuzzyForgivesTyposButNotNonsense()
        {
            Assert.True(Fuzzy.Score("roadmap", "ROADMAP.md", true) > 1);              // exact, a whole word
            Assert.True(Fuzzy.Score("raodmap", "ROADMAP.md", true) > 0);              // two letters swapped
            Assert.True(Fuzzy.Score("caterpiller", "caterpillar on moss.jpg", true) > 0);
            Assert.Equal(0, Fuzzy.Score("raodmap", "ROADMAP.md", false));             // fuzzy off
            Assert.Equal(0, Fuzzy.Score("moss", "Get Lossless.m3u8", true));          // a short word's typo'd start isn't enough
            Assert.Equal(0, Fuzzy.Score("zebra", "ROADMAP.md", true));
            Assert.True(Fuzzy.Score("hwin", "HubWindow.cs", true, letters: true) > 0);  // letters in order, for names
            Assert.True(Fuzzy.Score("Window", "HubWindow.cs", true) >= 1.1);          // a camelCase hump is a word start
        }

        [Fact]
        public void TheCatalogueSkipsBuildFoldersAndScratch()
        {
            var repo = Path.Combine(_tmp, "Game");
            foreach (var d in new[] { "docs", "bin", "obj", ".git", "_devSpace\\assets", "src" }) Directory.CreateDirectory(Path.Combine(repo, d));
            File.WriteAllText(Path.Combine(repo, "docs", "ROADMAP.md"), "# Roadmap\nship the moss level\nmore\n");
            File.WriteAllText(Path.Combine(repo, "src", "Level.cs"), "// moss shader\nclass Level {}\n");
            File.WriteAllText(Path.Combine(repo, "bin", "moss.dll"), "x");
            File.WriteAllText(Path.Combine(repo, "_devSpace", "assets", "moss.png"), "x");
            var cat = Catalog.Build(new[] { new Root { Name = "Game", Path = repo, Kind = PlaceKind.Project, ProjectKey = repo, ProjectName = "Game" } }, Array.Empty<Owner>());
            Assert.Contains(cat.Entries, e => e.Name == "ROADMAP.md" && e.Kind == FileKind.Doc && e.ProjectName == "Game");
            Assert.Contains(cat.Entries, e => e.Name == "docs" && e.IsDir);
            Assert.DoesNotContain(cat.Entries, e => e.Path.Contains("\\bin\\") || e.Path.Contains("_devSpace") || e.Path.Contains(".git"));

            var q = Query.Parse("moss");
            var found = new Found();
            var inside = Finder.Inside(cat, q, new TextCache(), found);
            var doc = Assert.Single(inside, h => h.E.Name == "ROADMAP.md");
            Assert.Equal(2, Assert.Single(doc.Lines).No);
            Assert.Contains(inside, h => h.E.Name == "Level.cs" && h.E.Kind == FileKind.Code);
            Assert.DoesNotContain(Finder.Inside(cat, q, new TextCache(), new Found(), code: false), h => h.E.Kind == FileKind.Code);
            Assert.Empty(Finder.Inside(cat, Query.Parse("moss -shader -level"), new TextCache(), new Found()));
        }

        [Fact]
        public void TagsMatchFuzzilyAndSayWhich()
        {
            var t = new Tagged { Name = "IMG_0042.jpg", Tags = new[] { "caterpillar", "moss", "nature", "leaf" } };
            Assert.True(t.Rate(Query.Parse("catterpillar leaf")) > 0);
            Assert.Contains("caterpillar", t.MatchedTags); Assert.Contains("leaf", t.MatchedTags);
            Assert.Equal(0, t.Rate(Query.Parse("moss -nature")));
            Assert.True(t.Rate(Query.Parse("tag:moss")) > 0);
            Assert.Empty(Finder.Names(new Catalog(), Query.Parse("tag:moss")));   // tag: searches tags only
        }
    }
}
