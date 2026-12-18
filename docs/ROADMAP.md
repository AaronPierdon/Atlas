# ROADMAP — Atlas

Where Atlas is going: ideas Aaron and Claude agreed are good, with the decisions made so far. Raw ideas start in
Aaron's NOTES and land here once agreed. Objectives are grouped into chunks; each chunk ships on its own. When a
chunk ships, its objectives leave this file (SUMMARY and ARCHITECTURE describe what's built). IDs are never reused.

## Direction (spec frozen 2026-11-30: `docs/design/LAB.md`)
Atlas takes Aaron's work from **idea to project to product**. **Atlas Lab** is the home (Ideas, Projects,
Products in OneDrive); **Atlas Code** is the code toolkit. The project folder in OneDrive is the source of truth,
the local repo is where work happens, GitHub is only for publishing. Nothing enters The Lab on its own.
- **Focus first:** The Lab helps Aaron work on a few projects at a time, not track everything at once.
- **No setup tax:** starting work on an idea must cost one click; The Lab builds the folders and docs.
- **A place that's fun to be in:** cards that look like what they are (chunk O), a library of glowing ideas (chunk G).
- **The spec wins:** where an older chunk below disagrees with `docs/design/LAB.md`, the spec is right.

## Now
### PH — The phone: Atlas on Android (Aaron, 2026-12-18: thinking it over; app project: `Atlas_Android`, made 2026-12-11, still the empty template)
Grows out of R19 / R43 and `atlas-mobile-plan.md` (Kotlin + Compose, min SDK 31; OneDrive through Microsoft Graph with
Aaron's sign-in; OneDrive stays the only truth; no server, no database). Built in waves; each wave is useful alone.
- **Wave 1 — Jot (the MVP, first):** capture and edit on the fly.
  - R87 Sign in (MSAL), find `▤ Atlas`, list The Lab's projects (their `⌬ Catalyzer\catalyzer.json`) and groups.
  - R88 A project's NOTES.md: read, append a line, edit (the notes drawer's format, so the PC and Claude read it
    as-is). Each quick note also lands as its own small file if NOTES.md changed on the PC meanwhile (no clobbering).
  - R89 New idea → a new .md in the Codex's Ideas (one file per capture: can't collide). Claude extrapolates later.
  - R90 Widgets (Glance): "note to <project>" (pinned per project) and "new idea"; one tap, type or speak, done.
  - Size: M. Needs nothing from the PC first.
- **Wave 2 — Lists:** R91 read and edit lists, R92 a widget per list (tick items from the home screen). Needs the
  conflict-safe list format built and lived with on the PC first (mobile plan, wait-list item 2). Size: M.
