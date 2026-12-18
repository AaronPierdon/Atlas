using System;
using System.Collections.Generic;
using System.Linq;

namespace Atlas.Weaver
{
    /// <summary>
    /// Onomastes offline: names with no model at all (any PC, no network). Greek and Latin roots, star-born syllables,
    /// joined so they read well aloud; each with the feel its roots give it.
    /// </summary>
    public static class Names
    {
        private static readonly (string root, string meaning)[] Greek =
        {
            ("Aeth", "of the upper air"), ("Astr", "of the stars"), ("Chron", "of time"), ("Kosm", "of order"), ("Phos", "of light"),
            ("Nyx", "of night"), ("Thal", "of the sea"), ("Pyr", "of fire"), ("Lyk", "of the wolf"), ("Hel", "of the sun"),
            ("Myth", "of story"), ("Erys", "of strife"), ("Ther", "of the hunt"), ("Kalyx", "of the bloom"), ("Zeph", "of the west wind"),
            ("Sol", "of the sun"), ("Kyr", "of the lord"), ("Mnem", "of memory"), ("Hyper", "beyond"), ("Telo", "of the end"),
            ("Psych", "of the soul"), ("Daed", "of craft"), ("Xan", "golden"), ("Kryph", "hidden"), ("Agath", "good"),
        };
        private static readonly (string root, string meaning)[] Latin =
        {
            ("Aur", "golden"), ("Noct", "of night"), ("Vor", "devouring"), ("Lum", "of light"), ("Ferr", "of iron"), ("Umbr", "of shadow"),
            ("Vigil", "watchful"), ("Ign", "of fire"), ("Sever", "stern"), ("Cael", "of the sky"), ("Mort", "of death"), ("Vel", "veiled"),
            ("Ard", "burning"), ("Sil", "of silence"), ("Aqu", "of water"), ("Grav", "heavy"), ("Corv", "of the raven"), ("Lux", "light"),
            ("Ves", "of the hearth"), ("Ter", "of the earth"), ("Tac", "silent"), ("Fulg", "of lightning"), ("Mar", "of the sea"),
        };
        private static readonly string[] Ends = { "ion", "ia", "is", "os", "a", "us", "ex", "ar", "ene", "ae", "ix", "on", "eus", "ora", "yn", "ith", "ael", "ara", "oth", "ius" };
        private static readonly string[] Star = { "Vael", "Kor", "Zyr", "Xe", "Qua", "Ry", "Ois", "Tey", "Ul", "Ixa", "Shae", "Vos", "Dra", "Nai", "Ekh", "Syl", "Orr", "Thae", "Yss", "Ka" };
        private static readonly string[] StarEnds = { "nar", "vex", "lith", "ra", "thos", "ix", "eon", "yra", "ul", "esh", "ari", "on", "qan", "is", "ael" };
        private static readonly string[] Places = { "Reach", "Expanse", "Hollow", "Spire", "Drift", "Crown", "Verge", "Deep", "Gate", "Shoal", "Halo", "Rift", "Bastion" };
        private static readonly string[] Orders = { "Order of", "House", "Concord of", "The Covenant of", "Choir of", "Synod of", "Legion of", "Keepers of" };

        /// <summary>Some names for a kind of entry: (name, feel).</summary>
        public static List<(string name, string feel)> Make(Kind k, int count, int? seed = null)
        {
            var r = seed is int s ? new Random(s) : new Random();
            var list = new List<(string, string)>();
            var seen = new HashSet<string>();
            for (int tries = 0; list.Count < count && tries < count * 20; tries++)
            {
                (string name, string feel) n = r.Next(3) switch
                {
                    0 => Classical(Greek, r, "Greek"),
                    1 => Classical(Latin, r, "Latin"),
                    _ => StarBorn(r),
                };
                if (k == Kind.Locus && r.NextDouble() < 0.4) n = (n.name + " " + Places[r.Next(Places.Length)], n.feel);
                else if (k == Kind.Ordo) n = (Orders[r.Next(Orders.Length)] + " " + n.name, n.feel);
                else if (k == Kind.Relic && r.NextDouble() < 0.5) n = ("The " + n.name + " " + new[] { "Engine", "Lens", "Crown", "Blade", "Codex", "Key", "Heart", "Loom" }[r.Next(8)], n.feel);
                if (n.name.Length < 4 || n.name.Length > 32 || !seen.Add(n.name)) continue;
                list.Add(n);
            }
            return list;
        }

        private static (string, string) Classical((string root, string meaning)[] roots, Random r, string tongue)
        {
            var a = roots[r.Next(roots.Length)];
            var end = Ends[r.Next(Ends.Length)];
            var name = Join(a.root, end);
            if (r.NextDouble() < 0.25)
            {
                var b = roots[r.Next(roots.Length)];
                name = Join(a.root, Lower(b.root)) + end;
                return (name, tongue + ": " + a.meaning + ", " + b.meaning);
            }
            return (name, tongue + ": " + a.meaning);
        }

        private static (string, string) StarBorn(Random r)
        {
            var name = Join(Star[r.Next(Star.Length)], StarEnds[r.Next(StarEnds.Length)]);
            if (r.NextDouble() < 0.3) name += "-" + Join(Star[r.Next(Star.Length)], StarEnds[r.Next(StarEnds.Length)]).ToLowerInvariant();
            return (name, "star-born");
        }

        private static string Lower(string s) => s.ToLowerInvariant();

        /// <summary>Join two parts without three consonants or two of the same vowel in a row.</summary>
        private static string Join(string a, string b)
        {
            b = b.ToLowerInvariant();
            if (a.Length > 0 && b.Length > 0 && IsVowel(a[^1]) && IsVowel(b[0]) && char.ToLowerInvariant(a[^1]) == b[0]) b = b.Substring(1);
            if (a.Length > 1 && b.Length > 0 && !IsVowel(a[^1]) && !IsVowel(a[^2]) && !IsVowel(b[0])) b = "a" + b;
            return a + b;
        }
        private static bool IsVowel(char c) => "aeiouyAEIOUY".IndexOf(c) >= 0;
    }
}
