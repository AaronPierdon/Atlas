using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Atlas.Lab
{
    /// <summary>
    /// Quick rename of a Lab project (ROADMAP R76, part 1; Aaron 2026-12-18): the card's title, the Lab folder and, for a
    /// code project, its history file and the repo's catalyzer.json name, with the repo's vault remote following the
    /// moved bundle. The id never changes, so everything keyed by id keeps working. Not here (R76's later parts): the
    /// source folder, GitHub, and the code itself.
    /// Order, stopping at the first failure with what's done listed: checks first (nothing touched), then the Lab
    /// folder, the bundle, the marker, the repo's manifest, the vault remote.
    /// </summary>
    public static class LabRename
    {
        public sealed class Plan
        {
            public string Title = "", FolderName = "", From = "", To = "", BundleFrom, BundleTo;
            public bool MovesFolder => !string.Equals(From, To, StringComparison.Ordinal);
            public string Problem;
        }

        public sealed class Result
        {
            public bool Ok;
            public string Say = "";
            public List<string> Done = new List<string>();
            public string NewFolder;
        }

        /// <summary>What a rename would do, and why it can't (Problem), without touching anything.</summary>
        public static Plan Check(LabV2.Item it, string newTitle)
        {
            var p = new Plan { Title = (newTitle ?? "").Trim(), From = it.Folder };
            if (p.Title == "") { p.Problem = "GIVE IT A NAME"; return p; }
            if (p.Title.Any(char.IsControl)) { p.Problem = "NO LINE BREAKS OR CONTROL CHARACTERS IN A NAME"; return p; }
            if (p.Title.Length > 80) { p.Problem = "80 CHARACTERS AT MOST (PRINCIPLES 09)"; return p; }
            p.FolderName = Vault.SafeName(p.Title);
            p.To = Path.Combine(Path.GetDirectoryName(it.Folder.TrimEnd('\\')) ?? "", p.FolderName);
            if (p.MovesFolder && !string.Equals(p.From, p.To, StringComparison.OrdinalIgnoreCase) && (Directory.Exists(p.To) || File.Exists(p.To)))
            {
                p.Problem = "THERE'S ALREADY A FOLDER CALLED " + p.FolderName.ToUpperInvariant() + " BESIDE IT";
                return p;
            }
            var oldBundle = it.Bundle;
            if (File.Exists(oldBundle))
            {
                p.BundleFrom = oldBundle;
                p.BundleTo = Path.Combine(LabV2.MetaDirOf(p.To), Vault.SafeName(p.Title) + ".bundle");
            }
            return p;
        }

        /// <summary>
        /// Renames it. <paramref name="repoFolder"/>: the code project's working copy on this PC (null for a project
        /// with no code, or when the repo isn't on this PC). <paramref name="movePrefs"/> is told old → new folder so
        /// settings keyed by path (card colours, order, hidden) follow.
        /// </summary>
        public static async Task<Result> Rename(LabV2.Item it, string newTitle, string repoFolder, Action<string, string> movePrefs = null)
        {
            var r = new Result();
            var plan = Check(it, newTitle);
            if (plan.Problem != null) { r.Say = plan.Problem; return r; }
            var oldTitle = it.Name;
            var oldFolder = it.Folder;
            try
            {
                // 1. the Lab folder (same-volume move: OneDrive keeps it as one item)
                if (plan.MovesFolder)
                {
                    if (string.Equals(plan.From, plan.To, StringComparison.OrdinalIgnoreCase))
                    {
                        // a change of letter case only: Windows needs a step through a temporary name
                        var tmp = plan.From.TrimEnd('\\') + ".renaming-" + Guid.NewGuid().ToString("N").Substring(0, 6);
                        Directory.Move(plan.From, tmp);
                        Directory.Move(tmp, plan.To);
                    }
                    else Directory.Move(plan.From, plan.To);
                    r.Done.Add("folder " + Path.GetFileName(plan.From) + " → " + plan.FolderName);
                    movePrefs?.Invoke(plan.From, plan.To);
                }
                it.Folder = plan.To;
                r.NewFolder = plan.To;

                // 2. the history file follows the name (Item.Bundle is derived from it)
                if (plan.BundleFrom != null)
                {
                    var from = Path.Combine(LabV2.MetaDirOf(plan.To), Path.GetFileName(plan.BundleFrom));
                    if (!string.Equals(from, plan.BundleTo, StringComparison.OrdinalIgnoreCase) && File.Exists(from))
                    {
                        File.Move(from, plan.BundleTo);
                        r.Done.Add("history " + Path.GetFileName(from) + " → " + Path.GetFileName(plan.BundleTo));
                    }
                }

                // 3. the marker
                it.Name = plan.Title;
                LabV2.Write(it);
                r.Done.Add("marker name → " + plan.Title);

                // 4. the repo's own catalyzer.json (only its name; every other key kept; refused if it has comments)
                if (it.IsCode && repoFolder != null && Directory.Exists(repoFolder))
                {
                    if (File.Exists(LabManifest.PathIn(repoFolder)) && LabManifest.HasComments(repoFolder))
                    {
                        r.Done.Add("repo catalyzer.json has comments: its name left as it was (edit it by hand)");
                    }
                    else
                    {
                        LabManifest.Set(repoFolder, new Dictionary<string, JsonNode> { ["name"] = JsonValue.Create(plan.Title) });
                        r.Done.Add("repo catalyzer.json name → " + plan.Title);
                    }
                    // 5. the vault remote points at the moved bundle
                    if (await Vault.Follow(repoFolder, it.Bundle)) r.Done.Add("vault remote → " + it.Bundle);
                }
                r.Ok = true;
                r.Say = "RENAMED " + oldTitle.ToUpperInvariant() + " → " + plan.Title.ToUpperInvariant();
                Log.Write("lab rename: " + oldFolder + " → " + plan.Title + " (" + string.Join("; ", r.Done) + ")");
            }
            catch (Exception ex)
            {
                r.Say = "STOPPED: " + ex.Message.ToUpperInvariant() + (r.Done.Count > 0 ? "  //  DONE: " + string.Join("; ", r.Done).ToUpperInvariant() : "  //  NOTHING CHANGED");
                Log.Write("lab rename " + oldFolder + ": " + ex);
            }
            return r;
        }
    }
}
