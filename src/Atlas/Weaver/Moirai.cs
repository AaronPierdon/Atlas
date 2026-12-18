using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Atlas.Weaver
{
    /// <summary>An era on the story's clock (a band on the timeline).</summary>
    public sealed class Era
    {
        public string Name { get; set; } = "";
        public double From { get; set; }
        public double To { get; set; }
        public string Color { get; set; }
    }

    /// <summary>One generator's settings (each has its own, shown beside it).</summary>
    public sealed class GenSettings
    {
        /// <summary>"local" = Ollama on this PC (free, offline); "openai" = any OpenAI-compatible server (OpenRouter's
        /// free models, Groq, LM Studio, a llama.cpp server...).</summary>
        public string Provider { get; set; } = "local";
        public string Endpoint { get; set; }
        public string Model { get; set; }
        public double Temperature { get; set; } = 0.9;
        public double TopP { get; set; } = 0.95;
        public int MaxTokens { get; set; } = 900;
        /// <summary>How much of the world goes with the request: none, linked (the entry and what it touches), all.</summary>
        public string Canon { get; set; } = "linked";
        /// <summary>Free words about the voice: "terse, noir", "lyrical, mythic"...</summary>
        public string Style { get; set; } = "";
        /// <summary>Generator-specific: lines of dialogue, paragraphs of filler...</summary>
        public int Length { get; set; } = 12;
        public GenSettings Copy() => (GenSettings)MemberwiseClone();
    }

    /// <summary>A Mythos's own settings: <c>Mythos\⌬ Weaver\weaver.json</c> (eras, clock, generators).</summary>
    public sealed class WeaverConfig
    {
        public string Clock { get; set; } = "year";
        public List<Era> Eras { get; set; } = new List<Era>();
        public Dictionary<string, GenSettings> Gen { get; set; } = new Dictionary<string, GenSettings>();
        /// <summary>The one-paragraph pitch shown in the Atrium.</summary>
        public string Logline { get; set; } = "";
        public string Genre { get; set; } = "";

        public static string PathIn(string root) => Path.Combine(root, "⌬ Weaver", "weaver.json");
        private static readonly JsonSerializerOptions J = new JsonSerializerOptions { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

        public static WeaverConfig Load(string root)
        {
            try { var p = PathIn(root); if (File.Exists(p)) return JsonSerializer.Deserialize<WeaverConfig>(File.ReadAllText(p), J) ?? new WeaverConfig(); } catch { }
            return new WeaverConfig();
        }
        public void Save(string root)
        {
            var p = PathIn(root); Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p + ".part", JsonSerializer.Serialize(this, J));
            if (File.Exists(p)) File.Replace(p + ".part", p, null); else File.Move(p + ".part", p);
        }
        public GenSettings For(string gen)
        {
            if (!Gen.TryGetValue(gen, out var g)) Gen[gen] = g = Moirai.Defaults(gen);
            return g;
        }
        public Era EraAt(double when) => Eras.FirstOrDefault(e => when >= e.From && when <= e.To);
    }

    /// <summary>
    /// The Moirai: Story Weaver's generators, on free models. Local first (Ollama, the same one Atlas titles notes with),
    /// or any OpenAI-compatible server. Each generator has its own settings; the world goes with every request as canon,
    /// so what comes back fits it. Nothing is written until Aaron accepts it.
    /// </summary>
    public static class Moirai
    {
        /// <summary>The generators: id, name, what it does.</summary>
        public static readonly (string id, string name, string does)[] Gens =
        {
            ("demiurge", "DEMIURGE", "FORGES PERSONAE: NPC PROFILES, LOOKS, MOODS, BEHAVIOUR, VOICE"),
            ("chorus", "CHORUS", "DIALOGUE: THE CAST TALKS, IN CHARACTER AND IN MOOD"),
            ("muse", "MUSE", "PROSE: FILLS A SECTION, DRAFTS A SCENE FROM ITS BEATS, DESCRIBES A PLACE"),
            ("onomastes", "ONOMASTES", "NAMES: GREEK, LATIN AND STAR-BORN NAMES FOR ANYTHING"),
        };
        public static string NameOf(string gen) => Gens.FirstOrDefault(g => g.id == gen).name ?? gen.ToUpperInvariant();

        public static GenSettings Defaults(string gen) => gen switch
        {
            "demiurge" => new GenSettings { Temperature = 0.95, MaxTokens = 1400, Canon = "linked", Length = 0 },
            "chorus" => new GenSettings { Temperature = 1.0, MaxTokens = 1100, Canon = "linked", Length = 14, Style = "natural, subtext over exposition" },
            "muse" => new GenSettings { Temperature = 0.85, MaxTokens = 1300, Canon = "linked", Length = 4, Style = "vivid, grounded, sensory" },
            "onomastes" => new GenSettings { Temperature = 1.1, MaxTokens = 300, Canon = "none", Length = 10, Style = "Greek, Latin and sci-fi" },
            _ => new GenSettings(),
        };

        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromMinutes(6) };
        /// <summary>The key for an OpenAI-compatible server lives in Atlas's own settings (never in the Mythos).</summary>
        public static Func<string> Key = () => null;

        /// <summary>Ask the model. Returns its text (thinking stripped).</summary>
        public static async Task<string> Ask(GenSettings s, string system, string user, bool json, CancellationToken ct)
        {
            string text;
            if (s.Provider == "openai")
            {
                var ep = (string.IsNullOrWhiteSpace(s.Endpoint) ? "https://openrouter.ai/api/v1" : s.Endpoint).TrimEnd('/');
                var body = new Dictionary<string, object>
                {
                    ["model"] = string.IsNullOrWhiteSpace(s.Model) ? "meta-llama/llama-3.3-70b-instruct:free" : s.Model,
                    ["messages"] = new object[] { new { role = "system", content = system }, new { role = "user", content = user } },
                    ["temperature"] = s.Temperature, ["top_p"] = s.TopP, ["max_tokens"] = s.MaxTokens,
                };
                if (json) body["response_format"] = new { type = "json_object" };
                using var req = new HttpRequestMessage(HttpMethod.Post, ep + "/chat/completions") { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };
                var key = Key(); if (!string.IsNullOrWhiteSpace(key)) req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", key);
                req.Headers.TryAddWithoutValidation("X-Title", "Atlas Story Weaver");
                using var resp = await Http.SendAsync(req, ct);
                var raw = await resp.Content.ReadAsStringAsync(ct);
                if (!resp.IsSuccessStatusCode) throw new InvalidOperationException((int)resp.StatusCode + " " + Short(raw));
                using var j = JsonDocument.Parse(raw);
                text = j.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
            }
            else
            {
                var ep = (string.IsNullOrWhiteSpace(s.Endpoint) ? Cabinet.LocalAi.Endpoint : s.Endpoint).TrimEnd('/');
                var body = new Dictionary<string, object>
                {
                    ["model"] = string.IsNullOrWhiteSpace(s.Model) ? Cabinet.LocalAi.Model : s.Model,
                    ["messages"] = new object[] { new { role = "system", content = system }, new { role = "user", content = user } },
                    ["stream"] = false, ["think"] = false, ["keep_alive"] = "15m",
                    ["options"] = new Dictionary<string, object> { ["temperature"] = s.Temperature, ["top_p"] = s.TopP, ["num_predict"] = s.MaxTokens, ["num_ctx"] = 8192 },
                };
                if (json) body["format"] = "json";
                using var req = new HttpRequestMessage(HttpMethod.Post, ep + "/api/chat") { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };
                HttpResponseMessage resp;
                try { resp = await Http.SendAsync(req, ct); }
                catch (HttpRequestException) { throw new InvalidOperationException("Ollama isn't running on this PC (Settings → General → local AI sets it up), or pick an online model in this generator's settings"); }
                using (resp)
                {
                    var raw = await resp.Content.ReadAsStringAsync(ct);
                    if (!resp.IsSuccessStatusCode) throw new InvalidOperationException("Ollama " + (int)resp.StatusCode + " " + Short(raw));
                    using var j = JsonDocument.Parse(raw);
                    text = j.RootElement.GetProperty("message").GetProperty("content").GetString() ?? "";
                }
            }
            return Clean(text);
        }

        private static string Short(string s) { s = (s ?? "").Replace("\n", " "); return s.Length > 200 ? s.Substring(0, 200) + "..." : s; }

        /// <summary>Strip a model's thinking and code fences.</summary>
        public static string Clean(string t)
        {
            t ??= "";
            int a = t.IndexOf("<think>", StringComparison.Ordinal), b = t.IndexOf("</think>", StringComparison.Ordinal);
            if (a >= 0 && b > a) t = t.Remove(a, b + 8 - a);
            t = t.Trim();
            if (t.StartsWith("```")) { int nl = t.IndexOf('\n'); t = nl > 0 ? t.Substring(nl + 1) : t; if (t.EndsWith("```")) t = t.Substring(0, t.Length - 3); }
            return t.Trim();
        }

        // ------------------------------------------------------------------ canon: the world, said briefly

        /// <summary>The world as a model should know it: the pitch, then entries (all, or the one and what it touches),
        /// each in a few lines. Kept under ~<paramref name="budget"/> characters.</summary>
        public static string Canon(Mythos m, Entry focus, string mode, int budget = 9000)
        {
            if (mode == "none") return "";
            var sb = new StringBuilder();
            sb.Append("WORLD: ").Append(m.Title);
            if (!string.IsNullOrWhiteSpace(m.Config.Genre)) sb.Append(" (").Append(m.Config.Genre).Append(')');
            sb.Append('\n');
            if (!string.IsNullOrWhiteSpace(m.Config.Logline)) sb.Append(m.Config.Logline.Trim()).Append("\n");
            IEnumerable<Entry> pick;
            if (mode == "all" || focus == null) pick = m.Entries.Where(e => e.Kind is not Kind.Scrap and not Kind.Chapter and not Kind.Scene);
            else
            {
                var set = new List<Entry>();
                set.AddRange(m.Links(focus).Select(x => x.to));
                set.AddRange(m.Backlinks(focus).Select(x => x.from).Where(x => x.Kind is Kind.Persona or Kind.Ordo or Kind.Locus or Kind.Relic or Kind.Event));
                foreach (var e in set.ToList()) set.AddRange(m.Links(e).Select(x => x.to).Where(x => x.Kind is Kind.Locus or Kind.Ordo));
                pick = set.Distinct().Where(e => e != focus);
            }
            sb.Append("\nKNOWN ENTRIES:\n");
            foreach (var e in pick.OrderBy(e => e.Kind).ThenBy(e => e.Name))
            {
                var line = Brief(e);
                if (sb.Length + line.Length > budget) { sb.Append("(more not shown)\n"); break; }
                sb.Append(line);
            }
            return sb.ToString();
        }

        /// <summary>An entry in a few lines: kind, name, the short facts, the lead.</summary>
        public static string Brief(Entry e, int textChars = 280)
        {
            var sb = new StringBuilder();
            sb.Append("- [").Append(Schema.Singular(e.Kind)).Append("] ").Append(e.Name);
            var facts = e.Fields.Where(kv => kv.Key is not ("kind" or "name" or "created" or "color" or "portrait" or "image") && !string.IsNullOrWhiteSpace(kv.Value))
                .Select(kv => kv.Key + "=" + kv.Value).ToList();
            if (facts.Count > 0) sb.Append(" {").Append(string.Join("; ", facts)).Append('}');
            var t = (e.Lead ?? "").Trim();
            if (t == "") t = e.Sections.Where(s => s.Title != "Draft").Select(s => s.Text.Trim()).FirstOrDefault(x => x != "") ?? "";
            t = t.Replace("\n", " ");
            if (t.Length > textChars) t = t.Substring(0, textChars) + "...";
            if (t != "") sb.Append(": ").Append(t);
            return sb.Append('\n').ToString();
        }

        private static string StyleLine(GenSettings s) => string.IsNullOrWhiteSpace(s.Style) ? "" : "\nStyle: " + s.Style.Trim() + ".";

        // ------------------------------------------------------------------ DEMIURGE: a persona's profile

        public static string DemiurgeSystem(GenSettings s) =>
            "You are the Demiurge, who shapes characters for a novelist's story world. You invent vivid, specific, coherent people " +
            "(and beings) who fit the world's canon and never contradict it. Avoid cliché names and stock traits; give each a " +
            "contradiction, a want and a wound. Reply with ONE JSON object only." + StyleLine(s);

        /// <summary>The fields the model fills for a persona.</summary>
        public const string PersonaJson =
            "{\"name\":\"\",\"epithet\":\"\",\"role\":\"protagonist|deuteragonist|antagonist|ally|mentor|foil|love|npc|mystery\",\"species\":\"\",\"age\":\"\"," +
            "\"height\":\"\",\"build\":\"\",\"eyes\":\"\",\"hair\":\"\",\"skin\":\"\",\"marks\":\"\",\"attire\":\"\"," +
            "\"mood\":\"one of: serene content curious playful wary melancholy grieving restless irritable furious afraid zealous cold hopeful ecstatic\"," +
            "\"volatility\":0,\"openness\":0,\"discipline\":0,\"warmth\":0,\"boldness\":0,\"honesty\":0," +
            "\"essence\":\"two sentences: who they are\",\"appearance\":\"a paragraph\",\"behaviour\":\"a paragraph: habits, tells, how each mood shows, what sets them off\"," +
            "\"voice\":\"how they speak: rhythm, vocabulary, tics, plus three sample lines in quotes\",\"desires_fears\":\"a paragraph\",\"history\":\"a paragraph\"," +
            "\"bonds\":[{\"to\":\"name of a known entry\",\"type\":\"kin|ally|friend|love|mentor|student|rival|enemy|master|servant|creator|mystery\",\"strength\":0}]}";

        public static string DemiurgeUser(Mythos m, Entry e, GenSettings s, string ask)
        {
            var sb = new StringBuilder(Canon(m, e, s.Canon));
            sb.Append("\nTASK: ");
            if (e == null || string.IsNullOrWhiteSpace(e.Name) || e.Name.StartsWith("New persona")) sb.Append("Create a new character for this world.");
            else
            {
                sb.Append("Complete and deepen this character. Keep every fact already given; fill what is empty.\n");
                sb.Append(Brief(e, 1200));
                foreach (var sec in e.Sections.Where(x => x.Text.Trim() != "")) sb.Append("## ").Append(sec.Title).Append(": ").Append(Trim(sec.Text, 600)).Append('\n');
            }
            if (!string.IsNullOrWhiteSpace(ask)) sb.Append("\nThe author asks: ").Append(ask.Trim()).Append('\n');
            sb.Append("\nNumbers are 0-100. Bonds only to names listed in KNOWN ENTRIES (up to 4). Reply as JSON shaped like:\n").Append(PersonaJson);
            return sb.ToString();
        }

        /// <summary>Lay a Demiurge reply onto an entry (empty fields filled; with overwrite, everything replaced). Returns what changed.</summary>
        public static List<string> ApplyPersona(Mythos m, Entry e, string json, bool overwrite)
        {
            var changed = new List<string>();
            using var j = JsonDocument.Parse(Extract(json));
            var r = j.RootElement;
            string S(string k) => r.TryGetProperty(k, out var v) ? (v.ValueKind == JsonValueKind.String ? v.GetString() : v.ValueKind == JsonValueKind.Number ? v.GetRawText() : null) : null;
            void F(string key, string val)
            {
                if (string.IsNullOrWhiteSpace(val) || val.Contains('|')) return;
                if (!overwrite && !string.IsNullOrWhiteSpace(e.Get(key))) return;
                e.Set(key, val.Trim()); changed.Add(key);
            }
            foreach (var k in new[] { "epithet", "role", "species", "age", "height", "build", "eyes", "hair", "skin", "marks", "attire", "mood" }) F(k, S(k));
            foreach (var k in new[] { "volatility", "openness", "discipline", "warmth", "boldness", "honesty" })
                if (double.TryParse(S(k), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d)) F(k, ((int)Math.Clamp(d <= 1 && d > 0 ? d * 100 : d, 0, 100)).ToString());
            if (e.Name.StartsWith("New persona") && S("name") is string nm && nm.Trim() != "" && m.Find(nm) == null) { e.Name = nm.Trim(); changed.Add("name"); }
            void Sec(string title, string key)
            {
                var v = S(key); if (string.IsNullOrWhiteSpace(v)) return;
                if (!overwrite && e.Text(title).Trim() != "") return;
                e.SetText(title, v.Trim()); changed.Add(title);
            }
            Sec("Essence", "essence"); Sec("Appearance", "appearance"); Sec("Behaviour", "behaviour"); Sec("Voice", "voice");
            Sec("Desires & Fears", "desires_fears"); Sec("History", "history");
            if (r.TryGetProperty("bonds", out var bonds) && bonds.ValueKind == JsonValueKind.Array)
            {
                var have = e.Bonds();
                foreach (var b in bonds.EnumerateArray())
                {
                    if (b.ValueKind != JsonValueKind.Object) continue;
                    var to = b.TryGetProperty("to", out var t) ? t.GetString() : null;
                    var target = m.Find(to, Kind.Persona, Kind.Ordo);
                    if (target == null || target == e || have.Any(x => x.To.Equals(target.Name, StringComparison.OrdinalIgnoreCase))) continue;
                    var type = b.TryGetProperty("type", out var ty) ? ty.GetString() ?? "ally" : "ally";
                    if (!Schema.Bonds.Contains(type)) type = "mystery";
                    int st = b.TryGetProperty("strength", out var sv) && sv.ValueKind == JsonValueKind.Number ? (int)Math.Clamp(sv.GetDouble(), 0, 100) : 50;
                    have.Add(new Bond { To = target.Name, Type = type, Strength = st });
                    changed.Add("bond:" + target.Name);
                }
                e.SetBonds(have);
            }
            return changed;
        }

        // ------------------------------------------------------------------ CHORUS: dialogue

        public static string ChorusSystem(GenSettings s) =>
            "You are the Chorus: you write dialogue for a novelist. Every speaker sounds like themselves (their voice notes, their " +
            "mood now, what they want and hide). Subtext over exposition; people interrupt, deflect and lie. Use the format\n" +
            "NAME: line\n(action or beat in parentheses on its own line when it helps)\nNo narration paragraphs, no title, no commentary." + StyleLine(s);

        public static string ChorusUser(Mythos m, List<Entry> cast, Entry place, string situation, string mood, Entry scene, GenSettings s)
        {
            var sb = new StringBuilder(Canon(m, scene ?? cast.FirstOrDefault(), s.Canon, 6000));
            sb.Append("\nSPEAKERS:\n");
            foreach (var c in cast)
            {
                sb.Append(Brief(c, 200));
                foreach (var t in new[] { "Voice", "Behaviour", "Desires & Fears" }) { var v = c.Text(t).Trim(); if (v != "") sb.Append("  ").Append(t).Append(": ").Append(Trim(v, 500)).Append('\n'); }
                var bonds = c.Bonds().Where(b => cast.Any(x => x.Key == b.To.ToLowerInvariant())).ToList();
                if (bonds.Count > 0) sb.Append("  Bonds here: ").Append(string.Join(", ", bonds.Select(b => b.Type + " of " + b.To + " (" + b.Strength + ")"))).Append('\n');
            }
            if (place != null) sb.Append("\nWHERE: ").Append(Brief(place, 300));
            if (scene != null)
            {
                sb.Append("\nSCENE: ").Append(scene.Name).Append('\n');
                var beats = scene.Text("Beats").Trim(); if (beats != "") sb.Append("Beats: ").Append(Trim(beats, 1200)).Append('\n');
            }
            if (!string.IsNullOrWhiteSpace(situation)) sb.Append("\nSITUATION: ").Append(situation.Trim()).Append('\n');
            if (!string.IsNullOrWhiteSpace(mood)) sb.Append("Mood of the exchange: ").Append(mood).Append('\n');
            sb.Append("\nWrite about ").Append(Math.Max(4, s.Length)).Append(" lines of dialogue.");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ MUSE: prose for a section

        public static string MuseSystem(GenSettings s) =>
            "You are the Muse, a novelist's writing partner. You write in clean Markdown prose (no headings unless asked), " +
            "specific and concrete, true to the world's canon, never generic. Write only the requested text." + StyleLine(s);

        public static string MuseUser(Mythos m, Entry e, string section, string ask, GenSettings s)
        {
            var sb = new StringBuilder(Canon(m, e, s.Canon));
            sb.Append("\nTHE ENTRY:\n").Append(Brief(e, 900));
            foreach (var sec in e.Sections.Where(x => x.Text.Trim() != "" && x.Title != section)) sb.Append("## ").Append(sec.Title).Append(": ").Append(Trim(sec.Text, 700)).Append('\n');
            var cur = e.Text(section).Trim();
            sb.Append("\nTASK: write the \"").Append(section).Append("\" section of this ").Append(Schema.Singular(e.Kind)).Append(", about ")
              .Append(Math.Max(1, s.Length)).Append(" paragraph(s).");
            if (e.Kind == Kind.Scene && section == "Draft")
            {
                sb.Append(" Draft the scene itself as finished prose from its beats, in the point of view given.");
                foreach (var who in e.List("who")) if (m.Find(who, Kind.Persona) is Entry p) sb.Append("\nCAST ").Append(Brief(p, 160)).Append("  Voice: ").Append(Trim(p.Text("Voice"), 300)).Append('\n');
            }
            if (cur != "") sb.Append("\nWhat is there now (continue or improve it, keep what works):\n").Append(Trim(cur, 2500));
            if (!string.IsNullOrWhiteSpace(ask)) sb.Append("\nThe author asks: ").Append(ask.Trim());
            return sb.ToString();
        }

        // ------------------------------------------------------------------ ONOMASTES: names

        public static string NamesSystem(GenSettings s) =>
            "You invent names for a story world: evocative, pronounceable, rooted in Greek and Latin and far-future sci-fi, never " +
            "existing famous names. One name per line, then ' — ' and a three-to-six word meaning or feel. No numbering." + StyleLine(s);

        public static string NamesUser(Mythos m, Kind k, string hint, GenSettings s) =>
            Canon(m, null, s.Canon, 2500) + "\nGive " + Math.Max(3, s.Length) + " names for a " + Schema.Singular(k) + (string.IsNullOrWhiteSpace(hint) ? "." : ": " + hint.Trim() + ".");

        // ------------------------------------------------------------------ helpers

        /// <summary>A JSON reply as lines a person reads ("Eyes: storm grey").</summary>
        public static string Pretty(string json)
        {
            try
            {
                using var j = JsonDocument.Parse(Extract(json));
                var sb = new StringBuilder();
                foreach (var p in j.RootElement.EnumerateObject())
                {
                    var label = char.ToUpperInvariant(p.Name[0]) + p.Name.Substring(1).Replace('_', ' ');
                    switch (p.Value.ValueKind)
                    {
                        case JsonValueKind.String: if (p.Value.GetString().Trim() != "") sb.Append(label).Append(": ").Append(p.Value.GetString().Trim()).Append("\n"); break;
                        case JsonValueKind.Number: sb.Append(label).Append(": ").Append(p.Value.GetRawText()).Append("\n"); break;
                        case JsonValueKind.Array:
                            var items = p.Value.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Object
                                ? string.Join(" ", x.EnumerateObject().Select(o => o.Value.ValueKind == JsonValueKind.String ? o.Value.GetString() : o.Value.GetRawText()))
                                : x.ToString()).ToList();
                            if (items.Count > 0) sb.Append(label).Append(": ").Append(string.Join(" · ", items)).Append("\n");
                            break;
                    }
                }
                return sb.ToString().TrimEnd();
            }
            catch { return Clean(json); }
        }

        private static string Trim(string s, int n) { s = (s ?? "").Replace("\n", " ").Trim(); return s.Length > n ? s.Substring(0, n) + "..." : s; }

        /// <summary>The JSON object inside a reply (models wrap it in words or fences now and then).</summary>
        public static string Extract(string t)
        {
            t = Clean(t);
            int a = t.IndexOf('{'), b = t.LastIndexOf('}');
            return a >= 0 && b > a ? t.Substring(a, b - a + 1) : t;
        }
    }
}
