# CLAUDE.md — working in the Atlas repo

Follows **Atlas Development Principles**, which live in this repo in `principles/` (README first;
github.com/AaronPierdon/Atlas/tree/main/principles). This app's own version is in `.catalyzer-principles`. Read
them before working (at least the CHANGELOG since that version). Rules below only add to them.

This repo is two things:
- **the app** (`src/`, `plugins/`, `tools/`, `docs/`);
- **the rulebook every app follows** (`principles/`).

Changing `principles/` changes the rules for every app:
- use `principles/PROMPTS.md` → *Change the principles*: pick MAJOR / MINOR / PATCH, bump `principles/VERSION`, and
  add a CHANGELOG entry that says what an app must do;
- never edit a rule without a changelog entry;
- when the app adopts a change itself, bump `.catalyzer-principles` too.

New chat:
1. Check the link (below).
2. Read this file, the principles (README, 05-RULES, the CHANGELOG since `.catalyzer-principles`), then
   `docs/HANDOFF.md`, `docs/ROADMAP.md` (*Now*) and `git log --oneline -20`.
3. Skim `docs/SUMMARY.md`, and read `docs/ARCHITECTURE.md` for the part you'll touch.
4. `docs/NOTES.md` is Aaron's. Read it when he asks you to pull his notes in; never edit it.

Every piece of work ends committed and pushed through the link, straight away, without asking (principles 05 rule
11). If this repo is in The Lab (its upstream is `vault`), push only to GitHub with `git push origin HEAD`, never a
bare `git push`; Atlas saves to OneDrive itself.

This file is the project's instructions: the Claude project's own instructions only point here.

Atlas is the hub the principles assume (07-APP-REPO), so a change to the conventions it reads changes both repos
together: `catalyzer.json`, `docs/NOTES.md` (its format and the notes drawer), `.catalyzer/link`, `principles/templates/`
(New code project copies them), `_Catalyzer\catalyzer.json` (The Lab's project marker).

Atlas is Aaron's project command center: a WPF / .NET 10 dashboard, extensible through plugins. GitHub: `AaronPierdon/Atlas`, branch `main`. On the PC it lives at `C:\Users\Aaron\source\repos\Atlas`, next to `Nexus`.

## Shape
- `src/Atlas.Sdk` — **the plugin API**.
  - Change it only by adding. Bump `Api.Version` when something new arrives. Never remove or rename anything.
- `src/Atlas` — the app.
  - Owns its theme layer (`Cz*` resources). It must never reference Nexus or any plugin.
- `plugins/*` — plugins. Each builds to `<install>\plugins\<Name>\`.
  - `Atlas.Nexus` → `NexusPlugin.dll`. It uses Nexus only through `Nexus.UI.Wpf.NexusPublicApi` (Nexus repo, `src/Nexus.Kit/Parts/NexusPublicApi.cs`).
  - `Atlas.Link` → `LinkPlugin.dll`. The LINK chip: a hidden Windows terminal per repo, for chats (`docs/design/LINK.md`).
  - `Atlas.Helpers` → `HelpersPlugin.dll`. A project's long-running scripts, hidden, from its card.
- Docs (principles 07):
  - `docs/SUMMARY.md` (what it does) · `ARCHITECTURE.md` (what it's built from, and why) · `HANDOFF.md` (last
    session, next, bugs, gaps) · `ROADMAP.md` (agreed ideas in chunks, decided against) · `NOTES.md` (Aaron's);
  - contracts in `docs/design/`: `LAB.md` (The Lab: the frozen spec) · `LINK.md` (the link) · `PLUGINS.md` (plugin
    API) · `MANIFEST.md` (catalyzer.json and the Lab marker) · `WEAVER.md` (Story Weaver's Mythos files).

## Running things on the PC (start here)
```bash
bash .catalyzer/link/run.sh --status            # ACTIVE = you have a hidden Windows terminal in this repo
bash .catalyzer/link/run.sh -t 600 -f tools/snap.ps1          # build + render every theme to _devSpace/snap
bash .catalyzer/link/run.sh 'git status; git log --oneline -5'
bash .catalyzer/link/run.sh -s -f tools/install.ps1           # install: survive mode (it restarts Atlas itself)
```
- If it's OFF, ask Aaron to click **LINK** on the Atlas card. Until then, the fallback is the Nexus helper
  (`script catalyzer build|snap|install|repo|git`, see `Nexus/_tools/scripts/catalyzer.ps1`).
- With the link on, **edit the PC copy directly** (the device shell sees this folder) and run git, builds and installs
  through the link. Git runs on Windows with Aaron's credentials; don't run git from the Linux VM (it can't delete
  its lock files there). The tarball sync in HANDOFF is only for when nothing else works.

## Rules
- Scratch goes in `_devSpace/` (git-ignored).
- Root layout follows principles 07, with two extra folders: `plugins/` (bundled plugins) and `principles/` (the
  rulebook lives here). That's an **EXCEPTION** to "nothing else at the root", because this repo is the hub.
- Look matters: chamfered glass, glow, decode-in text, nothing pops. Every colour comes from the theme. No literals in UI code.
- No console windows, ever: git and helper processes run hidden (`CreateNoWindow`).
- Installing Atlas restarts it (and everything its link and helpers were running): say so to Aaron first.
- **Versions:** `<Version>` in `src/Atlas/Atlas.csproj` is the only version. Every change that ships bumps
  it: PATCH for fixes and small touches, MINOR for a new feature, MAJOR only when Aaron says something big changed.
  Push it, and Aaron's Atlas shows UPDATE after he pulls (one click installs on top).
- Settings: `%APPDATA%\Atlas\settings.json`. Use `--snapshot <dir>` to render every theme, and look at the PNGs after UI changes.
- The Nexus repo's hard rules still apply to anything there:
  - never print the SQL password;
  - never look in `repos\archives`;
  - warn Aaron before installs that restart Nexus.
- Commit messages end with the attribution lines the session asks for.
