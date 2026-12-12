using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Atlas
{
    /// <summary>
    /// GitHub, the way git on this PC already talks to it. The sign-in is the one Git Credential Manager keeps for git
    /// (asked for with `git credential fill`, so if it's missing, GitHub's own sign-in window opens). Atlas never
    /// stores the token, never logs it and never shows it: it borrows it for one request and forgets it.
    /// </summary>
    public static class GitHub
    {
        public sealed class Repo
        {
            public string Name, FullName, Description, HtmlUrl, CloneUrl, Owner;
            public bool Private;
            public DateTime? Pushed;
        }

        private static readonly HttpClient Http = new HttpClient { BaseAddress = new Uri("https://api.github.com/"), Timeout = TimeSpan.FromSeconds(20) };

        static GitHub()
        {
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("Atlas/1.0");
            Http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            Http.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        }

        /// <summary>The token git uses for github.com (Git Credential Manager). May open GitHub's sign-in window.</summary>
        private static string Token()
        {
            var psi = new ProcessStartInfo("git", "credential fill")
            {
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
            };
            psi.Environment["GIT_TERMINAL_PROMPT"] = "0";
            using var p = Process.Start(psi);
            p.StandardInput.Write("protocol=https\nhost=github.com\n\n");
            p.StandardInput.Close();
            var o = p.StandardOutput.ReadToEndAsync();
            if (!p.WaitForExit(120000)) { try { p.Kill(true); } catch { } throw new Exception("GitHub sign-in timed out"); }
            var pass = o.Result.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("password="));
            if (pass == null) throw new Exception("no GitHub sign-in on this PC (sign in, then try again)");
            return pass.Substring(9);
        }

        private static async Task<JsonDocument> Call(HttpMethod method, string path, object body = null)
        {
            var token = Token();
            using var req = new HttpRequestMessage(method, path);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (body != null) req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            using var res = await Http.SendAsync(req);
            var text = await res.Content.ReadAsStringAsync();
            if (!res.IsSuccessStatusCode)
            {
                string msg = null;
                try { using var d = JsonDocument.Parse(text); if (d.RootElement.TryGetProperty("message", out var m)) msg = m.GetString(); } catch { }
                throw new Exception("GitHub " + (int)res.StatusCode + ": " + (msg ?? res.ReasonPhrase));
            }
            return JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text);
        }

        /// <summary>2.25 (DECK.md R82): the signed-in account's own contribution calendar (GitHub's green squares), day →
        /// count. Never opens a sign-in window: no quiet sign-in on this PC → null.</summary>
        public static async Task<Dictionary<DateTime, int>> Calendar()
        {
            if (!await SignedInQuiet()) return null;
            const string q = "query { viewer { contributionsCollection { contributionCalendar { weeks { contributionDays { date contributionCount } } } } } }";
            using var d = await Call(HttpMethod.Post, "graphql", new { query = q });
            var map = new Dictionary<DateTime, int>();
            var weeks = d.RootElement.GetProperty("data").GetProperty("viewer").GetProperty("contributionsCollection").GetProperty("contributionCalendar").GetProperty("weeks");
            foreach (var w in weeks.EnumerateArray())
                foreach (var day in w.GetProperty("contributionDays").EnumerateArray())
                    if (DateTime.TryParse(day.GetProperty("date").GetString(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dt))
                        map[dt.Date] = day.GetProperty("contributionCount").GetInt32();
            return map;
        }

        /// <summary>Who's signed in (login), or an exception saying why not.</summary>
        public static async Task<string> Login()
        {
            using var d = await Call(HttpMethod.Get, "user");
            var login = d.RootElement.GetProperty("login").GetString();
            try { SignedIn?.Invoke(login); } catch { }
            return login;
        }

        /// <summary>2.17: a sign-in worked (any thread). Atlas offers the GitHub defaults the first time.</summary>
        public static event Action<string> SignedIn;

        /// <summary>2.17: is git signed in to GitHub on this PC? Never shows a sign-in window (GCM_INTERACTIVE=never), 15 s at most.</summary>
        public static Task<bool> SignedInQuiet() => Task.Run(() =>
        {
            try
            {
                var psi = new ProcessStartInfo("git", "credential fill") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
                psi.Environment["GIT_TERMINAL_PROMPT"] = "0"; psi.Environment["GCM_INTERACTIVE"] = "never";
                using var p = Process.Start(psi);
                p.StandardInput.Write("protocol=https\nhost=github.com\n\n"); p.StandardInput.Close();
                var o = p.StandardOutput.ReadToEndAsync();
                if (!p.WaitForExit(15000)) { try { p.Kill(true); } catch { } return false; }
                return o.Result.Split('\n').Any(l => l.Trim().StartsWith("password="));
            }
            catch { return false; }
        });

        /// <summary>2.17: archive a repo (read-only, reversible in its settings). Safe to repeat. Returns its current owner/name.</summary>
        public static async Task<string> Archive(string fullName)
        {
            bool archived;
            using (var d = await Call(HttpMethod.Get, "repos/" + fullName))
            {
                archived = d.RootElement.TryGetProperty("archived", out var a) && a.GetBoolean();
                fullName = d.RootElement.GetProperty("full_name").GetString();
            }
            if (!archived) using (var _ = await Call(new HttpMethod("PATCH"), "repos/" + fullName, new { archived = true })) { }
            return fullName;
        }

        /// <summary>2.17: delete a repo with a token that has delete_repo (saved by GitHubKeys), not git's sign-in.</summary>
        public static async Task DeleteWith(string fullName, string token)
        {
            using var req = new HttpRequestMessage(HttpMethod.Delete, "repos/" + fullName);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var res = await Http.SendAsync(req);
            if (res.IsSuccessStatusCode) return;
            var text = await res.Content.ReadAsStringAsync();
            string msg = null;
            try { using var d = JsonDocument.Parse(text); if (d.RootElement.TryGetProperty("message", out var m)) msg = m.GetString(); } catch { }
            throw new Exception("GitHub " + (int)res.StatusCode + ": " + (msg ?? res.ReasonPhrase) + ((int)res.StatusCode is 403 or 404 ? "  (THE SAVED TOKEN NEEDS delete_repo)" : ""));
        }

        /// <summary>Every repo the account owns or works on, newest push first.</summary>
        public static async Task<List<Repo>> Repos()
        {
            var list = new List<Repo>();
            for (int page = 1; page <= 10; page++)
            {
                using var d = await Call(HttpMethod.Get, "user/repos?per_page=100&sort=pushed&affiliation=owner,collaborator,organization_member&page=" + page);
                int n = 0;
                foreach (var r in d.RootElement.EnumerateArray())
                {
                    n++;
                    string S(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                    list.Add(new Repo
                    {
                        Name = S("name"), FullName = S("full_name"), Description = S("description"), HtmlUrl = S("html_url"), CloneUrl = S("clone_url"),
                        Owner = r.TryGetProperty("owner", out var o) && o.TryGetProperty("login", out var l) ? l.GetString() : "",
                        Private = r.TryGetProperty("private", out var pv) && pv.GetBoolean(),
                        Pushed = DateTime.TryParse(S("pushed_at"), out var t) ? t.ToLocalTime() : (DateTime?)null,
                    });
                }
                if (n < 100) break;
            }
            return list;
        }

        /// <summary>A new, empty repo on the signed-in account. Returns its clone URL.</summary>
        public static async Task<Repo> Create(string name, string description, bool isPrivate)
        {
            using var d = await Call(HttpMethod.Post, "user/repos", new { name, description = description ?? "", @private = isPrivate, auto_init = false });
            var r = d.RootElement;
            return new Repo { Name = r.GetProperty("name").GetString(), FullName = r.GetProperty("full_name").GetString(), HtmlUrl = r.GetProperty("html_url").GetString(), CloneUrl = r.GetProperty("clone_url").GetString(), Private = isPrivate };
        }

        /// <summary>Does the signed-in account already have a repo by this name? (GitHub answers 404 for "no".)</summary>
        public static async Task<bool> Has(string name)
        {
            var login = await Login();
            try { using var d = await Call(HttpMethod.Get, "repos/" + Uri.EscapeDataString(login) + "/" + Uri.EscapeDataString(name)); return true; }
            catch (Exception ex) when (ex.Message.StartsWith("GitHub 404")) { return false; }
        }

        /// <summary>Retire a repo (principles 05 rule 13): rename it RETIRE--&lt;name&gt; (GitHub keeps redirects), then archive it
        /// (read-only, reversible). Safe to repeat: an already-retired name isn't renamed again. Returns the new owner/name.</summary>
        public static async Task<string> Retire(string fullName)
        {
            var name = fullName.Substring(fullName.IndexOf('/') + 1);
            var target = name.StartsWith("RETIRE--", StringComparison.OrdinalIgnoreCase) ? name : "RETIRE--" + name;
            bool archived;
            using (var d = await Call(HttpMethod.Get, "repos/" + fullName))
            {
                archived = d.RootElement.TryGetProperty("archived", out var a) && a.GetBoolean();
                fullName = d.RootElement.GetProperty("full_name").GetString();   // follows a redirect from an old name
                name = fullName.Substring(fullName.IndexOf('/') + 1);
            }
            if (target == name && archived) return fullName;                       // already retired: nothing to do
            if (target != name)
            {
                if (archived) using (var _u = await Call(new HttpMethod("PATCH"), "repos/" + fullName, new { archived = false })) { }   // an archived repo can't be renamed
                using (var r = await Call(new HttpMethod("PATCH"), "repos/" + fullName, new { name = target })) fullName = r.RootElement.GetProperty("full_name").GetString();
            }
            using (var r2 = await Call(new HttpMethod("PATCH"), "repos/" + fullName, new { archived = true })) { }
            return fullName;
        }

        /// <summary>Delete a repo for good. Needs the delete_repo permission, which git's sign-in usually lacks: then
        /// GitHub answers 403/404 and this throws "NEEDS THE DELETE PERMISSION" (the caller opens the repo's settings).</summary>
        public static async Task Delete(string fullName)
        {
            try { using var _ = await Call(HttpMethod.Delete, "repos/" + fullName); }
            catch (Exception ex) when (ex.Message.StartsWith("GitHub 403") || ex.Message.StartsWith("GitHub 404"))
            { throw new Exception("NEEDS THE DELETE PERMISSION (GIT'S SIGN-IN DOESN'T HAVE IT): DELETE IT IN THE REPO'S SETTINGS → DANGER ZONE"); }
        }

        /// <summary>The Lab's topics on a repo (lab-&lt;type&gt;, lab-in-&lt;parent&gt;): replaces every lab-* topic, keeps the rest.</summary>
        public static async Task SetLabTopics(string fullName, IList<string> lab)
        {
            var names = new List<string>();
            using (var d = await Call(HttpMethod.Get, "repos/" + fullName + "/topics"))
                if (d.RootElement.TryGetProperty("names", out var n)) names.AddRange(n.EnumerateArray().Select(x => x.GetString()).Where(x => x != null && !x.StartsWith("lab-")));
            names.AddRange(lab ?? new List<string>());
            using var _ = await Call(HttpMethod.Put, "repos/" + fullName + "/topics", new { names = names.Distinct().Take(20).ToArray() });
        }

        /// <summary>"https://github.com/Me/X.git" and "git@github.com:me/x" → "me/x" (for matching cards to repos).</summary>
        public static string Key(string url)
        {
            var w = Projects.WebUrl(url ?? "");
            if (w == null || !w.Contains("github.com/", StringComparison.OrdinalIgnoreCase)) return null;
            return w.Substring(w.IndexOf("github.com/", StringComparison.OrdinalIgnoreCase) + 11).Trim('/').ToLowerInvariant();
        }

        // ---------------------------------------------------------------- git (hidden), for clone / publish / push

        public static Task<(int code, string output)> Git(string dir, string args, int ms = 300000) => Task.Run(() =>
        {
            try
            {
                var psi = new ProcessStartInfo("git", (dir != null ? "-C \"" + dir + "\" " : "") + args)
                {
                    RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
                };
                psi.Environment["GIT_TERMINAL_PROMPT"] = "0";
                using var p = Process.Start(psi);
                var o = p.StandardOutput.ReadToEndAsync(); var e = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(ms)) { try { p.Kill(true); } catch { } return (124, "timed out"); }
                return (p.ExitCode, (o.Result + e.Result).Trim());
            }
            catch (Exception ex) { return (127, ex.Message); }
        });

        public static string First(string s) => (s ?? "").Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.Length > 0 && !x.StartsWith("hint:")) ?? "";
    }
}
