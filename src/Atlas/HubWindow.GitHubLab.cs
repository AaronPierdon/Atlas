using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Atlas.Lab;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// GitHub's place in the Lab (2.17).
    ///   The first time git is signed in to GitHub, a slide-up shows the GitHub defaults, already set (code projects go on
    ///   GitHub, repos are private, phone projects too, what happens to a decommissioned project's repo): review, toggle,
    ///   SAVE. Settings → GitHub has the same switches, the delete token, and PUBLISH THE REST (every code project in the
    ///   Lab that isn't on GitHub yet, in one go).
    /// </summary>
    public partial class HubWindow
    {
        private bool _ghSetupShown;

        /// <summary>At start (after the board settles) and whenever a GitHub sign-in works: the defaults, once.</summary>
        private void InitGitHubSetup()
        {
            GitHub.SignedIn += _ => Dispatcher.BeginInvoke(new Action(MaybeGitHubSetup));
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(25) };
            t.Tick += async (s, e) =>
            {
                t.Stop();
                if (Prefs.Offline || LabSettings.Current.GitHubSetupDone) return;
                if (await GitHub.SignedInQuiet()) MaybeGitHubSetup();
            };
            t.Start();
        }

        private void MaybeGitHubSetup()
        {
            if (_ghSetupShown || Prefs.Offline || LabSettings.Current.GitHubSetupDone || DialogOpen) return;
            _ghSetupShown = true;
            GitHubSetup(first: true);
        }

        /// <summary>The GitHub defaults, as a slide-up. First time: proposed values (code projects on GitHub on).</summary>
        private void GitHubSetup(bool first)
        {
            var S = LabSettings.Current;
            bool code = first ? true : S.SoftwareOnGitHub, phone = S.PhoneOnGitHub, priv = S.PrivateRepos;
            string mode = S.OnDecommission;
            var d = Dialog(first ? "GitHub is connected" : "GitHub defaults", 720, onEsc: null);
            d.Body.Children.Add(Para(first ? "Here's how the Lab will use it. These are already set the usual way: change anything, then SAVE. Settings → GitHub has them later." : "How the Lab uses GitHub.", 13.5, "CzTextBrush"));
            d.Body.Children.Add(Caption("new projects"));
            d.Body.Children.Add(new CzToggle(code, v => code = v, "Every new code project goes on GitHub too") { Margin = new Thickness(0, 4, 0, 4), ToolTip = "AFTER ONEDRIVE HAS IT  //  ONEDRIVE STAYS THE TRUTH" });
            d.Body.Children.Add(new CzToggle(phone, v => phone = v, "Projects from Atlas Remote (the phone) too") { Margin = new Thickness(0, 4, 0, 4) });
            d.Body.Children.Add(new CzToggle(priv, v => priv = v, "New repos are private") { Margin = new Thickness(0, 4, 0, 10) });
            d.Body.Children.Add(Caption("when a project is decommissioned, its github repo is..."));
            var modes = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            void Modes()
            {
                modes.Children.Clear();
                foreach (var (id, label, tip) in new[] { ("ask", "ARCHIVED, THEN ASK", "ARCHIVE IT (READ-ONLY, UNDOABLE), THEN ASK RIGHT THERE"), ("delete", "ARCHIVED, THEN DELETED", "DELETED ONCE THE LAB'S BACKUP IS CHECKED TO HOLD EVERYTHING"), ("archive", "ARCHIVED ONLY", "READ-ONLY ON GITHUB, KEPT"), ("never", "LEFT ALONE", "GITHUB ISN'T TOUCHED") })
                {
                    var ii = id;
                    modes.Children.Add(new CzButton(label, () => { mode = ii; Modes(); }, null, primary: mode == id, height: 28, tip: tip) { Margin = new Thickness(0, 0, 6, 6) });
                }
            }
            Modes();
            d.Body.Children.Add(modes);
            d.Body.Children.Add(Cz.Mono("DELETING NEEDS A TOKEN WITH DELETE_REPO  //  " + (GitHubKeys.Has ? "ONE IS SAVED" : "YOU'RE ASKED FOR ONE THE FIRST TIME"), 9.5, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(0, 2, 0, 4)));
            d.Buttons.Children.Add(Btn(first ? "LATER" : "CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("SAVE", () =>
            {
                var s = LabSettings.Current;
                s.SoftwareOnGitHub = code; s.PhoneOnGitHub = phone; s.PrivateRepos = priv; s.OnDecommission = mode; s.GitHubSetupDone = true;
                SaveLabSettings();
                d.Close();
                Say("GITHUB DEFAULTS SAVED" + (code ? "  //  NEW CODE PROJECTS GO ON GITHUB TOO" : ""));
                if (_drawerOpen) BuildSettings();
                if (first && code && NotOnGitHub().Count > 0) Dispatcher.BeginInvoke(new Action(PublishTheRest), System.Windows.Threading.DispatcherPriority.Background);
            }, "", primary: true));
        }

        // ------------------------------------------------------------------ settings → github

        internal void GitHubSetupForSnapshot() { _dialogHost.Visibility = Visibility.Collapsed; GitHubSetup(first: true); }
        private FrameworkElement _ghBox;
        internal void GitHubSettingsForSnapshot()
        {
            _dialogHost.Visibility = Visibility.Collapsed;
            OpenSettings("lab");
            Dispatcher.BeginInvoke(new Action(() => { try { _ghBox?.BringIntoView(); } catch { } }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private FrameworkElement GitHubSettings()
        {
            var S = LabSettings.Current;
            var box = new StackPanel();
            _ghBox = box;
            box.Children.Add(new CzToggle(S.SoftwareOnGitHub, v => { S.SoftwareOnGitHub = v; S.GitHubSetupDone = true; SaveLabSettings(); }, "New code projects go on GitHub too") { Margin = new Thickness(0, 8, 0, 4), ToolTip = "AFTER ONEDRIVE HAS IT  //  ONEDRIVE STAYS THE TRUTH" });
            box.Children.Add(new CzToggle(S.PhoneOnGitHub, v => { S.PhoneOnGitHub = v; SaveLabSettings(); }, "Projects from Atlas Remote too") { Margin = new Thickness(0, 4, 0, 4) });
            box.Children.Add(new CzToggle(S.PrivateRepos, v => { S.PrivateRepos = v; SaveLabSettings(); }, "New repos are private") { Margin = new Thickness(0, 4, 0, 8) });
            box.Children.Add(Cz.Mono("A DECOMMISSIONED PROJECT'S REPO  //  " + ModeText(S.OnDecommission), 10, "CzTextDimBrush").Also(t => { t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 4, 0, 6); }));
            var row = new WrapPanel();
            row.Children.Add(new CzButton("REVIEW THE DEFAULTS", () => GitHubSetup(first: false), "", height: 28) { Margin = new Thickness(0, 0, 8, 6) });
            int rest = NotOnGitHub().Count;
            if (rest > 0) row.Children.Add(new CzButton("PUBLISH THE REST  ·  " + rest, PublishTheRest, "", height: 28, tip: "CODE PROJECTS IN THE LAB THAT AREN'T ON GITHUB YET") { Margin = new Thickness(0, 0, 8, 6) });
            box.Children.Add(row);
            var tok = new WrapPanel();
            tok.Children.Add(Cz.Mono(GitHubKeys.Has ? "DELETE TOKEN SAVED (CREDENTIAL MANAGER)" : "NO DELETE TOKEN  //  ASKED FOR WHEN FIRST NEEDED", 10, GitHubKeys.Has ? "CzOkBrush" : "CzTextFaintBrush").Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 10, 6); }));
            if (GitHubKeys.Has) tok.Children.Add(new CzButton("FORGET IT", () => { GitHubKeys.Forget(); Say("DELETE TOKEN FORGOTTEN"); BuildSettings(); }, "", height: 26) { Margin = new Thickness(0, 0, 8, 6) });
            box.Children.Add(tok);
            return box;
        }

        // ------------------------------------------------------------------ publish the rest

        /// <summary>Code projects in the Lab, on this PC, with history but no remote.</summary>
        private List<Project> NotOnGitHub()
        {
            try { return _board.Items.Where(p => LabItemOf(p) is LabV2.Item it && it.IsCode && IsRepo(p) && p.Git != null && p.Git.IsRepo && p.Git.Remote == null).ToList(); }
            catch { return new List<Project>(); }
        }

        private void PublishTheRest()
        {
            var list = NotOnGitHub();
            if (list.Count == 0) { Say("EVERY CODE PROJECT IN THE LAB IS ON GITHUB"); return; }
            var pick = list.ToDictionary(p => p, p => true);
            bool priv = LabSettings.Current.PrivateRepos;
            var d = Dialog("Publish the rest to GitHub", 720, onEsc: null);
            d.Body.Children.Add(Para(list.Count + " code project(s) in the Lab aren't on GitHub yet. Each gets a repo under its own name and a push; OneDrive stays the truth.", 13.5, "CzTextBrush"));
            var rows = new StackPanel { Margin = new Thickness(0, 4, 0, 8) };
            var status = new Dictionary<Project, Action<string, Tone, bool>>();
            foreach (var p in list)
            {
                var pp = p;
                var r = new Grid { Margin = new Thickness(0, 0, 0, 4) };
                r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) }); r.ColumnDefinitions.Add(new ColumnDefinition());
                r.Children.Add(new CzToggle(true, v => pick[pp] = v, p.Name));
                var (st, set) = Step(""); Grid.SetColumn(st, 1); r.Children.Add(st); status[p] = set;
                rows.Children.Add(r);
            }
            d.Body.Children.Add(rows);
            d.Body.Children.Add(new CzToggle(priv, v => priv = v, "Private") { Margin = new Thickness(0, 4, 0, 4) });
            d.Buttons.Children.Add(Btn("NOT NOW", d.Close));
            var go = Btn("PUBLISH", null, "", primary: true);
            go.Click = async () =>
            {
                go.IsEnabled = false; d.Buttons.Children.Clear();
                int done = 0;
                foreach (var p in list.Where(x => pick[x]))
                {
                    var set = status[p];
                    var n = Regex.Replace(p.Name, @"[^A-Za-z0-9._-]", "-");
                    try
                    {
                        if ((await GitHub.Git(p.Folder, "rev-parse --verify HEAD")).code != 0) { set("NO COMMITS YET: SKIPPED", Tone.Warn, false); continue; }
                        if (await GitHub.Has(n)) { set("GITHUB ALREADY HAS " + n.ToUpperInvariant() + ": SKIPPED (PUBLISH IT FROM ITS CARD UNDER ANOTHER NAME)", Tone.Warn, false); continue; }
                        var r = await PublishCore(p, n, priv, s => set(s, Tone.Select, true));
                        set("PUBLISHED  //  " + r.HtmlUrl.ToUpperInvariant(), Tone.Ok, false);
                        Log.Write("published " + p.Name + " to " + r.HtmlUrl);
                        await Projects.LoadGit(p); _board.Touch(p);
                        done++;
                    }
                    catch (Exception ex) { set(ex.Message.ToUpperInvariant(), Tone.Danger, false); }
                }
                Say("PUBLISHED " + done + " PROJECT(S) TO GITHUB");
                d.Buttons.Children.Add(Btn("DONE", d.Close, primary: true));
            };
            d.Buttons.Children.Add(go);
        }
    }
}
