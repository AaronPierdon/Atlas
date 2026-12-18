# SUMMARY — Atlas

What Atlas does for Aaron, in plain words. How it's built is in [ARCHITECTURE.md](ARCHITECTURE.md).

## Direction
**Tables open in Lattice** (2.26): every CSV (LISTS, FILES, a project's folder) opens inside Atlas in Nexus's Lattice:
typed columns, sort and filter, edit with undo, a workbook's tables as tabs, MAKE WORKBOOK. It comes with Atlas's
Nexus plugin (the kit ships inside it), so it's there whether the Nexus app is installed or not; without the plugin,
Atlas's own list view still opens CSVs. Excel workbooks open in Lattice read only from FILES (OPEN IN EXCEL, CONVERT TO
CSV WORKBOOK); LISTS keeps its own Excel view, which edits values and keeps formulas. **App installs that can't even
start** (a script error) now say so, with the line, instead of pointing at an old log. Any open document has **WINDOW ↗**: saved and closed here, then its own window
(Lattice's app, or Glyph's).

**The deck** (2.25, contract `docs/design/DECK.md`): the button rows are three regions told apart without borders:
NAV·01 (accent: moves you), FLT·02 (select: what you see, with a shown/total level bar), OPS·03 (warn: acts), each
with its tag, a micro-number ruler with a light running through it, two corner brackets, a floor light and pips;
lit cell columns split them. **FLIP** (header) swaps the rows for a fixed side bar with a pill rail. The **info
pane** (bottom, right or off: the header's pane button, or the mosaic in the footer) tells the story of what's
selected: click a card, Ctrl / Shift-click or MULTI-SELECT for several, a group card under GROUPS, Esc clears,
nothing = the whole tab. Commits (with a tiny YOURS | GLOBAL switch), active days, streaks, files touched, notes,
last active; an activity matrix of Atlas's own data (commits, files written, dated notes, OneDrive saves; GitHub's
account calendar as a fifth layer) as a grid, strata or honeycomb; each project's share of the work.

