# WEAVER — Story Weaver's files (the contract)

Story Weaver (Atlas 2.29) keeps a Literature project's story world in a **Mythos** folder inside the project. Plain
files are the truth: every entry is a Markdown note anyone can open, and Atlas only reads and writes them.

## The folder
```
<Project>\Mythos\
  Personae\   characters            (kind: persona)
  Ordines\    factions, orders      (kind: ordo)
  Loci\       worlds and places     (kind: locus)
  Relics\     objects               (kind: relic)
  Chronos\    the timeline's events (kind: event)
  Scaenae\    books, chapters, scenes (kind: book | chapter | scene)
  Scripta\    notes and lists (kind: scrap); tables as .csv (Lattice) and other files
  Images\     pictures entries use (copied in, never moved)
  ⌬ Weaver\weaver.json   the clock, the eras, the logline/genre, each generator's settings
  README.md
```
WEAVE IT (a project's first open) makes the folders and `weaver.json`; nothing else in the project changes.
The compendium (MYTHOS → EXPORT) goes to `<Project>\Exports\<Title> Mythos Bible <date time>.md`, a new file each time.

## An entry
```markdown
---
kind: persona
name: Aethra Vael
epithet: the Listener
home: Kalyx
bonds: [Mnemos:mentor:85, Ixa Thal:love:70]
aliases: [Aethra, the Cartographer]
---

# Aethra Vael

The gist: a line or two (the "lead").

## Essence
...
## Voice
...
```
- **Front matter** holds the short facts, one `key: value` per line (YAML; quoted when needed). Lists are inline
  YAML: `[a, b]`. Bonds are `name:type:strength` (0–100; one-way: MIRROR writes the other side).
- **References are by name** (case-insensitive; `aliases` count too). Renaming an entry in Atlas moves its file and
  rewrites every reference to it.
- **`## sections`** are the long text, each its own Glyph page in Atlas; `###` and deeper stay inside a section.
  Code fences are respected. Any section can be added; the defaults per kind are in `Weaver/Mythos.cs` (`Schema`).
- The fields per kind are in `Schema.Fields`. Unknown keys are kept as they are.
- Saving writes `<file>.part`, then swaps it in (`File.Replace`). Nothing is ever deleted by Story Weaver.

## weaver.json
`Clock` (what a timeline number means: year, cycle, existence...), `Eras` (`Name`, `From`, `To`, `Color`),
`Logline`, `Genre`, and `Gen` (per generator: `Provider` local|openai, `Endpoint`, `Model`, `Temperature`, `TopP`,
`MaxTokens`, `Canon` none|linked|all, `Style`, `Length`). The online key is never here: it lives in Atlas's settings
(`WeaverKey`).
