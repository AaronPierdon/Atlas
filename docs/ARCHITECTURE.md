# ARCHITECTURE — Atlas

The inventory and the reasons: what Atlas is built from and why each piece was chosen. What it does for the
user is in [SUMMARY.md](SUMMARY.md). Contracts other code depends on are in `design/`: the link
([LINK](design/LINK.md)), `catalyzer.json` ([MANIFEST](design/MANIFEST.md)) and the plugin API
([PLUGINS](design/PLUGINS.md)).

## Stack at a glance
| Layer | Technology | Why this |
|---|---|---|
| App | .NET 10, WPF (`net10.0-windows`) | Windows-only desktop hub; same stack as Nexus, so the look and Nexus.Kit carry over |
| UI | code-built WPF: `OnRender` + `FrameworkElement`s, no XAML | chamfers, glow, decode-in text and live theme roles are easier to own in code than to fight in templates |
| Tray | Windows Forms `NotifyIcon` only | WPF has no tray icon; the menu itself is our glass `CzMenu` |
| Git | hidden `git.exe` processes | uses Aaron's real git config and Git Credential Manager, behaves exactly like his terminal, no native library to ship |
| GitHub | REST through `HttpClient`, the token borrowed from Git Credential Manager per request | no `gh` dependency and no stored secret: the key is never written or logged |
| Running things | Windows PowerShell 5.1, hidden, in a Job object (kill-on-close) | ships with Windows; the job guarantees nothing outlives Atlas |
| Settings / JSON | `System.Text.Json` | built in; settings are written atomically (temp file + move) and read tolerantly |
| OneDrive | MSAL.NET (system browser, `http://localhost`), Microsoft Graph over `HttpClient` | Microsoft's own sign-in library and its standard desktop flow; plain HTTP for the few Graph calls instead of the large Graph SDK |
| Extensibility | plugins: .dlls loaded into the default context against `Atlas.Sdk` | simple and fast; the cost (no unloading, so plugin on/off needs a restart) is accepted |

## Parts
| Part | Folder / project | Owns |
|---|---|---|
| **App** | `src/Atlas` | window, board, cards, drawers (settings, notes, feed, GitHub), dialogs (welcome, add project, cleanup), the power orb, the size sliders, theme layer, tray, plugin host |
| **The Lab** | `src/Atlas/Lab/` + `HubWindow.Lab.cs`, `HubWindow.LabV2.cs`, `HubWindow.NewProject.cs` | The Lab (spec `docs/design/LAB.md`): layout, project markers, Add to The Lab, the history bundle as a git remote, New Lab / code project, OneDrive sign-in |
| **Tests** | `tests/Atlas.Tests` | xUnit against throwaway folders and bare repos: The Lab (layout, add, new, break, GET), two PCs sharing a bundle, a new code project, manifests, names |
| **SDK** | `src/Atlas.Sdk` | the plugin API (API 5): themes, card actions and badges, project sources, background work, feeds, plugin settings. Add-only |
| **NexusPlugin** | `plugins/Atlas.Nexus` | the live Nexus theme (through `NexusPublicApi`) and the NEXUS button |
| **LinkPlugin** | `plugins/Atlas.Link` | LINK per card: a hidden Windows terminal through a mailbox in the repo |
| **HelpersPlugin** | `plugins/Atlas.Helpers` | a project's long-running scripts (`helpers` in `catalyzer.json`) |
| **Principles** | `principles/` | the Atlas Development Principles and the templates ADD PROJECT → SOFTWARE copies. Docs only, versioned in `principles/VERSION` |
| **tools** | `tools/` | `install.ps1` (Release → `%LOCALAPPDATA%\Programs\Atlas`, principles bundled), `uninstall.ps1`, `snap.ps1` |

The app never references a plugin or Nexus. Plugins only see the SDK.

## Libraries
| Library | Used for | Why this one |
|---|---|---|
| .NET 10 BCL (`System.Text.Json`, `HttpClient`, `FileSystemWatcher`, `Process`) | everything not UI | no third-party packages to update or audit |
| `Microsoft.Identity.Client` + `.Extensions.Msal` 4.92 | OneDrive sign-in, the encrypted token cache (DPAPI) | Microsoft's supported library for Entra / Microsoft account sign-in; hand-rolled OAuth would be the risk. The app's only NuGet packages |
| `Microsoft.VisualBasic.FileIO` | `_devSpace` cleanup to the Recycle Bin | the only built-in way to recycle rather than delete |
| Nexus.Kit (NexusPlugin only) | the live Nexus look | Nexus publishes its theme there; the app itself stays independent |

