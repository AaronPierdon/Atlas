using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Atlas.Sdk
{
    /// <summary>The plugin API version. Grows only by adding things; a plugin built against an older version keeps working.</summary>
    public static class Api
    {
        /// <summary>
        /// 1 = themes, project actions, project sources, log, data folder.
        /// 2 = card badges (<see cref="ProjectBadge"/>, clickable), background work (<see cref="IBackgroundWork"/>: the
        ///     header chip, the close prompt and the tray), feeds (<see cref="IFeed"/>: a live log drawer),
        ///     <see cref="IAtlasHost.IsSnapshot"/>.
        /// 3 = plugin options in Settings (<see cref="PluginSetting"/>).
        /// 4 = a badge can set its whole card's mood (<see cref="BadgeState.Card"/>, <see cref="CardMood"/>).
        /// 5 = folder openers (<see cref="IAtlasHost.AddFolderOpener"/>): the LAB button opens a folder in your file
        ///     manager of choice.
        /// 6 = <see cref="GitState.OnVault"/>: the repo keeps its history in the OneDrive vault (GitHub is optional).
        /// 7 = document editors (<see cref="IAtlasHost.AddDocEditor"/>, <see cref="IDocEditor"/>): Atlas opens notes,
        ///     text and PDFs inside itself with a plugin's editor (the Nexus plugin's Glyph).
        /// 8 = file browsers (<see cref="IAtlasHost.AddFileBrowser"/>, <see cref="IFileBrowser"/>): Codex → DOCUMENTS
        ///     shows a plugin's browser (Nexus Explorer's); <see cref="DocEditorProvider.PopOut"/> opens a file in the
        ///     editor's own window.
        /// 9 = <see cref="IDocText"/>: an editor that can also edit text that isn't a file of its own (Story Weaver's
        ///     sections: every long text box in it is the plugin's editor).
        /// </summary>
        public const int Version = 9;
    }

    /// <summary>
    /// A Atlas plugin. Put a public class implementing this in a .dll; Atlas finds it in a plugins folder
    /// (one folder per plugin, with the plugin's own dependencies beside it), creates it with its parameterless
    /// constructor and calls <see cref="Start"/> on the UI thread when it's switched on.
    /// </summary>
    public interface IAtlasPlugin
    {
        /// <summary>Permanent, lowercase-kebab (e.g. "nexus"). Used for its on / off switch and its data folder.</summary>
        string Id { get; }
        string Name { get; }
        string Version { get; }
        string Author { get; }
        string Description { get; }
        /// <summary>The lowest <see cref="Api.Version"/> it needs.</summary>
        int MinApi { get; }
        /// <summary>Register what it brings (themes, actions, sources). Called once, on the UI thread.</summary>
        void Start(IAtlasHost host);
        /// <summary>Called when Atlas closes (switching a plugin off takes effect at the next start).</summary>
        void Stop();
    }

    /// <summary>What Atlas offers a plugin.</summary>
    public interface IAtlasHost
    {
        int ApiVersion { get; }
        string AppVersion { get; }
        /// <summary>The UI thread (everything that touches WPF goes through it).</summary>
        Dispatcher Ui { get; }
        IThemeService Themes { get; }
        /// <summary>Every project on the board right now.</summary>
        IReadOnlyList<Project> Projects { get; }
        /// <summary>Raised (UI thread) after the board was rescanned.</summary>
        event Action ProjectsChanged;
        /// <summary>A button on project cards (shown where <see cref="ProjectAction.AppliesTo"/> says).</summary>
        void AddAction(ProjectAction action);
        /// <summary>More projects (folders) for the board, beside the scanned ones.</summary>
        void AddSource(IProjectSource source);
        /// <summary>Rescan everything (sources included).</summary>
        void Refresh();
        /// <summary>A folder of its own for the plugin's settings / cache (created on demand).</summary>
        string DataFolder(IAtlasPlugin plugin);
        /// <summary>A line in Atlas's log; also shown on the footer when <paramref name="show"/>.</summary>
        void Log(IAtlasPlugin plugin, string message, bool show = false);

        // ---------------------------------------------------------------- API 2

        /// <summary>API 2. A render-only run (--snapshot): draw, but don't start anything or write anything.</summary>
        bool IsSnapshot { get; }
        /// <summary>API 2. A status chip on project cards (shown where <see cref="ProjectBadge.AppliesTo"/> says).</summary>
        void AddBadge(ProjectBadge badge);
        /// <summary>API 2. Ask the cards to read their badges again (call it when your state changed; any thread).</summary>
        void UpdateBadges();
        /// <summary>
        /// API 2. Work that keeps running while Atlas is open (helpers, watchers...). Atlas shows it in the header,
        /// asks before closing while any is running, and offers "stop all" in the tray.
        /// </summary>
        void AddBackgroundWork(IBackgroundWork work);
        /// <summary>API 2. Open a live log drawer (Atlas's glass, mono lines, follows the end). One at a time.</summary>
        void ShowFeed(IFeed feed);

        // ---------------------------------------------------------------- API 3

        /// <summary>API 3. An on / off option of the plugin, shown in Settings → General (the plugin keeps the value).</summary>
        void AddSetting(IAtlasPlugin plugin, PluginSetting setting);

        // ---------------------------------------------------------------- API 5

        /// <summary>API 5. Offer to open folders (the LAB button uses it). <paramref name="open"/> gets a folder path and
        /// returns true if it opened it; the most recently added opener is asked first, File Explorer is the fallback.
        /// Check <see cref="ApiVersion"/> &gt;= 5 before calling (from a separate method, so older hosts never JIT it).</summary>
        void AddFolderOpener(IAtlasPlugin plugin, string name, Func<string, bool> open);

        // ---------------------------------------------------------------- API 7

        /// <summary>API 7. Offer an editor or viewer for some files: Atlas opens them inside itself with it (the newest
        /// provider that handles a file wins; with none, files open in their Windows app). Check
        /// <see cref="ApiVersion"/> &gt;= 7 before calling (from a separate method, so older hosts never JIT it).</summary>
        void AddDocEditor(IAtlasPlugin plugin, DocEditorProvider provider);

        // ---------------------------------------------------------------- API 8

        /// <summary>API 8. Offer a file browser: Codex → DOCUMENTS shows it (the newest wins; with none, Atlas's own
        /// list). Check <see cref="ApiVersion"/> &gt;= 8 before calling (from a separate method).</summary>
        void AddFileBrowser(IAtlasPlugin plugin, FileBrowserProvider provider);
    }

    /// <summary>API 8. Who supplies the file browser.</summary>
    public sealed class FileBrowserProvider
    {
        public string Name { get; set; }
        /// <summary>A new browser (UI thread).</summary>
        public Func<IFileBrowser> Create { get; set; }
    }

    /// <summary>API 8. A folder browser Atlas embeds (Codex → DOCUMENTS).</summary>
    public interface IFileBrowser
    {
        FrameworkElement View { get; }
        /// <summary>The folder shown (null before the first Navigate).</summary>
        string Current { get; }
        void Navigate(string folder);
        /// <summary>The host's own places, first on the rail under <paramref name="title"/>: (name, folder, Segoe glyph).</summary>
        void SetPlaces(IEnumerable<(string name, string path, string glyph)> places, string title = null);
        /// <summary>Back through the history, or up a folder when there's none (the mouse's back button).</summary>
        void Back();
        /// <summary>Forward through the history (the mouse's forward button).</summary>
        void Forward();
        /// <summary>Is there history to go back through?</summary>
        bool CanBack { get; }
        /// <summary>Which of the browser's own rail sections show (the host's places always do).</summary>
        void SetRail(bool quick, bool pins, bool drives);
        /// <summary>The rail as a strip of icons.</summary>
        bool RailCollapsed { get; set; }
        /// <summary>The rail was collapsed (true) or opened by the user.</summary>
        event Action<bool> RailToggled;
        /// <summary>A home button on the bar (the host's own start view); null hides it.</summary>
        Action Home { set; }
        /// <summary>The host's own right-click entries, by key: (path, isFolder) -> (label, action). Any time; only this host sees them.</summary>
        void AddMenu(string key, Func<string, bool, IEnumerable<(string label, Action run)>> items);
        void RemoveMenu(string key);
        /// <summary>A chip per file: (text, lit), or null for none.</summary>
        Func<string, (string text, bool lit)?> Opens { set; }
        /// <summary>Extra right-click entries for a path.</summary>
        Func<string, IEnumerable<(string label, Action run)>> Menu { set; }
        /// <summary>A file was opened (double-click / Enter).</summary>
        event Action<string> Opened;
        event Action<string> Navigated;
        event Action<string> Notice;
        void SetLook(Func<Color> ink, Func<Color> accent, Func<Color> select, Func<Color> faint, Func<Color> warn);
        void FocusIn();
    }

    /// <summary>API 7. Who can open which files inside Atlas.</summary>
    public sealed class DocEditorProvider
    {
        /// <summary>Shown to the user ("Glyph").</summary>
        public string Name { get; set; }
        /// <summary>True for a file path this editor opens (by extension; never read the file here).</summary>
        public Func<string, bool> Handles { get; set; }
        /// <summary>True for a file it opens read only (PDFs).</summary>
        public Func<string, bool> ReadOnly { get; set; } = _ => false;
        /// <summary>A new editor (called on the UI thread, once per opened file).</summary>
        public Func<IDocEditor> Create { get; set; }
        /// <summary>API 8, optional: open the file in the editor's own window (Glyph's). Null = no pop-out.</summary>
        public Action<string> PopOut { get; set; }
    }

    /// <summary>API 7. One open document inside Atlas.</summary>
    public interface IDocEditor
    {
        FrameworkElement View { get; }
        /// <summary>Open the file (throw on failure).</summary>
        void Load(string path);
        /// <summary>Write it back (throw on failure; read-only documents do nothing).</summary>
        void Save();
        bool IsDirty { get; }
        bool IsReadOnly { get; }
        /// <summary>What it's showing, for a chip: PAGE, TEXT, PDF.</summary>
        string Mode { get; }
        /// <summary>Dirty or mode changed.</summary>
        event Action Changed;
        /// <summary>A message for a toast.</summary>
        event Action<string> Notice;
        /// <summary>Colours from Atlas's theme, read when drawn.</summary>
        void SetLook(Func<Color> ink, Func<Color> accent, Func<Color> select, Func<Color> faint);
        void FocusIn();
        /// <summary>Closed: let go of the file.</summary>
        void Close();
    }

    /// <summary>
    /// API 9, optional on an <see cref="IDocEditor"/>: edit text that is not a file of its own (one section of a bigger
    /// note). Atlas reads <see cref="Text"/> and saves it where it belongs; the editor never writes a file in this mode.
    /// </summary>
    public interface IDocText
    {
        /// <summary>Show this text. <paramref name="path"/> is where it belongs (pictures resolve beside it, colours by
        /// its extension): never read or written.</summary>
        void LoadText(string text, string path);
        /// <summary>The text now (with the page's latest edits).</summary>
        string Text { get; }
        /// <summary>Atlas saved it: clean again.</summary>
        void MarkSaved();
        /// <summary>A small box among others (no line numbers, a smaller page font); effects = the moving light (off on
        /// low graphics levels).</summary>
        void SetCompact(bool compact, bool effects);
    }

    /// <summary>API 3. An on / off option a plugin shows in Settings.</summary>
    public sealed class PluginSetting
    {
        public string Id { get; set; } = "";
        public string Label { get; set; } = "";
        /// <summary>A line under the toggle.</summary>
        public string Note { get; set; }
        public Func<bool> Get { get; set; }
        public Action<bool> Set { get; set; }
    }

    /// <summary>API 2. One line in a feed.</summary>
    public sealed class FeedLine
    {
        public DateTime When { get; set; } = DateTime.Now;
        public string Text { get; set; } = "";
        public Tone Tone { get; set; } = Tone.Dim;
    }

    /// <summary>API 2. A live log Atlas can show in its drawer (see <see cref="IAtlasHost.ShowFeed"/>).</summary>
    public interface IFeed
    {
        /// <summary>Drawer title, e.g. the project's name.</summary>
        string Title { get; }
        /// <summary>A short status beside the title ("LINKED · RUNNING").</summary>
        BadgeState State { get; }
        /// <summary>The lines so far, oldest first (a snapshot; any thread).</summary>
        IReadOnlyList<FeedLine> Lines();
        /// <summary>Raised (any thread) when lines or state changed.</summary>
        event Action Changed;
        /// <summary>Buttons along the drawer's top (UNLINK, CANCEL...).</summary>
        IEnumerable<MenuEntry> Actions();
    }

    /// <summary>API 2. How a badge or line is coloured: a theme role, never a literal.</summary>
    public enum Tone { Faint, Dim, Accent, Select, Ok, Warn, Danger }

    /// <summary>API 2. A small status chip on a card: a light, a short text, and a menu when clicked.</summary>
    public sealed class ProjectBadge
    {
        public string Id { get; set; } = "";
        /// <summary>Lower = further left.</summary>
        public int Order { get; set; } = 100;
        public Func<Project, bool> AppliesTo { get; set; } = _ => true;
        /// <summary>What it shows for a project right now (null = nothing for this one). Called on the UI thread.</summary>
        public Func<Project, BadgeState> State { get; set; }
        /// <summary>What clicking it offers (null or empty = not clickable). Called on the UI thread. With
        /// <see cref="Click"/> set, this is the right-click menu instead.</summary>
        public Func<Project, IEnumerable<MenuEntry>> Menu { get; set; }
        /// <summary>A one-click action (e.g. a toggle). Left-click runs it; right-click opens <see cref="Menu"/>.</summary>
        public Action<Project> Click { get; set; }
    }

    /// <summary>API 2. A badge's look at one moment.</summary>
    public sealed class BadgeState
    {
        /// <summary>Short, capitals (e.g. "HELPERS 1/2").</summary>
        public string Text { get; set; } = "";
        public Tone Tone { get; set; } = Tone.Dim;
        /// <summary>The light breathes (something is busy).</summary>
        public bool Pulse { get; set; }
        public string Tip { get; set; }
        /// <summary>API 4. What this state asks of the whole card (the strongest mood across a card's badges wins).
        /// Keep it for what matters: ordinary states stay on the chip.</summary>
        public CardMood Card { get; set; }
    }

    /// <summary>API 4. A card's mood, weakest first. Linked: the card takes the select colour. Working: full energy (the
    /// card's two colours shift through it). Warn / Danger: a serious problem, the whole card goes amber / red.</summary>
    public enum CardMood { None, Linked, Working, Warn, Danger }

    /// <summary>API 2. A line in a Atlas menu.</summary>
    public sealed class MenuEntry
    {
        public string Text { get; set; } = "";
        /// <summary>A Segoe Fluent Icons / MDL2 glyph.</summary>
        public string Glyph { get; set; }
        /// <summary>Faint text after the label.</summary>
        public string Hint { get; set; }
        public Action Run { get; set; }
        public bool Separator { get; set; }
        public bool Danger { get; set; }
    }

    /// <summary>API 2. Something a plugin keeps running (see <see cref="IAtlasHost.AddBackgroundWork"/>).</summary>
    public interface IBackgroundWork
    {
        /// <summary>What one of them is called, plural, capitals: "HELPERS".</summary>
        string Name { get; }
        /// <summary>How many are running now.</summary>
        int Running { get; }
        /// <summary>Raised (any thread) when <see cref="Running"/> may have changed.</summary>
        event Action Changed;
        /// <summary>One line per running item, for the header chip's menu (each with its own stop).</summary>
        IEnumerable<MenuEntry> Items();
        /// <summary>Stop everything, now (Atlas is closing or the user asked).</summary>
        void StopAll();
    }

    /// <summary>The theme layer: every Atlas control draws from the current theme, live.</summary>
    public interface IThemeService
    {
        AtlasTheme Current { get; }
        IReadOnlyList<AtlasTheme> All { get; }
        /// <summary>Raised (UI thread) when the current theme changed or was updated.</summary>
        event Action Changed;
        /// <summary>Add a theme, or replace one with the same Id (if it's the current one, the change shows at once - live themes).</summary>
        void Register(AtlasTheme theme);
        /// <summary>Make a theme current (also remembered as your choice).</summary>
        void Apply(string id);
    }

    /// <summary>
    /// A theme: colour roles, fonts, a few look dials and (optionally) its own backdrop. Roles, never literals: controls
    /// ask for "accent", "select", "text"... so any theme reskins everything.
    /// </summary>
    public sealed class AtlasTheme
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        /// <summary>Who brought it ("Atlas", or a plugin's name).</summary>
        public string Source { get; set; } = "Atlas";

        public Color Bg0 { get; set; }        // window floor
        public Color Bg1 { get; set; }        // raised floor / gradients
        public Color Panel { get; set; }      // card glass (alpha = see-through)
        public Color PanelEdge { get; set; }  // card rims
        public Color Line { get; set; }       // faint rules, tracks
        public Color Text { get; set; }
        public Color TextDim { get; set; }
        public Color TextFaint { get; set; }
        /// <summary>The dominant colour: frames, icons, hover, graphs.</summary>
        public Color Accent { get; set; }
        /// <summary>The chosen / important thing: selection, primary buttons, focus.</summary>
        public Color Select { get; set; }
        public Color Ok { get; set; }
        public Color Warn { get; set; }
        public Color Danger { get; set; }

        public FontFamily FontUi { get; set; }
        public FontFamily FontHead { get; set; }
        public FontFamily FontMono { get; set; }
        /// <summary>Headings in capitals with extra tracking.</summary>
        public bool HeadCaps { get; set; } = true;

        /// <summary>0 = flat, 1 = normal glow, 2 = a lot.</summary>
        public double Glow { get; set; } = 1;
        /// <summary>Corner cut of panels in px (0 = square).</summary>
        public double Cut { get; set; } = 12;
        /// <summary>Scan lines on glass (0..1).</summary>
        public double Scan { get; set; } = 0.35;
        /// <summary>Light theme: ink instead of glow.</summary>
        public bool Light { get; set; }

        /// <summary>Optional: the theme's own window backdrop (null = Atlas's).</summary>
        public Func<FrameworkElement> Backdrop { get; set; }

        public AtlasTheme Clone() => (AtlasTheme)MemberwiseClone();
    }

    /// <summary>A project on the board: a folder (usually a git repo) + what its catalyzer.json says.</summary>
    public sealed class Project
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Folder { get; set; } = "";
        public string Description { get; set; } = "";
        public string GitHub { get; set; }
        /// <summary>The solution / project file to open in Visual Studio (null = none found).</summary>
        public string Solution { get; set; }
        /// <summary>Its own colour (from catalyzer.json "accent"), or null for the theme's.</summary>
        public Color? Accent { get; set; }
        public string Glyph { get; set; }
        public bool HasManifest { get; set; }
        /// <summary>Who added it ("scan", "manual", or a plugin's id).</summary>
        public string Origin { get; set; } = "scan";
        /// <summary>Everything in catalyzer.json, for plugins that read their own keys.</summary>
        public IReadOnlyDictionary<string, string> Extra { get; set; } = new Dictionary<string, string>();
        public GitState Git { get; set; } = new GitState();
    }

    public sealed class GitState
    {
        public bool IsRepo { get; set; }
        public bool Loaded { get; set; }
        public string Branch { get; set; }
        public int Ahead { get; set; }
        public int Behind { get; set; }
        public int Changed { get; set; }
        public string LastHash { get; set; }
        public string LastSubject { get; set; }
        public DateTime? LastWhen { get; set; }
        public string Remote { get; set; }
        /// <summary>The repo has the OneDrive vault as a remote (API 6). <see cref="Remote"/> never names the vault.</summary>
        public bool OnVault { get; set; }
        /// <summary>Commits per day, oldest first (the last 21 days).</summary>
        public int[] Daily { get; set; } = Array.Empty<int>();
    }

    /// <summary>A button on project cards.</summary>
    public sealed class ProjectAction
    {
        public string Id { get; set; } = "";
        public string Label { get; set; } = "";
        /// <summary>A Segoe Fluent Icons / MDL2 glyph.</summary>
        public string Glyph { get; set; }
        public string Tip { get; set; }
        /// <summary>Lower = further left. Built-ins use 0..50.</summary>
        public int Order { get; set; } = 100;
        public Func<Project, bool> AppliesTo { get; set; } = _ => true;
        public Action<Project> Run { get; set; }
    }

    /// <summary>Projects from somewhere else (another folder tree, a server, a list...).</summary>
    public interface IProjectSource
    {
        string Name { get; }
        /// <summary>Project folders. Called off the UI thread on every rescan.</summary>
        IEnumerable<string> Folders();
    }
}
