# Cleanup: every Sim member is one the game runs

## Hypothesis

A survey of the Sim's public and internal members, counting their names across the Sim, CLI, host,
page and tools, found three that the game never reads:

- `Carcasses.FrozenThroughHours` (24): nothing reads it, tests included. `FreezeThrough` sets a
  carcass frozen solid at once, and nothing counts the hours.
- `Scent.ScentSourceLevel` (0.5): nothing reads it. The `ScentSource` tag it was the threshold for has
  been removed, along with the rest of the tags.
- `Population.BirthsPerHeadPerGameDay`: only `SlowClockTests` calls it, while `Renew` works out the
  same rate inline twice (`row.BirthsPerHeadPerDay * SlowClock.Factor`). So the test checks a copy, not the
  rule the game runs. `Renew` now reads it through a private overload on the row. Each product is the
  same double in the same order, so no number moves.

Proof class: refactor.

## Left alone

- `Scent.FullLevel`: only tests read it, but it is the top of the named scale of levels
  (2026-12-08's cleanup left it for the same reason).
- `ContentOverrides.Applied`, `Save.WorldToJson`, `ActivityDef.HasHold`/`HasPageKind`,
  `Ground.Column.StandingWaterDepthM`: seams over private state for the tests, the fixture
  regeneration or the architecture tests.
