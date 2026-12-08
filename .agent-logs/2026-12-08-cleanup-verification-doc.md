# Cleanup: verification.md says what its tests check

## Hypothesis

The codebase scans came back clean (no members nothing but tests call that are not seams, no
history comments, no duplicated one-line helpers, no forwarding layers outside the body's facade).
The highest-impact unclaimed problem is doc drift in `documentation/verification.md`, an evergreen
doc agents read to replay property tests: it says the full-range fire-drying laws are skipped (both
`Direction_MoreFireHeat_NeverDriesSlower` and the torch one run, no `Skip`), that `Add` sums
`Bleeding` (bleeding left the effects for the injuries, `Bleeding.cs`; no `EffectKind.Bleeding`),
lists a `BleedMlPerHour` readout nothing has (the readouts test checks `MetabolicHeatFactor` and
`HealingFactor`), names three nightly test jobs where `nightly.yml` runs five (`steady`,
`quick-durations`), and says the gated Stryker run mutates `Effects.cs` alone (it also mutates
`Deprivations.cs`). Correct each to what the tests and configs do.

Proof class: docs.

## Revisions

## Left alone

- `Tools/Tune/Fights.Watchable` always returns true ("now that Sim reports its rounds"), but it is
  written to the tune log and asserted in `ProgressTests`: removing it changes a log field and test
  assertions.
- Dated docs (`documentation/rebuild/2026-11-*`, `specs/`) name members long gone; they are snapshots.
- `clean-room-architecture.md`'s "Today also" and "Not yet" notes: the file is claimed.

## Follow-ups

- `Fights.Watchable` and `ScenarioInfo.Watchable`: a predicate that is always true, with the
  TuneViewer reading it.
