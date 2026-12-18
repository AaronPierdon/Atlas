using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Atlas.Weaver
{
    /// <summary>
    /// ASTROLABE: the world as a 3D sky (three.js in WebView2, bundled: nothing is fetched). Places are star systems,
    /// people and things orbit where they belong, events burn along the paths of time, and nebulae gather where much
    /// happens. Its quality follows Atlas's graphics level: FULL blooms and drifts, ECO and STATIC draw plain and only
    /// when something changes. One WebView2 lives for the whole session and sleeps when its page is hidden.
    /// </summary>
    public sealed class Astrolabe
    {
        public readonly Grid View = new Grid();
        public Action<string> Open;
        private WebView2 _web;
        private bool _ready, _starting;
        private string _pending;
        private string _focus;
        private readonly TextBlock _note;

        public Astrolabe()
        {
            _note = Cz.Mono("", 11, "CzTextDimBrush");
            _note.HorizontalAlignment = HorizontalAlignment.Center; _note.VerticalAlignment = VerticalAlignment.Center; _note.TextWrapping = TextWrapping.Wrap; _note.MaxWidth = 640; _note.TextAlignment = TextAlignment.Center;
            View.Children.Add(_note);
        }

        public static string IdOf(Entry e) => Schema.Id(e.Kind) + ":" + e.Key;
        public static Entry Resolve(Mythos m, string id)
        {
            if (m == null || id == null) return null;
            int i = id.IndexOf(':'); if (i < 0) return null;
            var k = Schema.Parse(id.Substring(0, i)); var key = id.Substring(i + 1);
            return m.Entries.FirstOrDefault(e => e.Kind == k && e.Key == key);
        }

        /// <summary>Show a world (and fly to one entry).</summary>
        public void Show(Mythos m, Entry focus)
        {
            _pending = JsonSerializer.Serialize(Data(m));
            _focus = focus != null ? IdOf(focus) : null;
            if (_ready) Push(); else _ = Start();
        }

        public void Focus(string id) { _focus = id; if (_ready) Push(); }

        /// <summary>The sky as a PNG (snapshots: a window picture can't see WebView2).</summary>
        public async Task Capture(string file)
        {
            if (_web?.CoreWebView2 == null) return;
            using var fs = File.Create(file);
            await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);
        }

        /// <summary>Hidden: stop drawing (WebView2 throttles a hidden view; this also drops its frame loop).</summary>
        public void Sleep() { try { if (_web?.CoreWebView2 != null) _web.Visibility = Visibility.Hidden; } catch { } }

        private void Push()
        {
            try
            {
                _web.Visibility = Visibility.Visible;
                if (_pending != null) { _web.CoreWebView2.PostWebMessageAsJson(_pending); _pending = null; }
                if (_focus != null) { _web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { type = "focus", id = _focus })); _focus = null; }
            }
            catch (Exception ex) { Log.Write("astrolabe push: " + ex.Message); }
        }

        private async Task Start()
        {
            if (_starting) return;
            _starting = true;
            _note.Text = "OPENING THE SKY...";
            try
            {
                var dir = Extract();
                var data = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Atlas", "WebView2");
                var env = await CoreWebView2Environment.CreateAsync(null, data);
                _web = new WebView2 { Visibility = Visibility.Visible };
                var bg = Cz.T.Bg0;
                _web.DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, bg.R, bg.G, bg.B);
                View.Children.Add(_web);
                await _web.EnsureCoreWebView2Async(env);
                var core = _web.CoreWebView2;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.SetVirtualHostNameToFolderMapping("astrolabe.atlas", dir, CoreWebView2HostResourceAccessKind.DenyCors);
                core.WebMessageReceived += (s, e) =>
                {
                    try
                    {
                        using var j = JsonDocument.Parse(e.WebMessageAsJson);
                        var type = j.RootElement.GetProperty("type").GetString();
                        if (type == "ready") { _ready = true; _note.Text = ""; Push(); }
                        else if (type == "open") Open?.Invoke(j.RootElement.GetProperty("id").GetString());
                        else if (type == "layout") { var id = j.RootElement.GetProperty("id").GetString(); Prefs.Save(x => x.WeaverSky = id); }
                    }
                    catch { }
                };
                // never leave the sky: links open nowhere
                core.NewWindowRequested += (s, e) => e.Handled = true;
                core.NavigationStarting += (s, e) => { if (!e.Uri.StartsWith("https://astrolabe.atlas/", StringComparison.OrdinalIgnoreCase)) e.Cancel = true; };
                core.Navigate("https://astrolabe.atlas/index.html");
            }
            catch (Exception ex)
            {
                Log.Write("astrolabe: " + ex.Message);
                _note.Text = "THE SKY NEEDS MICROSOFT EDGE WEBVIEW2 (PART OF WINDOWS 11)  //  " + ex.Message.ToUpperInvariant() + "\n\nSYNDESMOS AND CHRONOS SHOW THE SAME WORLD WITHOUT IT.";
                _starting = false;
            }
        }

        /// <summary>The page and its script, from inside Atlas.exe to %LOCALAPPDATA%\Atlas\astrolabe\&lt;version&gt;.</summary>
        private static string Extract()
        {
            var asm = Assembly.GetExecutingAssembly();
            var ver = asm.GetName().Version?.ToString() ?? "0";
            var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Atlas", "astrolabe", ver);
            Directory.CreateDirectory(dir);
            foreach (var name in new[] { "index.html", "astrolabe.bundle.js" })
            {
                var path = System.IO.Path.Combine(dir, name);
                using var s = asm.GetManifestResourceStream("Atlas.Weaver.web." + name) ?? throw new FileNotFoundException("missing resource " + name);
                if (File.Exists(path) && new FileInfo(path).Length == s.Length) continue;
                using var f = File.Create(path);
                s.CopyTo(f);
            }
            return dir;
        }

        // ------------------------------------------------------------------ what the sky is made of

        private static string Hex(Color c) => "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");

        /// <summary>The world as the page wants it: theme, quality, nodes (with what each orbits), edges, eras.</summary>
        public static object Data(Mythos m)
        {
            var T = Cz.T;
            string q = Visuals.Level switch { VisualLevel.Full => "full", VisualLevel.Balanced => "balanced", VisualLevel.Eco => "eco", _ => "static" };
            if (Cz.Still) q = "static";
            var kinds = new[] { Kind.Persona, Kind.Ordo, Kind.Locus, Kind.Relic, Kind.Event };
            var list = m.Entries.Where(e => kinds.Contains(e.Kind)).ToList();
            string Anchor(Entry e)
            {
                Entry a = e.Kind switch
                {
                    Kind.Locus => m.Find(e.Get("within"), Kind.Locus),
                    Kind.Ordo => m.Find(e.Get("seat"), Kind.Locus),
                    Kind.Persona => m.Find(e.Get("home"), Kind.Locus) ?? m.Find(e.Get("ordo"), Kind.Ordo),
                    Kind.Relic => m.Find(e.Get("where"), Kind.Locus) ?? m.Find(e.Get("owner"), Kind.Persona, Kind.Ordo),
                    Kind.Event => m.Find(e.List("where").FirstOrDefault(), Kind.Locus) ?? m.Find(e.List("who").FirstOrDefault(), Kind.Persona, Kind.Ordo),
                    _ => null,
                };
                return a != null && a != e ? IdOf(a) : null;
            }
            var nodes = list.Select(e => new Dictionary<string, object>
            {
                ["id"] = IdOf(e), ["name"] = e.Name, ["kind"] = Schema.Id(e.Kind), ["color"] = Hex(Wv.Of(e)),
                ["weight"] = e.Kind == Kind.Event ? e.Num("weight", 50) / 100 : e.Kind == Kind.Persona ? RoleWeight(e.Get("role")) : 0.6,
                ["when"] = e.Kind == Kind.Event ? e.Num("when", 0) : (double?)null,
                ["era"] = e.Kind == Kind.Event ? (m.Config.EraAt(e.Num("when", 0))?.Name ?? e.Get("era")) : null,
                ["anchor"] = Anchor(e),
                ["within"] = e.Kind == Kind.Locus ? (m.Find(e.Get("within"), Kind.Locus) is Entry w ? IdOf(w) : null) : null,
                ["blurb"] = e.Blurb, ["type"] = e.Get("type"),
                ["tags"] = string.Join(" ", e.Fields.Select(f => f.Value)),
            }).ToList();
            var ids = new HashSet<string>(nodes.Select(n => (string)n["id"]));
            var edges = m.Edges().Where(x => ids.Contains(IdOf(x.a)) && ids.Contains(IdOf(x.b)))
                .Select(x => new Dictionary<string, object>
                {
                    ["a"] = IdOf(x.a), ["b"] = IdOf(x.b), ["type"] = x.how, ["w"] = x.w,
                    ["color"] = Schema.Bonds.Contains(x.how) ? Hex(Wv.Bond(x.how)) : null,
                }).ToList();
            return new Dictionary<string, object>
            {
                ["type"] = "data", ["title"] = m.Title, ["quality"] = q, ["layout"] = Prefs.Value.WeaverSky ?? "galaxy",
                ["theme"] = new Dictionary<string, string>
                {
                    ["bg"] = Hex(T.Bg0), ["bg1"] = Hex(T.Bg1), ["panel"] = "rgba(" + T.Panel.R + "," + T.Panel.G + "," + T.Panel.B + ",0.78)", ["line"] = Hex(T.Line),
                    ["text"] = Hex(T.Text), ["dim"] = Hex(T.TextDim), ["faint"] = Hex(T.TextFaint), ["accent"] = Hex(T.Accent), ["select"] = Hex(T.Select),
                    ["warn"] = Hex(T.Warn), ["ok"] = Hex(T.Ok), ["danger"] = Hex(T.Danger),
                    ["font"] = "'" + (T.FontUi?.Source ?? "Segoe UI").Split(',')[0].Trim() + "', 'Segoe UI', sans-serif",
                    ["mono"] = "'" + (T.FontMono?.Source ?? "Consolas").Split(',')[0].Trim() + "', Consolas, monospace",
                },
                ["nodes"] = nodes, ["edges"] = edges,
                ["eras"] = m.Config.Eras.Select(e => new { name = e.Name, from = e.From, to = e.To, color = e.Color }).ToList(),
            };
        }

        private static double RoleWeight(string role) => role switch { "protagonist" => 1, "antagonist" => 0.95, "deuteragonist" => 0.85, "mentor" or "love" or "foil" => 0.7, "npc" => 0.35, _ => 0.55 };
    }
}
