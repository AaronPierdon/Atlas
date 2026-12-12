using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Atlas.Lab;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// The Lab, 2.0.0: two tabs on one board. CODE is every repo in the source folder (filter: all / in The Lab / not in
    /// The Lab); LAB is every project in &lt;Lab&gt;\Projects. A repo enters The Lab only through ADD TO THE LAB; a non-code
    /// project only through ADD PROJECT. All the file and git work is in <see cref="LabV2"/>.
    /// </summary>
    public sealed partial class HubWindow
    {
        private static readonly object _labLock = new object();
        private static List<LabV2.Item> _labItems = new List<LabV2.Item>();
        private readonly WrapPanel _tabBar = new WrapPanel { Margin = new Thickness(28, 2, 28, 4), VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _tabEmpty = Cz.Text("", 13.5, "CzTextFaintBrush");

        private static List<LabV2.Item> LabItems { get { lock (_labLock) return _labItems.ToList(); } }

        /// <summary>The board's source for The Lab: non-code projects, and code projects whose repo isn't on this PC
        /// (their card offers GET). Scanned on every rescan, off the UI thread.</summary>
        private sealed class LabV2Source : IProjectSource
        {
            private readonly HubWindow _w;
            public LabV2Source(HubWindow w) { _w = w; }
            public string Name => "lab";
            public IEnumerable<string> Folders()
            {
                var root = LabNow.Local();
                var items = root != null && Directory.Exists(root) ? LabV2.Scan(root) : new List<LabV2.Item>();
                lock (_labLock) _labItems = items;
                var src = _w.SourceRootNow;
                // R54: a project folder that moved (renamed, marked) takes its repo's OneDrive link along
                if (src != null)
                    foreach (var i in items.Where(i => i.IsCode))
                    {
                        var rf = Path.Combine(src, i.Repo);
                        if (Directory.Exists(rf)) { var b = i.Bundle; _ = Task.Run(() => Vault.Follow(rf, b)); }
                    }
                return items.Where(i => !i.IsCode || src == null || !Directory.Exists(Path.Combine(src, i.Repo))).Select(i => i.Folder).ToList();
            }
        }
        private volatile string _sourceRootNow;
        private string SourceRootNow => _sourceRootNow;

        private void InitLabV2()
        {
            _sourceRootNow = ProjectsRoot;
            PluginHost.I?.AddSource(new LabV2Source(this));
            PluginHost.I?.AddBadge(new ProjectBadge
            {
                Id = "lab2", Order = -21,
                AppliesTo = p => LabItemOf(p) != null,
                State = LabV2Badge,
                Click = p => { if (LabItemOf(p) is LabV2.Item it) { if (it.IsCode && !IsRepo(p)) GetLabProject(it); else OpenLabFolder(it); } },
                Menu = p => LabV2Entries(p),
            });
            _board.Changed += () => { _sourceRootNow = ProjectsRoot; BuildTabBar(); };
            _tabEmpty.TextWrapping = TextWrapping.Wrap; _tabEmpty.Margin = new Thickness(12, 20, 12, 20); _tabEmpty.MaxWidth = 760;
            BuildTabBar();
        }

        private static bool IsRepo(Project p) => Directory.Exists(Path.Combine(p.Folder, ".git"));

        /// <summary>This card's project in The Lab: a Lab folder itself, or a repo some Lab project names.</summary>
        private LabV2.Item LabItemOf(Project p)
        {
            if (p == null) return null;
            var items = LabItems;
            var byFolder = items.FirstOrDefault(i => string.Equals(i.Folder, p.Folder, StringComparison.OrdinalIgnoreCase));
            if (byFolder != null) return byFolder;
            if (!IsRepo(p)) return null;
            var name = Path.GetFileName(p.Folder.TrimEnd('\\'));
            return items.FirstOrDefault(i => i.IsCode && string.Equals(i.Repo, name, StringComparison.OrdinalIgnoreCase));
        }

        // ------------------------------------------------------------------ tabs + filter

        /// <summary>The main tab (2.1.0): "cabinet" | "lab" | "warehouse" (the old "code" tab is the Lab's Software sub-tab).</summary>
        private string Tab => Prefs.Value.Tab is "atlas" or "cabinet" or "warehouse" ? Prefs.Value.Tab : "lab";
        private string LabSub => string.IsNullOrEmpty(Prefs.Value.LabSub) ? "all" : Prefs.Value.LabSub;
        private string CodeFilter => Prefs.Value.CodeFilter is "in" or "out" or "both" or "none" ? Prefs.Value.CodeFilter : "both";
        // IN THE LAB and NOT IN THE LAB toggle on their own (Aaron, 2026-12-06): both on = every software project,
        // both off = none, and a question in the middle (HubWindow.Pick.cs)
        private bool ShowIn => CodeFilter is "in" or "both";
        private bool ShowOut => CodeFilter is "out" or "both";
        private static string CodeFilterOf(bool inOn, bool outOn) => inOn ? (outOn ? "both" : "in") : (outOn ? "out" : "none");

        /// <summary>The Lab's sub-tabs: ALL, SOFTWARE, then every type whose category folder exists or that has a project.</summary>
        private IEnumerable<LabType> LabSubTypes()
        {
            var root = LabNow.Local();
            var cats = new HashSet<string>(root != null ? Categories(LabV2.ProjectsDir(root)) : Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            var used = new HashSet<string>(LabItems.Select(i => i.Type), StringComparer.OrdinalIgnoreCase);
            return LabTypes.All.Where(t => t.Id == "software" || cats.Contains(t.Label) || used.Contains(t.Id)).OrderBy(t => t.Id == "software" ? 0 : 1).ThenBy(t => t.Label);
        }

        private void BuildTabBar()
        {
            _tabBar.Children.Clear();
            // the main tabs on the left; the filters wrap in their own column, so a narrow window puts the overflow
            // under the first filter, not under the HOME button (Aaron, 2026-12-06)
            var head = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            var subs = new WrapPanel { VerticalAlignment = VerticalAlignment.Top };
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(subs, 1); row.Children.Add(head); row.Children.Add(subs);
            // CATALYZER's own tools sit on a second line under the main tabs, on the left
            var tools = new WrapPanel();
            var stack = new StackPanel(); stack.Children.Add(row); stack.Children.Add(tools);
            _tabBar.Children.Add(stack);
            void Main(string id, string label, string glyph, string tip) => head.Children.Add(new CzButton(label, () => { if (!CloseDoc()) return; Prefs.Save(x => x.Tab = id); BuildTabBar(); RebuildButtons(); Filter(); }, glyph, primary: Tab == id, height: 30, tip: tip) { Margin = new Thickness(0, 0, 8, 6) });
            void Sep(Panel to = null) => (to ?? subs).Children.Add(Cz.Mono("  │  ", 12, "CzTextFaintBrush").Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(4, 0, 4, 6); }));
            void Sub(string label, bool on, Action pick, string glyph = null) => subs.Children.Add(new CzButton(label, () => { if (!CloseDoc()) return; pick(); BuildTabBar(); RebuildButtons(); Filter(); }, glyph, primary: on, height: 26) { Margin = new Thickness(0, 2, 6, 6) });
            // Atlas, the front end to Me (2026-12-06): ATLAS · CODEX · CATALYZER (its LAB, SOFTWARE for code) · WAREHOUSE
            Main("atlas", null, "\uE909", "HOME  //  FIND ANYTHING  ·  BROWSE  ·  STORAGE HEALTH");   // icon only: the home button
            Main("cabinet", "CODEX", "\uE8F1", "IDEAS, NOTES, LISTS (THE FILE CABINET)");
            Main("lab", "CATALYZER", "\uE8B7", "THE LAB: PROJECTS OF EVERY TYPE  //  SOFTWARE: EVERY SOFTWARE PROJECT ON THIS PC");
            Main("warehouse", "WAREHOUSE", "\uE7B8", "FINISHED WORK AND RELEASES");
            Sep(head);
            if (Tab == "atlas") { }
            else if (Tab == "cabinet")
            {
                var cs = Prefs.Value.CabinetSub ?? "ideas";
                Sub("FILES", cs == "files", () => { Prefs.Save(x => x.CabinetSub = "files"); _codexDir = null; _filesHome = true; }, "\uEC50");   // your files: Nexus Explorer's browser with an ATLAS rail (else Atlas's own list)
                Sub("IDEAS", cs == "ideas", () => Prefs.Save(x => x.CabinetSub = "ideas"), "\uE82F");
                Sub("NOTES", cs == "notes", () => Prefs.Save(x => x.CabinetSub = "notes"), "\uE70B");
                Sub("LISTS", cs == "lists", () => Prefs.Save(x => x.CabinetSub = "lists"), "\uE8FD");
            }
            else if (Tab == "warehouse")
            {
                var cats = Categories(WarehousePath).ToList();
                if (Prefs.Value.WarehouseSub == null || !cats.Contains(Prefs.Value.WarehouseSub, StringComparer.OrdinalIgnoreCase)) { var first = cats.FirstOrDefault(); if (first != Prefs.Value.WarehouseSub) Prefs.Save(x => x.WarehouseSub = first); }
                foreach (var c in cats) { var cc = c; Sub(c.ToUpperInvariant(), string.Equals(Prefs.Value.WarehouseSub, c, StringComparison.OrdinalIgnoreCase), () => Prefs.Save(x => x.WarehouseSub = cc)); }
            }
            else
            {
                Sub("ALL", LabSub == "all", () => Prefs.Save(x => x.LabSub = "all"));
                Sub("GROUPS", LabSub == "groups", () => Prefs.Save(x => x.LabSub = "groups"), "\uE8F1");
                Sub("REMOTE INBOX" + (InboxNew > 0 ? "  ·  " + InboxNew : ""), LabSub == "remote", () => { Prefs.Save(x => x.LabSub = "remote"); _ = CheckInbox(); }, "\uE896");   // projects started away from this PC   // groups of projects, with their own notes and roadmap
                foreach (var t in LabSubTypes()) { var tt = t; Sub(t.Label.ToUpperInvariant(), LabSub == t.Id, () => Prefs.Save(x => x.LabSub = tt.Id), t.Id == "software" ? "\uE943" : t.Glyph); }
                void T(string label, bool on, Action pick) => tools.Children.Add(new CzButton(label, () => { pick(); BuildTabBar(); RebuildButtons(); Filter(); }, primary: on, height: 26) { Margin = new Thickness(0, 2, 6, 6) });
                if (LabSub == "software")
                {
                    bool inOn = CodeFilter is "in" or "both", outOn = CodeFilter is "out" or "both";
                    T("LAB PROJECTS", inOn, () => Prefs.Save(x => x.CodeFilter = CodeFilterOf(!inOn, outOn)));
                    T("LOCAL PROJECTS", outOn, () => Prefs.Save(x => x.CodeFilter = CodeFilterOf(inOn, !outOn)));
                }
                tools.Children.Add(new CzButton("ADD PROJECT", AddProject, "\uE710", primary: true, height: 26, tip: "ANY TYPE: SOFTWARE, MUSIC, ART...  //  YOU PICK WHAT IT IS") { Margin = new Thickness(0, 2, 6, 6) });
                if (LabNow.Local() is string lr && Directory.Exists(lr)) tools.Children.Add(new CzButton("OPEN THE LAB", () => PluginHost.I?.OpenFolder(lr), "\uE838", height: 26) { Margin = new Thickness(0, 2, 6, 6) });
            }
            ShowTab();
        }

        private void RebuildButtons() { foreach (var c in _cardOf.Values) c.BuildButtons(); }

        /// <summary>Does this card belong on the current tab? Only the Lab tab shows cards.</summary>
        private bool OnTab(Project p)
        {
            if (Tab != "lab") return false;
            var it = LabItemOf(p);
            if (LabSub == "all") return it != null;
            if (LabSub == "software")
            {
                if (p.Origin == "lab") return it != null && it.IsCode && ShowIn;   // in The Lab, not on this PC (GET)
                return it != null ? ShowIn : ShowOut;
            }
            return it != null && string.Equals(it.Type, LabSub, StringComparison.OrdinalIgnoreCase);
        }

        private void TabEmpty(int shown)
        {
            if (_tabEmpty.Parent is Panel old) old.Children.Remove(_tabEmpty);
            if (Tab == "lab" && LabSub is "groups" or "remote") { ShowPick(false); return; }
            var pick = Tab == "lab" && LabSub == "software" && CodeFilter == "none";
            ShowPick(pick);
            if (shown > 0 || Tab != "lab" || pick) return;
            _tabEmpty.Text = !LabNow.IsSet ? "Choose the Lab folder first: Settings → The Lab → CHOOSE."
                : LabSub == "software" ? (CodeFilter == "in" ? "No software project is in The Lab yet: turn on LOCAL PROJECTS, then right-click a card → Add to The Lab." : CodeFilter == "out" ? "Every software project on this PC is in The Lab." : "No software projects in " + ProjectsRoot + ".")
                : LabSub == "all" ? "Nothing in The Lab yet: ADD PROJECT, or bring a software project in from SOFTWARE (right-click its card → Add to The Lab)."
                : "No " + (LabTypes.LabelOf(LabSub) ?? LabSub).ToLowerInvariant() + " projects yet: ADD PROJECT.";
            _cards.Children.Add(_tabEmpty);
        }

        // ------------------------------------------------------------------ the chip and its menu

        private BadgeState LabV2Badge(Project p)
        {
            if (LabItemOf(p) is not LabV2.Item it) return null;
            var t = (LabTypes.LabelOf(it.Type) ?? it.Type).ToUpperInvariant();
            if (it.IsCode && !IsRepo(p)) return new BadgeState { Text = "NOT ON THIS PC  ·  GET", Tone = Tone.Accent, Tip = "THE CODE IS IN ITS LAB FOLDER'S HISTORY FILE  //  CLICK: CLONE IT INTO " + Path.Combine(ProjectsRoot, it.Repo).ToUpperInvariant() };
            var gname = GroupName(it.Group);
            if (gname != null) t += "  ·  " + gname.ToUpperInvariant();
            return new BadgeState { Text = "LAB  ·  " + t, Tone = Tone.Accent, Tip = "IN THE LAB  //  " + LabV2.RelTo(LabNow.Local() ?? it.Folder, it.Folder).ToUpperInvariant() + "  //  CLICK: OPEN ITS FOLDER  //  RIGHT-CLICK: MORE" };
        }

        private IEnumerable<MenuEntry> LabV2Entries(Project p)
        {
            var list = new List<MenuEntry>();
            if (LabItemOf(p) is not LabV2.Item it) return list;
            list.Add(new MenuEntry { Text = "Open its Lab folder", Glyph = "", Run = () => OpenLabFolder(it) });
            list.Add(new MenuEntry { Text = "Group…", Glyph = "\uE8F1", Hint = it.Group != null ? "in " + (GroupName(it.Group) ?? "a group") : "in no group", Run = () => GroupMenu(this, it.Group, id => SetProjectGroup(it, id)) });
            if (it.IsCode && IsRepo(p))
            {
                list.Add(new MenuEntry { Text = "Zip backup now", Glyph = "", Hint = "into _Catalyzer\\backups", Run = () => _ = ZipNow(p, it) });
                if (p.Git.Remote != null) list.Add(new MenuEntry { Text = "Break the GitHub link…", Glyph = "", Hint = "OneDrive and this PC only", Run = () => BreakGitHubDialog(p, it) });
            }
            if (it.IsCode && !IsRepo(p)) list.Add(new MenuEntry { Text = "Get it onto this PC", Glyph = "", Run = () => GetLabProject(it) });
            list.Add(new MenuEntry { Separator = true });
            list.Add(new MenuEntry { Text = "Decommission…", Glyph = "\uE7B8", Hint = "to _Scrapped  ·  GitHub archived", Danger = true, Run = () => DecommissionDialog(p, it) });   // HubWindow.Decommission.cs
            return list;
        }

        /// <summary>The card menu's Lab part: ADD TO THE LAB for a repo that isn't in it, the chip's entries for one that is.</summary>
        private List<CzMenu.Item> LabV2MenuItems(Project p)
        {
            var items = new List<CzMenu.Item>();
            if (LabItemOf(p) == null && IsRepo(p)) items.Add(new CzMenu.Item { Text = "Add to The Lab…", Glyph = "", Hint = "a summary first", Click = () => AddToLabDialog(p) });
            else items.AddRange(CzMenu.From(LabV2Entries(p), "lab"));
            return items;
        }

        private void OpenLabFolder(LabV2.Item it) { if (Directory.Exists(it.Folder)) PluginHost.I?.OpenFolder(it.Folder); else Say("ITS LAB FOLDER ISN'T THERE  //  " + it.Folder.ToUpperInvariant()); }

        // ------------------------------------------------------------------ add to the lab

        private void AddToLabDialog(Project p)
        {
            var root = LabNow.Local();
            if (root == null || !Directory.Exists(root)) { Drawer(true); Say("SET THE LAB FOLDER FIRST  //  SETTINGS → THE LAB"); return; }
            var name = Path.GetFileName(p.Folder.TrimEnd('\\'));
            var dest = Path.Combine(LabV2.ProjectsDir(root), LabV2.CategoryPath("software"), Vault.SafeName(name));
            var d = Dialog("Add " + p.Name + " to The Lab", 620, onEsc: null);
            d.Body.Children.Add(Para("Its folder goes in The Lab, and its whole git history is saved there as one file. From then on each push saves to OneDrive first" + (p.Git.Remote != null ? ", then GitHub (the link stays)." : ".") + " Nothing in the project's files changes.", 13.5));
            d.Body.Children.Add(Cz.Mono("FOLDER   " + LabV2.RelTo(root, dest).ToUpperInvariant() + "\nHISTORY  _CATALYZER\\" + Vault.SafeName(name).ToUpperInvariant() + ".BUNDLE\nREPO     " + p.Folder.ToUpperInvariant() + "  (GETS A \"VAULT\" REMOTE, UPSTREAM)" + (p.Git.Remote != null ? "\nGITHUB   KEPT: PUSHED AFTER ONEDRIVE" : ""), 10.5, "CzTextFaintBrush").Also(t => { t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 8, 0, 10); }));
            var (st, set) = Step(""); st.Visibility = Visibility.Collapsed; d.Body.Children.Add(st);
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            var go = Btn("ADD TO THE LAB", null, "", primary: true);
            go.Click = async () =>
            {
                go.IsEnabled = false; st.Visibility = Visibility.Visible; set("SAVING ITS HISTORY TO ONEDRIVE...", Tone.Select, true);
                LabV2.Result r = null;
                await RunGit(p, "ADDING TO THE LAB", async _ => { r = await LabV2.AddRepo(p.Folder, root, p.Description); return (r.Ok, r.Say); });
                if (r == null) { set("BUSY  //  TRY AGAIN IN A MOMENT", Tone.Warn, false); go.IsEnabled = true; return; }
                set(r.Say, r.Ok ? Tone.Ok : Tone.Danger, false);
                if (r.Ok) { d.Buttons.Children.Clear(); d.Buttons.Children.Add(Btn("OPEN ITS FOLDER", () => { d.Close(); OpenLabFolder(r.Item); })); d.Buttons.Children.Add(Btn("DONE", d.Close, primary: true)); _board.Rescan(); }
                else go.IsEnabled = true;
            };
            d.Buttons.Children.Add(go);
        }

        // ------------------------------------------------------------------ github: zip, break

        private async Task ZipNow(Project p, LabV2.Item it)
        {
            Say("ZIPPING " + p.Name.ToUpperInvariant() + "...");
            var z = await Task.Run(() => LabV2.Zip(p.Folder, it));
            Log.Write(p.Name + ": " + z.say, show: true);
        }

        private void BreakGitHubDialog(Project p, LabV2.Item it)
        {
            var d = Dialog("Break " + p.Name + "'s GitHub link", 600, onEsc: null);
            d.Body.Children.Add(Para("This PC's copy stops pushing to GitHub: OneDrive and this PC only. The repo on GitHub is left exactly as it is; retire or delete it there yourself when you're ready.", 13.5));
            bool zip = true;
            d.Body.Children.Add(new CzToggle(true, v => zip = v, "Zip the whole project into _Catalyzer\\backups first") { Margin = new Thickness(0, 6, 0, 8) });
            var (st, set) = Step(""); st.Visibility = Visibility.Collapsed; d.Body.Children.Add(st);
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            var go = Btn("BREAK THE LINK", null, "", primary: true);
            go.Click = async () =>
            {
                go.IsEnabled = false; st.Visibility = Visibility.Visible; set(zip ? "ZIPPING, THEN REMOVING THE REMOTE..." : "REMOVING THE REMOTE...", Tone.Select, true);
                (bool ok, string say) r = (false, "BUSY  //  TRY AGAIN IN A MOMENT");
                await RunGit(p, "BREAKING THE GITHUB LINK", async _ => { r = await LabV2.BreakGitHub(p.Folder, it, zip); return r; });
                set(r.say, r.ok ? Tone.Ok : Tone.Danger, false);
                if (r.ok) { p.GitHub = null; d.Buttons.Children.Clear(); d.Buttons.Children.Add(Btn("DONE", d.Close, primary: true)); _board.Rescan(); }
                else go.IsEnabled = true;
            };
            d.Buttons.Children.Add(go);
        }

        // ------------------------------------------------------------------ the other pc

        private async void GetLabProject(LabV2.Item it)
        {
            var dest = Path.Combine(ProjectsRoot, it.Repo);
            if (Directory.Exists(dest) && Directory.EnumerateFileSystemEntries(dest).Any()) { Say(dest.ToUpperInvariant() + " IS ALREADY THERE"); return; }
            Say("GETTING " + it.Name.ToUpperInvariant() + " FROM ONEDRIVE...");
            var (ok, say) = await LabV2.Get(it, ProjectsRoot);
            Log.Write(it.Name + ": " + say, show: true);
            if (ok) { Prefs.Save(x => { if (!x.Extra.Contains(dest, StringComparer.OrdinalIgnoreCase)) x.Extra.Add(dest); }); _board.Rescan(); }
        }

        // ------------------------------------------------------------------ settings → the lab

        private FrameworkElement LabV2Settings()
        {
            var box = new StackPanel();
            box.Children.Add(Note("The Lab holds Projects (a folder per category), _Catalyzer and _Scrapped. Nothing goes in on its own: add a software project from its card (right-click → Add to The Lab), or ADD PROJECT. Each project keeps its history, its marker and its doc copies in its own _Catalyzer folder."));
            var root = LabNow.Local();
            if (root != null && Directory.Exists(root))
            {
                var src = ProjectsRoot;
                var away = LabItems.Where(i => i.IsCode && !Directory.Exists(Path.Combine(src, i.Repo))).ToList();
                if (away.Count > 0)
                {
                    box.Children.Add(Cz.Mono("IN THE LAB, NOT ON THIS PC  ·  " + away.Count, 10, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 10, 0, 4)));
                    foreach (var it in away.Take(40))
                    {
                        var g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
                        g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                        g.Children.Add(Cz.Text(it.Name, 13.5, "CzTextBrush", "CzFontHead"));
                        var x = it;
                        var b = new CzButton("GET", () => GetLabProject(x), "", height: 26, tip: "CLONE IT INTO " + Path.Combine(src, it.Repo).ToUpperInvariant());
                        b.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(b, 1); g.Children.Add(b);
                        box.Children.Add(g);
                    }
                }
            }
            if (root != null && Directory.Exists(root))
            {
                var (bytes, suggest, limit) = LabV2.ScrappedSize(root);
                var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 4) };
                row.Children.Add(Cz.Mono("_SCRAPPED  ·  " + Vault.Size(bytes) + (suggest ? "  //  PAST " + Vault.Size(limit) + ": TIME TO CLEAN IT UP" : ""), 10, suggest ? "CzWarnBrush" : "CzTextDimBrush").Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 10, 6); }));
                var sd = LabV2.ScrappedDir(root);
                if (Directory.Exists(sd)) row.Children.Add(new CzButton("OPEN", () => PluginHost.I?.OpenFolder(sd), "\uE838", height: 26) { Margin = new Thickness(0, 0, 0, 6) });
                box.Children.Add(row);
                box.Children.Add(Note("Scrapped projects keep their category folders. Atlas never deletes them: it suggests a clean-up past 2% of the drive (at least 1 GB), and you delete what you want."));
            }
            var S = LabSettings.Current;
            return box;
        }

        // ------------------------------------------------------------------ automatic sync (every repo with a remote)

        private readonly Dictionary<string, DateTime> _autoTried = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        /// <summary>After each read of a repo with a remote: SYNC when anything is new on either side (Repo.SyncNow: a Lab
        /// repo pulls OneDrive and GitHub's extras, saves to OneDrive, mirrors to GitHub; a GitHub repo pulls and pushes).
        /// Clean merges happen; the same lines changed on both sides stops on the chip. Never while git or a chat is busy,
        /// at most one try per repo every 5 minutes. A branch GitHub never had is published only by PUSH.</summary>
        private void AutoSync(string folder, Repo.State s)
        {
            if (Prefs.Offline || s == null || !s.HasOrigin || s.Branch == null || _repoBusy.Contains(folder) || s.LockedBy != null) return;
            if (s.Kind is Repo.Kind.NotRepo or Repo.Kind.Busy or Repo.Kind.Conflict or Repo.Kind.Detached or Repo.Kind.Gone) return;
            bool incoming = s.AllBehind > 0;
            bool outgoing = s.HasUpstream ? s.Ahead > 0 : s.OnVault;   // a Lab branch OneDrive hasn't got yet is saved too
            if (!incoming && !outgoing) return;
            if (_autoTried.TryGetValue(folder, out var t) && DateTime.Now - t < TimeSpan.FromMinutes(5)) return;
            var p = _board.Items.FirstOrDefault(x => string.Equals(x.Folder, folder, StringComparison.OrdinalIgnoreCase));
            if (p == null) return;
            _autoTried[folder] = DateTime.Now;
            DoSync(p);
        }
    }
}
