# Cleanup: delete the kin members #880 left without a caller

## Hypothesis

The Sim should hold only what the game runs. #880 (one mind for every agent) moved the animals'
decide into `Minds/Deciding/` and left four members of `Fauna` in `Kin.cs` with no caller anywhere,
tests included: `WithKin`, `SideCount` (read only by `WithKin`), `KinSenseTiles` and
`KinLookEveryMinutes`. `March.cs` and `Keeping.cs` have their own private constants with those two
names; those are the ones read, so a plain grep shows hits that are not `Fauna`'s. Deleting the four
changes no behaviour.

Found by a scan for members whose only mention is their declaration, then checked by hand for
shadowing names.

Proof class: refactor.

## Left alone

- Members only the tests call (`Ground.SetClassState`, `Save.WorldToJson`, `Fauna.PileOrCacheSource`,
  `Fauna.HuntSource`, `Pools.ExpectedTree`, `Ground.Column.StandingWaterDepthM`, `Scent.FullLevel`,
  `ContentOverrides.Applied`): test seams over private state, or part of a named set, as the earlier
  runs judged them.
- `Work.DoneKg` and `Fauna.Mobile` have no caller in the Sim either, but `Work.cs` and `Fauna.cs` are busy.

## Follow-ups

- `Work.DoneKg` (no caller) and `Fauna.Mobile` (only a test calls it), once their files are free.
- Live docs still name the mind types #880 removed: the parity checklist (`HerdMind`, `PersonMind`),
  `2026-11-20-short-loop-plan.md` (`PersonMind`) and `rebuild/Tools/SimReplay/README.md` (`AnimalMind`).
