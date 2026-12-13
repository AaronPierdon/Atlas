using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Atlas.Lab;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// CATALYZER → GROUPS (2026-12-09): groups tie separate Lab projects together (any category, on GitHub or not).
    /// Each group card shows its projects and opens the group's own NOTES and ROADMAP inside Atlas. A project joins or
    /// leaves a group from its card's menu, or from the group. Removing always zips first (LabGroups.Remove).
    /// </summary>
    public partial class HubWindow
    {
        private List<LabGroups.Group> _groups = new List<LabGroups.Group>();

        private List<LabGroups.Group> Groups()
        {
            var root = LabNow.Local();
            try { _groups = root != null && Directory.Exists(root) ? LabGroups.List(root) : new List<LabGroups.Group>(); }
            catch (Exception ex) { Log.Write("groups: " + ex.Message); }
            return _groups;
        }

        private string GroupName(string id) => id == null ? null : _groups.FirstOrDefault(g => g.Id == id)?.Name ?? Groups().FirstOrDefault(g => g.Id == id)?.Name;

        // ------------------------------------------------------------------ picking a group

        /// <summary>A menu at the mouse: every group (the current one ticked), a new group, no group.</summary>
        private void GroupMenu(UIElement anchor, string current, Action<string> picked)
        {
            var items = new List<CzMenu.Item>();
            foreach (var g in Groups()) { var gg = g; items.Add(new CzMenu.Item { Text = g.Name, Glyph = "", Check = g.Id == current, Click = () => picked(gg.Id) }); }
            if (items.Count > 0) items.Add(new CzMenu.Item { Separator = true });
            items.Add(new CzMenu.Item { Text = "New group…", Glyph = "", Click = () => NewGroupDialog(g => picked(g.Id)) });
            items.Add(new CzMenu.Item { Text = "No group", Check = current == null, Click = () => picked(null) });
            new CzMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint }.Show(anchor, "GROUP", items);
        }

        /// <summary>A "group" picker button for a dialog: shows the choice, opens the menu.</summary>
        private CzButton GroupPickButton(Func<string> get, Action<string> set)
        {
            var b = new CzButton("", null, "", height: 30) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
            void Show() => b.SetLabel(get() == null ? "NO GROUP  ▾" : "GROUP  " + (GroupName(get()) ?? "?").ToUpperInvariant() + "  ▾");
            b.Click = () => GroupMenu(b, get(), id => { set(id); Show(); });
            Show();
            return b;
        }

        private void SetProjectGroup(LabV2.Item it, string id)
        {
            try { LabGroups.SetGroup(it, id); Say(id == null ? it.Name.ToUpperInvariant() + " IS IN NO GROUP" : it.Name.ToUpperInvariant() + " → GROUP " + (GroupName(id) ?? "").ToUpperInvariant()); }
            catch (Exception ex) { Say("COULDN'T SET THE GROUP: " + ex.Message.ToUpperInvariant()); }
            _board.Rescan();
            if (Tab == "lab" && LabSub == "groups") BuildPane();
        }

        private void NewGroupDialog(Action<LabGroups.Group> made = null)
        {
            var root = LabNow.Local();
            if (root == null || !Directory.Exists(root)) { OpenSettings("lab"); Say("SET THE LAB FOLDER FIRST  //  SETTINGS → THE LAB"); return; }
            var d = Dialog("New group", 560, onEsc: null);
            d.Body.Children.Add(Para("A group ties projects together (any category, on GitHub or not). It gets its own folder with a ROADMAP and NOTES for ideas that span them. The projects stay where they are.", 13.5));
            d.Body.Children.Add(Caption("name"));
            var (nr, name) = Field("e.g. MAWP");
            d.Body.Children.Add(nr);
            d.Body.Children.Add(Caption("what ties them together (one line)"));
            var (dr, desc) = Field("e.g. The player on every screen: PC, phone, Shield");
            d.Body.Children.Add(dr);
            var (st, set) = Step(""); st.Visibility = Visibility.Collapsed; d.Body.Children.Add(st);
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            var go = Btn("MAKE IT", null, "", primary: true);
            go.Click = () =>
            {
                st.Visibility = Visibility.Visible;
                var r = LabGroups.Create(root, name.Text, desc.Text);
                set(r.Say, r.Ok ? Tone.Ok : Tone.Warn, false);
                if (!r.Ok) return;
                Groups();
                d.Close();
                made?.Invoke(r.Group);
                if (Tab == "lab" && LabSub == "groups") BuildPane();
            };
            d.Buttons.Children.Add(go);
            Dispatcher.BeginInvoke(new Action(() => name.Focus()), System.Windows.Threading.DispatcherPriority.Input);
        }

        private void RenameGroupDialog(LabGroups.Group g)
        {
            var d = Dialog("Rename " + g.Name, 520, onEsc: null);
            d.Body.Children.Add(Para("Only the group's folder and its name change: its projects keep pointing at it.", 13.5));
            var (nr, name) = Field("new name", g.Name);
            d.Body.Children.Add(nr);
            var (st, set) = Step(""); st.Visibility = Visibility.Collapsed; d.Body.Children.Add(st);
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            var go = Btn("RENAME", null, null, primary: true);
            go.Click = () =>
            {
                st.Visibility = Visibility.Visible;
                var r = LabGroups.Rename(g, name.Text);
                set(r.Say, r.Ok ? Tone.Ok : Tone.Warn, false);
                if (!r.Ok) return;
                d.Close(); Groups(); BuildPane(); _board.Poke();
            };
            d.Buttons.Children.Add(go);
        }

        // ------------------------------------------------------------------ removing (zips first, always)

        private void RemoveGroupDialog(LabGroups.Group g)
        {
            var root = LabNow.Local(); if (root == null) return;
            var members = LabGroups.Members(root, g.Id, LabItems);
            bool empty = LabGroups.IsEmpty(root, g, LabItems);
            var d = Dialog("Remove the group " + g.Name, 640, onEsc: null);
            if (empty)
            {
                d.Body.Children.Add(Para("It's empty: no projects, nothing written in its notes or roadmap. It just goes.", 13.5));
                d.Buttons.Children.Add(Btn("CANCEL", d.Close));
                d.Buttons.Children.Add(Btn("REMOVE IT", () => { d.Close(); RunRemove(g, false); }, null, primary: true));
                return;
            }
            d.Body.Children.Add(Para("Its notes and roadmap are zipped into The Lab's removed-backups first (kept 5 years or 5 GB), then the group folder goes.", 13.5));
            bool all = false;
            var choice = new StackPanel { Margin = new Thickness(0, 6, 0, 8) };
            d.Body.Children.Add(choice);
            var typed = new StackPanel(); d.Body.Children.Add(typed);
            var boxes = new List<(TextBox box, string name)>();
            CzButton go = null;
            void Check() { if (go != null) go.IsEnabled = !all || boxes.All(b => string.Equals(b.box.Text.Trim(), b.name, StringComparison.Ordinal)); }
            void Draw()
            {
                choice.Children.Clear();
                choice.Children.Add(new CzButton("THE GROUP ONLY  //  ITS " + members.Count + " PROJECT(S) STAY", () => { all = false; Draw(); }, null, primary: !all, height: 32) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 6) });
                if (members.Count > 0)
                    choice.Children.Add(new CzButton("THE GROUP AND ITS " + members.Count + " PROJECT(S)", () => { all = true; Draw(); }, "", primary: all, height: 32) { HorizontalAlignment = HorizontalAlignment.Left });
                typed.Children.Clear(); boxes.Clear();
                if (all)
                {
                    typed.Children.Add(Para("⚠  WARNING 1 OF 3: every project's Lab folder below is zipped, checked, then REMOVED from The Lab.", 13, "CzWarnBrush"));
                    typed.Children.Add(Para("⚠  WARNING 2 OF 3: their GitHub repos are NOT deleted (you'll get the list). Code on this PC in the source folder stays too.", 13, "CzWarnBrush"));
                    typed.Children.Add(Para("⚠  WARNING 3 OF 3: type each project's name exactly to confirm it.", 13, "CzWarnBrush"));
                    foreach (var m in members)
                    {
                        typed.Children.Add(Caption(m.Name));
                        var (row, box) = Field("type " + m.Name);
                        box.TextChanged += (s, e) => Check();
                        boxes.Add((box, m.Name));
                        typed.Children.Add(row);
                    }
                }
                Check();
            }
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            go = Btn("REMOVE", null, "", primary: true);
            go.Click = () => { d.Close(); RunRemove(g, all); };
            d.Buttons.Children.Add(go);
            Draw();
        }

        private async void RunRemove(LabGroups.Group g, bool withProjects)
        {
            var root = LabNow.Local(); var src = ProjectsRoot;
            Say("REMOVING " + g.Name.ToUpperInvariant() + "  //  ZIPPING FIRST...");
            var r = await Task.Run(() => LabGroups.Remove(root, g, withProjects, src));
            Log.Write("remove group " + g.Name + (withProjects ? " with projects" : "") + ": " + r.Say + (r.Zips.Count > 0 ? " // " + string.Join(", ", r.Zips) : ""), show: true);
            Say(r.Say);
            if (r.Ok && (r.LeftAlone.Count > 0 || withProjects))
            {
                var d = Dialog("Removed", 620, onEsc: null);
                d.Body.Children.Add(Para(r.Say, 13.5, "CzTextBrush"));
                if (r.LeftAlone.Count > 0) d.Body.Children.Add(Para("Left alone on this PC (delete them yourself if you want): " + string.Join(", ", r.LeftAlone), 12.5));
                d.Body.Children.Add(Para("Any GitHub repos they had are untouched: retire them on GitHub when you're ready.", 12.5));
                if (r.Zips.Count > 0) d.Buttons.Children.Add(Btn("SHOW THE BACKUPS", () => Launch.Shell("explorer.exe", "/select,\"" + r.Zips[0] + "\""), ""));
                d.Buttons.Children.Add(Btn("DONE", d.Close, primary: true));
            }
            Groups(); _board.Rescan();
            if (Tab == "lab" && LabSub == "groups") BuildPane();
        }

        // ------------------------------------------------------------------ the GROUPS view

        private void GroupsPane()
        {
            var root = LabNow.Local();
            var bar = new WrapPanel { Margin = new Thickness(0, 4, 0, 10) };
            bar.Children.Add(new CzButton("NEW GROUP", () => NewGroupDialog(), "", primary: true, height: 30) { Margin = new Thickness(0, 0, 8, 6) });
            _pane.Children.Add(bar);
            if (root == null || !Directory.Exists(root)) { _pane.Children.Add(Cz.Text("Set The Lab folder first (Settings → The Lab).", 13.5, "CzTextFaintBrush")); return; }
            var groups = Groups();
            var items = LabItems;
            var q = _search.Text.Trim();
            if (q != "") groups = groups.Where(g => g.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || g.Description.Contains(q, StringComparison.OrdinalIgnoreCase)
                                                || items.Any(i => i.Group == g.Id && i.Name.Contains(q, StringComparison.OrdinalIgnoreCase))).ToList();
            _pane.Children.Add(Cz.Mono(LabGroups.Dir(root).ToUpperInvariant() + "   //   " + groups.Count + " GROUP(S)", 10, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(0, 0, 0, 10)));
            if (groups.Count == 0)
            {
                _pane.Children.Add(Cz.Text(q == "" ? "No groups yet. A group ties projects together (say MAWP: the PC app, the phone app, the Shield app) and holds notes and a roadmap for all of them. NEW GROUP, or right-click a project's card → Group." : "No group matches \"" + q + "\".", 13.5, "CzTextFaintBrush").Also(t => { t.TextWrapping = TextWrapping.Wrap; t.MaxWidth = 760; t.HorizontalAlignment = HorizontalAlignment.Left; }));
                return;
            }
            var wrap = new WrapPanel();
            foreach (var g in groups) wrap.Children.Add(GroupCard(g, items.Where(i => i.Group == g.Id).OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList(), root));
            _pane.Children.Add(wrap);
        }

        private FrameworkElement GroupCard(LabGroups.Group g, List<LabV2.Item> members, string root)
        {
            var card = new Border { Width = 460, Margin = new Thickness(0, 0, 14, 14), Padding = new Thickness(16, 12, 16, 12), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3) };
            card.SetResourceReference(Border.BackgroundProperty, "CzPanelBrush");
            bool picked = _selection.GroupId == g.Id;   // 2.25: a click on the card selects the group for the info pane
            card.SetResourceReference(Border.BorderBrushProperty, picked ? "CzSelectBrush" : "CzEdgeBrush");
            if (picked) { card.BorderThickness = new Thickness(1.6); Cz.Glow(card, Cz.T.Select, 16, 0.5); }
            card.Cursor = Cursors.Hand; card.ToolTip = "CLICK: THE GROUP IN THE INFO PANE";
            card.MouseLeftButtonUp += (s, e) => { if (e.Handled || Cz.IsInteractive(e.OriginalSource as DependencyObject, card)) return; e.Handled = true; if (picked) _selection.Clear(); else _selection.PickGroup(g.Id); };
            var sp = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(Cz.Icon("", 16, "CzAccentBrush").Also(i => { i.VerticalAlignment = VerticalAlignment.Center; i.Margin = new Thickness(0, 0, 10, 0); }));
            var title = Cz.Text(g.Name.ToUpperInvariant(), 19, "CzTextBrush", "CzFontHead", FontWeights.SemiBold);
            head.Children.Add(title);
            head.Children.Add(Cz.Mono(members.Count + " PROJECT(S)", 9.5, "CzAccentBrush").Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(12, 3, 0, 0); }));
            sp.Children.Add(head);
            if (g.Description != "") sp.Children.Add(Cz.Text(g.Description, 12.5, "CzTextDimBrush").Also(t => { t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(26, 2, 0, 0); }));
            var list = new StackPanel { Margin = new Thickness(26, 10, 0, 8) };
            if (members.Count == 0) list.Children.Add(Cz.Mono("NO PROJECTS YET  //  ADD ONE BELOW, OR FROM A CARD'S MENU", 9.5, "CzTextFaintBrush"));
            foreach (var m in members)
            {
                var row = new Grid { Background = Brushes.Transparent, Cursor = Cursors.Hand, MinHeight = 26 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) }); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Children.Add(Cz.Icon(LabTypes.Find(m.Type)?.Glyph ?? "", 12, "CzTextDimBrush").Also(i => i.VerticalAlignment = VerticalAlignment.Center));
                var n = Cz.Text(m.Name, 13.5, "CzTextBrush"); n.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(n, 1); row.Children.Add(n);
                var t = Cz.Mono((LabTypes.LabelOf(m.Type) ?? m.Type).ToUpperInvariant() + (m.IsCode ? "  ·  CODE" : ""), 9, "CzTextFaintBrush"); t.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(t, 2); row.Children.Add(t);
                var mm = m;
                row.ToolTip = m.Folder;
                row.MouseLeftButtonUp += (s, e) => { e.Handled = true; OpenLabFolder(mm); };
                row.MouseRightButtonUp += (s, e) =>
                {
                    new CzMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint }.Show(row, mm.Name.ToUpperInvariant(), new List<CzMenu.Item>
                    {
                        new CzMenu.Item { Text = "Open its Lab folder", Click = () => OpenLabFolder(mm) },
                        new CzMenu.Item { Text = "Take it out of " + g.Name, Click = () => SetProjectGroup(mm, null) },
                    });
                    e.Handled = true;
                };
                list.Children.Add(row);
            }
            sp.Children.Add(list);
            var btns = new WrapPanel();
            void B(string label, string glyph, Action a, string tip = null, bool primary = false) => btns.Children.Add(new CzButton(label, a, glyph, primary: primary, height: 26, tip: tip) { Margin = new Thickness(0, 0, 6, 6) });
            B("NOTES", "", () => OpenDoc(g.Notes), "OPENS INSIDE ATLAS", primary: true);
            B("ROADMAP", "", () => OpenDoc(g.Roadmap), "OPENS INSIDE ATLAS");
            B("ADD PROJECT", "", () =>
            {
                var cands = LabItems.Where(i => i.Group != g.Id).OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
                var items = cands.Select(c => new CzMenu.Item { Text = c.Name, Glyph = LabTypes.Find(c.Type)?.Glyph, Hint = c.Group != null ? "now in " + (GroupName(c.Group) ?? "another group") : (LabTypes.LabelOf(c.Type) ?? "").ToLowerInvariant(), Click = () => SetProjectGroup(c, g.Id) }).ToList();
                if (items.Count == 0) items.Add(new CzMenu.Item { Text = "Every Lab project is already in it" });
                new CzMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint }.Show(card, "ADD TO " + g.Name.ToUpperInvariant(), items);
            });
            B("FOLDER", "", () => PluginHost.I?.OpenFolder(g.Folder));
            B("RENAME", "", () => RenameGroupDialog(g));
            B("REMOVE…", "", () => RemoveGroupDialog(g), "ZIPPED FIRST  //  YOU CHOOSE WHETHER ITS PROJECTS GO TOO");
            sp.Children.Add(btns);
            card.Child = sp;
            return card;
        }
    }
}
