using System;
using System.IO;
using System.Linq;
using Atlas.Cabinet;
using Xunit;

namespace Atlas.Tests
{
    /// <summary>Settings → BACKUP &amp; CACHE (2.28): retiring old backups never takes the newest; months add up.</summary>
    public class StorageTests
    {
        private static Rotation.Copy C(string when, long b = 10) => new Rotation.Copy { Path = when, When = DateTime.Parse(when), Bytes = b };

        [Fact]
        public void RetiringKeepsTheNewestCopyHoweverOld()
        {
            var copies = new[] { C("2025-01-01"), C("2025-03-01"), C("2025-02-01") };
            var go = Storage.OlderThan(copies, new DateTime(2026, 12, 1));
            Assert.Equal(2, go.Count);
            Assert.DoesNotContain(go, c => c.Path == "2025-03-01");
        }

        [Fact]
        public void OnlyCopiesBeforeTheDateGo()
        {
            var copies = new[] { C("2026-12-10"), C("2026-11-20"), C("2026-09-01"), C("2026-06-01") };
            var go = Storage.OlderThan(copies, new DateTime(2026, 10, 12));
            Assert.Equal(new[] { "2026-09-01", "2026-06-01" }, go.Select(c => c.Path));
            Assert.Empty(Storage.OlderThan(Array.Empty<Rotation.Copy>(), DateTime.Now));
        }

        [Fact]
        public void MonthsAddUpTheLastYear()
        {
            var m = Storage.ByMonth(new[] { C("2026-12-03", 5), C("2026-12-20", 7), C("2026-01-15", 3), C("2025-12-31", 100) }, new DateTime(2026, 12, 13));
            Assert.Equal(12, m[11]);
            Assert.Equal(3, m[0]);
            Assert.Equal(15, m.Sum());   // a year and more ago isn't counted
        }

        [Fact]
        public void ASettingsFileIsCheckedBeforeItsRestored()
        {
            var f = Path.Combine(Path.GetTempPath(), "atlas-set-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(f, "{ \"roots\": [\"C:\\\\code\"], \"uiScale\": 1.1 }");
                var v = Storage.ReadSettings(f, out var why);
                Assert.NotNull(v); Assert.Null(why); Assert.Equal(1.1, v.UiScale);
                File.WriteAllText(f, "not json");
                Assert.Null(Storage.ReadSettings(f, out why)); Assert.NotNull(why);
            }
            finally { File.Delete(f); }
        }
    }
}
