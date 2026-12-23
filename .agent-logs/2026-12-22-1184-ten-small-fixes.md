# #1184: Ten small fixes from the loose ends: names, one source for a number, dead references

Hypothesis:
- Changes: `Report`, `Priorities`, `Carcasses`, `Ground`, `Shelters` and `names.json` in the Sim; `ViewBuilder`, `Scenarios`, `BandHost` and `TileMenu` in the web host; `Fights`, `Trace` and `Progress` in Tune with the TuneViewer; `ratchets.md`; test comments.
- Affects: nothing in play. The rest priorities and the rest bar turn at the same debts; the fuel floor counts the same stock, since content only makes fuel stock need an axe; "2 chagas" reads "2 chaga". `Shelter.FromFind` is a saved member, so its rename changes `Save.Format` and an old save stops loading, as `save-format.md` says it does before release.
- Stays green: `PrioritiesTests`, the rest bar's test in `GameHostTests`, `ConservationButcheringTests`, `SaveFixtureTests`, `Tune.Tests`, the world fingerprint once the renamed member and the format hash are put back.
- First red: a `ReportTests` case whose fuel stock needs a shovel fails because it counts as "with an axe"; a `NamesTests` row fails on "2 chagas".

Design:
- The rest tiers' one source is `Priorities.RestLineMinutes(species, priority)`: the sleep debt a priority starts at. `RestPriority` compares with it and `ViewBuilder.RestedPct` draws its bar through it. It sits in `Priorities`, where every other priority's lines are, and `SleepDebt` keeps knowing nothing of priorities.
- `Carcasses.AllCutBelowKg` is the one threshold both `AllCut`s and `SplitCut` read.
- Renames: `GroundState` to `GroundClassState`, `packingLevel` to `snowPackingLevel` as `Surface.GroundTraversalFactor` calls it, `FromFind` to `FindPoolIndex`.
- Every fight can be watched, so with `Watchable` go what only an unwatchable fight used: `Replays.NoHook`, `ReplayResult.TraceNote`, the null `Frames`, and the viewer's `traceNote`.

Revised (review): no one is here to agree the seams → chose `Report.WorkHourTableHours`, which catches stock counted under the wrong tool and misses which stock content places, and `Names.Amount`, which catches the plural. The rest are renames and moves that existing tests cover.
Revised (review): `MapGen` is internal and the web host is no friend of the Sim's, so `Scenarios.cs` cannot read `MapGen.Manhattan` → `MapGen` is public, rather than a second copy of the distance in `Map` or the whole host seeing the Sim's internals.
Revised (review): fuel stock that needs a tool other than an axe is in neither count, not by hand → the test asserts both.
Revised (review): `FindPoolIndex` reads as a verb → `PoolIndex`, as `PoolId.Index` calls it, for the parameters too.
Revised (review): `2026-11-21-effects-for-bodies-and-things` is the record `ExposureTests` meant → it names it. No record covers the square-root wind in `ConvectionTests` → the reference goes.
Revised: `Carcasses.TakeReady` held a third copy of the 0.01, whether a resource is all cut → it reads `AllCutBelowKg` too.
Revised: every fight has frames, so `app.js`'s no-rounds branch and the replay's unread `info` were dead → removed with `traceNote`. `ProgressTests` checked the removed members → it checks that every replayed fight has frames.
Revised: "Review N:" history also stood in `AnimalTests`, `ArchitectureTests`, `CombatTests`, `Phase3GateTests`, `OddsTests`, `ReportTests` and a `MakeTests` heading → those went too. "Body review B4" and its like stay: they name findings in `2026-11-21-body-review.md`.
Revised: `Phase2GateTests` and four more places in the web host held the same inline distance → they read `MapGen.Manhattan` too. `GameHostTests` keeps two sums over a track's drawn ends, which are view fields and no `TileId`.
Revised (review): `PoolIndex` lost that the shelter was found, which `ReplacedBy` reads from its being null → `FoundPoolIndex`.
Revised (review): `ExposureTests` lost emergent-world-design §3.4, which holds the formula, and the same section states the square-root wind → both headers name it.
Revised (review): the `OddsTests` comment was false for light snow, and three in `SkillsTests`, `KillChainTests` and `AnimalTests` overstated or lost their why → reworded. "Review" history in `SubstrateTests`, `StepRulesTests` and `ContentStrictTests` went as well.
Revised (review): the review would move the distance to `Map` or `TileId` rather than make `MapGen` public → kept as built, since the issue names `MapGen.Manhattan` and about ninety places call it; the pull request says so.
