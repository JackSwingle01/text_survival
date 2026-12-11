# Ratchet one-type-per-file: Combat.cs, CombatObserver.cs (#947)

Hypothesis: a move only. Both files sit in `Sim/Combat/`, a folder named for the partial `Combat` they
are parts of, so the new files go beside them and no folder is made. `Combat.cs` keeps its part of
`Combat`; `Cell`, `Fighter`, `CombatUnit` and `Encounter` get their own files. `CombatObserver.cs`
keeps its part of `Combat` (`Watch`, `Record`, `Report`); `ICombatObserver` goes to
`ICombatObserver.cs`. No behaviour changes; the world fingerprint proves it.

- Revised: no scout or design-review sub-agents, as in #933's and #863's runs. The ticket fixes every
  placement rule, and the fingerprint and the fast suite check the result.
- Revised: every enum and bodiless record in `Combat.cs` stays with `Combat`. `Awareness` is read by
  `CombatUnit` once and by `Combat` throughout; `Formation` and `DroppedWeapon` are a property each on
  `Encounter` and used by `Combat`'s code; the rest are used only by `Combat`. None has a clear other home.
- Revised: `CombatRoundView` and `FighterView` go with `ICombatObserver`: they are what its one method
  takes, and `Combat.Report` only builds them to hand over.
- `Combat.cs` lost both `using` lines (`System.Numerics` to `Cell.cs`, `System.Text.Json.Serialization`
  to `CombatUnit.cs` and `Encounter.cs`). `CombatObserver.cs` kept only its namespace line.
- Revised: the comment ratchet failed for `CombatUnit.cs` (27%) and `Encounter.cs` (24%); their comments
  were within the limit inside `Combat.cs`. Both go on `OverCommentLimit` at their share, as the job's
  "any list a failing test names" says. No comment was edited.
- `.github/parentheticals-allowed.txt`: `Combat.cs` 21 splits into `Combat.cs` 18 and `CombatUnit.cs` 3;
  `CombatObserver.cs` 3 moves to `ICombatObserver.cs` 3.
- No other references: no stryker glob, `mutation-paths.txt` line, `SimFile` lookup or current doc in
  `documentation/` names either path. `EnumCatchAll`'s `Combat.cs:TypeOf`, `WhereThingsGo`'s `Combat.cs`
  (SelectFormation) and `OneMindArchitecture`'s `InputReaders` entry stay true: those members stay in
  `Combat.cs`. `rebuild/Tools/TuneViewer/README.md` names `CombatObserver.cs` as the trace hook; `Watch`
  still lives there, so it stays.
- Checks: the fast suite's one failure was the comment ratchet above (3082 passed); after the entries it
  passes in full. The fingerprint is the same on seeds 1 to 4. The ratchet's remaining command no longer
  prints either file.
- Revised: no `mp:code-review` pass. The diff is a line-for-line move plus list entries, and the
  fingerprint is a stronger check of a move than a read.
