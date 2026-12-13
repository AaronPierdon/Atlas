using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Atlas.Cabinet;
using Atlas.Lab;

namespace Atlas
{
    /// <summary>
    /// The Codex's items (2.16). Two ways, chosen in Settings → Codex:
    ///   BY HAND (default): Files, Ideas, Notes and Lists each have a folder (anywhere), and + adds more items.
    ///   AS IS: "use my Codex folder as is": every folder at the top of the Codex folder is an item; Ideas, Notes and
    ///   Lists are found there by name (a folder mark in front is fine) and the pickers go grey. The folders are the settings.
    /// Either way they're the CODEX cards on FILES and the ATLAS rail (with The Lab and The Warehouse).
    /// </summary>
    public partial class HubWindow
    {
        private string OneDriveRoot => OneDrive.LocalRoot(Prefs.Value.LabDrive ?? "personal");

        private string FromStored(string v)
        {
            if (string.IsNullOrWhiteSpace(v)) return null;
            if (v.StartsWith("od:")) return OneDriveRoot is string od ? OneDrive.ToLocal(od, v.Substring(3)) : null;
            return v;
        }

        /// <summary>The Codex folder: as set, else the folder that holds Ideas, Notes and Lists (when they share one), else next to the Lab.</summary>
        private string CodexMaster()
        {
            var set = FromStored(Prefs.Value.CodexFolder);
            if (set != null) return set;
            var lab = LabNow.Local(); var od = OneDriveRoot;
            var parents = new[] { Locations.Place.Ideas, Locations.Place.Notes, Locations.Place.Lists }
                .Select(p => Locations.Get(p, lab, Prefs.Value.Places, od)).Where(p => !string.IsNullOrEmpty(p))
                .Select(p => Path.GetDirectoryName(p.TrimEnd('\\'))).Where(p => p != null).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (parents.Count == 1) return parents[0];
            return Locations.Default(Locations.Place.Files, lab);
        }

        /// <summary>A folder's name without its mark ("▤ Ideas" → "Ideas").</summary>
        private static string Plain(string name)
        {
            var s = new string((name ?? "").SkipWhile(c => !char.IsLetterOrDigit(c)).ToArray()).Trim();
            return s == "" ? name ?? "" : s;
        }

        /// <summary>The Codex folder's folder called <paramref name="name"/> (marks ignored), or where it would be.</summary>
        private static string CodexChild(string master, string name)
        {
            try
            {
                if (Directory.Exists(master))
                    foreach (var d in Directory.EnumerateDirectories(master))
                        if (string.Equals(Plain(Path.GetFileName(d)), name, StringComparison.OrdinalIgnoreCase)) return d;
            }
            catch { }
            return Path.Combine(master, name);
        }

        private static string CodexGlyph(string plain) => plain.ToLowerInvariant() switch
        {
            "ideas" => "", "notes" => "", "lists" => "", "files" => "", "codex" => "",
            _ => "",
        };

        /// <summary>The Codex's items that exist now: (name, folder, glyph).</summary>
        private List<(string name, string path, string glyph)> CodexItems()
        {
            var list = new List<(string, string, string)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Add(string n, string p, string g)
            {
                if (string.IsNullOrEmpty(p)) return;
                try { p = Path.GetFullPath(p).TrimEnd('\\'); } catch { return; }
                if (Directory.Exists(p) && seen.Add(p)) list.Add((n, p, g));
            }
            if (Prefs.Value.CodexAuto)
            {
                var m = CodexMaster();
                if (m == null || !Directory.Exists(m)) return list;
                Add("Codex", m, CodexGlyph("codex"));
                try
                {
                    foreach (var d in new DirectoryInfo(m).EnumerateDirectories("*", new EnumerationOptions { AttributesToSkip = FileAttributes.Hidden | FileAttributes.System, IgnoreInaccessible = true })
                                 .Where(d => !d.Name.StartsWith(".")).OrderBy(d => Plain(d.Name), StringComparer.CurrentCultureIgnoreCase))
                        Add(Plain(d.Name), d.FullName, CodexGlyph(Plain(d.Name)));
                }
                catch { }
                return list;
            }
            Add("Files", PlacePath(Locations.Place.Files), CodexGlyph("files"));
            Add("Ideas", PlacePath(Locations.Place.Ideas), CodexGlyph("ideas"));
            Add("Notes", PlacePath(Locations.Place.Notes), CodexGlyph("notes"));
            Add("Lists", PlacePath(Locations.Place.Lists), CodexGlyph("lists"));
            foreach (var x in Prefs.Value.CodexExtra) Add(string.IsNullOrWhiteSpace(x.Name) ? Path.GetFileName((FromStored(x.Path) ?? "").TrimEnd('\\')) : x.Name, FromStored(x.Path), CodexGlyph(x.Name ?? ""));
            return list;
        }