## Main classes
| Class | File | What it's for |
|---|---|---|
| `App` | `src/Atlas/App.cs` | start-up, single instance, `--snapshot`, `--autostart` |
| `Board` | `Board.cs` | the project list, rescans, the folder watcher |
| `Projects` | `Projects.cs` | finding projects, reading `catalyzer.json`, reading git |
| `ProjectCard` | `ProjectCard.cs` | one card: header, git line, activity, badges, buttons |
| `HubWindow` (partial: `.Settings` `.Work` `.Feed` `.Notes` `.GitHub` `.NewProject` `.Welcome` `.DevSpace` `.Dialog` `.Lab` `.LabV2` `.Cabinet` `.Atlas`) | `HubWindow*.cs` | the window and everything on it |
| `AtlasIndex` | `Atlas/AtlasIndex.cs` | Atlas home: scan every home (never opens cloud-only files), find by name and note text, storage health, possible duplicates (size + first/last 64 KB) |
| `Notes` | `Notes.cs` | reading and editing `docs/NOTES.md`, and syncing it (NOTES.md only) |
| `NotesCache` | `NotesCache.cs` | the notes backups: snapshot each new version, cap the size, purge projects that left |
| `Repo` | `Repo.cs` | whole-repo git: where it stands (`State`, `Kind`, block reasons), and safe `Pull` / `Push` / `CommitFiles` |
| `HubWindow.Git` | `HubWindow.Git.cs` | the GIT chip, the git drawer, FETCH ALL, Visual Studio on Git Changes |
| `HubWindow.Apps` | `HubWindow.Apps.cs` | UPDATE / INSTALL on each app's card: repo `<Version>` vs installed exe, runs the app's `tools\install.ps1` hidden |
| `HubWindow.Update` | `HubWindow.Update.cs` | the UPDATE chip: repo version vs running version, runs `tools\install.ps1 -Log` hidden |
| `GitHub` | `GitHub.cs` | GitHub REST (repos, create, `Has`, retire) and hidden git for clone / push |
| `LabTypes` | `Lab/LabTypes.cs` | the project types (= flat category folders) and their starter folders; name rules, ids (slugs) |
| `LabManifest` | `Lab/LabManifest.cs` | Atlas's keys in a repo's `catalyzer.json` (id, type, code): edit atomically keeping other keys |
| `OneDrive` | `Lab/OneDrive.cs` | MSAL sign-in, Graph item by path (is the Lab folder in the cloud), local ↔ OneDrive paths |
| `LabCreate`, `LabRoot` | `Lab/LabCreate.cs` | a new code project without UI: checks, templates, first commit, GitHub if asked; `LabRoot` = the Lab folder's place in OneDrive |
| `LabV2` | `Lab/LabV2.cs` | The Lab: layout (`Ensure`), the `_Catalyzer\catalyzer.json` marker, `Scan` of Projects\, `AddRepo`, `NewProject`, `Zip`, `BreakGitHub`, `Get`, `ScrappedSize` |
| `Vault` | `Lab/Vault.cs` | a code project's history as one git bundle in its `_Catalyzer` folder (`BackupTo`: verified, swapped in atomically, skipped when refs haven't moved, refused when the bundle has commits this repo lacks), monthly copies, doc copies, `Restore`; the bundle as the `vault` git remote (`AttachBundle`, `AdoptBundle`, `Track`, `Push`, `Get`) |
| `LabSettings` | `Lab/LabSettings.cs` | The Lab's one setting (new code projects on GitHub or not), tolerant JSON |
| `Locations` | `Cabinet/Locations.cs` | where Ideas, Notes, Lists and The Warehouse are (`od:` OneDrive-relative or absolute; defaults next to The Lab) |
| `CabinetFiles` | `Cabinet/CabinetFiles.cs` | one .md per idea / note: YAML header, atomic write + read-back, safe and free names, `List` of a folder, `Backup` (one checked zip into `⧌ Backups`) |
| `Marks` | `Cabinet/Marks.cs` | folder marks (`⌬` `↑` `↓` `▤` `⧌`, from Settings; old marks, bracketed or not, stay skipped) and `Skip` (also `_` and `.`), used by The Lab and the Warehouse |
| `GoogleTasks` | `Cabinet/GoogleTasks.cs` | OAuth for installed apps (loopback + PKCE, refresh token DPAPI-encrypted in `%LOCALAPPDATA%\Atlas\google.token`), lists, tasks, complete; `Import` (save, read back, then complete; dedup by task id) |
| `Titles` | `Cabinet/Titles.cs` | the title rule (`Clean`: 1–4 words, ≤ 30 characters), the prompt, `Name` through any `IChatClient` (Microsoft.Extensions.AI), `Fallback` |
| `Lists` | `Cabinet/Lists.cs` | lists (.md checkboxes) and columnar lists (RFC 4180 CSV, UTF-8 with BOM, style file keyed by header), `All` (sub-folders as groups), `RepairStyles`, atomic read-back writes |
| `Sheets` | `Data/Sheets.cs` | **shared** column-data model for any module: CSV + style or .xlsx (ClosedXML): open (values, formulas, styles), `SetCell` / `AddRow` (formulas carried down) / `DeleteRow`, backup before the first .xlsx change, read-only when parts would be lost, `ExportXlsx` |
| `SheetView` | `Data/SheetView.cs` | **shared** Nexus-styled table view of a sheet tab; the host decides what clicks do |
| `HubWindow.Lists` | `HubWindow.Lists.cs` | FILE CABINET → LISTS: the overview, a list's editor, the table view, new list / columnar list |
| `Rotation` | `Cabinet/Rotation.cs` | the grandfather–father–son rotation (pure): `Plan` (kept with the reason, removed), `Due`, the size limit, Aaron's defaults |
| `Backups` | `Cabinet/Backups.cs` | the sources (writing, history, projects, warehouse), checked zips (`Zip`), `RunDue` (due + changed), `CleanUp` (preview or apply), the shared state file |
| `HubWindow.Backups` | `HubWindow.Backups.cs` | the hourly check, Settings → Backups, the clean-up preview |
| `LocalAi` | `Cabinet/LocalAi.cs` | Ollama on 127.0.0.1 as an `IChatClient` (thinking off), `Check`, `SetUp` (winget install, start, pull with progress) |
| `HubWindow.Cabinet` | `HubWindow.Cabinet.cs` | the FILE CABINET and WAREHOUSE panes, NEW IDEA / NOTE, FROM GOOGLE TASKS, Settings → locations and Google Tasks |
| `HubWindow.Lab` | `HubWindow.Lab.cs` | OneDrive sign-in, choosing the Lab folder, the LAB button, Settings → The Lab's setup, the welcome's step 3 |
| `HubWindow.UpdateTray` | `HubWindow.UpdateTray.cs` | updates in the tray: `PendingUpdates` (installed apps whose repo version is newer, then Atlas), the dot icon, the notice, UPDATE ALL (apps, then Atlas via `AfterInstall`) |
| `HubWindow.LabV2` | `HubWindow.LabV2.cs` | the LAB / CODE tabs and filter, the LAB chip and menu, Add to The Lab, Break the GitHub link, GET, `AutoSync` |
| `HubWindow.AddProject` | `HubWindow.AddProject.cs` | ADD PROJECT: the one dialog for every type; the required TYPE tag; SOFTWARE runs `LabCreate` + `LabV2.AddRepo` + the hand-off, the rest `LabV2.NewProject` |
| `HubWindow.Orb`, `PowerOrb`, `TextMenus` | `HubWindow.Orb.cs` | the logo's right-click: title glitch, reactor burst, the oval power orb (POWER OFF, TRAY, RESTART); text boxes' right-click as a `CzMenu` in every window |
| `ActivityIndex`, `ActivityData`, `Selection` | `Activity.cs` | a project's year per day (commits yours / all, files, notes, syncs), cached 15 min; the selection rules (one, many, group) |
| `Deck`, `RegionFrame`, `MicroRuler`, `SegmentSplit`, `PipRow`, `LevelBar`, `PillRail`, `MosaicHandle`, `MiniChip`, `ActivityMatrix` | `Deck.cs` | the deck's drawn pieces and the matrix (grid, strata, comb) |
| `HubWindow.Deck` | `HubWindow.Deck.cs` | BuildTabBar's panels wrapped into regions; top rows on the card grid (`ArrangeTop` from `Fit`'s columns) or a side bar |
| `HubWindow.Dock` | `HubWindow.Dock.cs` | 2.28: `Compose` builds the stage inside-out (centre → nav → info pane); `Wrap` + `PaneSplit` (resize); `DockButton` |
| `Query`, `Fuzzy`, `Catalog`, `Finder`, `TextCache` | `Find/Finder.cs` | 2.28 search: syntax, fuzzy scoring, the file catalogue (no file opened), parallel text search |
| `WinIndex`, `ShellThumb` | `Find/WinIndex.cs` | the Windows Search index over OLE DB (tags, PDF/Office words); shell thumbnails on one STA thread |
| `HubWindow.Find` | `HubWindow.Find.cs` | SEARCH EVERYTHING: the results layer, sections, ADVANCED |
| `HubWindow.SettingsTabs`, `Storage`, `HoloRing`, `MonthBars`, `CzSlider` | `HubWindow.SettingsTabs.cs`, `Storage.cs`, `Meters.cs` | 2.28 the Settings window: tab rail, GRAPHICS sizes, LOCATIONS cards, SEARCH, BACKUP & CACHE |
| `LatticeDoc` | `plugins/Atlas.Nexus/LatticeDoc.cs` | CSVs and workbooks inside Atlas through the kit's `LatticeView` (registered after Glyph, so it wins for tables); pop-out = the Lattice app, else the kit's `LatticeWindow` in Atlas's process |
| `HubWindow.InfoPane`, `SelectRim` | `HubWindow.InfoPane.cs` | selection from card clicks, the pane (who, metrics, matrix, share), docking, GitHub's calendar, the rim adorner |
| `Tune` | `Tune.cs` | the header's size sliders (UI zooms `_root`, CRD scales `_cards`; `Fit` measures in card units) |
| `PluginHost` | `Plugins.cs` | loads plugins, implements `IAtlasHost` |
| `ThemeService`, `Cz` | `Theme.cs`, `Controls.cs` | theme roles as `Cz*` resources; the drawn controls (Glass, CzButton, Chip, CzMenu…) |
| `Prefs`, `Log` | `Prefs.cs` | settings.json; the log (rolls at 1 MB) |
| `LinkPlugin`, `Link` | `plugins/Atlas.Link/LinkPlugin.cs` | the link: mailbox, queue, runner, feed |
| `HelpersPlugin` | `plugins/Atlas.Helpers/HelpersPlugin.cs` | helpers: start, stop, restart, logs, trust |

