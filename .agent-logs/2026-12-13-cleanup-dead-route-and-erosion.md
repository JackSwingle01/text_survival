# Cleanup: members the game never runs leave the Sim

## Hypothesis

A token count of every Sim member's name across the Sim, the host, the CLI, the tools and the page,
with comments stripped, found three members that the game never runs, in files that no other agent is
working on:

- `PlanRunner.WalkRoute`: nothing calls it, tests included. The march walked its way out through it
  until #982; the march now hands its leg to the decide loop as a `Next` with a `Route`.
- `Fauna.Mobile`: a private helper that nothing calls.
- `Tracks.ErosionAt`: only `TracksTests` reads it. The game ages prints by `WeatheringAt`, the sky as
  the tile lets it in, so the open-sky erosion clock, its cache `World.ErosionCache` and its helper
  `ClockAt` only served the tests. The clock moves to `TestKit.ErosionAt`, with its cache in a
  per-world `ConditionalWeakTable`, and the tests read it from there. No assertion changes.
  `ErosionPerMinute` stays: `WeatheringPerMinute` builds on it.

Proof class: refactor.

## Left alone

- `Travel.CrossingMinutes`, `Ground.SetClassState`/`Compact`/`StandingWaterDepthM`, `Scent.FullLevel`,
  `Map.TerrainProps`: only tests read them, but their files are busy in other agents' work.
- `LocationDef.Traits`: no code reads it, but `locations.json` fills it on every place, and the
  loader refuses an unknown field, so removing it means editing content.
