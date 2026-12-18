using System;
using System.Linq;
using System.Windows;
using Atlas.Lab;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>RENAME… on a Lab project's card (ROADMAP R76 part 1; Lab/LabRename.cs does the work).</summary>
    public sealed partial class HubWindow
    {
        private void RenameLabProjectDialog(Project p, LabV2.Item it)
        {
            var d = Dialog("Rename " + it.Name, 600, onEsc: null);
            d.Body.Children.Add(Para("The card's title and its Lab folder change; the project keeps its id, so its groups, notes and links follow."
                + (it.IsCode ? " Its history file and the repo's catalyzer.json name follow too, and its vault remote is re-pointed. The repo's folder in your source folder, GitHub and the code keep their names." : ""), 13.5));
            var (nr, name) = Field("new name", it.Name);
            d.Body.Children.Add(nr);
            var preview = Cz.Mono("", 10.5, "CzTextFaintBrush").Also(t => { t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 8, 0, 10); });
            d.Body.Children.Add(preview);
            void Show()
            {
                var plan = LabRename.Check(it, name.Text);
                preview.Text = plan.Problem ?? ("TITLE    " + plan.Title.ToUpperInvariant() + "\nFOLDER   " + (plan.MovesFolder ? Leaf(plan.From) + "  →  " + plan.FolderName.ToUpperInvariant() : "UNCHANGED")
                    + (plan.BundleFrom != null ? "\nHISTORY  " + System.IO.Path.GetFileName(plan.BundleTo).ToUpperInvariant() : ""));
            }
            static string Leaf(string f) => System.IO.Path.GetFileName(f.TrimEnd('\\')).ToUpperInvariant();
            name.TextChanged += (s, e) => Show();
            Show();
            var (st, set) = Step(""); st.Visibility = Visibility.Collapsed; d.Body.Children.Add(st);
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            var go = Btn("RENAME", null, null, primary: true);
            go.Click = async () =>
            {
                go.IsEnabled = false; st.Visibility = Visibility.Visible; set("RENAMING...", Tone.Select, true);
                var repo = it.IsCode && IsRepo(p) ? p.Folder : null;
                var r = await LabRename.Rename(it, name.Text, repo, MoveFolderPrefs);
                set(r.Say, r.Ok ? Tone.Ok : Tone.Danger, false);
                if (!r.Ok) { go.IsEnabled = true; return; }
                d.Buttons.Children.Clear();
                d.Buttons.Children.Add(Btn("DONE", d.Close, primary: true));
                _board.Rescan();
            };
            d.Buttons.Children.Add(go);
        }

        /// <summary>Settings keyed by a project's folder (card colours, order, hidden, extra folders) follow a moved folder.</summary>
        private static void MoveFolderPrefs(string from, string to)
        {
            string Map(string f) => string.Equals(f?.TrimEnd('\\'), from.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) ? to : f;
            Prefs.Save(x =>
            {
                x.Order = x.Order.Select(Map).ToList();
                x.Hidden = x.Hidden.Select(Map).ToList();
                x.Extra = x.Extra.Select(Map).ToList();
                var key = from.TrimEnd('\\').ToLowerInvariant();
                foreach (var k in x.CardColors.Keys.Where(k => k.TrimEnd('\\') == key).ToList())
                {
                    var v = x.CardColors[k];
                    x.CardColors.Remove(k);
                    x.CardColors[to.ToLowerInvariant()] = v;
                }
            });
        }
    }
}
