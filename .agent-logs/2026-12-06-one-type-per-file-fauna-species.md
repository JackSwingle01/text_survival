# Ratchet one-type-per-file: Fauna.cs, Species.cs (#819)

Hypothesis: `Fauna.cs` counts two types (`HerdMind`, a record with a body, then the partial `Fauna`) and
`Species.cs` two (`SpeciesStats`, a record with a body, then `SpeciesTable`). The move gives `HerdMind`,
`SpeciesStats` and `SpeciesTable` files of their own in new folders `Animals/Fauna/` (with Fauna's other
partials, `Needs.cs`, `Kin.cs`, `Scavenging.cs`) and `Animals/Species/`. Tests that name files go by file name
only (`AnimalMindTests.MindFiles`, `SpeciesLoadingFiles`, `EnumCatchAll`'s `Fauna.cs:ActivityPct`), and every
file keeps its name, so none of their lists change. No Stryker glob or mutation path names these files. The
world fingerprint stays the same.

Revised: scout and design review done inline, not by sub-agents: a move-only change whose rules the issue
spells out, and whose check (the fingerprint, the ratchet test) is an equality, not a judgement.

Revised: where the enums and bodiless records went. `Fauna.cs` keeps `HerdBehavior`, `Diet`, `HerdActivity`,
the activity records and `SightingPools` (used by Fauna's code; `HerdBehavior` and `Diet` are also fields of
`SpeciesStats`, so "most" is unclear and they stay with the file's main type). `Species.cs` keeps only the
`Species` enum, the type it is named for. `SpeciesStats.cs` takes `Group`, `ActivityPattern`, `Ability`, `Role`,
`Temperament`, `Motion`, `PersonBuild` and `FatRange` (the row's fields); `SpeciesTable.cs` takes `Sex` and
`Running` (its parameters and return type).

Revised: `HerdMind.cs` alone is at 27% comment lines (its property docs), over the 10% limit, so it joins
`CommentHygieneTests.OverCommentLimit` at 27, a list entry the job allows. `Fauna.cs` was under the limit
together with them.

Revised: `clean-room-architecture.md` paths updated for `Species.cs`, `Fauna.cs` and `Needs.cs`.

Evidence: `OneTypePerFileTests` green; fast suite (`Category!=Slow`) 3015 passed, 0 failed; fingerprint
against origin/main: "same: no behaviour change on seeds 1 2 3 4"; the ratchet's remaining command prints
neither file.