**Polish, 2.22 – 2.24** (2026-12-12): right-click the ATLAS logo for the **power orb** (the title glitches and flares,
the reactor spins up, an oval unfolds: POWER OFF in the middle, a second click when helpers are running; TRAY and
RESTART on its sides). The **tray icon is always there**; its menu ends with *Power off Atlas*. **No native menus**:
a right-click in any text box opens Atlas's own. **ADD PROJECT** is the one way in (the header's +, the Lab's tool
row, the GitHub panel): a **TYPE tag** stays lit warn until you pick what it is; SOFTWARE does what New code project
did, in the same dialog; CLONE FROM GITHUB and ADD AN EXISTING FOLDER sit at its foot. **CODIFIER is now SOFTWARE** on
screen (Codifier stays the name for the code's own assets). **Size sliders** in the header: UI zooms the whole
window, CRD scales the cards (Ctrl + / - / 0, Ctrl + wheel over the cards). Next: chunk S, `docs/design/DECK.md`.

**Rename a Lab project** (2.30): a Lab card's menu → **Rename…**: the title and the Lab folder (made safe for Windows), its history file, the repo's catalyzer.json name and vault remote follow; the id never changes. The source folder, GitHub and the code keep their names (ROADMAP R76).

**⌬ Catalyzer** (2.21): a Lab project's own folder (its marker, history file, doc copies, backups) is `⌬ Catalyzer` (the app-data mark), like the Lab's top folders. `_Catalyzer` from before still reads; on start Atlas renames each project's `_Catalyzer` once, and a repo's OneDrive link follows its history file on the rescan.

**Catalyzer is now Atlas** (2.20): the app, its exe (Atlas.exe), install folder (%LOCALAPPDATA%\Programs\Atlas), settings (%APPDATA%\Atlas), data (%LOCALAPPDATA%\Atlas), solution, projects, namespaces and SDK (IAtlasHost, IAtlasPlugin, AtlasTheme). CATALYZER stays the name of the Lab section (idea → project → product) and CODIFIER its code side. The first start copies settings and data from the old Catalyzer folders (Legacy.cs); the installer retires the old Catalyzer copy and carries its start-at-sign-in entries over. File formats keep their names: `.catalyzer\` (the link, the principles), `catalyzer.json`, the Lab's `_Catalyzer` folders, the CATALYZER_* environment variables.

**The mesh** (2.19): every computer publishes its own status file next to the Lab, `<Atlas>\⌬ Status\<COMPUTER>.json` (its agent every 3 minutes, or the app when no agent runs): when, which version, agent or app, Remote Inbox waiting, and every Lab project's state there (on it or not, branch, changes, ahead / behind, its GitHub repo). One file per computer, so OneDrive never has two writers on a file; Atlas Home's COMPUTERS reads them all (quiet ones dimmed), and Atlas Remote will read the same files. No database, no server: a rebuildable cache.

**Source folders and bringing everything in** (2.18): Settings → Source folders is the code's own library: several folders, the first is where new code projects go (NEW CODE PROJECTS GO HERE moves another to the top). BRING THEM ALL IN… lists every software project in them, looks each one up on GitHub (its remote, else a repo of yours with the same name, whose history is compared with this one without changing anything), and proposes: add to the Lab; LINK a GitHub repo that's the same project (or empty); CREATE one that isn't there (on when code projects go on GitHub); and a CONFLICT warning, with an -2 name left unticked, when GitHub has a different project under that name. Nothing runs until GO.

**The Atlas agent, GitHub by default, decommissioning** (2.17): `Atlas.exe --agent` is Atlas with no window, started when you sign in (Settings → Atlas agent; not a Windows service, which couldn't see OneDrive or the GitHub sign-in). Every 3 minutes it looks at the Remote Inbox and, with "add from Atlas Remote automatically" on, adds new projects to the Lab with their defaults; it never writes settings.json (agent.json and agent-log.txt are its own), and the app shows what it added. With no agent running the app does the same. The first time git is signed in to GitHub, a slide-up offers the GitHub defaults already set (code projects go on GitHub, phone projects too, private repos, what happens to a decommissioned project's repo); Settings → GitHub has them later, plus PUBLISH THE REST. A Lab card's DECOMMISSION… syncs, moves the project to _Scrapped, archives its GitHub repo, then (ask / remember) deletes it, only after checking the Lab's backup holds every branch and tag GitHub has; the delete token lives in Windows' Credential Manager. Every dialog is now a slide-up from the bottom edge.

**Files and the Codex** (2.16): CODEX → FILES opens on cards: one per Codex item, The Lab, The Warehouse, and "pick up where you left off". A card opens Nexus Explorer's bare browser (SDK API 8, the Nexus plugin) with only Atlas's rail (the Codex items, The Lab, The Warehouse), foldable to icons; the bar always shows, and its home button, FILES, or the mouse's back button with no history left return to the cards. A file Atlas can open (Glyph: notes, text, PDFs) opens inside Atlas, right-click offers a Glyph window, anything else opens in its Windows app. Right-click a Lab project's folder → Open in Atlas (the Lab tab, scrolled to its card, which pulses); right-click any folder → Add to the Codex. Settings → Codex: the Codex folder; Files, Ideas, Notes and Lists each by hand plus + for more, or "use my Codex folder as is" (every top folder is an item, Ideas / Notes / Lists found by name, the pickers go grey). The mouse's back button closes the top menu, dialog, panel or document first; forward goes forward; the side wheel scrolls sideways anywhere. Without the plugin FILES is Atlas's own list. The update dialog lists what's running, each with its own stop.

**Groups and the Remote Inbox** (2.14.0): CATALYZER → GROUPS ties separate Lab projects together (any category, on
GitHub or not); each group has its own folder with NOTES and ROADMAP, and removing one zips it first (kept 5 years / 5 GB).
CATALYZER → REMOTE INBOX: projects started away from the PC (Atlas Remote, a cloud chat) arrive as branches of one private
GitHub repo, atlas-remote-inbox; ADD TO LAB makes them Lab projects (OneDrive first, a GitHub repo only if ticked) and
clears the branch. Design: the Atlas project's lab-inbox-design.md.

**Documents open inside Atlas** (2.13.0): notes as editable pages (lists, check lists, tables, pictures), other text,
and PDFs read only, with Glyph from the Nexus plugin; anything else opens in its Windows app. **CODEX → FILES** browses
every file and folder of the Codex, and each file shows a chip: ATLAS (opens inside) or OUTSIDE (its Windows app).

**Atlas** (2.12.0) is the front end to everything of Aaron's: the app opens as Atlas with four tabs, ATLAS (find
anything, browse, storage health), CODEX (ideas, notes, lists; was The File Cabinet), CATALYZER (The Lab, plus
SOFTWARE: every repo; was Codifier, and Atlas Code before that) and WAREHOUSE. The exe and folders are still called Atlas.

Atlas takes Aaron's work from **idea to project to product** (spec: `docs/design/LAB.md`). **Atlas Lab** is
one of three homes: **The File Cabinet** (ideas, notes, lists), **The Lab** (every project) and **The Warehouse**
(finished things). **Atlas Code** is the code toolkit: every repo as a card, git, the link, notes, helpers,
installs. Lab 1.0 shipped in 2.0.0, the three homes and Google Tasks in 2.1.0; the Unsorted sorter is next.

## In one paragraph
Aaron builds several apps at once (Nexus, MAWP and its phone and TV siblings, utilities) across machines and chats.
Atlas is the one place they all live: every repo as a glass card with its git state, its notes and a hidden
terminal its Claude chat can use, and every project (code or not) in The Lab, with its history in OneDrive. New
projects start here, already wired to the principles and Claude. It
also carries the rulebook every app follows (`principles/`), so the hub and its rules ship together.

## Features
### The board
- **A card per repo** under the projects folder (`source\repos` by default; more folders, single projects and
  hidden ones in Settings). New repos appear by themselves.
- Each card shows the branch, CLEAN / n CHANGED / n TO PUSH / TO PULL, the last commit and 21 days of activity, plus
  buttons: FOLDER, GITHUB, CODE, VS, TERMINAL, NEXUS, and the project's own (from its `catalyzer.json`). Extras fold
  into a ⋯ menu.
- Search (Ctrl+F), rescan (F5), hide, move to front, and a right-click menu (copy path, edit catalyzer.json, card
  colours, refresh).
- **Card colours:** a primary and a secondary per card (right-click → Card colours; kept in Atlas's settings, not
  the repo). Default primary: `catalyzer.json`'s `accent`, else the theme's.
- **The card's mood:** linked → the card takes the select colour; the link, git, an install or a notes sync working
  → full energy, its two colours shift through each other (MAWP's busy look); a serious problem (a conflict, a
  diverged branch, a failed install) → the whole card goes red / amber. Everything else stays on the chips and text.

### The Lab (2.0.0)
- **Spec:** `docs/design/LAB.md`. The Lab folder holds **Projects**, `_Catalyzer` and `_Scrapped`; choosing it
  makes those, mirrors Projects' category folders (Art, Business, Games, Literature, Music, Photography, Software,
  Video...) into `_Scrapped`, and nothing else. `[+]` folders (like
  `Music\Bitwig\[+] Unsorted`) are app inboxes, never projects.
- **Three main tabs:** **FILE CABINET** (IDEAS / NOTES / LISTS), **LAB** (ALL plus a sub-tab per type; SOFTWARE
  is every repo in the source folder, with EVERY REPO / IN THE LAB / NOT IN THE LAB) and **WAREHOUSE** (a sub-tab per
  folder in it).
- **The File Cabinet (2.1.0):** NEW IDEA / NEW NOTE write one small .md each (YAML header, atomic, read back, never
  overwrite); search covers titles and text; click opens, right-click shows it in Explorer. **FROM GOOGLE TASKS**
  (Settings → Google Tasks: Aaron's own Desktop OAuth client, sign in once, pick a list for ideas and one for notes)
  saves each open task, reads it back, then marks it done; failures stay open; re-runs never duplicate.
- **BACK UP** (2.2.0) on Ideas, Notes and Lists: everything (attachments too) into one checked, timestamped zip in
  the folder's `⧌ Backups`; originals untouched. **Folder marks** (principles 07: `⌬` app data, `↑` exports, `↓` imports,
  `▤` drawer and library, `⧌` backups) are settings, and a mark used before stays skipped.
- **Lists** (2.8.0, FILE CABINET → LISTS): **lists** (`.md` checkboxes: tick, add, remove, CLEAR TICKED) and
  **columnar lists** (`.csv` + an optional `.style.json` of widths, types, formats, colours: add a row, click a cell to
  change it, remove a row, OPEN IN EXCEL makes a real styled .xlsx in `↑ Exports`). Excel workbooks (.xlsx) in the
  folder open in the same view, every tab, formulas kept (shown in the accent colour, changed only in Excel), a checked
  backup before the first change, read-only when they have charts, pivots, pictures or macros. Sub-folders are groups:
  move files in Explorer and Atlas follows (a style file left behind follows its CSV).
- **Move between Ideas and Notes** (2.7.0): right-click a row → Move to Ideas / Move to Notes; the file, its header
  (the id gets the new prefix, the old one kept as `was:`) and its attachments (`⌬ Attachments\<id>\`, links fixed)
  move together; the old copy goes only after the new one is checked.
- **Scheduled backups** (2.6.0): ideas, notes and lists weekly, Lab git history daily, Lab projects monthly, The
  Warehouse (off, to a folder of your choice); kept on a rotation (days, then weeks, then months, the first and last of
  every year forever), each zip checked; Settings → Backups explains it in plain words, BACK UP NOW, PREVIEW CLEAN-UP,
  CLEAN-UP on / off (off = nothing is ever removed).
- **Local AI titles** (2.4.0): ideas and notes from Google Tasks get a short title (1–4 words, ≤ 30 characters) from
  a small model running on this PC through Ollama (nothing leaves the PC); the whole text stays in the body. RETITLE
  fixes earlier ones (backup first). Settings → Local AI: SET UP AI installs Ollama and downloads the model; TEST;
  on / off. Without it, a stand-in title from the first words, improved later.
- **Locations** (Settings → File Cabinet and Warehouse): Ideas, Notes, Lists and The Warehouse, each CHOOSE / OPEN;
  stored OneDrive-relative so both PCs agree; default next to The Lab.
- **Add to The Lab** (a repo card's right-click, or the git window): `Projects\Software\<Name>` with
  `_Catalyzer\catalyzer.json`, the repo's whole history as `_Catalyzer\<Name>.bundle` (its `vault` remote and
  upstream), doc copies; GitHub stays as a mirror. **Every repo syncs by itself** (2.10.0): local only = commit;
  GitHub only = pull + push; in The Lab = OneDrive is the truth (in from OneDrive and anything GitHub got first, out
  to OneDrive, then GitHub). Two PCs that both moved are merged cleanly; only the same lines changed on both sides
  stops, with nothing touched. A stale PC never overwrites.
- **Updates in the tray** (2.11.0): when Atlas or an installed app (its repo has `tools\install.ps1`, or
  `catalyzer.json` → `app`) has a newer version in its repo than the one installed, the tray icon shows with a dot and
  a notice. Click it: UPDATE ALL or one app (each builds, closes, installs, restarts; Atlas itself goes last). On a
  second PC the repos arrive from OneDrive by themselves, so a change made on one PC becomes an update offer on the other.
- **Break the GitHub link** (the LAB chip's menu): a zip into `_Catalyzer\backups`, then the remote goes; GitHub's
  copy is left as it is.
- **ADD PROJECT** (2.23), any type but SOFTWARE: its folder under `Projects\<category>`, starter folders, README /
  ROADMAP / NOTES. SOFTWARE: a repo in the source folder, with *Add to The Lab* as a switch.
- **The other PC:** Settings → The Lab → *In The Lab, not on this PC* → GET (or the card's chip).
- **`_Scrapped`:** Settings → The Lab shows its size and suggests a clean-up past 2% of the drive (at least 1 GB).
  Atlas never deletes.

### Story Weaver (2.29)
A place to write. A Literature project's story world — its **Mythos** — as one living compendium inside Atlas
(the quill in the header, or WEAVE on a Literature card; files: `docs/design/WEAVER.md`).
- **The rail:** ATRIUM (the world at a glance: pitch, counters, each book's words and tension line, a strip of the
  timeline, what the story turns around, lately, make), PERSONAE, ORDINES, LOCI, RELICS, CHRONOS, SCAENAE,
  SYNDESMOS, ASTROLABE, SCRIPTA, MYTHOS, COSMOS (your worlds).
- **An entry:** its name, the gist, its facts in panels that flow (identity, looks, mind with a behaviour radar and
  mood, the web of bonds with strengths, a star colour, a picture), then its sections — **every long text is a
  Glyph page** (lists, tables, pictures; the tool bar shows while you write). Threads on the right: what it points
  at and what points at it. Everything saves as you go; renames follow every reference.
- **CHRONOS:** eras as bands, events as stars sized by weight, one sky or a lane per life / per place; wheel zooms,
  drag pans, double-click makes an event there. **SCAENAE:** books on a shelf, each with its tension line across
  its scenes, chapters as panels of scene cards (status light, words, tension). **SYNDESMOS:** a matrix of who is
  bound to whom (bond colour, strength as light, shared scenes as rings). **MYTHOS:** the whole world compiled into
  one document (the bible), EXPORT writes it to the project's Exports.
- **ASTROLABE:** the world as a 3D sky (three.js in WebView2, bundled): GALAXY (places as star systems, the rest
  orbiting where they belong, nebulae where much happens), CHRONOS (time along a helix), WEB (only the ties);
  layers, find, click to follow a star's threads, double-click to open it. Its quality follows GRAPHICS.
- **The Moirai** (free models: Ollama on this PC, or any OpenAI-compatible server, OpenRouter's free models by
  default), each with its own settings (model, temperature, top-p, length, canon, style): DEMIURGE forges personae
  (a new NPC from a prompt, or fills a profile), CHORUS writes dialogue in character and mood, MUSE writes any
  section (a scene's draft from its beats), ONOMASTES makes Greek, Latin and star-born names (offline too).
  Nothing changes until you accept it.
- **Graphics:** FULL drifts the nebula, twinkles, blooms the sky; BALANCED keeps the glow; ECO and STATIC draw it
  still and plain (the sky renders only when something changes).

### Starting and managing projects
- **First-run welcome:** pick the projects folder; GitHub works through the PC's existing git sign-in (nothing
  stored).
- **GitHub panel:** every repo on the account against this PC: CLONE what's missing, PUSH what's ahead, PUBLISH a
  local repo. Nothing is ever deleted.
- **ADD PROJECT → SOFTWARE:** a repo from the templates (GitHub only if asked, Add to The Lab as a switch); it ends
  with the Claude hand-off (project instructions and a kickoff prompt, each with COPY). Other types: see *The Lab*.

### Git on the card
- A **GIT chip** on every card says where the repo stands against GitHub and what to do next, and clicking it does
  it: **PULL ↓n**, **PUSH ↑n**, **PUBLISH BRANCH**, **COMMIT n** (opens the git panel), or **✓ IN STEP** (click to
  check GitHub now). Its tip says when GitHub was last checked. Right-click: pull, push, git panel, check now,
  Visual Studio, GitHub.
- **Odd situations block the buttons** and send you to **Visual Studio's Git Changes window** (the solution opens
  on it; if Visual Studio already has it open, that window comes to the front): a conflict or a merge / rebase in
  progress, the same lines changed on both sides, a detached HEAD, a branch deleted on GitHub, git busy, or a chat
  running something through the link.
- **Safe by design:** SYNC brings in first and merges only when git can do it cleanly; it never forces; a new branch
  is published to GitHub only on PUSH and only if GitHub has none by that name.
- **The git panel** (from the chip): what GitHub has that you don't and the other way round (commit by commit), the
  changed files with checkboxes (new files and flagged ones start unticked: possible secrets like `.env` or keys,
  files over 50 MB, `_devSpace` scratch, line-ending-only changes), a suggested message you can edit, **COMMIT**
  and **COMMIT + PUSH**. It commits exactly the ticked files.
- **FETCH ALL** in the header checks GitHub for every project and says what needs doing ("2 TO PULL · 1 TO
  PUSH"); it also happens quietly every 15 minutes. The header counts TO PULL and TO PUSH.
- **Versions** (the git window): the last tags, commits since, MARK VERSION with the app's `<Version>` filled in; a
  tag goes to OneDrive (and GitHub) with the next push.
- **Publish to GitHub** (the git window): for a repo in The Lab that isn't on GitHub. OneDrive stays the truth: each
  push saves to OneDrive, then GitHub.

### Updating your apps
- Every app that follows the install contract (principles 07) gets a chip on its card: **UPDATE a → b** when its
  repo's version is newer than the installed exe, **INSTALL** when it isn't installed, nothing when they match.
  One click runs the app's own `tools\install.ps1` hidden: build, close the app, install on top, restart it. The chip
  pulses while it runs, then says ✓ INSTALLED or INSTALL FAILED (click: the log, in
  `%LOCALAPPDATA%\Atlas\installs\`). Right-click: install now, the log, the install folder.

### Updating Atlas
- When the Atlas repo holds a newer version than the one running, an **UPDATE** chip lights in the header.
  One click builds it, closes Atlas, installs on top and starts the new one, in about a minute. If the build
  fails, the running copy stays and the chip says so (click: the log; right-click: try again). Settings, links and
  notes backups always stay. `tools\install.cmd` does the same by double-click.

### Notes (Aaron's own)
- A **NOTES** chip on every card shows how many notes the repo's `docs/NOTES.md` holds; clicking it slides in the
  notes drawer.
- Type and press Enter: the note lands at the top, stamped with the date and time. RAW edits the whole file; EDITOR
  opens it in the editor; double-click a note (or right-click → Edit)
  to change it, synced or not (it keeps its stamp; auto-sync pushes the edit); right-click to copy or remove it.
- **SYNC** commits NOTES.md alone, brings in notes written elsewhere (phone, another PC) and pushes. It happens by
  itself a minute after the last edit (Settings can turn that off), and a SYNC ↑/↓ chip shows when the card is out
  of step.
- **WIPE + SYNC** clears the notes for a fresh slate once a chat has pulled them in, after a confirm, and syncs.
- **Backups:** every version Atlas sees is kept in `%LOCALAPPDATA%\Atlas\notes-cache\`, up to a size cap
  per project (Settings, 100 MB by default). A project's backups are deleted when it leaves the board. NOTES
  BACKUPS (in the drawer) opens the folder.

### Working with Claude
- **LINK:** one click gives a repo a hidden Windows terminal its chat can use for builds, git and installs. Every
  command shows in the card's feed. Links come back when Atlas starts (a setting).
- **Helpers:** a project's long-running scripts run hidden from its card, and stop when Atlas stops. A helper
  only starts by itself after Aaron has started it once.
- **`_devSpace` chip:** the scratch pad's size; a cleanup that lists old files first and sends them to the Recycle
  Bin.

### The window
- **X keeps Atlas in the tray** (it keeps checking GitHub); click the tray icon to open it, right-click it (or the
  ATLAS logo) → Power off to quit. A one-time hint says so. Settings → General → *Close to the tray* turns it off (then X quits, or
  asks when work is running: ask / stop all / keep in tray). Run at Windows start goes straight to the tray.
  Windows shutting down always really quits.
- Live themes (4 built in, plus Nexus through its plugin), reduce motion, visuals levels (FULL / BALANCED / ECO / STATIC, a separate one over Remote Desktop; ambience pauses when nobody can see it), a single instance.
- **Plugins:** switch on or off, import a .dll or .zip (Settings → Plugins).
- **Panels anywhere (2.28):** the NAV and INFO buttons in the header put the nav panel top / left / right / off and
  the info pane bottom / top / left / right / off (both can share a side); drag a panel's inner edge to resize it.
  With the nav on top, its regions line up with the card columns at any width.
- **SEARCH EVERYTHING (2.28):** type in the header box and press Enter: projects, file and folder names (forgiving
  typos), words inside notes and docs (code folded away under each project), PDF and Office words and photo tags
  from the Windows index, with thumbnails. `a b` both · `a OR b` · `-x` · `"exact words"` · `tag:` · `ext:` · `in:`;
  ADVANCED (Ctrl+Shift+F) has boxes for all / any / none / phrase, places and options.
- **Settings (2.28)** is a window with tabs: General, Graphics (UI and card size), Locations, Lab & GitHub,
  Search, Backup & Cache (what Atlas keeps, clear caches, retire backups older than a date, copies of the
  settings: save, save as, restore), Connections, Plugins, About.

## A typical session
1. Atlas starts with Windows into the tray; open it from the tray or the Start menu.
2. Glance at the board: what's changed, what's ahead, which notes are new.
3. Jot a note on a card, or start a new project and paste the hand-off into Claude.
4. Click LINK on the card a chat is working in; watch its commands in the feed.

## Where its data lives
| What | Where |
|---|---|
| Settings | `%APPDATA%\Atlas\settings.json` |
| Plugin data | `%APPDATA%\Atlas\plugin-data\<id>\` |
| Log | `%LOCALAPPDATA%\Atlas\log.txt` |
| Notes backups | `%LOCALAPPDATA%\Atlas\notes-cache\<project>\` |
| Update log | `%LOCALAPPDATA%\Atlas\update.log` |
| Install | `%LOCALAPPDATA%\Programs\Atlas` (Apps & Features entry; `tools\uninstall.ps1`) |
| OneDrive sign-in | `%LOCALAPPDATA%\Atlas\msal.cache` (encrypted for your Windows account; Settings → The Lab → SIGN OUT clears it) |

In a repo it only writes `docs/NOTES.md` (from the notes drawer), `.catalyzer/` (the link mailbox, git-ignored), the
`vault` remote in `.git/config` (Add to The Lab) and, for a new code project, the new folder. In The Lab it writes
project folders you make or add, and their `_Catalyzer` folders. It never deletes a repo or a project.

## Works with
- **GitHub (optional):** clone, pull, push, publish, notes sync, through the PC's git sign-in.
- **OneDrive:** The Lab, as the synced folder on this PC; sign-in (Microsoft Graph) checks the Lab folder is in the cloud.
- **Visual Studio** (Community is fine): everything git that isn't a safe one-click case.
- **Nexus:** the live Nexus look and the NEXUS button, through NexusPlugin. Atlas runs fine without it.
- **Claude chats:** through the repo folder: the link mailbox, `docs/NOTES.md` and the principles.
