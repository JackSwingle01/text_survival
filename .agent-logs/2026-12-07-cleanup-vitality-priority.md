# Cleanup: delete Priorities.VitalityPriority, which nothing calls

## Hypothesis

The Sim should hold only what the game runs (the concept of #646, #707 and #812). A token count of
every `public`/`internal` member declared in `rebuild/Sim` against `Sim`, `Cli`, `Web/Host` and
`Sim.Tests` found two members with no caller at all: `WorkSession.DoneKg` and
`Priorities.VitalityPriority`. Earlier cleanup logs (2026-12-04, 2026-12-06) flagged
`VitalityPriority` and left it only because its file was busy then; it is not busy now.
`HealthPriority` keeps reading the vitality lines (`HealthCriticalVitalityPct`, `HealthNeedVitalityPct`),
so they stay. Proof class: refactor.

## Revisions

(none)

## Left alone

- `WorkSession.DoneKg`: no caller, but a saved field; dropping it changes the save format.
- Members only the tests call (`Pools.ExpectedTree`, `Travelling.Agree`, `Body.TemperatureChangeFPerHour`,
  `GroundMemory.TrailTierAt` and others): test seams over state the game keeps, a separate concept.
- `BodyTierTests.TierBreachesToday`: an exception list empty since #199; a test-only change, smaller
  than dead code in the Sim.

## Follow-ups

- `WorkSession.DoneKg` is saved and read by nothing; dropping it needs a save change.