## How the main flows work
### Start-up
1. `App.Main` keeps one copy running (a second start brings the first back, even from the tray), then `Boot`:
   theme service → `Board` → `PluginHost.LoadAll` → `HubWindow` → rescan.
2. `Board.Rescan` → `Projects.Scan` finds the repos; `Projects.Read` reads each `catalyzer.json`; `Projects.LoadGit`
   reads git in the background.
3. `HubWindow.BuildCards` makes a `ProjectCard` per project; plugins add buttons, badges, themes and work.

### Notes
1. `HubWindow.InitNotes` registers the `notes` and `notes-sync` badges; `NotesBadge` counts notes, cached by file
   time.
2. `OpenNotes` loads `Notes` and draws the list. Enter → `Notes.Add` (top of `## Notes`, stamped
   `yyyy-MM-dd HH:mm`).
3. `Notes.Sync` commits NOTES.md alone, then runs the repo's one sync (`Repo.SyncNow`, below): a Lab repo brings
   in OneDrive and GitHub's extras and saves to OneDrive, then GitHub; a GitHub repo pulls and pushes; a local repo
   just commits. `PullIfSafe` (opening the notes) is the same sync without sending. Triggered by the SYNC chip, the
   drawer, and auto-sync 60 s after the last edit.
4. **WIPE + SYNC:** confirm → `PullIfSafe` → backup → `Notes.Wipe` (keeps the intro, empties the notes) → `Sync`.
5. A `FileSystemWatcher` per `docs\` folder refreshes the chip and drawer when anything changes the file, and
   `NotesCache.Snapshot` saves the new version.

### Git on the card
1. `Board.GitLoaded` (after every `Projects.LoadGit`) → `RefreshRepo` → `Repo.Read`: `status --porcelain=v1 -b -z`,
   in-progress markers (`MERGE_HEAD`, `rebase-*`…), `index.lock`, unfinished link requests, `FETCH_HEAD`'s time,
   incoming / outgoing logs, risky-file flags. `Finish` turns that into one `Kind`, a one-line `Why`, and
   `CanPull` / `CanPush` / `CanCommit` with the reason when they're off.
2. `GitBadge` draws the chip; `GitGo` does the one sensible thing for its `Kind`.
3. `Repo.Pull` re-reads with a fetch and refuses unless `CanPull`, then `merge --ff-only @{u}`. `Repo.Push` re-reads
   with a fetch, refuses unless `CanPush`, then `push` (or, for a new branch, `ls-remote` first and `push -u` only if
   GitHub has no branch by that name). `Repo.CommitFiles` does `add -A` and `commit` with `--pathspec-from-file`, so
   only the ticked files go in.
4. Every action runs through `RunGit` (one at a time per repo, blocked while notes sync), then re-reads the repo,
   git and notes state.
5. A 15-minute timer and FETCH ALL fetch every repo, three at a time.

### ADD PROJECT → SOFTWARE
1. The dialog fills a `LabCreate.Plan` (name, one line, GitHub or not).
2. `LabCreate.Run`: `CheckLocal` (name, folder free, principles) and `CheckRemote` (GitHub `Has`, only if GitHub is
   on). Nothing is made until all pass.
3. `Scaffold` copies the templates; `LabManifest.Set` writes `id`, `type`, `code`. `git init`, first commit; GitHub
   `Create` (private by default) and push if asked.
4. *Add to The Lab* switched on: `LabV2.AddRepo` (below). Then the Claude hand-off.

### Add to The Lab, and sync
1. `LabV2.AddRepo` makes `<Lab>\Projects\Software\<repo>` (refused when a folder by that name holds something
   else), its starter folders, `_Catalyzer\catalyzer.json` and a README.
2. `Vault.AdoptBundle`: the `vault` remote points at `_Catalyzer\<Name>.bundle`, `BackupTo` writes it (with doc
   copies), `fetch vault`, and the branch's upstream becomes `vault/<branch>`. GitHub (`origin`) stays.
3. `Repo.Read`: a repo with a `vault` remote is a Lab repo whatever its branch tracks; ahead / behind are measured
   against `vault/<branch>`, and `MirrorBehind` counts what GitHub (any other remote) has on top.
   **`Repo.SyncNow` is the one sync (2.10.0):** fetch all; bring in OneDrive (or GitHub for a GitHub-only repo),
   then on a Lab repo GitHub's extras: fast-forward, or a clean merge; the same lines changed on both sides aborts the
   merge and stops with nothing touched. Then send: a Lab repo `Vault.Push` (its stale-PC guard still refuses to drop
   anything), then each GitHub remote that lacks it (a branch GitHub never had only on PUSH); a GitHub repo `git
   push`. PULL, PUSH, the chip and COMMIT + PUSH all go through it.
4. `AutoSync` runs after each read of **every** repo with a remote: anything new on either side → `SyncNow`. Never
   while git or a chat (the link) is busy; one try per repo per 5 minutes.
5. Another PC: `LabV2Source` lists a code project whose repo isn't in the source folder as a Lab card; GET =
   `Vault.Get` (clone the bundle, rename `origin` to `vault`, track it).

### Updating Atlas
`CheckUpdate` (whenever the Atlas repo is re-read) compares `<Version>` in `src/Atlas/Atlas.csproj` with
the running assembly. UPDATE runs `tools\install.ps1 -Log %LOCALAPPDATA%\Atlas\update.log` hidden: it builds
into `_devSpace\publish` first, then closes Atlas, copies on top, and starts the new copy (or the old one again
if a later step failed). If the script exits while this copy still runs, the build failed and the chip says so.

### LINK
1. `LinkPlugin.Toggle` → `Link.Activate` prepares `.catalyzer\link\` (`.gitignore`, `README.md`, `run.sh`, `STATUS`),
   sets aside old requests, starts a 750 ms poll and a 15 s heartbeat.
2. A chat runs `run.sh '<PowerShell>'`, which writes `in\<id>.ps1`.
3. `Link.Tick` → `PickUp` moves it to `out\` (adding the BOM PowerShell 5.1 needs), reads its options, queues it.
   Requests tracked by git are refused.
4. `Link.Launch` starts the hidden runner in the kill-on-close job; it writes `out\<id>.log` and `.done`.
5. `Tail` streams the log into the card's feed.

### Closing with work running
`HubWindow.InitWork` → `Closing`: if `PluginHost.Running > 0`, `Prefs.CloseWithWork` decides: `Prompt`, `ToTray` or
`Exit` (stops everything).

## Data
```
source\repos\*  --scan-->  Project (+ catalyzer.json)  --git.exe-->  GitState  -->  ProjectCard
      | docs\NOTES.md  <--Notes-->  notes drawer --SYNC--> git commit/pull/push      | badges (notes, link, helpers)
      |        \--watcher--> NotesCache --> %LOCALAPPDATA%\Atlas\notes-cache\<project>\
      | .catalyzer\link\in\*.ps1  --LinkPlugin-->  powershell (hidden, job)  --> out\*.log/.done --> feed
