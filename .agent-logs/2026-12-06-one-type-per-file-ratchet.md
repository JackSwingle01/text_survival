# Ratchet: one type per file

Hypothesis: the rebuild packs many types into one file (`Ids.cs` 18, `Items.cs` 10). A ratchet holds
each file to one counted type: classes, structs, interfaces and records with a body. Enums and bodiless
records may stay beside the type they serve, so closed families of one-line records (`WorldEvent.cs`,
`Dto.cs`) stay as they are; the parts of a partial type count once, so topic files (`BodySurvival.cs`)
stay. Read through Roslyn's syntax tree, with no semantic model, so it is cheap. Scope: `Sim`, `Cli`,
`Web`, `Tools`; test projects exempt. Today: 50 files, 145 types past their first.

Decisions (Jack, in conversation): a folder for every split, even of two files; state + rules pairs
(`CacheState` + `Caches`) split like any other; the comment limit gets a floor first (separate PR,
`claude/affectionate-keller-smmk32`), so a split-off small type keeps its why.

Revised: `Activity.cs` holds `ActivityDef` and `ActivityDef<T>`; the check keys types by name and arity,
so both count, and the message shows the type parameters.

Revised: `rebuild/Sim.Tests/mutation-paths.txt` names `rebuild/Sim/Body/Body.cs` by path, and the Stryker
`mutate` globs name `Effects.cs`, `Deprivations.cs` and `BodySurvival.cs`; a split that leaves them
behind silently drops types from mutation testing, so the job names both.

Evidence:
- `OneTypePerFileTests` green with today's list; its unit test pins what counts.
- `ratchets.py run --dry-run` files `Ratchet: one-type-per-file — Fauna.cs, Species.cs`, 48 more after.
