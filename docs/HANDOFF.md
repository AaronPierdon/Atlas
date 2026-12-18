# HANDOFF — Atlas

The baton between chats, and Claude's working list. Short and current: each chat rewrites *Last session* and keeps
the lists true. History is in git, not here.

## Last session — 2026-12-18 (3): RENAME… for Lab projects (Atlas 2.30.0)
- Aaron (07:10): "add the ability to quickly rename lab projects… do it for me programmatically". R76 part 1 built:
  a Lab project card's menu has **Rename…** (title + Lab folder). `Lab/LabRename.cs` (no UI, tested): checks first
  (empty, control characters, > 80 characters, a folder clash: nothing touched), then the Lab folder (the folder name is
  the title made safe: `Symbion: X` → `Symbion- X`; a case-only change steps through a temp name), the history file
  (`<name>.bundle` follows the name), the marker's `name`, the repo's catalyzer.json `name` (other keys kept; refused
  if it has comments), and the vault remote (`Vault.Follow`). The id never changes. Settings keyed by folder (order,
  hidden, extra, card colours) follow (`MoveFolderPrefs`). Dialog: `HubWindow.LabRename.cs`, with a live preview.
- Not in it (R76's later parts): the source folder, GitHub, the code. Tests: LabRenameTests (3).
- Used by hand the same morning: Literature › Eternia + Symbion Temp → **Symbion**; Software › GalacticLegacy →
  **Symbion** (Symbion.bundle; the repo folder stays GalacticLegacy). Not snapshotted (menu item + dialog only).

## Earlier — 2026-12-18 (2): Story Weaver's GUIDE and tips (Atlas 2.29.1)
- Aaron: a legend / how-to button, hover tips on every text box and label, a quality pass.
- GUIDE in the Weaver's header (F1, or click the crest; shows itself once on first open): HOW TO in six steps, THE
  PANES (click one to go), THE WORDS (every Latin/Greek name), AN ENTRY's anatomy, KEYS & MOUSE, GRAPHICS.
  `HubWindow.WeaverGuide.cs` holds the words; the same text feeds the tips (`WvTip`: 450 ms in, 20 s to read).
- Tips on the rail, page titles, counters, cards, every field label and editor (`WvFieldHelp`), every section box
  (`WvSectionHelp`; slower on the writing area), threads, generators, timeline, scene cards, tension lines, matrix.
- Quality: a hovered star that isn't drawn can't crash CHRONOS; the nebula/crest/timeline clocks wake again when
  the graphics level goes back to FULL; the list filter resets per page; an entry changed on disk while open isn't
  overwritten unseen (warns once; RELOAD or save again); snapshots never use up the first-time guide.

## Earlier — 2026-12-18: STORY WEAVER (Atlas 2.29.0, SDK API 9, Nexus plugin 1.4.0)
Aaron (04:34, then away): build "Story Weaver" in Atlas, polished, a cool place to write, Glyph in every text box,
free-model generators with settings, a 3D eye-candy star map, Greek/Latin/sci-fi names; Catalyzer/Glyph look,
simple on low-end PCs. Built in full (SUMMARY → Story Weaver; contract `docs/design/WEAVER.md`):
- Mythos files per Literature project; rail ATRIUM · PERSONAE · ORDINES · LOCI · RELICS · CHRONOS · SCAENAE ·
  SYNDESMOS · ASTROLABE · SCRIPTA · MYTHOS · COSMOS; entry editor (fields in panels, radar, bonds, sections as Glyph
  pages, threads); Moirai DEMIURGE / CHORUS / MUSE / ONOMASTES with per-generator settings (Ollama or
  OpenAI-compatible; key in `WeaverKey`); the Astrolabe (three.js in WebView2, GALAXY / CHRONOS / WEB).
- SDK API 9 `IDocText`; Nexus plugin `GlyphText` (compact: the page's tool bar shows only while writing).
- **Eternia seeded** as the first world (R70): 88 entries from the OneNote notebook, the series summary, the SAR
  docs, Story Scraps and the Stranger Beings (pictures downscaled into `Mythos\Images`). Aaron's prose "The sand was
  black" is the draft of scene *The Black Sand*. Conflicts in the notes are listed in *Scripta → Open Questions*
  (Jakk/Jack/Amos, Moar/Mator, Omitron/Omicron, Som). Book titles are working titles.
- Snapshots: `--scenes weaver` (a sample world in %TEMP%), `weaver-world` (ATLAS_WEAVE_DIR). Tests 166 (WeaverTests).
- **Not installed** (installing restarts Atlas). The Astrolabe was checked in Chrome (RenderTargetBitmap can't see
  WebView2); look at it on the PC once installed.
- Next ideas (ROADMAP W): drag a star to pin it; per-scene word goals; a "story so far" Muse summary per book; the
  Chorus speaking a scene line by line; export the bible as a Doc/PDF; Codex ideas tagged `became: <world>` shown in
  the Atrium.

## Earlier — 2026-12-13 (2): 2.28.1, readiness check for Monday
- Search's PDF / Office words never worked: Windows Search's SQL has no `IN` (every query failed, logged as
  "windows index: One or more errors"). Now an OR chain; checked against the real index.
- Readiness check (log, version, autostart): installed Atlas was still 2.26.0; Atlas is not in Windows' Run key
  (Settings → General → Run at Windows start was off); MAW_Android's fetch fails hourly: one of its remotes points
  at a path from an old Claude session (`...sessions/rcw-.../mnt/MAW_Android/_staging/phone.bundle`). Reported to
  Aaron; MAW_Android not touched.

## Last session — 2026-12-13: search, docking, the Settings window (Atlas 2.28.0)
Aaron's list (2026-12-13), all built:
- **Tray:** a left click always opens Atlas (an update waiting used to make it open the menu); restore + a moment
  on top so Windows really brings it forward. Updates are in the right-click menu.
- **The deck sits on the card grid:** `Fit` publishes the columns, `ArrangeTop` puts region edges on card edges
  (NAV · FILTER · TOOLS in a row; NAV · TOOLS over FILTER when narrower; stacked in one column).
- **Docking** (`HubWindow.Dock.cs`): nav top / left / right / off, info pane bottom / top / left / right / off, both
  may share a side (nav innermost). The stage is built inside-out (`Compose`/`Wrap`); `PaneSplit` resizes (sizes in
  Prefs; double-click = usual size). `DockButton`s in the header replace FLIP (a little window, panel lit on its side;
  right-click picks).
- **SEARCH EVERYTHING** (`Find/Finder.cs`, `Find/WinIndex.cs`, `HubWindow.Find.cs`): Enter in the header box (typing
  still filters cards). Projects; names (fuzzy, folders too); words inside docs (code folded per project); PDF /
  Office words and tags (System.Keywords) from the Windows index, with shell thumbnails (cache-only for cloud
  files). Syntax AND / OR / -x / "phrase" / tag: / ext: / in:; ADVANCED boxes, places, options. The catalogue
  skips bin/obj/.git/node_modules and any *devSpace folder (Aaron's 200 GB game assets). Never opens a cloud-only
  file. Tested on the real machine: 19.5k entries, 4.7k files read in ~0.5 s, 360 tagged Warehouse hits for "moss".
- **The Settings window** (`HubWindow.SettingsTabs.cs`): the drawer became a large panel with a tab rail: GENERAL,
  GRAPHICS (UI / CARD size sliders, visuals, theme), LOCATIONS (each place as a card), LAB & GITHUB, SEARCH, BACKUP
  & CACHE (`HoloRing` meters, `MonthBars`, caches with CLEAR, backups per kind with RETIRE OLDER THAN → Recycle
  Bin, never the newest copy; settings copies: auto at start, SAVE AS, RESTORE → restart), CONNECTIONS, PLUGINS,
  ABOUT. `OpenSettings(tab)`. Inside the window, so the UI slider scales it.
- `--snapshot dir --scenes widths,dock,find,settings` renders single scenes (`HubWindow.Scenes.cs`).
- Tests 160 (FindTests, StorageTests). **Not installed.**
- Decided (2026-12-13): `_devSpace` keeps its name. Aaron asked about ⌬ (the app-data mark), then kept principles 07's
  rule: inside repos folders stay plain `_` names (game engines and build tools break on spaces and non-ASCII paths).

## Earlier — 2026-12-12 (5): Excel in Lattice, installs that can't start say why (Atlas 2.27.0)
- Aaron's Nexus UPDATE failed (exit 1) and Atlas pointed at yesterday's log: Nexus's `install.ps1` didn't parse (fixed
  in Nexus 4b617b7). Now `RunInstall` writes its own first line into the log, and when a failed install never wrote to
  it, runs Windows PowerShell's parser on the script and says the line and the error ("install didn't start").
- `LatticeDoc` handles .xlsx / .xlsm read only (kit 1.8.0): FILES and documents open them in Lattice; LISTS keeps
  Atlas's own Excel view (it edits values and keeps formulas).
- **Not installed.**

## Earlier — 2026-12-12 (4): Lattice inside Atlas (Atlas 2.26.0; Nexus 1.4.0 / kit 1.7.0)
- Aaron: CSVs need a proper, pretty viewer and editor; it became **Lattice**, Nexus's table app and a kit part (built in
  the Nexus repo with his go-ahead; its HANDOFF has the details). Here: `plugins/Atlas.Nexus/LatticeDoc.cs` (an
  `IDocEditor`, registered after Glyph), LISTS sends CSVs to it (`OpenList`), the document header's **WINDOW ↗**
  (any editor with a pop-out), snapshot `atlas-doc-csv.png`. Atlas's own grid stays for .md lists, Excel and no plugin.
- Answered Aaron: the Nexus plugin already ships Nexus.Kit inside Atlas's install, so Lattice is always there.
- **Not installed.**

## Earlier — 2026-12-12 (3): the safety pass (Atlas 2.25.1)
- Aaron: Atlas is his front end now; nothing may be deleted by mistake or go quietly out of step. Audited every delete
  and the sync paths (OneDrive bundle, GitHub mirror, fetch, notes cache, backups rotation, decommission, group
  removal, Follow). Fixed four, all tested (`SafetyTests`, 150 tests):
  1. OneDrive's history file unreadable (still syncing from the other PC, half-written) read as "nothing missing" and
     could be overwritten: now `Vault.Readable` first, a retry, then it refuses ("NOTHING WAS REPLACED").
  2. GitHub refusing the mirror push left GitHub behind for good (AutoSync only looked at OneDrive): `State.MirrorAhead`,
     the chip says GITHUB ↑n, AutoSync retries every 5 minutes.
  3. A failed fetch (expired sign-in, offline, repo gone) was ignored, so the chip could say IN STEP while GitHub had
     a chat's commits: `State.FetchFailed`, the chip says CAN'T CHECK until a fetch works, logged once an hour.
  4. Note backups were deleted the moment a project left the board (a folder deleted or moved by mistake is exactly
     when they're needed): kept 90 days (`NotesCache.Grace`, a `left.txt` mark).
  Plus: an OneDrive conflict copy (`<name>-<PC>.bundle`) holding work this PC lacks is reported in the sync's message.
- Checked and fine: the bundle swap (build, verify, then replace; stale-PC guard), backups rotation (newest and
  yearlies always kept, only its own zips), decommission (moves to _Scrapped; GitHub deleted only after the backup is
  checked to hold every branch and tag), group removal (zipped and checked first), Follow (only re-points when the old
  file is gone and the new exists), _devSpace clean-up (Recycle Bin).
- **Not installed.**

## Earlier — 2026-12-12 (2): the deck (Atlas 2.25.0, chunk S)
- Aaron's answers locked DECK.md: Grid default, selection drives only the pane, fixed side bar, a tiny YOURS | GLOBAL
  switch for commits, GitHub's calendar in the pane. Cards untouched (their redesign is next: ROADMAP chunk T).
- Built: `Activity.cs` (index + `Selection`), `Deck.cs` (drawn pieces + `ActivityMatrix`), `HubWindow.Deck.cs`
  (regions, FLIP, side bar), `HubWindow.InfoPane.cs` (selection, pane, rim adorner), `GitHub.Calendar`. Body grid is
  now rows header · deck · main · pane · footer, columns side bar · content · right pane. 146 tests (+6).
- Snapshots: `atlas-deck-*.png` (top / side × bottom / right / off; one, many, group, none). Fixed on the way: the
  level bar must leave its old region before each rebuild.
- **Not installed**: Aaron installs it (UPDATE restarts Atlas).

## Earlier — 2026-12-12: polish (Atlas 2.22.0 – 2.24.0) and the deck demos
- **Checked first:** builds clean (warnings only in Nexus.Kit), 140 tests, the runtime log clean. Fixed: the tray menu
  opened off to the side on a scaled screen; the tests wrote their temp Lab folders into the app's log (now
  `test-log.txt`, a module initializer in the tests).
- **2.22.0, Aaron's note (09:34):** right-click the logo → title glitch + reactor burst + the oval power orb
  (`HubWindow.Orb.cs`: POWER OFF, a second click when helpers run; TRAY; RESTART). Tray icon always shown; tray menu
  ends with *Power off Atlas*. `TextMenus`: text boxes in every window open a `CzMenu`, never Windows' own.
- **2.23.0:** ADD PROJECT (`HubWindow.AddProject.cs`) replaces NEW CODE PROJECT and NEW LAB PROJECT everywhere; the
  TYPE tag is required (warn until picked); SOFTWARE runs the code flow inline. CODIFIER → SOFTWARE on screen.
- **2.24.0:** `Tune.cs`, the header's UI and CRD size sliders (MAWP's look); dialogs size in UI units; the header's
  stats drop from the right when tight.
- **Demos + requirements:** the Claude canvas *Atlas deck redesign demos* (the deck with regions / flip / selection /
  info pane, the accent kit, the activity matrix three ways) and `docs/design/DECK.md`; ROADMAP chunk S (R77–R82).
- **Not installed** (installing restarts Atlas): Aaron clicks UPDATE.

## Earlier — 2026-12-05 (2): updates in the tray, the laptop (Atlas 2.11.0 – 2.11.1)
- **Tray** (`HubWindow.UpdateTray`): a dot + notice when Atlas or an installed app has a newer repo version; click
  = UPDATE ALL (apps, then Atlas) or one. **Old clones join The Lab**: `Vault.AdoptBundle` connects a copy that's
  behind OneDrive (it used to refuse) and the sync catches it up. **Atlas is in The Lab** now (push with
  `git push origin HEAD`). Nexus 1.1.0 follows the install contract (its repo's commit). 118 tests, incl. a whole
  laptop run (old clone joins, catches up, works, REACTOR mirrors to GitHub).
- **The laptop, once** (then hands-off): OneDrive signed in, The Lab and the File Cabinet "Always keep on this
  device"; Atlas's UPDATE (its old copy still pulls its repo from GitHub) → 2.11.1; Settings → The Lab →
  `▤ Me\▤ The Lab`; right-click the Atlas, Nexus and MAWP cards → Add to The Lab (says CONNECTED); the tray then
  offers UPDATE ALL. Needs git + the .NET 10 SDK (it builds). Not done yet: it needs Aaron at the laptop.

## Earlier — 2026-12-05: one sync (Atlas 2.10.0 – 2.10.1, principles 9.7.0)
- Aaron: "I don't wanna think about git again." **One rule:** local only = commit; GitHub only = pull + push; in The
  Lab = OneDrive is the truth, GitHub a mirror, whatever reaches GitHub first folded in. `Repo.SyncNow` does it all
  (clean merges, the same lines changed on both sides stops with nothing touched, never forces); PULL / PUSH / chip /
  COMMIT + PUSH / AutoSync (now every repo with a remote) / notes SYNC all use it. A `vault` remote makes it a Lab repo
  whatever the branch tracks. R54: `Vault.Follow` re-points a repo whose Lab folder moved, on every Lab scan. 117 tests.
- **Fixed on the PC:** MAWP's vault remote still pointed at `[+] Me\The Lab\Projects\…` (renamed): re-pointed, its
  bundle verified identical. Nexus (already in The Lab) reconnected; both synced through `SyncNow`: in step. Nexus
  CLAUDE.md now says fetch first, `git push Nexus HEAD`.
- **Not installed** (installing restarts Atlas): Aaron clicks UPDATE.

## Earlier — 2026-12-03: Life in The Lab, the desktop sort (Atlas 2.9.0, principles 9.6.0)
- **Code:** a **Life** project type (one per person: NEW PROJECT offers it only while there's none, `LabV2.NewProject`
  refuses a second; starter folder Journal). The Lab's top folders may wear a mark (Aaron renamed them `▤ Projects`,
  `⌬ Catalyzer`, `⌬ Scrapped`): `LabV2.Top` / `ProjectsDir` / `ScrappedDir` use the marked one, and `Ensure` no longer
  makes plain duplicates. 108 tests. **Not installed** (installing restarts Atlas): UPDATE when ready.
- **Aaron's files (Sort to Assets on the desktop, a chat with the link):**
  - Lists (`⌬ Lists`): `Media\` one CSV per non-empty My Media.xlsx sheet (9; 6 empty ones made no files), Milkdrop
    Favorites.csv, Music.md (Music.txt word for word, to sort by hand), Fan-Made Star Trek.md (26 productions, a line
    each, Wikipedia links, tick when watched); `Music Production\VST Favorites.csv`; `Photography\Flowers to
    Photograph.md`; `Personal\Places to Update My Info.md` (done ones ticked). Originals moved to
    `⌬ Lists\⧌ Backups\Catalogs & Lists (originals, imported 2026-12-03)`.
  - Notes: `Souls I Obtained in Star Trek Online.md` (original in `⌬ Notes\⧌ Backups\Imported 2026-12-03`).
  - Playlists (525 app backups) to `Profiles & Settings\Playlists`; college coursework (350 files) to
    `Personal Documents\Civics\College Documents\University of Phoenix\Me\Coursework`.
  - **Life Force** made with NEW PROJECT's own code in `▤ Projects\Life\Life Force`; all 57 files moved in (journal
    years in its Journal). Every archive on the desktop tested clean with 7-Zip first (69).
- Left for Aaron: the empty `Projects`, `_Catalyzer`, `_Scrapped` beside the marked ones in The Lab (Atlas made
  them before 2.9.0; it never deletes), two empty folder shells in Sort to Assets, and `The Lab (Old)` (untouched).

## Earlier — 2026-12-01: Lists (Atlas 2.8.0)
- Aaron: lists (.md) and columnar lists (.csv), sub-folders as groups (no "book"), Excel kept as the format for
  workbooks with formulas, a **shared** table component for every module. Built `Cabinet/Lists.cs`,
  `Data/Sheets.cs` (ClosedXML 0.105.1), `Data/SheetView.cs`, `HubWindow.Lists.cs`; snapshots use sample lists in a
  temp folder (never Aaron's). 105 tests. Empty Notes / Lists backup zips removed.
- Open: Finances.xlsx has formulas (it stays .xlsx; Atlas shows and edits values, Excel edits formulas). Where
  My Media.xlsx and Finances.xlsx live wasn't said; nothing of Aaron's was opened.

## Earlier — 2026-12-01: move between Ideas and Notes (Atlas 2.7.0)
- `CabinetFiles.MoveTo` + the row's right-click menu (Open, Show in Explorer, Move to Ideas / Notes); 96 tests.

## Before that — 2026-12-01: scheduled backups (Atlas 2.6.0, principles 9.5.0)
- `Cabinet/Rotation.cs`, `Cabinet/Backups.cs`, `HubWindow.Backups.cs`; Settings → Backups; 95 tests.
- First pass (2026-12-01 13:18): Ideas (215 files), MAWP history (18.8 MB); MAWP project skipped (1.8 GB even
  without its 7 files over 100 MB: needs a cold backup, R47). Notes / Lists were empty (1 KB zips from before the
  empty-skip; harmless).
- Ideas vs tasks (Aaron, 13:20): the 49 tasks and 3 unsure moved to **Notes** as `category: unsorted` (header
  `was: <idea id>`; backup `Ideas 2026-12-01 1321.zip` first). Notes is the catch-all for random things, sorted by AI
  later. Ideas 161, Notes 52. Still open: the backup questions (warehouse target, clean-up on, where backups live)
  and a Tasks section.

## Before that — 2026-12-01: marks without brackets (Atlas 2.5.0, principles 9.4.0)
- `⌬` app data / attachments, `↑` exports, `↓` imports, `▤` drawer and library, `⧌` backups; Explorer's sort checked.
  On the drive: `Ideas\⧌ Backups`, `Ideas\⌬ Attachments` (links updated). Old bracketed marks still skipped.
- Watch: `▤ Me` rename (from `[+] Me`) still to do by Aaron; then repoint MAWP's `vault` remote.

## Before that — 2026-12-01: local AI titles (Atlas 2.4.0, principles 9.3.0)
- Ollama installed on REACTOR (winget, 0.40.19); models pulled for a bake-off: qwen3.5:4b, gemma3:4b, llama3.2:3b.
- `Cabinet/Titles.cs`, `Cabinet/LocalAi.cs` (an `IChatClient`), Tasks import titles with it, RETITLE (backup first;
  old title into the body; ids kept), Settings → Local AI (SET UP AI, TEST, on / off, model). 78 tests.
- 86 ideas imported from `The File Cabinet (Old)\Ideas` (txt, docx, doc, wps, png) with `source: import`, `from:`;
  attachments in `[⌬] Attachments\<id>\`. *Web-like os* `became: Nexus`.
- Watch: MAWP's Sentinel can fill the 8 GB GPU; titles still work, slower.

## Before that — 2026-12-01: folder marks in the principles (Atlas 2.3.0, principles 9.2.0)
- Aaron's set: `[▤]` drawer, `[→]` incoming, `[←]` leaving, `[⏣]` archives / backups, `[⌬]` app data / temp / dev;
  `_` stays inside repos. Principles 07 *Folder marks*; Atlas's five marks in Settings; BACK UP writes `[⏣] Archives`.
- Watch: renaming `[+] Me` (to `▤ Me`) by hand would break the Lab location and every Lab repo's `vault` remote (R54 first).

## Before that — 2026-12-01: backups and folder marks (Atlas 2.2.0)
- **Aaron's NOTES (09:35):** a `[=] Archives` for ideas, notes and lists; zip everything, attachments too, into one
  timestamped zip; the mark shouldn't be hard-coded.
- **Built:** `Cabinet/Marks.cs` (marks in Settings → FOLDER MARKS; `LabV2.Skip` uses it; renamed marks stay skipped);
  `CabinetFiles.Backup` + a BACK UP button on Ideas, Notes and Lists. 68 tests; snapshot checked.
- **Aaron's live test of 2.1.x:** Google Tasks set up and imported (127 ideas on the board).

## Earlier — 2026-11-30 (6): three homes and Google Tasks (Atlas 2.1.0, principles 9.1.0)
- **Aaron asked:** locations for Ideas, Notes, Lists, The Lab and The Warehouse (was the Media Cabinet); tabs FILE
  CABINET [IDEAS NOTES LISTS] / LAB [a sub-tab per type, Software with the in-Lab filter] / WAREHOUSE [per folder];
  Ideas and Products out of The Lab; one small .md per note; Google Tasks built in now; Lists and indexing to ROADMAP.
- **Built:** `Cabinet/Locations.cs`, `Cabinet/CabinetFiles.cs`, `Cabinet/GoogleTasks.cs`, `HubWindow.Cabinet.cs`;
  new tab bar in `HubWindow.LabV2.cs`; `LabV2.Ensure` makes only Projects, `_Catalyzer`, `_Scrapped` (never touches
  The Warehouse); Settings → *File Cabinet and Warehouse* and *Google Tasks*.
- **Verified:** builds; 65 tests (new `CabinetTests`: headers, names, clashes, locations, Google parsing, import with
  fakes: dedup, read-back, failures keep the task open, an unwritable folder completes nothing); snapshots of every tab.
- **Aaron's to do:** delete the empty `The Lab\Ideas` and `The Lab\Products` if he wants (Atlas never deletes).

## Ready to test (2.1.0)
1. UPDATE (Atlas restarts). Settings → *File Cabinet and Warehouse*: CHOOSE Ideas, Notes, Lists, The Warehouse.
2. Google Cloud console: a project → enable the Google Tasks API → OAuth consent screen (External, add himself as a
   test user) → Audience → **Publish app** (in Testing the sign-in ends after 7 days) → Clients → *Desktop app*;
   paste the ID and secret in Settings → *Google Tasks*. The "unverified app" warning: Advanced → continue.
3. SIGN IN WITH GOOGLE: it asks which list is ideas and which is notes (LOCK IN; CHANGE LISTS… later). FILE
   CABINET → FROM GOOGLE TASKS. Rename a list in Tasks and import again: a notice, still linked.
4. First migration by hand into the empty folders, then batch migration with Claude.

## Earlier — 2026-11-30: The Lab 1.0 (2.0.0 – 2.0.2, principles 9.0.0 – 9.0.2)
- Spec frozen with Aaron (Claude Doc "Atlas spec: idea → project → product"; contract `docs/design/LAB.md`).
- Built: the LAB / CODE tabs, Add to The Lab (history bundle in `_Catalyzer`, `vault` upstream, GitHub kept), the
  stale-PC guard, AutoSync, Break the GitHub link + zip, GET, New Lab project, flat categories mirrored into
  Products and `_Scrapped`, `[+]` folders skipped, `_Scrapped` size and clean-up hint. Chats push a Lab repo with
  `git push origin HEAD` (9.0.2).
- **Aaron's test so far:** MAWP added to The Lab (ONEDRIVE + GITHUB, IN STEP), his old files copied in.

## Next
0. Aaron installs 2.25 and uses it. Next is chunk T, the cards' redesign, when he starts it (he had a card-click idea
   he'll bring then).
1. Aaron finishes migrating and cleaning his folders; he jots friction in NOTES instead of solving it.
2. The rest of the acceptance test when he's ready: a laptop GET → commit → push → the PC pulls; Break the GitHub
   link on a small repo; New Lab project MOSS.
3. Batch migration of ideas, notes and products into the three homes, when Aaron says go (summary first).
4. ROADMAP → *Now* → chunk O: R52 the Unsorted sorter first, then what Aaron picks.
5. Before Atlas goes public: scan its whole git history for rule 12 (IPs, emails, user paths, keys).

## Bugs

## Known gaps
- A branch deleted on purpose still sits in the bundle, so the stale-PC guard refuses later pushes ("pull first").
  Re-bundle by hand for now (a FORGET BRANCH button is a small follow-up).
- OneDrive may still be downloading the other PC's newest bundle when you push: the push is refused until it lands
  (never lost), and CHECK ONEDRIVE a minute later shows PULL.
- A plain `git push` (a chat, Visual Studio) fails on a Lab repo: its upstream is the bundle. Chats push with
  `git push origin HEAD`; Atlas saves to OneDrive (principles 05 rule 11). Aaron pushes only from Atlas.
- Old 1.x keys in repos' `catalyzer.json` (`parent`, `lab`, `group`) and old Lab settings in prefs are ignored.
  Aaron's old Lab folders (`The Lab (Old)`, `The New Lab\_LabTest`, `Development\`) are his to clean up.
- Deleting a GitHub repo needs `delete_repo`, which git's sign-in lacks; retire or delete it on GitHub.
- Editing a `catalyzer.json` that has `//` comments is refused (System.Text.Json would drop them); remove them first.
- New code project's GitHub check uses the PC's git sign-in account; a repo under another account isn't seen.
- A helper's (or link request's) grandchildren started in its first milliseconds could escape the job (it's
  assigned right after start); in practice PowerShell takes far longer to start.
- The GitHub panel lists the repos the PC's git sign-in can see. A second account (StackView is under `Aetrocles`)
  shows only if that sign-in has access.
- The Nexus helper must not be a Atlas helper: installing Atlas would kill it mid-install. Through the link,
  install Atlas with `run.sh -s` (survive).
- The link runs whatever it's sent, as Aaron: the chat's rules are the guard, and the feed is the record.
- Plugin on/off and import need a restart (assemblies can't unload from the default context).
- Notes backups are read by a chat through the link only (`%LOCALAPPDATA%` isn't in the repo folder).
