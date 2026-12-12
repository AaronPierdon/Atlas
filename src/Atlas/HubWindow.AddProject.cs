using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Atlas.Lab;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// ADD PROJECT (2.23.0, Aaron 2026-12-12: "only Add project button in all places does same thing.. opens the dialog..
    /// add a very omnipresent obvious important mandatory tag.. what project is it.. if software is selected.. we
    /// automatically do what add codifier project did"). One dialog for every kind of project, from every entry point
    /// (the header's +, the Lab's tool row, the GitHub panel, a first run). Nothing is picked for you: the TYPE tag in the
    /// dialog's corner stays lit warn until you choose, and MAKE IT won't go without it.
    /// SOFTWARE: a repo in the source folder from the principles' templates, its first commit, GitHub if asked, The Lab
    /// if asked (<see cref="LabCreate"/>, <see cref="LabV2.AddRepo"/>), then the Claude hand-off.
    /// Anything else: a folder with its starter folders and docs in The Lab (<see cref="LabV2.NewProject"/>).
    /// </summary>
    public sealed partial class HubWindow
    {
        /// <summary>The add-project dialog. <paramref name="startType"/> pre-picks a type when the context says so (the
        /// Lab's sub-tab you're on, the GitHub panel); otherwise you pick.</summary>
        private void AddProject() => AddProject(null);
        private void AddProject(string startType)
        {
            var labRoot = LabNow.Local();
            bool labHere = LabNow.IsSet && labRoot != null && Directory.Exists(labRoot);
            if (startType == null && Tab == "lab" && LabTypes.Find(LabSub) != null) startType = LabSub;   // on MUSIC: music
            string type = LabTypes.Find(startType) != null && !(LabTypes.Find(startType).OnePerLab && LabItems.Any(i => i.Type == startType)) ? startType : null;
            LabV2.Item parent = null;
            string groupId = null;
            var plan = new LabCreate.Plan { Type = "software", Code = true, Private = true, GitHub = LabSettings.Current.GitHubDefault("software") };
            bool addToLab = labHere;

            var d = Dialog("Add project", 700, onEsc: null);
            // the tag: top right of the dialog, always in view, warn until a type is picked
            var tag = new Chip(32) { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            if (d.Title.Parent is Grid head) head.Children.Add(tag);
            d.Body.Children.Add(Para("Every project starts here. SOFTWARE makes a code project: its repo in your source folder, its history in The Lab, GitHub as you choose. Every other type is a folder in The Lab with its starter folders and docs (README, ROADMAP, NOTES).", 13.5));

            var typeCap = Cz.Mono("", 10, "CzWarnBrush").Also(t => t.Margin = new Thickness(0, 6, 0, 6));
            d.Body.Children.Add(typeCap);
            var typeRow = new WrapPanel { Margin = new Thickness(12, 12, 4, 4) };
            var typeFrame = new System.Windows.Shapes.Path { StrokeThickness = 1.2 };
            var typeBox = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            typeBox.Children.Add(Cz.Under(typeFrame)); typeBox.Children.Add(typeRow);
            typeBox.SizeChanged += (s, e) => typeFrame.Data = Cz.Chamfer(Math.Max(4, e.NewSize.Width), Math.Max(4, e.NewSize.Height), 9);
            d.Body.Children.Add(typeBox);
            d.Body.Children.Add(Caption("name"));
            var (nameRow, name) = Field("e.g. MOSS");
            d.Body.Children.Add(nameRow);
            d.Body.Children.Add(Caption("what it's for (one line)"));
            var (descRow, desc) = Field("e.g. An automated moss lab: sealed pods, cups as the product");
            d.Body.Children.Add(descRow);
            // software: where the code goes
            var codeBox = new StackPanel();
            var toggles = new WrapPanel { Margin = new Thickness(0, 6, 0, 6) };
            codeBox.Children.Add(toggles);
            d.Body.Children.Add(codeBox);
            // everything else: inside another project?
            var labBox = new StackPanel();
            labBox.Children.Add(Caption("inside"));
            var parentBtn = new CzButton("", null, "", height: 30) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
            labBox.Children.Add(parentBtn);
            d.Body.Children.Add(labBox);
            var groupBox = new StackPanel();
            groupBox.Children.Add(Caption("group"));
            groupBox.Children.Add(GroupPickButton(() => groupId, id => groupId = id));
            d.Body.Children.Add(groupBox);
            var where = Cz.Mono("", 10, "CzTextFaintBrush"); where.TextWrapping = TextWrapping.Wrap; where.Margin = new Thickness(0, 4, 0, 8);
            d.Body.Children.Add(where);
            var steps = new StackPanel(); d.Body.Children.Add(steps);
            var (st, set) = Step(""); st.Visibility = Visibility.Collapsed; d.Body.Children.Add(st);
            // already have it: the two ways in that aren't "make a new one"
            var have = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            have.Children.Add(Cz.Mono("ALREADY HAVE IT?", 10, "CzTextFaintBrush").Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 10, 6); }));
            have.Children.Add(new CzButton("CLONE FROM GITHUB", () => { d.Close(); OpenGitHub(); }, "", height: 26) { Margin = new Thickness(0, 0, 6, 6) });
            have.Children.Add(new CzButton("ADD AN EXISTING FOLDER", () => { d.Close(); AddFolder(); }, "", height: 26) { Margin = new Thickness(0, 0, 6, 6) });
            d.Body.Children.Add(have);

            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            var go = Btn("MAKE IT", null, "", primary: true);
            d.Buttons.Children.Add(go);

            void Refresh()
            {
                var lt = LabTypes.Find(type);
                bool code = type == "software";
                tag.Set(lt == null ? "TYPE  ·  REQUIRED" : "TYPE  ·  " + lt.Label.ToUpperInvariant(), lt == null ? Tone.Warn : Tone.Select, lt == null, lt == null ? "PICK WHAT IT IS BELOW  //  NOTHING IS MADE WITHOUT IT" : lt.Hint.ToUpperInvariant());
                typeCap.Text = lt == null ? "WHAT IS IT?  ·  REQUIRED: PICK ONE" : "WHAT IS IT?";
                typeCap.SetResourceReference(TextBlock.ForegroundProperty, lt == null ? "CzWarnBrush" : "CzTextDimBrush");
                var fc = lt == null ? Cz.T.Warn : Cz.T.Select;
                typeFrame.Stroke = fc.A(lt == null ? 0.85 : 0.35).Brush(); typeFrame.Fill = fc.A(lt == null ? 0.06 : 0.02).Brush();
                if (lt == null) Cz.Glow(typeFrame, fc, 14, 0.6); else typeFrame.Effect = null;
                typeRow.Children.Clear();
                foreach (var t in LabTypes.All.Where(x => !(x.OnePerLab && LabItems.Any(i => i.Type == x.Id))).OrderBy(x => x.Id == "software" ? 0 : 1))
                {
                    var x = t;
                    typeRow.Children.Add(new CzButton(t.Label.ToUpperInvariant(), () => { type = x.Id; Refresh(); }, x.Id == "software" ? "" : t.Glyph, primary: t.Id == type, height: 32, tip: t.Hint.ToUpperInvariant()) { Margin = new Thickness(0, 0, 8, 8) });
                }
                codeBox.Visibility = code ? Visibility.Visible : Visibility.Collapsed;
                labBox.Visibility = lt != null && !code ? Visibility.Visible : Visibility.Collapsed;
                groupBox.Visibility = lt != null && labHere && (!code || addToLab) ? Visibility.Visible : Visibility.Collapsed;
                toggles.Children.Clear();
                if (code)
                {
                    if (labHere) toggles.Children.Add(new CzToggle(addToLab, v => { addToLab = v; Refresh(); }, "Add to The Lab") { Margin = new Thickness(0, 0, 24, 8), ToolTip = "ITS HISTORY IN ONEDRIVE: THE LAB\\PROJECTS\\SOFTWARE\\<NAME>" });
                    toggles.Children.Add(new CzToggle(plan.GitHub, v => { plan.GitHub = v; Refresh(); }, "Also on GitHub") { Margin = new Thickness(0, 0, 24, 8), ToolTip = "ONLY TO PUBLISH IT  //  YOU CAN PUBLISH LATER FROM ITS GIT WINDOW" });
                    if (plan.GitHub) toggles.Children.Add(new CzToggle(plan.Private, v => plan.Private = v, "Private") { Margin = new Thickness(0, 0, 24, 8) });
                }
                parentBtn.SetLabel(parent == null ? "NOT INSIDE ANOTHER PROJECT  ▾" : "INSIDE " + parent.Name.ToUpperInvariant() + "  ▾");
                go.SetLabel(code ? "CREATE" : "MAKE IT");
                var n = string.IsNullOrWhiteSpace(name.Text) ? "<NAME>" : name.Text.Trim();
                if (lt == null) where.Text = "PICK WHAT IT IS: THE TYPE DECIDES WHERE IT GOES AND WHAT IT STARTS WITH";
                else if (code)
                    where.Text = "HERE  " + Path.Combine(ProjectsRoot, n).ToUpperInvariant() +
                        "\nLAB   " + (addToLab && labHere ? "THE LAB \\ PROJECTS \\ " + LabV2.CategoryPath("software").ToUpperInvariant() + " \\ " + n.ToUpperInvariant() + "  (ITS HISTORY IN ONEDRIVE)" : labHere ? "NOT IN THE LAB (ADD IT LATER FROM ITS CARD)" : "NOT IN THE LAB  //  SETTINGS → THE LAB SETS ONE UP");
                else if (!labHere) where.Text = "THE LAB ISN'T SET UP ON THIS PC: SETTINGS → THE LAB → CHOOSE (SOFTWARE WORKS WITHOUT IT)";
                else
                {
                    var folder = parent != null ? Path.Combine(parent.Folder, n) : Path.Combine(LabV2.ProjectsDir(labRoot), LabV2.CategoryPath(type), n);
                    where.Text = "FOLDER  " + LabV2.RelTo(labRoot, folder).ToUpperInvariant() + "\nSTARTS  " + string.Join(", ", (lt.LabFolders ?? Array.Empty<string>()).Concat(new[] { "README.md", "ROADMAP.md", "NOTES.md" })).ToUpperInvariant();
                }
            }
            name.TextChanged += (s, e) => Refresh();
            parentBtn.Click = () =>
            {
                var items = new List<CzMenu.Item> { new CzMenu.Item { Text = "Not inside another project", Check = parent == null, Click = () => { parent = null; Refresh(); } }, new CzMenu.Item { Separator = true } };
                foreach (var x in LabItems.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)) { var xx = x; items.Add(new CzMenu.Item { Text = x.Name, Glyph = LabTypes.Find(x.Type)?.Glyph, Hint = LabTypes.LabelOf(x.Type)?.ToLowerInvariant(), Check = parent == x, Click = () => { parent = xx; Refresh(); } }); }
                new CzMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom }.Show(parentBtn, "INSIDE", items);
            };
            Refresh();
            Dispatcher.BeginInvoke(new Action(() => name.Focus()), System.Windows.Threading.DispatcherPriority.Input);

            go.Click = async () =>
            {
                if (type == null) { st.Visibility = Visibility.Visible; set("PICK WHAT IT IS FIRST  //  THE TYPE TAG, TOP RIGHT", Tone.Warn, true); return; }
                if (type != "software")
                {
                    if (!labHere) { st.Visibility = Visibility.Visible; set("SET THE LAB FOLDER FIRST  //  SETTINGS → THE LAB", Tone.Warn, false); return; }
                    st.Visibility = Visibility.Visible;
                    var r = LabV2.NewProject(labRoot, name.Text, type, desc.Text, parent?.Folder, groupId);
                    set(r.Say, r.Ok ? Tone.Ok : Tone.Warn, false);
                    if (!r.Ok) return;
                    Log.Write("new lab project " + r.Item.Name + " at " + r.Item.Folder, show: true);
                    d.Buttons.Children.Clear();
                    d.Buttons.Children.Add(Btn("OPEN ITS FOLDER", () => { d.Close(); OpenLabFolder(r.Item); }));
                    d.Buttons.Children.Add(Btn("DONE", d.Close, primary: true));
                    Prefs.Save(x => x.Tab = "lab"); BuildTabBar();
                    _board.Rescan();
                    return;
                }
                // SOFTWARE: what NEW CODE PROJECT did, in this dialog
                if (_creating) return;
                st.Visibility = Visibility.Collapsed;
                steps.Children.Clear();
                var lines = new Dictionary<string, Action<string, Tone, bool>>();
                void Show(string key, string text, Tone tone, bool busy)
                {
                    Dispatcher.Invoke(() =>
                    {
                        if (!lines.TryGetValue(key, out var s2)) { var (row, sv) = Step(""); steps.Children.Add(row); lines[key] = s2 = sv; }
                        s2(text, tone, busy);
                    });
                }
                plan.Name = name.Text.Trim(); plan.Description = desc.Text.Trim();
                plan.SourceRoot = ProjectsRoot; plan.PrinciplesDir = PrinciplesDir();
                _creating = true; go.IsEnabled = false;
                try
                {
                    if (plan.GitHub && Prefs.Value.GitHubLogin == null)
                    {
                        Show("check", "CHECKING GITHUB...", Tone.Select, true);
                        try { var login = await GitHub.Login(); Prefs.Save(p => p.GitHubLogin = login); }
                        catch (Exception ex) { Show("check", "GITHUB: " + ex.Message.ToUpperInvariant() + "  //  OR SWITCH 'ALSO ON GITHUB' OFF", Tone.Warn, false); return; }
                    }
                    var o = await new LabCreate(plan, Show).Run(GitHub.Has, GitHub.Create);
                    foreach (var w in o.Warnings) Log.Write("new project " + plan.Name + ": " + w);
                    if (!o.Ok)
                    {
                        if (o.Folder != null && Directory.Exists(o.Folder))
                            steps.Children.Add(Para("What's done stays done (nothing is undone or deleted). Fix the cause, then finish by hand or ask a chat; the folder is " + o.Folder + ".", 12, "CzTextFaintBrush"));
                        return;
                    }
                    Log.Write("new code project " + plan.Name + " at " + o.Folder + (o.GitHubUrl != null ? " / " + o.GitHubUrl : ""), show: true);
                    Prefs.Save(x => { if (!x.Extra.Contains(o.Folder, StringComparer.OrdinalIgnoreCase)) x.Extra.Add(o.Folder); });
                    if (addToLab && LabNow.Local() is string lroot && Directory.Exists(lroot))
                    {
                        Show("lab", "ADDING IT TO THE LAB...", Tone.Select, true);
                        var ar = await LabV2.AddRepo(o.Folder, lroot, plan.Description, "software", groupId);
                        Show("lab", ar.Say, ar.Ok ? Tone.Ok : Tone.Warn, false);
                        if (!ar.Ok) o.Warnings.Add("The Lab: " + ar.Say);
                    }
                    _board.Rescan();
                    d.Close();
                    Handoff(plan.Name, plan.Description, o.Folder, o.GitHubUrl, o.Version, o.Warnings);
                }
                catch (Exception ex) { Show("error", ex.Message.ToUpperInvariant(), Tone.Danger, false); }
                finally { _creating = false; go.IsEnabled = true; }
            };
        }
    }
}
