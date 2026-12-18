using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Atlas
{
    /// <summary>Atlas's settings (%APPDATA%\Atlas\settings.json).</summary>
    /// <summary>A Codex item added by hand (Settings → Codex → +).</summary>
    public sealed class CodexSpot
    {
        public string Name { get; set; } = "";
        public string Path { get; set; } = "";
    }

    public sealed class PrefsData
    {
        public int Ver { get; set; } = 1;
        public string Theme { get; set; } = "nexus";   // the Nexus plugin's live theme when it's there, else Catalyst
        /// <summary>Folders whose sub-folders are projects (default: %USERPROFILE%\source\repos).</summary>
        public List<string> Roots { get; set; } = new List<string>();
        /// <summary>Single project folders added by hand.</summary>
        public List<string> Extra { get; set; } = new List<string>();
        /// <summary>Project folders you hid.</summary>
        public List<string> Hidden { get; set; } = new List<string>();
        /// <summary>Your card order (folders); the rest follow by last commit.</summary>
        public List<string> Order { get; set; } = new List<string>();
        /// <summary>Plugins switched off (ids).</summary>
        public List<string> PluginsOff { get; set; } = new List<string>();
        public double Width { get; set; } = 1500;
        public double Height { get; set; } = 920;
        public bool Maximized { get; set; }
        /// <summary>2.24: the header's size sliders. UI zooms the whole window; CARD scales the card field only.</summary>
        public double UiScale { get; set; } = 1;
        public double CardScale { get; set; } = 1;
        /// <summary>2.25 (chunk S): the button regions on top or as a side bar; the info pane bottom / right / off; the
        /// matrix's mode and layers (c commits, f files, n notes, s syncs, g GitHub); commits: mine or all.</summary>
        public string DeckLayout { get; set; } = "top";
        public string InfoPane { get; set; } = "bottom";
        public string InfoPaneLast { get; set; } = "bottom";
        /// <summary>2.28: DeckLayout is "top", "side" (left), "right" or "off"; InfoPane "bottom", "top", "left", "right" or
        /// "off". Both can share a side (the nav panel sits inside, next to the cards). Their dragged sizes.</summary>
        public double NavWidth { get; set; } = 284;
        public double InfoWidth { get; set; } = 380;
        public double InfoHeight { get; set; } = 236;
        /// <summary>2.28 SEARCH EVERYTHING: ADVANCED open; places ("catalyzer,codex,warehouse"; empty = all); fuzzy names
        /// and tags; look inside code; ask the Windows index (tags, PDF / Office words).</summary>
        public bool FindAdvanced { get; set; }
        public string FindPlaces { get; set; } = "";
        public bool FindFuzzy { get; set; } = true;
        public bool FindCode { get; set; } = true;
        public bool FindIndex { get; set; } = true;
        public string MatrixMode { get; set; } = "grid";
        public string MatrixLayers { get; set; } = "cfn";
        public string CommitScope { get; set; } = "mine";
        public bool ReduceMotion { get; set; }
        /// <summary>Visuals on this PC: "full", "balanced", "eco" or "static" (see <see cref="VisualLevel"/>).</summary>
        public string VisualsLocal { get; set; } = "full";
        /// <summary>Visuals inside a Remote Desktop session (software rendering: the CPU pays for every frame).</summary>
        public string VisualsRemote { get; set; } = "eco";
        /// <summary>The hex lattice on the window floor.</summary>
        public bool HexFloor { get; set; } = true;
        /// <summary>Your colours per card (folder, lower case → "#RRGGBB" primary / secondary; null = the default).</summary>
        public Dictionary<string, CardColorPref> CardColors { get; set; } = new Dictionary<string, CardColorPref>();
        /// <summary>Closing while helpers (plugins' background work) run: "ask", "stop" (stop all and exit) or "tray".</summary>
        public string CloseWithWork { get; set; } = "ask";
        /// <summary>X hides Atlas to the tray (it keeps checking GitHub); Exit is in the tray menu. Off: X quits
        /// (or asks, with work running, per <see cref="CloseWithWork"/>).</summary>
        public bool CloseToTray { get; set; } = true;
        /// <summary>The one-time "still running in the tray" hint has been shown.</summary>
        public bool TrayHintShown { get; set; }
        /// <summary>Notes edited in the panel commit (NOTES.md only) and push themselves a minute after the last edit.</summary>
        public bool NotesAutoSync { get; set; } = true;
        /// <summary>Notes backups (NotesCache): the cap per project in MB; 0 = take no new backups.</summary>
        public int NotesCacheMB { get; set; } = 100;
        /// <summary>The welcome has been seen (first start).</summary>
        public bool FirstRunDone { get; set; }
        /// <summary>The GitHub login git's sign-in belongs to (display only; the key itself is never stored).</summary>
        public string GitHubLogin { get; set; }
        /// <summary>The Lab: the folder project files go in, relative to the OneDrive root ("[+] Me/The Lab"); null = not set.</summary>
        public string LabPath { get; set; }
        /// <summary>Which OneDrive the Lab folder is in: "personal" or "business".</summary>
        public string LabDrive { get; set; } = "personal";
        /// <summary>The OneDrive account signed in (display only; tokens live in the encrypted MSAL cache, never here).</summary>
        public string OneDriveUser { get; set; }
        /// <summary>Another Azure app (client) id for OneDrive sign-in; null = The Lab's own registration.</summary>
        public string OneDriveClientId { get; set; }
        /// <summary>2.0.0: the board's tab, "lab" or "code", and the code tab's filter ("all", "in", "out").</summary>
        public string Tab { get; set; } = "atlas";
        public string CodeFilter { get; set; } = "all";
        /// <summary>The Remote Inbox repo (atlas-remote-inbox) clone URL, once set up.</summary>
        public string RemoteInbox { get; set; }
        /// <summary>The folder CODEX → FILES showed last.</summary>
        public string DocsFolder { get; set; }
        /// <summary>2.16: the Codex's own folder ("od:..." or a path; unset = next to the Lab).</summary>
        public string CodexFolder { get; set; }
        /// <summary>2.16: "use my Codex folder as is": every folder at its top is a Codex item (Ideas / Notes / Lists by name).</summary>
        public bool CodexAuto { get; set; }
        /// <summary>2.16: more Codex items, by hand (name, "od:..." or a path).</summary>
        public List<CodexSpot> CodexExtra { get; set; } = new List<CodexSpot>();
        /// <summary>2.17: projects from Atlas Remote are added to the Lab without asking (by the agent, or this app when no agent runs).</summary>
        public bool RemoteAutoAdd { get; set; }
        /// <summary>2.17: the last agent.json "added" count this app has shown.</summary>
        public int AgentAddedSeen { get; set; }
        /// <summary>2.16: CODEX → FILES's rail as icons.</summary>
        public bool FilesRailSmall { get; set; }
        /// <summary>2.1.0: the sub-tab under each main tab (File Cabinet: ideas / notes / lists; Lab: all or a type id;
        /// Warehouse: a category folder's name).</summary>
        public string CabinetSub { get; set; } = "ideas";
        public string LabSub { get; set; } = "all";
        public string WarehouseSub { get; set; }
        /// <summary>Where Ideas, Notes, Lists and The Warehouse are (Cabinet/Locations.cs): "od:&lt;OneDrive-relative&gt;" or a path.</summary>
        public Dictionary<string, string> Places { get; set; } = new Dictionary<string, string>();
        /// <summary>Google Tasks: Aaron's own "Desktop app" OAuth client, and which lists feed Ideas and Notes (id|title).</summary>
        public string GoogleClientId { get; set; }
        public string GoogleClientSecret { get; set; }
        public string GoogleIdeasList { get; set; }
        public string GoogleNotesList { get; set; }
        /// <summary>Folder marks (Cabinet/Marks.cs, principles 07): only the ones Aaron changed, by kind (Drawer, Incoming,
        /// Leaving, Archives, AppData); marks used before stay skipped.</summary>
        public Dictionary<string, string> FolderMarks { get; set; } = new Dictionary<string, string>();
        public List<string> OldMarks { get; set; } = new List<string>();
        /// <summary>2.4.0 the local AI (Cabinet/LocalAi.cs): titles for ideas and notes from Google Tasks.</summary>
        public bool AiOn { get; set; } = true;
        public string AiEndpoint { get; set; }
        public string AiModel { get; set; }
        /// <summary>2.6.0 scheduled backups (Cabinet/Backups.cs): a policy per kind (writing, history, projects, warehouse),
        /// whether clean-up may remove old copies (off = preview only), and where warehouse copies go.</summary>
        public Dictionary<string, Cabinet.Rotation.Policy> BackupPolicies { get; set; } = new Dictionary<string, Cabinet.Rotation.Policy>();
        public bool BackupCleanUp { get; set; }
        public string WarehouseBackupTo { get; set; }
        public DateTime? BackupLastRun { get; set; }
        /// <summary>The Lab's settings as JSON (Lab/LabSettings.cs).</summary>
        public string LabSettings { get; set; }
        // 2.29 Story Weaver: the last world and page, the timeline's lanes, the sky's layout; the online generators' key
        // (pasted by Aaron, kept here and never in a Mythos)
        public string WeaverLast { get; set; }
        public string WeaverView { get; set; }
        public string WeaverLanes { get; set; }
        public string WeaverSky { get; set; }
        public string WeaverKey { get; set; }
        public bool WeaverGuided { get; set; }   // the guide showed itself once
    }

    public sealed class CardColorPref
    {
        public string Primary { get; set; }
        public string Secondary { get; set; }
    }

    public static class Prefs
    {
        /// <summary>A card's colours you set (or null), and a colour from "#RRGGBB" (or null).</summary>
        public static CardColorPref ColorsFor(string folder) => folder != null && Value.CardColors.TryGetValue(folder.ToLowerInvariant(), out var c) ? c : null;
        public static System.Windows.Media.Color? Hex(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            try { return (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(s.Trim()); } catch { return null; }
        }

        /// <summary>%APPDATA%\Atlas. A --snapshot run (which never writes) on a PC that hasn't started Atlas yet reads the
        /// old %APPDATA%\Catalyzer instead (Legacy.cs copies it over on the first real start).</summary>
        public static string Folder => _folder ??= PickFolder();
        private static string _folder;
        private static string PickFolder()
        {
            var roam = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var atlas = Path.Combine(roam, "Atlas"); var old = Path.Combine(roam, Legacy.OldName);
            if (Offline && !File.Exists(Path.Combine(atlas, "settings.json")) && File.Exists(Path.Combine(old, "settings.json"))) return old;
            return atlas;
        }
        private static string FilePath => Path.Combine(Folder, "settings.json");
        private static readonly JsonSerializerOptions Opt = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };
        private static PrefsData _v;
        public static bool Offline;   // --snapshot: never write

        public static PrefsData Value
        {
            get
            {
                if (_v != null) return _v;
                try { if (File.Exists(FilePath)) _v = JsonSerializer.Deserialize<PrefsData>(File.ReadAllText(FilePath), Opt); } catch (Exception ex) { Log.Write("prefs: " + ex.Message); }
                _v ??= new PrefsData();
                if (_v.Roots.Count == 0) _v.Roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "source", "repos"));
                return _v;
            }
        }

        /// <summary>2.28: put back a saved copy (Settings → BACKUP &amp; CACHE → RESTORE); Atlas restarts right after.</summary>
        public static void Restore(PrefsData v) { _v = v; Save(null); }

        /// <summary>Read settings.json again at the next use (the agent: the app may have changed it).</summary>
        public static void Reload() => _v = null;

        public static void Save(Action<PrefsData> edit)
        {
            edit?.Invoke(Value);
            if (Offline) return;
            try
            {
                Directory.CreateDirectory(Folder);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(_v, Opt));
                File.Move(tmp, FilePath, true);
            }
            catch (Exception ex) { Log.Write("prefs save: " + ex.Message); }
        }
    }

    /// <summary>%LOCALAPPDATA%\Atlas\log.txt (rolls at 1 MB).</summary>
    public static class Log
    {
        private static string FilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Atlas", "log.txt");
        private static readonly object Gate = new object();
        /// <summary>Another log file in the same folder (the agent writes agent-log.txt, never the app's).</summary>
        public static void UseFile(string name) => FilePath = Path.Combine(Path.GetDirectoryName(FilePath), name);
        public static event Action<string> Shown;
        public static void Write(string line, bool show = false)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                    var fi = new FileInfo(FilePath);
                    if (fi.Exists && fi.Length > 1_000_000) File.Move(FilePath, FilePath + ".old", true);
                    File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + line + Environment.NewLine);
                }
            }
            catch { }
            if (show) Shown?.Invoke(line);
        }
        public static void Write(Exception ex) => Write(ex.GetType().Name + ": " + ex.Message + " " + ex.StackTrace?.Split('\n')[0]?.Trim());
    }
}
