using System;
using System.IO;
using System.Linq;
using Atlas.Weaver;
using Xunit;

namespace Atlas.Tests
{
    /// <summary>Story Weaver (2.29): entries survive the round trip, renames follow every reference, nothing is lost.</summary>
    public class WeaverTests
    {
        private static string Temp() { var d = Path.Combine(Path.GetTempPath(), "atlas-weaver-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d); return d; }

        [Fact]
        public void AnEntryReadsBackAsItWasWritten()
        {
            var e = new Entry { Kind = Kind.Persona };
            e.Set("kind", "persona"); e.Set("name", "Aethra Vael"); e.Set("epithet", "the Listener: who hears"); e.Set("bonds", "[Mnemos:mentor:85, Ixa Thal:love:70]");
            e.Lead = "A cartographer.";
            e.SetText("Voice", "Quick.\n\n### Tics\n- \"Listen.\"");
            e.SetText("History", "```\n## not a section\n```\nBorn on Kalyx.");
            var back = Mythos.Parse(Mythos.Format(e));
            Assert.Equal(Kind.Persona, back.Kind);
            Assert.Equal("Aethra Vael", back.Name);
            Assert.Equal("the Listener: who hears", back.Get("epithet"));
            Assert.Equal("A cartographer.", back.Lead);
            Assert.Equal(2, back.Sections.Count);
            Assert.Contains("### Tics", back.Text("Voice"));
            Assert.Contains("## not a section", back.Text("History"));
            var bonds = back.Bonds();
            Assert.Equal(2, bonds.Count);
            Assert.Equal("mentor", bonds[0].Type); Assert.Equal(85, bonds[0].Strength); Assert.Equal("Ixa Thal", bonds[1].To);
        }

        [Fact]
        public void RenamingFollowsEveryReferenceAndMovesTheFile()
        {
            var dir = Temp();
            try
            {
                Sample.Make(dir);
                var m = Mythos.Load(dir);
                var kalyx = m.Find("Kalyx");
                var old = kalyx.Path;
                m.Rename(kalyx, "Kalyx Prime");
                Assert.False(File.Exists(old));
                Assert.True(File.Exists(kalyx.Path));
                var again = Mythos.Load(dir);
                Assert.Equal("Kalyx Prime", again.Find("Aethra Vael").Get("home"));
                Assert.Contains("Kalyx Prime", again.Find("Aethra Is Born").List("where"));
                Assert.Equal("Kalyx Prime", again.Find("Noctis Hollow").Get("within"));
                Assert.Null(again.Find("Kalyx"));
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        [Fact]
        public void TheWorldHangsTogether()
        {
            var dir = Temp();
            try
            {
                Sample.Make(dir);
                var m = Mythos.Load(dir);
                var a = m.Find("Aethra Vael");
                Assert.Contains(m.Backlinks(a), x => x.from.Name == "The Choir Lens");
                Assert.Contains(m.Links(a), x => x.to.Name == "Kalyx");
                var book = m.Find("The Dimming", Kind.Book);
                Assert.Equal(5, m.ScenesOf(book).Count);
                Assert.Equal("Survey at Dawn", m.ScenesOf(book)[0].Name);
                Assert.True(m.Shared(a, m.Find("Ixa Thal")) >= 2);
                Assert.Equal("The Dimming", m.Config.EraAt(1221)?.Name);
                var bible = HubWindow.Bible(m);
                Assert.Contains("## Personae", bible);
                Assert.Contains("Aethra Vael", bible);
                Assert.Contains("The First Lane Goes Dark", bible);
                var canon = Moirai.Canon(m, a, "linked");
                Assert.Contains("Mnemos", canon);
                Assert.DoesNotContain("Survey at Dawn", canon);
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        [Fact]
        public void SavingNeverLeavesAPartFileOrOverwritesAnother()
        {
            var dir = Temp();
            try
            {
                var m = Mythos.Load(dir); m.EnsureFolders();
                var a = m.Create(Kind.Locus, "Same"); m.Save(a);
                var b = m.Create(Kind.Locus, "Same"); m.Save(b);
                Assert.NotEqual(a.Path, b.Path);
                Assert.NotEqual(a.Name, b.Name);
                Assert.Empty(Directory.GetFiles(Path.Combine(m.Root, "Loci"), "*.part"));
                m.Save(a);
                Assert.Equal(2, Directory.GetFiles(Path.Combine(m.Root, "Loci"), "*.md").Length);
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        [Fact]
        public void ADemiurgeReplyFillsOnlyWhatIsEmpty()
        {
            var dir = Temp();
            try
            {
                Sample.Make(dir);
                var m = Mythos.Load(dir);
                var a = m.Find("Aethra Vael");
                var json = "Here you go: {\"eyes\":\"green\",\"build\":\"wiry\",\"warmth\":0.4,\"appearance\":\"Tall.\",\"bonds\":[{\"to\":\"Prior Selen\",\"type\":\"rival\",\"strength\":40},{\"to\":\"Nobody\",\"type\":\"ally\",\"strength\":9}]}";
                var changed = Moirai.ApplyPersona(m, a, json, overwrite: false);
                Assert.Equal("storm grey, flecked with gold", a.Get("eyes"));
                Assert.Equal("wiry", a.Get("build"));
                Assert.Equal("70", a.Get("warmth"));
                Assert.Equal("Tall.", a.Text("Appearance"));
                Assert.Contains(a.Bonds(), b => b.To == "Prior Selen" && b.Type == "rival");
                Assert.DoesNotContain(a.Bonds(), b => b.To == "Nobody");
                Assert.Contains("build", changed);
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        [Fact]
        public void OfflineNamesComeWithoutAModel()
        {
            var n = Names.Make(Kind.Persona, 12, seed: 4);
            Assert.Equal(12, n.Count);
            Assert.All(n, x => Assert.InRange(x.name.Length, 4, 32));
            Assert.Equal(12, n.Select(x => x.name).Distinct().Count());
            Assert.All(Names.Make(Kind.Ordo, 5, seed: 2), x => Assert.Contains(" ", x.name));
        }
    }
}
