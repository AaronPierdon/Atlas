using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Atlas.Lab;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// CATALYZER → REMOTE INBOX (Atlas Remote, 2026-12-09): projects started away from the PC wait in the private
    /// GitHub repo atlas-remote-inbox. This checks it every few minutes (a cheap ls-remote), shows what's new (a badge on
    /// the tab and on Atlas Home), and ADD TO LAB / DISCARD them (RemoteInbox does the work). Asks every time.
    /// </summary>
    public partial class HubWindow
    {
        private List<RemoteInbox.Entry> _inbox = new List<RemoteInbox.Entry>();
        private DateTime _inboxAt;
        private string _inboxErr;
        private bool _inboxBusy;
        private DispatcherTimer _inboxTimer;
        private int _inboxSeen = -1;

        private string InboxUrl => string.IsNullOrWhiteSpace(Prefs.Value.RemoteInbox) ? null : Prefs.Value.RemoteInbox;
        private int InboxNew => _inbox.Count(e => e.Kind == RemoteInbox.Kind.New);

        private void InitRemote()
        {
            if (Prefs.Offline) return;   // snapshots never touch the network
            _inboxTimer = new DispatcherTimer(TimeSpan.FromMinutes(3), DispatcherPriority.Background, (s, e) => _ = CheckInbox(), Dispatcher);
            _inboxTimer.Start();
            var first = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            first.Tick += (s, e) => { first.Stop(); _ = CheckInbox(); };
            first.Start();
        }

        private async Task CheckInbox(bool loud = false)
        {
            var url = InboxUrl;
            if (url == null || _inboxBusy || Prefs.Offline) return;
            _inboxBusy = true;
            try
            {
                var list = await Task.Run(() => RemoteInbox.Look(url));
                _inbox = list; _inboxErr = null; _inboxAt = DateTime.Now;
                var gone = await Task.Run(() => RemoteInbox.PruneDiscarded(url, list));
                if (gone.Count > 0) { _inbox = _inbox.Where(e => !gone.Contains(e.Branch)).ToList(); Log.Write("remote inbox: deleted " + gone.Count + " discarded more than 30 days ago"); }
                int n = InboxNew;
                if (_inboxSeen >= 0 && n > _inboxSeen) { Say("REMOTE INBOX  //  " + (n - _inboxSeen) + " NEW PROJECT(S) WAITING"); Log.Write("remote inbox: " + n + " waiting", show: true); }
                _inboxSeen = n;
                if (await StandInAutoAdd(url)) _inbox = await Task.Run(() => RemoteInbox.Look(url));   // no agent running: this app adds them
            }
            catch (Exception ex) { _inboxErr = ex.Message; if (loud) Say("REMOTE INBOX: " + ex.Message.ToUpperInvariant()); Log.Write("remote inbox: " + ex.Message); }
            finally { _inboxBusy = false; }
            try { AgentNews(); } catch (Exception ex) { Log.Write("agent news: " + ex.Message); }
            BuildTabBar();
            if (Tab == "atlas" || (Tab == "lab" && LabSub == "remote")) BuildPane();
        }

        /// <summary>Atlas Home's line about it (only when something is waiting).</summary>
        private FrameworkElement InboxBadge()
        {
            int n = InboxNew;
            if (n == 0) return null;
            return new CzButton("REMOTE INBOX  ·  " + n + " NEW PROJECT" + (n == 1 ? "" : "S") + " WAITING", () => { Prefs.Save(x => { x.Tab = "lab"; x.LabSub = "remote"; }); BuildTabBar(); RebuildButtons(); Filter(); }, "", primary: true, height: 30, tip: "STARTED AWAY FROM THIS PC  //  ADD THEM TO THE LAB") { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12) };
        }

        // ------------------------------------------------------------------ the view

        private void RemotePane()
        {
            var url = InboxUrl;
            var head = new StackPanel { Margin = new Thickness(0, 2, 0, 10) };
            head.Children.Add(Cz.Head("REMOTE INBOX", 22, "CzTextBrush"));
            head.Children.Add(Cz.Mono("PROJECTS STARTED AWAY FROM THIS PC (ATLAS REMOTE, A CLOUD CHAT)  //  ADD THEM TO THE LAB, ONE CLICK EACH", 10, "CzAccentBrush"));
            _pane.Children.Add(head);
            if (url == null) { RemoteSetup(); return; }
            var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            bar.Children.Add(new CzButton(_inboxBusy ? "CHECKING..." : "CHECK NOW", () => _ = CheckInbox(true), "", height: 28) { Margin = new Thickness(0, 0, 8, 6) });
            var web = url.EndsWith(".git") ? url.Substring(0, url.Length - 4) : url;
            if (web.StartsWith("https://")) bar.Children.Add(new CzButton("ON GITHUB", () => Launch.Url(web), "", height: 28) { Margin = new Thickness(0, 0, 8, 6) });
            _pane.Children.Add(bar);
            _pane.Children.Add(Cz.Mono(url.ToUpperInvariant() + "   //   " + (_inboxAt == default ? "NOT CHECKED YET" : "CHECKED " + _inboxAt.ToString("HH:mm")) + (_inboxErr != null ? "   //   " + _inboxErr.ToUpperInvariant() : ""), 10, _inboxErr != null ? "CzWarnBrush" : "CzTextFaintBrush").Also(t => { t.Margin = new Thickness(0, 0, 0, 12); t.TextWrapping = TextWrapping.Wrap; }));

            var fresh = _inbox.Where(e => e.Kind == RemoteInbox.Kind.New).OrderByDescending(e => e.When).ToList();
            var stuck = _inbox.Where(e => e.Kind == RemoteInbox.Kind.Claimed).ToList();
            var thrown = _inbox.Where(e => e.Kind == RemoteInbox.Kind.Discarded).OrderByDescending(e => e.DiscardedOn).ToList();
            if (fresh.Count == 0 && stuck.Count == 0)
                _pane.Children.Add(Cz.Text("Nothing waiting. Start a project from your phone or a cloud chat with: \"start <idea> in my Atlas Remote Inbox\". It shows up here within a few minutes.", 13.5, "CzTextFaintBrush").Also(t => { t.TextWrapping = TextWrapping.Wrap; t.MaxWidth = 760; t.HorizontalAlignment = HorizontalAlignment.Left; }));
            foreach (var e in fresh) _pane.Children.Add(InboxRow(e, url));
            if (stuck.Count > 0)
            {
                _pane.Children.Add(Cz.Mono("BEING ADDED  //  ANOTHER PC, OR AN ADD THAT DIDN'T FINISH", 10, "CzWarnBrush").Also(t => t.Margin = new Thickness(0, 14, 0, 6)));
                foreach (var e in stuck) _pane.Children.Add(InboxRow(e, url));
            }
            if (thrown.Count > 0)
            {
                _pane.Children.Add(Cz.Mono("DISCARDED  //  KEPT 30 DAYS, THEN DELETED", 10, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(0, 14, 0, 6)));
                foreach (var e in thrown) _pane.Children.Add(InboxRow(e, url));
            }
        }

        private FrameworkElement InboxRow(RemoteInbox.Entry e, string url)
        {
            var g = new Grid { Margin = new Thickness(0, 2, 0, 4), MinHeight = 48 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(Cz.Icon(LabTypes.Find(e.Category)?.Glyph ?? "", 16, e.Kind == RemoteInbox.Kind.New ? "CzAccentBrush" : "CzTextFaintBrush").Also(i => i.VerticalAlignment = VerticalAlignment.Center));
            var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(Cz.Text(e.Title, 15, e.Kind == RemoteInbox.Kind.Discarded ? "CzTextDimBrush" : "CzTextBrush", "CzFontHead", FontWeights.SemiBold));
            var age = e.When is DateTime w ? Ago(w) : "";
            var meta = (LabTypes.LabelOf(e.Category) ?? e.Category).ToUpperInvariant() + "  ·  " + e.Branch.ToUpperInvariant() + (age != "" ? "  ·  " + age.ToUpperInvariant() : "") +
                       (e.DiscardedOn is DateTime d ? "  ·  DELETED IN " + Math.Max(0, (int)(RemoteInbox.KeepDiscarded - (DateTime.Now - d)).TotalDays) + " DAYS" : "");
            if (e.Description != "") mid.Children.Add(Cz.Text(e.Description, 12, "CzTextDimBrush").Also(t => t.TextTrimming = TextTrimming.CharacterEllipsis));
            mid.Children.Add(Cz.Mono(meta, 9, "CzTextFaintBrush"));
            Grid.SetColumn(mid, 1); g.Children.Add(mid);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            async Task Do(Func<Task<(bool ok, string say)>> f, string done) { var (ok, say) = await f(); Say(ok ? done : "REMOTE INBOX: " + say.ToUpperInvariant()); await CheckInbox(); }
            if (e.Kind == RemoteInbox.Kind.New)
            {
                btns.Children.Add(new CzButton("ADD TO LAB…", () => InboxAddDialog(e, url), "", primary: true, height: 28) { Margin = new Thickness(6, 0, 0, 0) });
                btns.Children.Add(new CzButton("DISCARD", () => _ = Do(() => RemoteInbox.Discard(url, e), "DISCARDED  //  UNDO WITHIN 30 DAYS"), "", height: 28, tip: "KEPT 30 DAYS  //  UNDO ANY TIME BEFORE THEN") { Margin = new Thickness(6, 0, 0, 0) });
            }
            else if (e.Kind == RemoteInbox.Kind.Claimed)
                btns.Children.Add(new CzButton("RELEASE", () => _ = Do(() => RemoteInbox.Release(url, e), "BACK IN THE INBOX"), "", height: 28, tip: "PUT IT BACK AS NEW (ONLY IF NO OTHER PC IS ADDING IT RIGHT NOW)") { Margin = new Thickness(6, 0, 0, 0) });
            else
                btns.Children.Add(new CzButton("UNDO", () => _ = Do(() => RemoteInbox.Undo(url, e), "BACK IN THE INBOX"), "", height: 28) { Margin = new Thickness(6, 0, 0, 0) });
            Grid.SetColumn(btns, 2); g.Children.Add(btns);
            var line = new System.Windows.Shapes.Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, Opacity = 0.45 };
            line.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "CzLineBrush"); Grid.SetColumnSpan(line, 3); g.Children.Add(line);
            return g;
        }

        private static string Ago(DateTime t)
        {
            var d = DateTime.Now - t;
            if (d.TotalMinutes < 2) return "just now";
            if (d.TotalHours < 1) return (int)d.TotalMinutes + " min ago";
            if (d.TotalDays < 1) return (int)d.TotalHours + " h ago";
            return (int)d.TotalDays + " d ago";
        }

        // ------------------------------------------------------------------ setting it up

        private void RemoteSetup()
        {
            _pane.Children.Add(Para("Not set up yet. SET IT UP makes one private repo on your GitHub, atlas-remote-inbox, with the rules any Claude session follows: each project you start away from this PC goes in as its own branch, and shows up here to add to The Lab. GitHub stays clean: that's the only repo it makes.", 13.5).Also(t => { t.MaxWidth = 760; t.HorizontalAlignment = HorizontalAlignment.Left; }));
            var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 6) };
            var (st, set) = Step(""); st.Visibility = Visibility.Collapsed;
            row.Children.Add(new CzButton("SET IT UP", async () =>
            {
                st.Visibility = Visibility.Visible; set("TALKING TO GITHUB...", Tone.Select, true);
                try
                {
                    var url = await RemoteInbox.Ensure(GitHub.Has, GitHub.Create, GitHub.Login);
                    Prefs.Save(x => x.RemoteInbox = url);
                    set("READY  //  " + url.ToUpperInvariant(), Tone.Ok, false);
                    await CheckInbox(true);
                }
                catch (Exception ex) { set("GITHUB: " + ex.Message.ToUpperInvariant(), Tone.Warn, false); }
            }, "", primary: true, height: 30) { Margin = new Thickness(0, 0, 8, 6) });
            _pane.Children.Add(row);
            _pane.Children.Add(st);
            _pane.Children.Add(Para("Then, once: let Claude use it. In Claude, connect GitHub and allow the atlas-remote-inbox repository.", 12.5, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(0, 8, 0, 0)));
        }

        // ------------------------------------------------------------------ add to lab

        private void InboxAddDialog(RemoteInbox.Entry e, string url)
        {
            var lab = LabNow.Local();
            if (lab == null || !Directory.Exists(lab)) { OpenSettings("lab"); Say("SET THE LAB FOLDER FIRST  //  SETTINGS → THE LAB"); return; }
            var p = new RemoteInbox.AddPlan { Name = RemoteInbox.SuggestName(e.Title), Category = e.Category, Description = e.Description, Group = _groups.Concat(Groups()).FirstOrDefault(g => string.Equals(g.Name, e.Group, StringComparison.OrdinalIgnoreCase) || g.Id == e.Group)?.Id, Private = LabSettings.Current.PrivateRepos };
            p.GitHub = string.Equals(e.Category, "software", StringComparison.OrdinalIgnoreCase) && LabSettings.Current.SoftwareOnGitHub && LabSettings.Current.PhoneOnGitHub;   // 2.17: Settings → GitHub
            var d = Dialog("Add " + e.Title + " to The Lab", 660, onEsc: null);
            d.Body.Children.Add(Para("Started remotely" + (e.When is DateTime w ? " " + Ago(w) : "") + ". It becomes a Lab project: its code on this PC, its whole history in OneDrive. GitHub only if you tick it.", 13.5));
            d.Body.Children.Add(Caption("name (its folder: letters, digits, . _ -)"));
            var (nr, name) = Field("e.g. MealPlanner", p.Name);
            d.Body.Children.Add(nr);
            d.Body.Children.Add(Caption("category"));
            var cats = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            d.Body.Children.Add(cats);
            void Cats()
            {
                cats.Children.Clear();
                foreach (var t in LabTypes.All) { var tt = t; cats.Children.Add(new CzButton(t.Label.ToUpperInvariant(), () => { p.Category = tt.Id; Cats(); }, t.Glyph, primary: t.Id == p.Category, height: 28) { Margin = new Thickness(0, 0, 6, 6) }); }
            }
            Cats();
            d.Body.Children.Add(Caption("group"));
            d.Body.Children.Add(GroupPickButton(() => p.Group, id => p.Group = id));
            var gh = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };
            d.Body.Children.Add(gh);
            var (rr, repo) = Field("github repo name", p.Name);
            rr.Margin = new Thickness(0, 0, 0, 8);
            d.Body.Children.Add(rr);
            bool repoTouched = false;
            repo.TextChanged += (s, a) => { if (repo.IsKeyboardFocused) repoTouched = true; };
            name.TextChanged += (s, a) => { if (!repoTouched) repo.Text = name.Text.Trim(); };
            void Gh()
            {
                gh.Children.Clear();
                gh.Children.Add(new CzToggle(p.GitHub, v => { p.GitHub = v; Gh(); }, "Also create a GitHub repo") { Margin = new Thickness(0, 0, 24, 6), ToolTip = "AFTER ONEDRIVE HAS IT  //  NEVER ITS UPSTREAM" });
                if (p.GitHub) gh.Children.Add(new CzToggle(p.Private, v => p.Private = v, "Private") { Margin = new Thickness(0, 0, 24, 6) });
                rr.Visibility = p.GitHub ? Visibility.Visible : Visibility.Collapsed;
            }
            Gh();
            var steps = new StackPanel(); d.Body.Children.Add(steps);
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            var go = Btn("ADD TO LAB", null, "", primary: true);
            bool running = false;
            go.Click = async () =>
            {
                if (running) return;
                running = true; go.IsEnabled = false; steps.Children.Clear();
                var lines = new Dictionary<string, Action<string, Tone, bool>>();
                void Show(string key, string text, bool ok, bool busy) => Dispatcher.Invoke(() =>
                {
                    if (!lines.TryGetValue(key, out var s)) { var (row, st) = Step(""); steps.Children.Add(row); lines[key] = s = st; }
                    s(text, busy ? Tone.Select : ok ? Tone.Ok : Tone.Warn, busy);
                });
                p.Name = name.Text.Trim(); p.GitHubName = repo.Text.Trim();
                try
                {
                    var r = await RemoteInbox.Add(url, e, p, LabNow.Local(), ProjectsRoot, GitHub.Has, GitHub.Create, Show);
                    if (!r.Ok) { Show("result", r.Say, false, false); return; }
                    Log.Write("remote inbox: added " + p.Name + " → " + r.Item.Folder + (r.GitHubUrl != null ? " / " + r.GitHubUrl : ""), show: true);
                    Prefs.Save(x => { if (!x.Extra.Contains(r.Folder, StringComparer.OrdinalIgnoreCase)) x.Extra.Add(r.Folder); });
                    d.Buttons.Children.Clear();
                    d.Buttons.Children.Add(Btn("OPEN ITS LAB FOLDER", () => { d.Close(); OpenLabFolder(r.Item); }, ""));
                    if (r.GitHubUrl != null) d.Buttons.Children.Add(Btn("GITHUB", () => Launch.Url(r.GitHubUrl), ""));
                    d.Buttons.Children.Add(Btn("DONE", d.Close, primary: true));
                    _board.Rescan();
                    _ = CheckInbox();
                }
                catch (Exception ex) { Show("error", ex.Message.ToUpperInvariant(), false, false); }
                finally { running = false; go.IsEnabled = true; }
            };
            d.Buttons.Children.Add(go);
        }
    }
}
