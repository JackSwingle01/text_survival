# Ratchet one-type-per-file: Body.cs, BodySurvival.cs (#863)

Hypothesis: a move only. `Body.cs` gives `Tissue`, `Region`, `BodyState` and `DamageResult` their own
files beside it in `Sim/Body/`; `BodySurvival.cs` gives `SurvivalContext`, `SurvivalDelta` and
`HeatBalance` theirs. Both keep their part of the partial `Body`, so no folder is made. No behaviour
changes; the world fingerprint proves it.

- Revised: no scout or design-review sub-agents. The ticket fixes every placement rule, and the
  fingerprint and the fast suite check the result; a scout would only repeat the grep below.
- Revised: the enums (`BodyKind`, `BodyFunction`, `TissueKind`, `DamageType`, `BodyTarget`) and the
  bodiless `DamageInfo` stay in `Body.cs`. Counted per type in the two files, the partial `Body` uses
  each most, apart from `BodyKind`. `BodyState` uses `BodyKind` 5 times there and `Body` uses it 3
  times, but `Body`'s other partial files use it too. That makes the call unclear, so it stays with the
  main type.
- Revised: `Precipitation` stays in `BodySurvival.cs`. `SurvivalContext` and `Body` use it twice each,
  so the call is unclear and it stays with the main type.
- `Body.cs` lost its `using System.Text.Json.Serialization;`: nothing left there uses it.
- Revised: the comment ratchet failed for three new small files (`BodyState.cs` 18%, `SurvivalContext.cs`
  15%, `Tissue.cs` 23%). The comments were within the limit while they shared the big files. They are
  now on `OverCommentLimit` at their current share, as the job's "any list a failing test names" says.
  No comment was edited.
- Stryker `stryker-config.body.json` now also mutates `SurvivalContext.cs`, `SurvivalDelta.cs` and
  `HeatBalance.cs`. `mutation-paths.txt` adds `BodyState.cs`, `Region.cs`, `Tissue.cs` and
  `DamageResult.cs` next to `Body.cs`.
- Docs: `BodySurvival.cs` still holds the survival half of `Body`, so the mentions in `verification.md`,
  `clean-room-architecture.md` and `mutation.yml` stay true. `EnumCatchAll`'s `Body.cs:` keys name
  members of `Body`, which did not move.
- Checks: `Architecture` tests pass. The fast suite passes (3108 passed, 2 skipped). The fingerprint is
  the same on seeds 1 to 4. The ratchet's remaining command prints 46 files, neither of these.
- Revised: no `mp:code-review` pass. The diff is a line-for-line move plus list entries, and the
  fingerprint is a stronger check of a move than a read.
