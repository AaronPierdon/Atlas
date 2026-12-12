using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Atlas.Lab;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// A software project's pieces for ADD PROJECT (HubWindow.AddProject.cs, 2.23.0; this was NEW CODE PROJECT's own
    /// dialog): where the principles are, and the Claude hand-off afterwards (project instructions and the kickoff
    /// prompt, with COPY).
    /// </summary>
    public sealed partial class HubWindow
    {
        /// <summary>The principles folder: bundled with the install, or the Atlas repo's own (dev).</summary>
        private string PrinciplesDir()
        {
            var here = Path.Combine(AppContext.BaseDirectory, "principles");
            if (File.Exists(Path.Combine(here, "VERSION"))) return here;
            foreach (var p in _board.Items)
            {
                var d = Path.Combine(p.Folder, "principles");
                if (File.Exists(Path.Combine(d, "VERSION")) && Directory.Exists(Path.Combine(d, "templates"))) return d;
            }
            return null;
        }

        private bool _creating;

        /// <summary>After ADD PROJECT → SOFTWARE: what to paste into Claude, with COPY buttons, and the few clicks that remain.</summary>
        private void Handoff(string name, string what, string dir, string url, string version, IList<string> warnings = null)
        {
            const bool code = true;
            var gh = url != null ? url.Replace("https://", "") : "(not on GitHub yet)";
            var instructions =
                "Project repo: " + gh + " (PC: " + dir + ")\n" +
                "Rules: Atlas Development Principles, github.com/AaronPierdon/Atlas/tree/main/principles\n" +
                "(PC: " + Path.Combine(ProjectsRoot, "Atlas", "principles") + ")\n\n" +
                "Read CLAUDE.md first and follow it: it's this project's instructions." + (code ? " Check the Atlas link before running anything." : "") + " " +
                "End every piece of work by updating HANDOFF (and SUMMARY" + (code ? " / ARCHITECTURE" : "") + " / ROADMAP if they changed), committing and pushing. " +
                "Never edit docs/NOTES.md: it's mine.";
            var kickoff =
                  "This is the first chat for " + name + ": " + (what == "" ? "(tell Claude what it's for)" : what) + "\n" +
                  "Atlas made the repo from the principles' templates (" + version + ")" + (url != null ? " and pushed it to " + gh : "") + ", and gave it a card.\n" +
                  "- Read the principles: README, 04-WORKFLOW, 05-RULES, 07-APP-REPO (\"Wiring an app to Atlas\").\n" +
                  "- Fill in SUMMARY from what I said (ask me what you need), then CLAUDE.md, ARCHITECTURE, ROADMAP and the tools\\ scripts for the stack we pick.\n" +
                  "- Ask me to click LINK on the " + name + " card, check it with --status, and run the first build through it.\n" +
                  "- Update HANDOFF and commit. If it's in The Lab, push only to GitHub with git push origin HEAD (if there is one); Atlas saves to OneDrive.\n" +
                  "- Then give me the Morning brief to schedule from inside this project (principles PROMPTS → Morning brief).";

            var d = Dialog(name + " is ready", 720, onEsc: null);
            d.Body.Children.Add(Para("The repo, the docs and the first commit are done" + (url != null ? ", and it's on GitHub" : "") + ". Now Claude, in about a minute:", 13.5, "CzTextBrush"));
            if (warnings != null) foreach (var w in warnings) d.Body.Children.Add(Para("Heads up: " + w, 12.5, "CzWarnBrush"));
            var how = new[]
            {
                "In the Claude desktop app on this PC: Projects → New project → name it " + name + " → add the folder " + dir + ".",
                "Paste the PROJECT INSTRUCTIONS below into the project's instructions.",
                "Start a chat in the project, paste the KICKOFF, send.",
                "Click LINK on the " + name + " card when the chat asks.",
            };
            for (int i = 0; i < how.Length; i++) d.Body.Children.Add(Para((i + 1) + ".  " + how[i], 13));
            void Block(string label, string text)
            {
                var head = new Grid { Margin = new Thickness(0, 10, 0, 6) };
                head.Children.Add(Caption(label));
                var copy = new CzButton("COPY", null, "", height: 26) { HorizontalAlignment = HorizontalAlignment.Right };
                copy.Click = () => { try { Clipboard.SetText(text); copy.SetLabel("COPIED"); Say(label.ToUpperInvariant() + " COPIED"); } catch (Exception ex) { Log.Write("copy: " + ex.Message, show: true); } };
                head.Children.Add(copy);
                d.Body.Children.Add(head);
                var box = Cz.Mono(text, 10.5, "CzTextBrush"); box.TextWrapping = TextWrapping.Wrap; box.Margin = new Thickness(10, 0, 0, 6);
                d.Body.Children.Add(box);
            }
            Block("project instructions", instructions);
            Block("kickoff", kickoff);
            d.Buttons.Children.Add(Btn("OPEN FOLDER", () => Launch.Shell("explorer.exe", "\"" + dir + "\""), ""));
            if (url != null) d.Buttons.Children.Add(Btn("GITHUB", () => Launch.Url(url), ""));
            d.Buttons.Children.Add(Btn("DONE", d.Close, primary: true));
        }
    }
}
