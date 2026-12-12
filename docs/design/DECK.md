# DECK — the regions, the flip, the info pane, the activity matrix

The contract for Atlas's next look (asked by Aaron 2026-12-12, built in chunk S of ROADMAP). Demos: the Claude
canvas *Atlas deck redesign demos* (three artboards: the deck, the accent kit, the activity matrix). Where a demo and
this file disagree, this file wins. Status: **locked 2026-12-12 and built in 2.25.0** (Aaron's answers are at the end of
this file).

## Why
Three rows of buttons (main tabs, filters, tools) read as one wall. They need telling apart without the old full
borders: holographic accents, animated separators, clean geometry (Aaron's marked-up reference: the micro-number
rulers, the pip rows, the segmented bars, the pill rail, the tag frames, the mosaic block with "bottom toggle info
pane"). Then: room to move the bars (top rows or a side bar), and an info pane that tells the story of whatever is
selected, with a contribution-style activity grid built from Atlas's own data.

## D1 — Three regions, each with a role colour
| Region | Tag | Holds | Role colour (theme role, never a literal) |
|---|---|---|---|
| NAV | `NAV·01` | HOME, CODEX, CATALYZER, WAREHOUSE | Accent (moves you) |
| FILTER | `FLT·02` | ALL, GROUPS, REMOTE INBOX, SOFTWARE and the type tabs (or a section's own sub-tabs) | Select (what you see) |
| TOOLS | `OPS·03` | ADD PROJECT, LAB PROJECTS / LOCAL PROJECTS, OPEN THE LAB (or a section's own actions) | Warn (acts) |

Each region carries, and only these:
1. **Tag**: a small chamfered tag in the role colour (code + a mono micro-caption, e.g. `MAIN // 04 DECKS`).
2. **Micro-ruler**: one line of tiny mono numbers under the tag, with a light sweeping through it.
3. **Two corner brackets** (top-left, bottom-right: the chamfer's pair) and a floor light fading downward.
   **Never a closed border.**
4. **Pip row** under NAV and FILTER: one pip per button, the active one lit. FILTER also shows a **level bar**
   (shown / total) at its right.
Between regions: a **segment split**, a column of small cells lighting in turn (vertical in the top layout,
horizontal in the side bar). The button style stays `CzButton`.

## D2 — The flip: TOP rows or a SIDE bar
- A FLIP button in the header switches NAV + FILTER + TOOLS between the **top** (rows across, as today) and a
  **side bar** on the left (about 270 px, regions stacked, buttons wrapping).
- In the side bar, a **pill rail** runs down its edge: a long pill per region, the one in view lit; clicking one
  scrolls to it.
- The choice is saved (`Prefs.DeckLayout` = `top` | `side`). Feedback-pace animation (~300 ms): the regions slide
  to their new place; no flash of an empty layout.

## D3 — The info pane
- Docked **bottom**, docked **right**, or **off** (`Prefs.InfoPane`). The header's PANE button cycles them; the
  **mosaic handle** in the footer (the selection's last 7 weeks as 7×7 pixels) opens and closes it.
- Its **lit edge** faces the content (top edge when bottom, left edge when right); it slides in from that edge.
- Bottom: three columns (who / matrix / share), wrapping when narrow. Right: the same stacked, matrix at 26 weeks.

## D4 — Selection (future-proofed for multi)
- `Selection { Kind: None | One | Many | Group; IReadOnlyList<Project> Projects; string GroupId }`. The info pane
  always works from the list (one project = a list of one), so multi and group need no second code path.
- Click a card: select it alone. **Ctrl or Shift-click**: add or drop it. A **MULTI-SELECT** toggle in the pane does
  the same for touch. Esc clears. A group card (GROUPS) or a group's chip selects the group.
- Selecting never filters the board; it only drives the info pane (and a selected card's look: select-colour rim
  and an inner glow).
- Kept by folder path (later by `catalyzer.json` id, R18), so a rescan keeps it.

## D5 — What the info pane says
- Tag: `SINGLE` (accent), `MULTI · n` (warn), `GROUP` (select); a title; one line (the project's description, or
  what was added up).
- Metrics over 365 days: COMMITS, ACTIVE DAYS, BEST STREAK, FILES TOUCHED, NOTES, LAST ACTIVE.
- The activity matrix (D7) with layer toggles and a less-to-more legend.
- Single: the current streak. Multi or group: **share of the work** per project (bars, largest first).

## D6 — The activity index (our own metadata)
Per project, per day, last 365 days, four counts:
| Layer | Where it comes from |
|---|---|
| COMMITS | `git log --all --since=365.days --author=<git user.email> --format=%ad --date=short` (one read per repo, in `Repo` with the git state) |
| FILES | last-write dates in the repo's work tree (not `.git`, `bin`, `obj`, `_devSpace`, `node_modules`) and in its Lab folder; a Lab-only project uses its Lab folder alone |
| NOTES | dated lines in `docs/NOTES.md` (`- yyyy-mm-dd hh:mm — …`) and the project's Codex notes |
| SYNCS | Atlas's own log: saves to OneDrive and pushes for that repo |
- Two commit counts: **yours** (this PC's `git user.email`) and **global** (everyone's). A tiny YOURS | GLOBAL switch
  sits beside COMMITS in the info pane.
- Cached at `%LOCALAPPDATA%\Atlas\activity\<hash>.json` for 15 minutes, rebuilt off the UI thread (at most 40,000
  files walked per folder). Nothing new to sign in to. Tests against throwaway repos and folders.
- A fifth layer, **GITHUB · ACCOUNT**: GitHub's own contribution calendar (GraphQL `contributionCalendar`) for the
  whole signed-in account, not the selection. Only with a quiet GitHub sign-in already on the PC; never opens one.

## D7 — The matrix control
- One control, three modes: **Grid** (GitHub's 7 × weeks shape; the default), **Strata** (a strip per layer, a
  column per week: what the work was), **Comb** (hex cells; the reactor's shape).
- `Weeks` = 52 docked bottom, 26 docked right. Five levels by quarters of the selection's busiest day; one layer on =
  that layer's colour (commits accent, files select, notes warn, syncs a fourth theme role), several = accent;
  the top level glows.
- Cells decode in left to right when the selection changes; a soft light sweeps across; the tooltip gives the date
  and each count.

## D8 — Motion and energy
- Ambient pieces (ruler sweep, segment split, matrix sweep) run at ambient pace: still on low energy.
- Feedback pieces (flip, pane slide, selection, cells decoding in) run at feedback pace. Reduce motion: none of it.
- Everything works with the UI and CARD size sliders (2.24).

## D9 — Checks
- Snapshots for each combination: top / side × bottom / right / off, plus single, multi and group selections.
- Tests: the activity index (counts per day, the author filter, incremental rebuild, Lab-only projects), the
  selection rules (click, toggle, group, rescan keeps it).

## Aaron's answers (2026-12-12)
1. Matrix default: **Grid** (Strata and Comb one click away).
2. Selection **only drives the info pane**; it never filters the board.
3. Side bar: **fixed** at 270 px.
4. Commits: undecided, so **a tiny YOURS | GLOBAL switch** beside COMMITS in the pane (default yours).
5. GitHub's calendar: **yes**, in the info pane (maybe on the card later, with the cards' own redesign).
- The cards are **not** touched in this chunk (their redesign comes next); a selected card gets a rim drawn over it.
