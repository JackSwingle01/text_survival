# Cleanup: members only the tests call leave the Sim

Hypothesis: four public Sim members are called by nothing but tests, each a one-line wrapper over public
or internal reads the tests can make themselves: `Fire.WarmthFor` (`Exposure.At(...).Warmth`),
`Traversal.IsHazardous` (`PaceMatters(FallPct(EffectiveHazardLevel))`), `Traversal.SurfaceExcessMinutes`
(one GroundTests use) and `Exposure.OpenAirF` (`Walking(...).AirF`). The Sim should hold only what the game
runs (the same rule as the merged cleanup that moved `DistanceFromEdge` into the tests). Fix: delete them;
the two used across several test files become `TestKit` helpers, the other two are inlined at their callers.
`ArchitectureTests`' exposure rule drops `OpenAirF` from its banned names, since it no longer exists. No
assertion changes. Proof class: refactor.

Survey also found, not taken:
- `Fire.StartChancePct` is test-only too, but `OddsTests.FireOdds_AreTheOldNumbers_AndAddUp` asserts it
  equals `StartOdds(...).TotalPct`; deleting it means deleting that assertion.
- `Combat.DetectionRisk`, `Needs.HuntSource`, `Needs.PileOrCacheSource` and `Pools.ExpectedTree` are
  test-only, but they wrap private code; moving them would widen the Sim's interface.
- `GroundMemory.TrailTierAt` is read only by tests: remembered trail tiers are written in play and never read.
- `BodySurvival.ComfortTemperatureF`, `SevereHypothermiaThresholdF` and `TemperatureChangeFPerHour` are
  test-only, in a busy file.