        // ------------------------------------------------------------------ settings → codex

        private FrameworkElement _codexBox;
        internal void CodexSettingsForSnapshot()
        {
            OpenSettings("places");
            Dispatcher.BeginInvoke(new Action(() => { try { _codexBox?.BringIntoView(); } catch { } }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private FrameworkElement CodexSettings()
        {
            var box = new StackPanel();
            _codexBox = box;
            bool auto = Prefs.Value.CodexAuto;
            void Rebuild() { _cabCache.Clear(); RefreshAtlasRail(); if (_drawerOpen) BuildSettings(); ShowTab(); }

            var master = CodexMaster();
            box.Children.Add(Cz.Mono("THE CODEX FOLDER", 10, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 10, 0, 4)));
            var mrow = new WrapPanel();
            bool mThere = master != null && Directory.Exists(master);
            mrow.Children.Add(Cz.Mono(master == null ? "NOT SET" : master.ToUpperInvariant() + (Prefs.Value.CodexFolder == null ? "  (FOUND FROM IDEAS / NOTES / LISTS)" : "") + (mThere ? "" : "  //  NOT THERE YET"), 10.5, mThere ? "CzTextBrush" : "CzWarnBrush").Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.TextWrapping = TextWrapping.Wrap; t.MaxWidth = 380; t.Margin = new Thickness(0, 0, 10, 6); }));
            mrow.Children.Add(new CzButton("CHOOSE", () =>
            {
                var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "The Codex folder", InitialDirectory = mThere ? master : OneDriveRoot ?? "" };
                if (dlg.ShowDialog(this) != true) return;
                Prefs.Save(x => x.CodexFolder = Locations.ToStored(dlg.FolderName, OneDriveRoot));
                Say("THE CODEX  //  " + dlg.FolderName.ToUpperInvariant()); Rebuild();
            }, "", height: 26) { Margin = new Thickness(0, 0, 6, 6) });
            if (mThere) mrow.Children.Add(new CzButton("OPEN", () => PluginHost.I?.OpenFolder(master), "", height: 26) { Margin = new Thickness(0, 0, 6, 6) });
            box.Children.Add(mrow);

            box.Children.Add(new CzToggle(auto, on => { Prefs.Save(x => x.CodexAuto = on); Rebuild(); }, "Use my Codex folder as is") { Margin = new Thickness(0, 8, 0, 2), ToolTip = "EVERY FOLDER AT THE TOP OF THE CODEX FOLDER IS A CODEX ITEM  //  THE PICKERS BELOW GO GREY" });
            box.Children.Add(Note(auto
                ? "Every folder at the top of the Codex folder is a Codex item, and the Codex folder itself is FILES. Ideas, Notes and Lists are found by name (a mark in front is fine); add or rename folders there and Atlas follows."
                : "Files, Ideas, Notes and Lists can each be anywhere; + adds more Codex items. Turn on \"as is\" to let the Codex folder decide instead."));

