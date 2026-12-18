using System;
using System.Threading.Tasks;
using System.Windows;

namespace Atlas
{
    /// <summary>Quick snapshot scenes (Atlas.exe --snapshot dir --scenes a,b): one look at a time while building.</summary>
    public sealed partial class HubWindow
    {
        internal async Task Scene(string name, string dir, Action<string> save)
        {
            switch (name)
            {
                case "widths":
                    foreach (var layout in new[] { "top" })
                        foreach (var wd in new[] { 1100, 1366, 1600, 1920 })
                        {
                            Width = wd; TabForSnapshot("lab", "software"); DeckForSnapshot(layout, "bottom", "none");
                            await Task.Delay(1800); save("widths-" + layout + "-" + wd);
                        }
                    Width = 1600;
                    break;
                case "dock":
                    foreach (var (nav, info) in new[] { ("top", "left"), ("left", "left"), ("right", "bottom"), ("off", "top"), ("left", "right"), ("top", "off") })
                    {
                        TabForSnapshot("lab", "software"); DockForSnapshot(nav, info);
                        await Task.Delay(2200); save("dock-" + nav + "-" + info);
                    }
                    DockForSnapshot("top", "bottom");
                    break;
                case "find":
                    TabForSnapshot("lab", "software");
                    foreach (var (text, adv, file) in new[] { ("atlas", false, "find-atlas"), ("roadmap OR handoff -archive", true, "find-adv"), ("moss", false, "find-tags") })
                    {
                        FindForSnapshot(text, adv);
                        await Task.Delay(file == "find-atlas" ? 20000 : 9000); save(file);
                    }
                    CloseFind(); _search.Text = "";
                    break;
                case "weaver":
                {
                    // 2.29 Story Weaver: a sample world in a scratch folder, every page
                    var dirw = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "atlas-weaver-sample", "Aurelian Drift");
                    Weaver.Sample.Make(dirw);
                    var guided0 = Prefs.Value.WeaverGuided; Prefs.Value.WeaverGuided = true;
                    OpenWeaver(dirw);
                    foreach (var v in new[] { "atrium", "persona", "chronos", "scaenae", "syndesmos", "mythos", "cosmos" })
                    {
                        WvGo(v, null, false);
                        await Task.Delay(v == "mythos" ? 3500 : 1600); save("weaver-" + v);
                    }
                    LoadWorld(dirw);
                    foreach (var (n, file) in new[] { ("Aethra Vael", "entry-persona"), ("Survey at Dawn", "entry-scene"), ("Kalyx", "entry-locus") })
                    {
                        WvOpen(_wm.Find(n));
                        await Task.Delay(3000); save("weaver-" + file);
                    }
                    WvGo("astrolabe", null, false); await Task.Delay(6000); save("weaver-astrolabe");
                    CloseWeaver();
                    Prefs.Save(x => x.WeaverGuided = guided0);
                    break;
                }
                case "weaver-world":
                {
                    // a real world (ATLAS_WEAVE_DIR = a project folder with a Mythos), read only in effect: every page, no edits
                    var w = Environment.GetEnvironmentVariable("ATLAS_WEAVE_DIR");
                    if (string.IsNullOrEmpty(w) || !Weaver.Mythos.Exists(w)) break;
                    var guided = Prefs.Value.WeaverGuided;   // a snapshot mustn't use up Aaron's first-time guide
                    Prefs.Value.WeaverGuided = true;
                    OpenWeaver(w);
                    WeaverGuide(); await Task.Delay(2500); save("world-guide"); _dialogHost.Visibility = Visibility.Collapsed;
                    foreach (var v in new[] { "atrium", "persona", "ordo", "locus", "chronos", "scaenae", "syndesmos", "scripta" })
                    {
                        WvGo(v, null, false);
                        await Task.Delay(1800); save("world-" + v);
                    }
                    foreach (var n in new[] { "Jakk", "Moar", "The SAR", "The Black Sand", "Stranger Beings" })
                        if (_wm.Find(n) is Weaver.Entry e) { WvOpen(e); await Task.Delay(3200); save("world-entry-" + n.Replace(" ", "-").ToLowerInvariant()); }
                    WvGo("astrolabe", null, false); await Task.Delay(9000);
                    if (_astro != null) await _astro.Capture(System.IO.Path.Combine(dir, "scene-world-sky.png"));
                    CloseWeaver();
                    Prefs.Save(x => x.WeaverGuided = guided);
                    break;
                }
                case "settings":
                    foreach (var t in new[] { "general", "graphics", "places", "lab", "search", "storage", "connect", "plugins", "about" })
                    {
                        OpenSettings(t);
                        await Task.Delay(t == "storage" ? 4500 : 1200); save("settings-" + t);
                    }
                    Drawer(false);
                    break;
            }
        }
    }
}
