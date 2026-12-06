# Cleanup: members only the tests call

## Hypothesis

The Sim should hold only what the game runs (the same concept as #646 and #707). A token count of
every `public`/`internal` member declared in `rebuild/Sim` against `Sim`, `Cli`, `Web/Host` and `Tools`
found three whose only callers are tests:

- `Fire.StartChancePct`: a wrapper over `Fire.StartOdds(...).TotalPct`, which every game caller reads.
- `Combat.DetectionRisk`: a wrapper over the private `ExposedDetectionChance` at `StalkStepMeters`; the
  game calls `ExposedDetectionChance` with the step's real metres.
- `Body.ComfortTemperatureF`: a calibration formula for clo, read by two `SurvivalTests` only.

The tests keep their checks: `FireTests` reads `StartOdds(...).TotalPct`, `CombatTests` calls
`ExposedDetectionChance` (now `internal`) at `StalkStepMeters`, and `ComfortTemperatureF` moves into
`SurvivalTests` beside `StillAir`. `OddsTests` drops the one line that compared the wrapper with the
odds it wrapped. Proof class: refactor.

## Revisions

- Dropping `ComfortTemperatureF` took six code lines out of `BodySurvival.cs` and left it at 10.05% comments, over `CommentHygieneTests`' limit. Deleted the comment on `Bleed`, which only restated `body.WoundedBy ?? BloodLoss`.

## Left alone

- Test-only constants that sit in a table of their kind: `Body.SevereHypothermiaThresholdF` (the
  temperature thresholds), `Scent.FullLevel` (the scent levels).
- `Effects.GrowthOf`, `GroundMemory.TrailTierAt`, `Ground.Column.StandingWaterDepthM`: reads of state the
  game keeps, beside the members it does call.
- `Save.WorldToJson`: the save fixture's writer.
- `Priorities.VitalityPriority`, `Needs.HuntSource`, `Needs.PileOrCacheSource`: busy files.
- `WorkSession.DoneKg`: no caller at all, but a saved field (save format).

## Follow-ups

- `WorkSession.DoneKg` is saved and read by nothing; dropping it changes the save.