            var hand = new StackPanel { IsEnabled = !auto, Opacity = auto ? 0.42 : 1 };
            foreach (var (p, label) in new[] { (Locations.Place.Files, "FILES"), (Locations.Place.Ideas, "IDEAS"), (Locations.Place.Notes, "NOTES"), (Locations.Place.Lists, "LISTS") })
            {
                var pp = p;
                var path = PlacePath(p);
                bool set = Prefs.Value.Places.ContainsKey(Locations.Key(p));
                bool there = path != null && Directory.Exists(path);
                hand.Children.Add(Cz.Mono("CODEX → " + label, 10, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 10, 0, 4)));
                var row = new WrapPanel();
                row.Children.Add(Cz.Mono(path == null ? "NOT SET" : path.ToUpperInvariant() + (set || auto ? "" : "  (DEFAULT)") + (there ? "" : "  //  NOT THERE YET"), 10.5, there ? "CzTextBrush" : "CzWarnBrush").Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.TextWrapping = TextWrapping.Wrap; t.MaxWidth = 380; t.Margin = new Thickness(0, 0, 10, 6); }));
                row.Children.Add(new CzButton("CHOOSE", () => ChoosePlace(pp), "", height: 26) { Margin = new Thickness(0, 0, 6, 6) });
                if (there) row.Children.Add(new CzButton("OPEN", () => PluginHost.I?.OpenFolder(path), "", height: 26) { Margin = new Thickness(0, 0, 6, 6) });
                hand.Children.Add(row);
            }
            if (Prefs.Value.CodexExtra.Count > 0) hand.Children.Add(Cz.Mono("MORE CODEX ITEMS", 10, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 12, 0, 4)));
            foreach (var x in Prefs.Value.CodexExtra.ToList())
            {
                var xx = x;
                var path = FromStored(x.Path);
                bool there = path != null && Directory.Exists(path);
                var row = new WrapPanel();
                row.Children.Add(Cz.Text(x.Name, 13, "CzTextBrush").Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 10, 6); }));
                row.Children.Add(Cz.Mono((path ?? "?").ToUpperInvariant() + (there ? "" : "  //  NOT THERE"), 10, there ? "CzTextDimBrush" : "CzWarnBrush").Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.TextWrapping = TextWrapping.Wrap; t.MaxWidth = 300; t.Margin = new Thickness(0, 0, 10, 6); }));
                row.Children.Add(new CzButton("REMOVE", () => { Prefs.Save(s => s.CodexExtra.RemoveAll(e => e.Path == xx.Path)); Say("REMOVED FROM THE CODEX  //  " + xx.Name.ToUpperInvariant() + "  //  THE FOLDER IS UNTOUCHED"); Rebuild(); }, "", height: 26, tip: "ONLY FROM THE CODEX  //  THE FOLDER STAYS") { Margin = new Thickness(0, 0, 6, 6) });
                hand.Children.Add(row);
            }
            hand.Children.Add(new CzButton("ADD A FOLDER", () => AddCodexFolder(null), "", height: 28, tip: "ANY FOLDER BECOMES A CODEX ITEM (A CARD ON FILES, A LINE ON THE RAIL)") { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 6) });
            box.Children.Add(hand);

            if (auto)
            {
                var found = CodexItems().Skip(1).Select(i => i.name).ToList();
                box.Children.Add(Cz.Mono("FOUND IN THE CODEX FOLDER  //  " + (found.Count == 0 ? "NOTHING YET" : string.Join("  ·  ", found).ToUpperInvariant()), 10, "CzAccentBrush").Also(t => { t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 6, 0, 6); }));
            }
            return box;
        }

        /// <summary>A folder becomes a Codex item (by hand only). Null asks which.</summary>
        private void AddCodexFolder(string folder)
        {
            if (Prefs.Value.CodexAuto) { Say("THE CODEX FOLLOWS ITS FOLDER  //  PUT THE FOLDER IN IT, OR TURN OFF \"AS IS\" IN SETTINGS"); return; }
            if (folder == null)
            {
                var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "Add a folder to the Codex", InitialDirectory = CodexMaster() ?? OneDriveRoot ?? "" };
                if (dlg.ShowDialog(this) != true) return;
                folder = dlg.FolderName;
            }
            folder = folder.TrimEnd('\\');
            if (CodexItems().Any(i => string.Equals(i.path, folder, StringComparison.OrdinalIgnoreCase))) { Say("ALREADY IN THE CODEX"); return; }
            var name = Plain(Path.GetFileName(folder));
            Prefs.Save(x => x.CodexExtra.Add(new CodexSpot { Name = name, Path = Locations.ToStored(folder, OneDriveRoot) }));
            Say("IN THE CODEX NOW  //  " + name.ToUpperInvariant());
            RefreshAtlasRail();
            if (_drawerOpen) BuildSettings();
            if (Tab == "cabinet") ShowTab();
        }

        // ------------------------------------------------------------------ the Lab from a folder

        private static bool Inside(string path, string root)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(root)) return false;
            var p = path.TrimEnd('\\'); var r = root.TrimEnd('\\');
            return string.Equals(p, r, StringComparison.OrdinalIgnoreCase) || p.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The Lab project a path belongs to (its folder or anything in it), or null.</summary>
        private LabV2.Item LabItemAt(string path) => LabItems.Where(i => !string.IsNullOrEmpty(i.Folder) && Inside(path, i.Folder)).OrderByDescending(i => i.Folder.Length).FirstOrDefault();

        /// <summary>Atlas's Lab tab, scrolled to the project's card, which pulses.</summary>
        private void RevealLabProject(LabV2.Item it)
        {
            if (it == null) return;
            var p = _cardOf.Keys.FirstOrDefault(k => LabItemOf(k) is LabV2.Item li && string.Equals(li.Folder, it.Folder, StringComparison.OrdinalIgnoreCase));
            if (p == null) { Say(it.Name.ToUpperInvariant() + " HAS NO CARD YET  //  OPENING ITS FOLDER"); OpenLabFolder(it); return; }
            if (_search.Text != "") _search.Text = "";
            Prefs.Save(x => { x.Tab = "lab"; x.LabSub = "all"; });
            BuildTabBar(); RebuildButtons(); Filter();
            var card = _cardOf[p];
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try { card.BringIntoView(); } catch { }
                if (!Cz.Still)
                {
                    var a = new DoubleAnimation(0.25, 1, TimeSpan.FromMilliseconds(380)) { RepeatBehavior = new RepeatBehavior(3), FillBehavior = FillBehavior.Stop };
                    card.BeginAnimation(OpacityProperty, a);
                }
                Say("THE LAB  //  " + it.Name.ToUpperInvariant());
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }
}