plugins\*\*.dll  --PluginHost-->  themes · actions · badges · sources · background work · feeds
```
Where each store lives is in [SUMMARY → Where its data lives](SUMMARY.md#where-its-data-lives).

## Decisions and patterns
- **Repos are the source of truth; Atlas keeps no database.** Everything it shows is read from the folder,
  git and `catalyzer.json`, so a chat and Atlas always agree.
- **The link is a file mailbox, not a server.** Nothing listens on a port; a chat already sees the repo folder, so
  that's the channel. Requests that arrived with a pull or clone (tracked by git) are refused.
- **Notes sync touches NOTES.md only.** It never pushes a chat's unpushed work and never pulls code; anything else
  is left for the project's chat.
- **Nothing runs from a cloned repo until Aaron says so.** A helper's `auto` works only after a first manual start
  (`trusted.json`).
- **Git: one sync, nothing to think about** (Aaron, 2026-12-05). Local only = commit; GitHub only = pull + push; in
  The Lab = OneDrive is the source of truth and GitHub mirrors (whatever lands on GitHub first is folded in). Clean
  merges happen by themselves; never a force, never rewritten history. Only the same lines changed on both sides, a
  merge or rebase in progress, a detached HEAD or a deleted branch stop it (Visual Studio's Git window or a chat).
- **Every git action re-reads first.** The chip can be minutes old; `Pull` and `Push` fetch and re-check before they
  touch anything, so a stale button can't do something unsafe.
- **Updates build before they close.** A broken build never takes Atlas (or any app) away. The same install
  contract (principles 07) covers every app, so one chip and one code path update all of them; installs run as their
  own process, outside Atlas's job, so they survive Atlas restarting.
- **The project folder carries everything.** Marker, history bundle, doc copies and zips sit in the project's own
  `_Catalyzer` folder, so a project folder copied by hand is still a whole project. The board learns The Lab from one
  scan of `Projects\` per rescan (`LabV2Source`), cached for the chips and tabs. A code project is linked to its repo
  by the repo's folder name (`repo` in the marker), the same on every PC; Atlas keeps no index or database.
- **Nothing enters The Lab on its own.** No bulk import, no backup of every repo, no folder watcher that moves things:
  a repo or project goes in only when Aaron adds or makes it (spec rule 1).
- **The vault is a git remote.** git fetches straight from a bundle file, so a Lab repo's `vault` remote points at its
  bundle and its branch tracks `vault/<branch>`: `Repo` keeps one model (ahead / behind / pull / diverged) for OneDrive
  and GitHub alike, and only PUSH differs. A bundle is one finished file, so OneDrive syncs it safely; git's live files
  never enter OneDrive. It's built in %TEMP%, verified, then moved over the old one, and never replaced by a history
  that's missing any of its heads (`Vault.Missing`): two PCs share one file, and a stale PC must not erase the
  other's work. A plain `git push` can't write a bundle, so chats push to GitHub only and Atlas saves to OneDrive
  (principles 05 rule 11). Known gaps: the remote URL is a path on this PC, so a Lab folder moved by hand breaks it
  until it's added again; OneDrive may still be downloading the other PC's newest bundle (a push then waits).
- **The Lab folder is a synced folder.** Settings store it relative to the OneDrive root, so it works on any PC; the
  local root comes from the OneDrive client's registry entry. Atlas works in the synced copy; sign-in only checks
  the folder is in the cloud.
- **Tokens never touch settings or logs.** MSAL's cache is DPAPI-encrypted per Windows user; settings keep only the
  account name for display.
- **Never delete for the user.** GitHub actions don't delete; `_devSpace` cleanup lists first and recycles; `_Scrapped` only suggests a clean-up.
- **The SDK is add-only.** `Api.Version` goes up when something arrives; nothing is renamed or removed, and plugins
  declare a `MinApi`.
- **No colour literals.** UI asks for roles (`CzAccentBrush`, `Tone.Ok`); themes fill them.

## Where to change things
- **Atlas home** (find, browse, storage health): `HubWindow.Atlas.cs`; the homes it covers are `AtlasHomes()`.
- **A document open inside Atlas:** `HubWindow.Doc.cs` (`OpenDoc`, the ATLAS / OUTSIDE chip); the editor comes from a
  plugin through SDK API 7 (`AddDocEditor`, `IDocEditor`; the Nexus plugin's `GlyphDoc`). CODEX → FILES:
  `HubWindow.CodexFiles.cs`.
- **Groups:** `Lab/LabGroups.cs` (folders, ids in each project's marker, zipped removal, retention); UI
  `HubWindow.Groups.cs`. **Remote Inbox:** `Lab/RemoteInbox.cs` (ls-remote, atomic claim, add, discard/undo, setup);
  UI `HubWindow.Remote.cs` (checks every 3 min).
- **The look:** themes in `Theme.cs`, drawn controls in `Controls.cs`.
- **A setting:** `Prefs.cs` (data) + `HubWindow.Settings.cs` (its row).
- **A card button:** a project's own go in its `catalyzer.json`; global ones in a plugin's `AddAction`.
- **A new plugin:** copy `plugins/Atlas.Helpers`; see [design/PLUGINS.md](design/PLUGINS.md).
- **What a chat reads about the link:** `plugins/Atlas.Link/Assets/README.md` (written into every linked repo).

## Outside connections
- **GitHub:** git remotes and REST, with Aaron's credentials from Git Credential Manager.
- **OneDrive:** Microsoft Graph (`Files.ReadWrite`, `User.Read`, delegated) through the Azure app registration
  "The Lab" (a public client id in `OneDrive.DefaultClientId`; Settings can override it as `oneDriveClientId`).
- **Nexus:** the settings bus and theme, through NexusPlugin only.
- **Claude chats:** through the repo folder: `.catalyzer\link`, `docs\NOTES.md`, `principles/`.

## File browsers (SDK API 8)

A plugin can add a file browser with `IAtlasHost.AddFileBrowser(plugin, FileBrowserProvider)`; `PluginHost.Browser` is the newest. `IFileBrowser` exposes `View`, `Navigate`, `SetPlaces` (with a section title, "ATLAS"), `Back` / `Forward`, `Opens` (label per file), `Menu` (extra right-click items), `SetLook` and the events Opened/Navigated/Notice. The app never references Nexus: the Atlas.Nexus plugin wraps Nexus.Kit's `NxFileBrowser` (NexusBrowser.cs). `DocEditorProvider.PopOut` (API 8) opens a file in the editor's own window (Glyph). CODEX → FILES (HubWindow.Documents.cs; Atlas's own list without the plugin) hosts the browser in a layer under the doc layer, so an opened document covers it.

## Story Weaver (2.29)
- `Weaver/Mythos.cs` — the model: `Kind`, `Schema` (folders, fields, default sections), `Entry` (front matter in
  order, lead, `## sections`), `Mythos` (load, parse/format, atomic save, rename with references, links/backlinks,
  edges, the story's order). `Weaver/Moirai.cs` — `WeaverConfig` (weaver.json) and the generators: one HTTP client
  for Ollama's `/api/chat` and OpenAI-compatible `/chat/completions`, canon builder, prompts, `ApplyPersona`.
  `Weaver/Names.cs` — offline names. `Weaver/WeaverParts.cs` — the controls (Nebula, EntryCard, WSlider, Radar,
  TensionLine, ChronosView, WebMatrix, Loom, WText). `Weaver/Astrolabe.cs` + `Weaver/web/` — the sky.
