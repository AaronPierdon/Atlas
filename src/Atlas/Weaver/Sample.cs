using System.Collections.Generic;
using System.IO;

namespace Atlas.Weaver
{
    /// <summary>A small world for snapshots and tests (written to a scratch folder, never into The Lab).</summary>
    public static class Sample
    {
        public static string Make(string projectFolder)
        {
            if (Directory.Exists(Mythos.RootOf(projectFolder))) return projectFolder;
            Directory.CreateDirectory(projectFolder);
            var m = Mythos.Load(projectFolder);
            m.Config.Logline = "When the star-lanes of the Aurelian Drift begin to go dark, a cartographer who can hear the stars sing must choose between the Synod that raised her and the machine that remembers what the stars were for.";
            m.Config.Genre = "space opera, mythic";
            m.Config.Clock = "cycle";
            m.Config.Eras = new List<Era>
            {
                new Era { Name = "The Kindling", From = 0, To = 400 },
                new Era { Name = "The Long Concord", From = 400, To = 1100 },
                new Era { Name = "The Dimming", From = 1100, To = 1240 },
            };
            m.EnsureFolders();
            Entry E(Kind k, string name, string lead, params (string k, string v)[] f)
            {
                var e = m.Create(k, name); e.Lead = lead;
                foreach (var (key, v) in f) e.Set(key, v);
                return e;
            }
            void S(Entry e, string sec, string text) => e.SetText(sec, text);

            var drift = E(Kind.Locus, "Aurelian Drift", "A river of young stars, bound by singing lanes.", ("type", "galaxy"), ("biome", "void"), ("danger", "40"));
            var kalyx = E(Kind.Locus, "Kalyx", "A garden world of glass forests under a white sun.", ("type", "planet"), ("within", "Aurelian Drift"), ("biome", "crystal"), ("climate", "mild, ringing winds"), ("gravity", "0.9 g"), ("danger", "20"));
            var noct = E(Kind.Locus, "Noctis Hollow", "A dead moon hollowed into a cathedral for the Synod.", ("type", "moon"), ("within", "Kalyx"), ("biome", "subterranean"), ("danger", "55"));
            var ferr = E(Kind.Locus, "Ferrum Reach", "Shipyards strung between three iron moons.", ("type", "station"), ("within", "Aurelian Drift"), ("biome", "orbital"), ("danger", "35"));
            var umbra = E(Kind.Locus, "The Umbral Shoal", "Where the lanes go dark first.", ("type", "void"), ("within", "Aurelian Drift"), ("biome", "void"), ("danger", "90"));
            S(kalyx, "Land & Sky", "Forests of living glass that ring in the wind; the sky is white at noon and violet at dusk.");

            var synod = E(Kind.Ordo, "Synod of Lux", "Keepers of the star-lanes, who sing them open.", ("form", "order"), ("seat", "Noctis Hollow"), ("power", "80"));
            var forge = E(Kind.Ordo, "House Ferrum", "Shipwrights and lane-breakers.", ("form", "house"), ("seat", "Ferrum Reach"), ("power", "60"));

            var aeth = E(Kind.Persona, "Aethra Vael", "A cartographer who hears the stars sing.", ("epithet", "the Listener"), ("role", "protagonist"), ("species", "human"), ("age", "27"), ("home", "Kalyx"), ("ordo", "Synod of Lux"),
                ("eyes", "storm grey, flecked with gold"), ("hair", "cropped, ash white"), ("mood", "restless"), ("openness", "85"), ("discipline", "55"), ("warmth", "70"), ("boldness", "62"), ("honesty", "80"), ("volatility", "45"), ("bonds", "[Mnemos:mentor:85, Corvin Ferr:rival:60, Ixa Thal:love:70]"));
            S(aeth, "Essence", "She maps what others only sing. She wants to be useful, and is afraid she is only strange.");
            S(aeth, "Voice", "Quick, precise, then suddenly quiet. \"Listen. No — *listen*.\"");
            var mnem = E(Kind.Persona, "Mnemos", "A machine that remembers what the stars were for.", ("epithet", "the Last Archive"), ("role", "mentor"), ("species", "machine"), ("home", "The Umbral Shoal"), ("mood", "melancholy"),
                ("openness", "95"), ("discipline", "90"), ("warmth", "40"), ("boldness", "30"), ("honesty", "60"), ("volatility", "10"), ("bonds", "[Aethra Vael:student:80]"));
            var corv = E(Kind.Persona, "Corvin Ferr", "Heir of House Ferrum, who breaks lanes for profit.", ("role", "antagonist"), ("species", "human"), ("home", "Ferrum Reach"), ("ordo", "House Ferrum"), ("mood", "cold"),
                ("openness", "40"), ("discipline", "80"), ("warmth", "25"), ("boldness", "90"), ("honesty", "30"), ("volatility", "60"), ("bonds", "[Aethra Vael:rival:75, Prior Selen:ally:50]"));
            var ixa = E(Kind.Persona, "Ixa Thal", "A pilot with a laugh like a dropped tray.", ("role", "love"), ("species", "thalassan"), ("home", "Ferrum Reach"), ("mood", "playful"), ("openness", "70"), ("warmth", "90"), ("boldness", "80"), ("bonds", "[Aethra Vael:love:70]"));
            var selen = E(Kind.Persona, "Prior Selen", "First Voice of the Synod.", ("role", "foil"), ("species", "human"), ("home", "Noctis Hollow"), ("ordo", "Synod of Lux"), ("mood", "zealous"), ("bonds", "[Aethra Vael:master:65, Mnemos:enemy:80]"));
            synod.Set("leader", "Prior Selen"); forge.Set("leader", "Corvin Ferr");

            var lens = E(Kind.Relic, "The Choir Lens", "A lens that turns starsong into maps.", ("type", "artefact"), ("owner", "Aethra Vael"), ("where", "Kalyx"), ("power", "70"));

            var ev = new[]
            {
                E(Kind.Event, "The First Song", "The Synod sings the first lane open.", ("when", "12"), ("weight", "90"), ("who", "[Synod of Lux]"), ("where", "[Noctis Hollow]")),
                E(Kind.Event, "Mnemos Falls Silent", "The archive shuts itself away in the Shoal.", ("when", "390"), ("weight", "70"), ("who", "[Mnemos]"), ("where", "[The Umbral Shoal]")),
                E(Kind.Event, "The Concord of Iron", "House Ferrum and the Synod share the lanes.", ("when", "410"), ("span", "40"), ("weight", "60"), ("who", "[House Ferrum, Synod of Lux]"), ("where", "[Ferrum Reach]")),
                E(Kind.Event, "Aethra Is Born", "On Kalyx, in a storm of ringing glass.", ("when", "1197"), ("weight", "50"), ("who", "[Aethra Vael]"), ("where", "[Kalyx]")),
                E(Kind.Event, "The First Lane Goes Dark", "A convoy vanishes in the Shoal.", ("when", "1221"), ("weight", "85"), ("who", "[Corvin Ferr]"), ("where", "[The Umbral Shoal]")),
                E(Kind.Event, "The Listener Hears Mnemos", "Aethra hears a voice under the starsong.", ("when", "1224"), ("weight", "95"), ("who", "[Aethra Vael, Mnemos]"), ("where", "[The Umbral Shoal]")),
                E(Kind.Event, "Trial at Noctis", "The Synod tries Aethra for heresy.", ("when", "1226"), ("weight", "80"), ("who", "[Aethra Vael, Prior Selen, Ixa Thal]"), ("where", "[Noctis Hollow]")),
            };
            var book = E(Kind.Book, "The Dimming", "Book one.", ("number", "1"), ("status", "draft"), ("pov", "Aethra Vael"), ("target", "90000"));
            S(book, "Logline", "A cartographer who hears the stars sing learns why they are going dark, and who wants them to.");
            var c1 = E(Kind.Chapter, "Glass Weather", "", ("book", "The Dimming"), ("number", "1"), ("pov", "Aethra Vael"), ("status", "draft"));
            var c2 = E(Kind.Chapter, "The Shoal", "", ("book", "The Dimming"), ("number", "2"), ("pov", "Aethra Vael"), ("status", "outline"));
            var scenes = new[]
            {
                E(Kind.Scene, "Survey at Dawn", "", ("chapter", "Glass Weather"), ("number", "1"), ("pov", "Aethra Vael"), ("where", "Kalyx"), ("who", "[Aethra Vael, Ixa Thal]"), ("tension", "25"), ("status", "draft")),
                E(Kind.Scene, "A Convoy Lost", "", ("chapter", "Glass Weather"), ("number", "2"), ("pov", "Aethra Vael"), ("where", "Ferrum Reach"), ("who", "[Aethra Vael, Corvin Ferr]"), ("tension", "55"), ("status", "draft")),
                E(Kind.Scene, "Summons", "", ("chapter", "Glass Weather"), ("number", "3"), ("pov", "Aethra Vael"), ("where", "Noctis Hollow"), ("who", "[Aethra Vael, Prior Selen]"), ("tension", "45"), ("status", "outline")),
                E(Kind.Scene, "Into the Dark", "", ("chapter", "The Shoal"), ("number", "1"), ("pov", "Aethra Vael"), ("where", "The Umbral Shoal"), ("who", "[Aethra Vael, Ixa Thal]"), ("tension", "75"), ("status", "seed")),
                E(Kind.Scene, "The Voice Under the Song", "", ("chapter", "The Shoal"), ("number", "2"), ("pov", "Aethra Vael"), ("where", "The Umbral Shoal"), ("who", "[Aethra Vael, Mnemos]"), ("tension", "92"), ("status", "seed")),
            };
            S(scenes[0], "Beats", "- Dawn survey over the glass forest\n- Ixa teases her about talking to stars\n- A note in the song is missing");
            S(scenes[0], "Draft", "The forest rang before the sun cleared the ridge, a long bright chord that Aethra felt in her teeth. She held the Choir Lens to her eye and waited for the lanes to show themselves.");
            var scrap = E(Kind.Scrap, "Open questions", "", ("type", "question"));
            S(scrap, "Text", "- What did the stars used to be *for*?\n- Does Corvin know what is in the Shoal?");
            foreach (var e in new List<Entry> { drift, kalyx, noct, ferr, umbra, synod, forge, aeth, mnem, corv, ixa, selen, lens, book, c1, c2, scrap }) m.Save(e);
            foreach (var e in ev) m.Save(e);
            foreach (var e in scenes) m.Save(e);
            m.Config.Save(m.Root);
            return projectFolder;
        }
    }
}
