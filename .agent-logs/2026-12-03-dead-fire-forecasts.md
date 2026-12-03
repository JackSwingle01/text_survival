# Cleanup: Fire.Forecast is the one fire forecast

Hypothesis: `Fire.ForecastLight` (strike odds and flame hours for one strike) and `Fire.WillCatch`
(whether a fuel put on now catches) have had no reader since the NPC moved to `Fire.Forecast` (#270);
only their own agreement tests call them. `ForecastLight` is a second answer to what `Fire.Forecast`
answers ("the one answer to what fire can be had"), so it breaks "Single source of truth" and fails the
deletion test: deleting it removes no complexity from any caller. Fix: delete both, `LightForecast` and
`IfLit` with them, the tests that call only them, and their names in the Forecast row of "Where things
go". `NoStrike_IsForecastAbove95Pct` keeps its `StartOdds` bound, which is what the verb shows. No
behaviour changes, so the proof's class is refactor (world fingerprint).

Survey also found, not taken: two members with no caller (`BodySurvival.ClothingHeatStoredF`,
`Ground.Impassable`), `Pools.ExpectedTree` and about 20 more Sim members only tests call;
`SpeciesNamedInCode` and `MayCallDirectly` are exception lists with no `dev/ratchets.md` section.

Follow-up: the remaining test-only Sim members, judged one by one (some are test seams on purpose).