- `HubWindow.Weaver.cs` (shell, rail, routing, saving as you go, cosmos, atrium, kinds, bible, astrolabe),
  `HubWindow.WeaverEntry.cs` (an entry: fields, sections, threads, the generators' flows and settings),
  `HubWindow.WeaverViews.cs` (chronos, scaenae, syndesmos). The layer sits in `_center` under the document layer, so
  a table or note opened from it shows on top; the info pane steps aside while it's open.
- **Glyph everywhere** without referencing Nexus: SDK API 9 `IDocText` (an editor that takes loose text). The
  Nexus plugin's `GlyphText` implements it; `WText` uses it, or falls back to a plain text box with no plugin.
- **The sky** is three.js r170 bundled with esbuild into one script (`astrolabe.src.js` → `astrolabe.bundle.js`),
  embedded in Atlas.exe and extracted to `%LOCALAPPDATA%\Atlas\astrolabe\<version>`, served by WebView2's virtual
  host `astrolabe.atlas` (no network). Atlas posts the world as JSON; the page posts back `open` and `layout`.

## The Codex's items (2.16)

`HubWindow.Codex.cs`. `Prefs.CodexFolder` (stored like places: `od:` inside OneDrive), `CodexAuto`, `CodexExtra`. `PlacePath` is the one place that resolves Ideas / Notes / Lists / Files: in "as is" mode they are the Codex folder's folders by name (`CodexChild`, marks ignored) and Files is the Codex folder; by hand they come from `Places`, Files defaulting to the Codex folder. `CodexItems()` feeds FILES's cards and the browser's ATLAS rail. IFileBrowser (API 8) also has `SetRail`, `RailCollapsed`/`RailToggled`, `Home`, `CanBack`, `AddMenu`/`RemoveMenu` (Atlas adds "atlas": Open in Atlas / a Glyph window, Open in Atlas for anything in a Lab project, Add to the Codex).

## The Atlas agent and GitHub cleanup (2.17)

- `Agent.cs`: `Atlas.exe --agent` (Main hands off before any WPF starts). Mutex `Local\Atlas.Agent` (one per user), stop event `Local\Atlas.AgentStop` (the app's STOP IT and install.ps1 set it; the agent finishes its tick and exits). HKCU Run value `Atlas.Agent` = start at sign-in. Each tick: `Prefs.Reload()`, `RemoteInbox.Look`, `PruneDiscarded`, and with `Prefs.RemoteAutoAdd` `Agent.AutoAdd` (the same `RemoteInbox.Add` as ADD TO LAB, plan from the entry + `LabSettings`). It writes only `%LOCALAPPDATA%\Atlas\agent.json` (pid, at, waiting, added[], addedCount, error) and `agent-log.txt`; the app's `AgentNews` turns new `addedCount` into a toast + rescan. Without an agent, the app's 3-minute inbox check calls `AutoAdd` itself (`StandInAutoAdd`); the inbox's atomic claim keeps it to one adder. GCM_INTERACTIVE=never in the agent: no sign-in windows from background work.
- `LabSettings`: `SoftwareOnGitHub`, `PhoneOnGitHub`, `PrivateRepos`, `OnDecommission` (ask / delete / archive / never), `GitHubSetupDone`. `HubWindow.GitHubLab.cs`: the first-sign-in slide-up (`GitHub.SignedIn` event, or `GitHub.SignedInQuiet()` 25 s after start), Settings → GitHub, PUBLISH THE REST (`PublishCore`, shared with PUBLISH).
- `HubWindow.Decommission.cs` + `Lab/GitHubCleanup.cs`: sync → `MoveToScrapped` (same path under _Scrapped; the local repo's vault remote follows the bundle) → `GitHub.Archive` → delete per `OnDecommission` only if `BackupHasEverything(bundle, remote)` (a temp bare repo fetches the bundle; every refs/heads and refs/tags SHA from `ls-remote` must exist in it) → `GitHub.DeleteWith(full, token)` with the delete_repo token from `GitHubKeys` (Credential Manager, generic `Atlas/GitHub delete`), then the local `origin` is removed.
- `Dialog(...)` is a slide-up (bottom-anchored, lit top edge, rises in and sinks out); everything that used it (NEW PROJECT, PUBLISH, inbox ADD, groups, the update prompt) changed with it.
