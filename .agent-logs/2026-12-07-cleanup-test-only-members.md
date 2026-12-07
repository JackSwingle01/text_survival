# Cleanup: members only the tests call leave the Sim

## Hypothesis

The Sim should hold only what the game runs (the concept of #646, #707 and #812; the 2026-12-07
VitalityPriority log listed these as the next one). A token count of every `public`/`internal`
member declared in `rebuild/Sim`, against `Sim`, `Cli`, `Web/Host`, `Tools` and the page with
comments stripped, found members that only tests call. Four can be rebuilt in `TestKit` from what
the Sim already exposes, with no visibility widened and no assertion changed:

- `Body.TemperatureChangeFPerHour`: `Body.CalculateHeatBalance(...).DegreesFPerHour`.
- `Body.SevereHypothermiaThresholdF` (89.6 F): no rule in the Sim reads it; only two cold tests do.
- `Effects.GrowthOf`: the effect row's `Growth`, from `Content.Tables.Effects`.
- `GroundMemory.TrailTierAt`: read from `GroundMemory.Trails()`. Trail bits are written only between
  seen tiles (`RememberTrailTier` throws otherwise) and a tile is never unseen, so the `Seen` check
  it made gives the same answer.

Proof class: refactor.

## Revisions

(none)

## Left alone

- Seams over private state (`Pools.ExpectedTree`, `Fauna.PileOrCacheSource`, `Fauna.HuntSource`,
  `Tracks.ErosionAt`, `Ground.Column.StandingWaterDepthM`, `ContentOverrides.Applied`): moving them
  would widen a private member for the tests.
- `Traversal.CrossingMinutes`: `TripTests` asserts it equals `Trip.Terms(...).TotalMinutes`; moved
  into the tests, that assertion would check itself.
- `Travelling.Agree` and `Save.WorldToJson`: their test files are busy.
- `Ground.Column.Compact`: a snow-packing mechanic nothing in play runs ("Not built: ... route
  packing" in `Ground.cs`); deleting it deletes its tests, which this run may not do.

## Follow-ups

- `Ground.Column.Compact` is tested but never run in play; build route packing on it or delete both.