- **Wave 3 — Files:** R93 browse the Lab, Codex and Warehouse; open PDFs (Android's PdfRenderer) and pictures,
  anything else hands off to its app. R94 **the Atlas folder kept on the phone**: an app-owned mirror kept current
  with Graph delta sync (OneDrive's own "keep offline" stores files where other apps can't open them, and folders
  need a Microsoft 365 plan), so everything above works offline. Size: L.
- **Wave 4 — the rest:** R95 Story Weaver on the phone (read a world, write a scene's draft and beats); R96 COMPUTERS
  status (the `⌬ Status` files) and new Lab projects through the Remote Inbox; R67 / chunk P previews; LINK on/off.
- Open: the look (Aaron); which lists go first; voice notes (Android speech-to-text into a note) in wave 1 or later.
- Before wave 1: Aaron tries Story Weaver (2.29) on the PC — its feedback may change what the phone's notes need.

### W — Story Weaver (Aaron, 2026-12-18; 2.29.0 built while he was away, waiting for his look)
- Built: see SUMMARY → Story Weaver. Eternia is the first world (R70 done as its Mythos).
- Next, when Aaron has looked: R80 pin stars on the Astrolabe (positions saved in weaver.json); R81 word goals per
  scene and a writing streak; R82 MUSE "the story so far" per book; R83 CHORUS line by line, accept each line;
  R84 the bible as a Doc/PDF; R85 Codex ideas that `became:` a world listed in its Atrium; R86 more kinds if he wants
  them (creatures/fauna, languages).
### U — Done 2.28.0 (2026-12-13): search everything, docking + resize, the deck on the card grid, the Settings window, tray click
- `_devSpace` keeps its name (decided 2026-12-13: principles 07's plain `_` rule inside repos). Ideas: search history / saved searches; a
  search box inside FILES; per-place rebuild on folder change (a watcher) instead of the 3-minute refresh.
### T — The cards (Aaron, 2026-12-12: "we're gonna redesign, we're gonna improve the cards", next)
- Chunk S (the deck, 2.25.0) shipped without touching the cards. Their redesign is next; ideas so far: GitHub's
  calendar on the card (DECK.md answer 5), R56 distinct cards per type, R6 drag to reorder. Aaron starts it.

### O — The spec's Later list (after Aaron's test of 2.0.x), in the order Aaron picks
- **R52 The Unsorted sorter** (first): any `↓ Unsorted` folder (Bitwig and FL Studio save there; copy anything
  started elsewhere in). Scan, a slide-out list with checkboxes, a category dropdown with *Add new*, APPLY to move the
  ticked ones (summary first); year / album / your own categories; removing a category asks twice and steers its
  projects back to Unsorted or a year folder; optional Windows notification when something lands; a setting so other
  users can rename or switch off the Unsorted folders. Good details from the dropped chunk N (app profiles: key file
  pattern, settle after the app closes, never move while the app runs) feed it.
  - Size: M
- **R53 Scrap**: moves a project's whole folder to `_Scrapped\<category>` (summary first); deleting stays Aaron's,
  from Explorer with the folder selected and a "backed up?" warning. Size: S
- **R55 Family links**: a Business linked to its Hardware and Software projects, the MAWP family grouped on the board;
  metadata only, nothing moves. Size: S
- **R56 Distinct cards per type**: circuit traces for code, typing characters and pencils for literature, waveforms
  for music; alive and informative without words. Size: L
- **R57 The idea library** (2.1.0 built the files, the IDEAS / NOTES tabs and Google Tasks import): categories and
  tags (`_Catalyzer\taxonomy.json`, editing the header from the app), batch import from `Notes & Ideas`, *Make it a
  project*. Size: M
- **R58 Release**: a project's outputs into `<The Warehouse>\<category>\<Name>\<version>`, linked both ways. Size: M
- **R60 Lists** (2.8.0 built lists, columnar lists, Excel workbooks, sub-folder groups): still to come: several
  CSVs shown and edited as one unit (Aaron: "later"), lists apps watch (a downloader reads its list), the phone
  editor (R19). Size: M
- **R68 Lab only in Software** (Aaron, 2026-12-01): a SOFTWARE filter for code projects that are in The Lab but have
  no source on this PC (next to EVERY REPO / IN THE LAB / NOT IN THE LAB). Their cards are slim: GET, the Lab folder,
  notes; no LINK, helpers, PREVIEW, git or terminal until the source is here. Size: S
- **R63 Attachments** (Aaron, 2026-11-30): an idea or note stays one flat .md; its images and files go in
  `<folder>\⌬ Attachments\<id>\` (by id, so renames never break it) with a relative Markdown link added to the .md.
  Drag and drop onto a row or card, or a small upload button beside it; later from the phone app. A picture marker on
  rows that have some; moving or scrapping an idea takes its folder along. Never one folder per idea. Size: S
- **R71 AI built into Atlas** (Aaron, 2026-12-01: "pre-baked for the laptop"): the model runs inside Atlas
  (llama.cpp through LLamaSharp, GPU when there is one, CPU otherwise), downloaded on first run, no Ollama to
  install; it's another `IChatClient`, so nothing else changes. Until then SET UP AI does it in one click. Size: M
- **R72 Auto-sort with the local AI**: suggest a category and tags for new ideas and notes (from
  `_Catalyzer\taxonomy.json`, R57), Aaron approves; later retrieval ("what did I write about cairns?"). Size: M
- **R73 Downloads sorter** (later; MAW stays untouched until Aaron says): movie or TV from release-name patterns
  (S01E04, year + resolution; *guessit*-style parsing), artist / album / genre from MusicBrainz + AcoustID and TMDB,
  the local AI only for messy leftovers and ties, Aaron approves anything uncertain. Size: L
- **R62 List watchers** (Aaron, 2026-11-30): link a list file to a Google Tasks list (locked in by the list's id, the
  same rename / gone warnings as ideas and notes); each open task is added to that one file, read back, then marked
  done, never one file per task. `ListName.md`: a line (`- title`, its notes indented under it). `ListName.csv`:
  Aaron picks the column for the task's title and the column for its notes when he links it (other columns left
  empty; header kept; quoting done right). Same rules as ideas: atomic write, dedup by task id (a hidden id column
  or an HTML comment), failures stay open in Tasks; one Tasks list feeds one place only. Size: M
- **R61 Indexing**: make sure Windows Search indexes the File Cabinet's .md text (or Atlas's own index past a few
  thousand files). Size: S
- **R59 Git browser** in the Code tab (tree, git status colours, file history). Size: M
- Later still: lists to a standard data format (My Media.xlsx retires into MAWP's database), type templates (R11),
  the phone app (R19), agents (chunk L), the story writer.

### Q — The names, and how the pieces split (Aaron, 2026-12-01; cut over in 2.12.0, 2026-12-06)
Shape (Aaron, 2026-12-06): **Atlas(Codex, Atlas(Codifier), Warehouse)**, "the ultimate front end to ME". The app
opens as Atlas: ATLAS · CODEX · CATALYZER (The Lab + Codifier) · WAREHOUSE. Atlas home: find anything (names, plus
the text of notes and lists; cloud-only files are never opened), browse every home, storage health (size, local vs
cloud-only, last backup, possible duplicates, never deleted). The exe, repo, install and settings folders keep the
Atlas name until Aaron says.
Nexus stays Nexus (bespoke, not a product; a public release would need another name: Winstep Nexus is an established
Windows dock). The rest:
- **Atlas**: the synergiser of thought into form, idea → project → product (The Lab).
- **Atlas.Codifier**: the code side of Atlas (repo cards, git, the link, notes, helpers, installs; was
  "Atlas Code").
- **Codex**: the File Cabinet (ideas, notes, lists; `Cabinet/`, `Data/`).
- **Atlas**: the asset manager over all of it (Codex, The Warehouse, media); a module of the Nexus world.
- **The Warehouse**: a manual place for now.
- ~~R74 Rename in the app~~ done in 2.12.0 (window, tabs, tray, brand); the folders on disk unchanged.
- **R75 Codex as its own module, then maybe its own app** (2.13.0: Codex notes open inside Atlas in Glyph's page
  mode through the Nexus plugin, SDK API 7; CODEX → FILES browses it all): already separate in code (`Cabinet/`, `Data/`); it uses
  Glyph's editor from the kit for notes (Nexus R28) instead of building one here, so R42 moves to Nexus (R29–R30).
  Size: M

### A — Every app on principles 5.0.0
- **R1 Principles badge**: each card shows its repo's `.catalyzer-principles` (or old `.nexus-principles`) against
  the current principles VERSION; behind = warn, with a tip that names the Update prompt.
  - Decided: a badge through the existing badge API; reads one file, no git.
  - Open: whether clicking it copies the Update prompt.
  - Size: S
- **R2 Convert the apps**: MAWP first (its doc plan is agreed: 19 docs → the five + `design/CONTRACT.md` and
  `design/RUNBOOK.md`), then Nexus and the rest, each in its own chat with "update to the latest principles".
  - Decided: the 5.0.0 and 5.1.0 changelogs are the recipe (5.1: the install contract and `<Version>`, which light
    the UPDATE chip); Aaron OKs deletions per repo. No app has `tools\install.ps1` yet, so no card shows UPDATE
    until its chat does this.
  - Size: M

## Next
### L — Agents and pipelines in The Lab (talked through 2026-11-29)
The ladder: chat → skills → agents → scheduled tasks → orchestrated pipelines. Build each rung only when the one
below is trusted. A project's CLAUDE.md is already an agent's briefing; the link is already the execution channel;
the Dev Status doc is already the report.
- **R76 Rename a project, everywhere at once (agentic)** (asked 2026-12-11, after the app's own Catalyzer → Atlas rename
  was done by hand): a Codifier card's RENAME… slide-up takes the new name, checks every clash first, then does the
  identity parts itself and hands the code to a Claude Code session with strict rename instructions:
  - identity (Atlas does it, in this order, stopping at the first failure with what's done listed):
    1. unlink the link and stop the project's helpers (their file watchers hold the folder);
    2. the source folder (`repos\Old` → `repos\New`);
    3. the Lab folder, its marker (`name`, `repo`) and its history file (`Old.bundle` → `New.bundle`; the repo's vault
       remote follows on the next rescan);
    4. GitHub: rename the repo (GitHub keeps redirects), then `origin` points at the new URL;
    5. Atlas's own records keyed by path: card colours, hidden, extra folders, notes backups, the group membership;
  - the code (a Claude Code session through the link, on its own branch): the rename rules as a prompt (product name,
    exe / assembly, namespaces, solution and project files, install folder, settings and data folders with a one-time
    migration like 2.20's Legacy.cs, mutex / event / Run-key names, docs), what never changes (file formats such as
    `.catalyzer\`, `catalyzer.json`, `_Catalyzer`, history in CHANGELOGs, NOTES.md), then build, tests and snapshots
    before anything is committed;
  - a summary at the end: every place renamed, anything it couldn't, and how to undo it.
  - **Part 1 done in 2.30.0 (2026-12-18)**: Rename… on any Lab card: title, Lab folder, history file, marker, the
    repo's catalyzer.json name, vault remote, settings keyed by folder (`Lab/LabRename.cs`). Steps 1, 2, 4 and the code
    are still to do.
  - Size: L
- **R37 The Nexus polisher agent**: given an app, snapshot every screen, check against the Nexus skills (nexus-ui,
  nexus-adopt), fix what's off, report with before / after shots. First experiment: one app, judge the output.
  - Size: M
- **R38 A reviewer agent**: fresh eyes on a change before install (logic, safety, docs updated).
  - Size: S
- **R39 Style bibles** (Literature): per story world, Aaron's voice and vibe, sample passages, characters, as a skill.
  Writing stays a conversation (AI drafts, Aaron paraphrases and steers). Later: a **continuity checker** agent
  across a series (timeline, characters), reading the project's folder.
  - Size: S
- **R40 Lab pipelines (the orchestrator)**: work streams as pipelines of agents per project type (e.g. nightly for
  every app: tests, polish pass, HANDOFF, a "needs you" list in the morning). The Lab is the dispatch board. Only
  after R37 and R38 have earned trust.
  - Size: L
- **R41 Claude Code on the PC** for software work (direct, not through the link), with the link kept for phone and
  voice sessions.
  - Size: S
- Music: Claude helps with theory, arrangement, MIDI for Bitwig, Bitwig controller scripts (JavaScript) and a
  session-buddy chat; sound generation and live playing need other tools.

### M — Markdown for everything, and out of OneNote (agreed 2026-11-30)
Decided: everything Aaron writes is Markdown (plain text: any app, any AI, git-friendly, provider-proof). Word only
for documents that must look a certain way for someone else. Tables are CSV, one table per file, with an optional
style file beside it (R69); Excel files are no longer used. OneNote stays for now, until R44 backs it up as text.
Atlas holds ideas, notes and lists for now; separate Lab, File Cabinet and Warehouse front ends that tie together
may come later (chunk E), the files never change for it. Shopping stays in Google Keep (live checkboxes in the store,
Keep Live adds to the list by voice); other voice lists go Google Tasks → R62 → a list file.
- **R42 The notes editor (PC), OneNote's replacement** (2026-12-01: moved to Nexus as Glyph's page mode, Nexus
  ROADMAP R26–R30; Atlas embeds it) (scope from Aaron, 2026-12-01): formatted text with images
  inline: bold, colour, headings, bullet and numbered lists, checklists; an image can be aligned left / centre /
  right or nudged a few pixels; paste or drop an image (R63's `⌬ Attachments`); notebooks → sections → pages as
  folders → folders → .md files, shown as a tree. Fun to use, Nexus-styled.
  - Decided: plain .md underneath; no free canvas, ink or squiggles (liked, not used).
  - Open: how alignment, nudge and colour are written down. Proposal: Pandoc-style attributes
    (`![](<⌬ Attachments/<id>/a.png>){align=center nudge=8}`, `[teal text]{color=teal}`): readable by any AI, rendered
    by Pandoc and markdown-it, shown as plain text elsewhere.
  - Size: L
- **R43 Edit Markdown on the phone** (part of R19): open a .md from the Lab folder through Graph, edit, save back;
  Graph's eTag (If-Match) refuses to overwrite a newer copy, so two devices never clobber each other.
  - Size: M
- **R44 OneNote, backed up as text, automatically**: Microsoft Graph's OneNote API (delegated Notes.Read, added to
  the Azure app "The Lab") reads every notebook, section and page; The Lab converts each page to Markdown (images
  saved beside it) into `<File Cabinet>\OneNote\<notebook>\<section>\<page>.md` (a folder Aaron picks), on a schedule. At worst, the raw text
  of everything is always there.
  - Size: M
- **R45 Move notebooks into The Lab**: from R44's export, pick notebooks / sections and turn them into Lab projects
  (story frameworks → Literature, business ideas → Business, learning → Records), with a summary to approve first.
  - Size: M
- **R69 Tables** (2026-12-12: moved to Nexus as **Lattice**, embedded here; CSV + a Frictionless `datapackage.json` per
  workbook, the look from the theme, not a style file; its next steps are in Nexus's ROADMAP). Was: **CSV plus a style file** (Aaron's idea, 2026-12-01; 2.8.0 built the style file, the view and Excel
  export / editing through the shared `Data/Sheets.cs`; still to come: inline cell editing, column types and colours
  edited from the view, IMPORT an .xlsx into CSVs): one table per `.csv`; `<name>.csv-style.json`
  beside it holds column types (borrowed from W3C CSVW), widths, number formats, colours, conditional formatting,
  keyed by column header (a reordered column keeps its style); a viewer / editor opens several tables as tabs.
  Open: formulas (start without; later column formulas in the style file, calculated by the viewer).
  - Size: L
- **R70 Notes into a project, by AI** (Aaron, 2026-12-01): pick a set of ideas, notes and lists (say, every note for a
  story) and a chat turns them into a proper Lab project: the type's documents, a README, a ROADMAP, the notes kept
  as sources and linked; a summary first, originals untouched. Builds on R57's *Make it a project* and R45.
  - Size: M
- **R46 Convert Word docs to Markdown**: a batch conversion keeping headings and nested lists (e.g. the life plan,
  old roadmaps); the .docx is kept beside it until Aaron deletes it.
  - Size: S
- **R47 COLD BACKUP**: a button that mirrors the Lab folder to a plugged-in drive (3-2-1: PC, OneDrive, cold drive)
  and a reminder when it's been too long; OneDrive syncs mistakes too, so it isn't a backup on its own.
  - Size: S
- Later, in the phone app: a notes widget.

### B — Notes from anywhere
- **R3 Notes from the phone**: "note this for <App>" in any chat lands a timestamped line in that repo's NOTES;
  Atlas shows it after the next fetch or SYNC.
  - Decided: the chat writes NOTES on Aaron's word only (PROMPTS → *Note this*); pull-on-open already brings it in.
  - Decided: a project with no app yet gets a Lab project (R12), with its own NOTES, instead of a shared "ideas" repo.
  - Size: S

### C — Card tools
- **R4 Claude Code button**: a card button that opens Claude Code in that repo (and its recent sessions), as an
  alternative to the chat + link.
  - Size: S
- **R6 Drag to reorder cards** (today: move to front, and `Order` in settings).
  - Size: S

### G — The idea library (now R57's look: the orbs are Lab ideas, .md files in `Ideas\`)
- **R17 The library of orbs**: every idea (including the existing folders of story, business, art and song ideas)
  sits on a shelf as a softly glowing orb. Pick one up and it becomes active and brightens; work on it and it grows
  more intricate and lit; put it back and it keeps everything done to it. Only a few orbs in hand at once (R14).
  In the starship look (01), energy dial applies.
  - Decided: an orb is a Lab project (R12); turning it into real work is one click (folders, notes, repo if code).
  - Open: how the existing idea folders are imported (one orb per file, or per folder).
  - Size: L
- **R18 Project IDs and links**: every project gets a stable unique id in its `catalyzer.json`. Notes and roadmap
  lines link to another project with a tag (`@moss-oven`). The Lab scans on start and builds the link web in memory;
  linked orbs share a hue and lean toward each other, and tapping a link shows the notes that connect them ("why").
  - Decided: the files are the truth; **no database** for this. If speed ever needs one, it's a cache rebuilt from
    the files, never the source.
  - Size: M
- **R19 The Atlas phone app** (comes before chunk P, Aaron 2026-12-01): projects, LINK and PREVIEW on / off, commit
  and push, notes, ideas and lists, and the WebView portal (R67); the only app in the phone's Tailscale split tunnel.
  It talks to this PC's Atlas over the tailnet.
- **R20 Could it be a product?** Build it for Aaron first. Then post a short video of the library (orbs glowing and
  linking); if people keep asking where to get it, that's the signal to think about selling it. Polishing for
  strangers (installers, support, other setups) is a different job, only taken on by choice.
  - Size: S

### P — Previews: a project's web page on the phone (talked through 2026-12-01; after the phone app R19)
Proven in the StreamRelease chat: `tailscale serve --bg --yes http://127.0.0.1:<port>` publishes a server that
listens only on this PC at `https://<pc>.<tailnet>.ts.net`, tailnet only, real HTTPS, no firewall rule (Serve and
HTTPS are on for the tailnet). A page a chat builds for review (results, a review app, feedback for training) is
opened from the phone and can write Aaron's answers back.
Decided:
- Only for **software projects whose source is on this PC** (R68's slim cards have none). A port exists only while
  that project's preview is on; nothing listens otherwise.
- **A port per project:** Atlas gives each a stable tailnet port (8401–8499) so phone bookmarks keep working, and
  hands the server its local port (`PORT`), so two projects never collide. Paths per project were rejected (every
  page would need a base path; absolute URLs and websockets break).
- **Atlas owns the process**, not the link session (today's pages die on a relink or restart): started hidden,
  bound to 127.0.0.1, restarted on a crash with a backoff, logged to `_devSpace\preview.log`, re-applied when
  Atlas starts; its state in one JSON file. It reuses the Helpers runner; it's a core feature, not a plugin.
- **Tailscale is found, not assumed:** PATH, then `Program Files\Tailscale`; `tailscale status --json` for the
  name (read live, never stored). Chip states, never failures: LOCAL ONLY (no Tailscale), SERVE OFF (the one admin
  step), ON (URL + QR).
- **On the PC only Tailscale talks to the network** (serve hands connections to 127.0.0.1); no dev runtime is ever
  let through the firewall. On the phone: Chrome in the split tunnel for now; later the phone app's built-in WebView
  is the only app in the tunnel, so no browser has to be built.
- **Never Funnel** (public internet).
- **Writes check `Origin`:** a page that saves answers refuses any request whose Origin isn't its own (stops another
  site in the same browser from posting to it). Answers are saved inside the project (`_devSpace\feedback\*.jsonl`)
  where its chat reads them; nothing goes to a cloud service from the page.
Open: idle auto-stop (default: on until turned off); previews only on the PC where they're turned on (default yes);
a per-preview token in the QR (with the phone app).
- **R64 PREVIEW chip** on a software card (beside LINK and HELPERS): `catalyzer.json` `"preview": { "run": ...,
  "port": ... }`; on / off; URL and QR on the card; a chat starts it through the link ("start the preview"). The
  contract becomes `docs/design/PREVIEW.md` when it's built. Machine and tailnet names stay out of the repo
  (`<pc>`, `<tailnet>`, principles 05 rule 12).
  - Size: M
- **R65 The index page**: `https://<pc>.<tailnet>.ts.net/` lists every running preview (Atlas's own tiny page,
  read only). The phone's portal before the app has one.
  - Size: S
- **R66 Principles rule (with R64)**: any page a project wants viewed on the phone goes through PREVIEW: binds
  127.0.0.1, takes its port from `PORT`, relative URLs, Origin-checked writes, answers saved in the project, tailnet
  only, never Funnel.
  - Size: S
- **R67 In the phone app (R19)**: PREVIEW on / off per project and a WebView portal that opens any preview; a small
  tailnet-only control API for it (built with the app, not before; it reads the same state file).
  - Size: M

## Later
### D — The dev kit identity
- **R7 Devkit**: a home for the principles plus reusable assets (themes, controls, scripts, templates), with
  The Lab as its companion tool.
  - Decided: the app's name is **The Lab** (R16); naming the kit later is cheap, GitHub redirects old links.
  - Open: one repo (The Lab + principles + assets, as today) or two (a devkit repo, The Lab as an app in it);
    whether 08-ASSETS's shared assets move in.
  - Size: M

### E — More than one machine, more than one repo
- **Three front ends, maybe** (Aaron, 2026-12-01): a Lab app, a File Cabinet app (notes, lists, ideas: R42, R69) and
  a Warehouse app that tie together, if Atlas gets too big. Same files, same code library; nothing migrates.
- **R8 Cross-device Lab**: the same board on the laptop, GitHub and the OneDrive Lab folder as the backends, each PC
  running its own link. The phone is R19.
  - Open: per-machine settings vs shared; how a card shows "not cloned here".
  - Size: L
- **R9 Project groups**: work on several repos as one (MAWP PC + Android + TV): a group card, linked together, the
  family's CONTRACT one click away.
  - Size: M
- **R10 Nexus integration**: Atlas as a Nexus developer utility, always standalone so Nexus reinstalls never
  touch it.
  - Size: M

## Decided against — don't bring back
- The 1.x Lab (chunks F, H, I, J, K, N): group repos (Music Years / Albums / Misc, Business / Hardware / Records one
  history each), git reading straight from OneDrive, group sync, the `TheLab` repo, `_Vault`, `project.lab` markers
  with a folder watcher and move offers, per-type homes, "every project has a repo", GitHub topics `lab-*`, the
  board import pick — replaced by the spec (`docs/design/LAB.md`): a project is a folder with `_Catalyzer`, git only
  for code (or when asked), nothing enters on its own; removed from the code in 2.0.3 — 2026-11-30
- Retire-or-remove deleting a local clone or a Lab folder — the spec never deletes; Scrap (R53) moves to `_Scrapped`
  — 2026-11-30
- `_Inbox` and `_Archive` at the Lab's root — `[+] Unsorted` folders and `_Scrapped` do those jobs — 2026-11-30
- One repo per song (or per small content project) — a thousand repos in eight years; a song is a folder, git only
  when asked — 2026-11-29, updated 2026-11-30
- A shared helper queue with MAWP's helper (`_Helpers`) — scrapped by Aaron; the link replaced it — 2026-11-22
- Automating the Claude desktop app through `claude://` links — they only prefill prompts and always ask before
  using a folder; scheduled tasks (Morning brief) do the job — 2026-11-23
- Being a code editor or a git client — Atlas launches the real ones and shows state — 2026-11-22
- A custom backend database or file sync — the OneDrive Lab folder is the backend (files, and each code project's
  history as one bundle); The Lab uses OneDrive's sync, it never syncs files itself. A database may only ever be a
  cache rebuilt from the files (R18) — 2026-11-22, updated 2026-11-30
- A `.git` folder inside OneDrive — OneDrive syncing it corrupts repos; code lives in `source\repos`, its history
  goes to OneDrive as one bundle file — 2026-11-29, updated 2026-11-30
- A hard dependency on Nexus — Nexus only arrives through a plugin — 2026-11-22
- Notes as a shared to-do list (Inbox / Next up / Ideas / Bugs / Done, written by chats too) — NOTES is Aaron's
  alone; Claude's list is HANDOFF, agreed ideas are ROADMAP (principles 5.0.0) — 2026-11-24
- A separate TODO.md — it duplicates HANDOFF + ROADMAP + NOTES — 2026-11-24
- Conflict resolution, rebase, stash, branch management, force-push or history editing inside Atlas — those
  need judgment; Visual Studio's Git window does them — 2026-11-25
- VS Code as the hand-off for git — Aaron works in Visual Studio Community — 2026-11-25
