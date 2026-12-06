# #607: Used ground painted on the map

Hypothesis:
- Changes: Signs (Sign.Level for worked, grazed, felled, picked ground), SeenSign (holds the level as read), MapView and SurfaceDto (each tile's used ground from the held signs; truth for the observer), ground-state.js (the four levels in a cell's state), terrain-core.js (the styles Jack picked on #612: worked C, grazed B, felled C, picked B, stumps 1 and 2 mixed), Scenarios (`used`), shots.mjs (`used` states).
- Affects: the map's ground under every tile with held used-ground signs; the save (a held sign's level: format hash and fixture); map rebakes when a level changes; trodden ground, routes, snow, sprites elsewhere unchanged.
- Stays green: SubstrateTests, GameHostTests (trodden, remembered ground), TileSheetTests, SaveFixtureTests after regeneration, terrain.test.mjs (reach, art names, rebake).
- First red: a GameHost test that a grazed tile seen and left still sends its grazed level out of sight fails on SurfaceDto having no Grazed.

Revised (review): TreeState.Felled counts only on limited stands, and every terrain forest is unlimited, so felled ground never existed in play → Pools.Fall counts every felled tree; Standing still reads it only for limited stands, so no stand's timber changes.
Revised (review): a scenario seeding held signs straight into memory would skip the Sim and be dropped by the next look → the `used` scenario writes real pool state (worked, grazed, picked, felled) on the nearest tiles of each terrain that have the pool, and the player stands on each to notice it; a kind a terrain has no pool for (felled on marsh) is left out, since play cannot make it.
Revised (review): the prototype's marks() runs usedAt and classify per grid point per pixel → each mark's test is kept per grid point and seed.
Revised (review): a held used-ground sign later snowed over in sight stays as read (Memories.Look keeps what it cannot make out while the trace lasts) → kept: it is #606's rule for every sign; noted in the PR.
Revised: terrain.test.mjs's patchwork (the input of the bake-alone and reach tests) gains used ground on some cells, and the reach test's far state all four kinds → those pre-existing tests now also hold the used-ground marks to the bake reach.
Revised: seed 1's camp sees only forest and one marsh tile, and every stock near it is a hidden find → the `used` scenario moves the player to the nearest place with forest, plain, marsh and hills within two tiles, each with a stock (and the forest trees), and marks the picked stocks discovered, as picking them would.
Revised: the close map is needed to see the marks at all → shots states `used-close` and `used-winter-close` zoom the map in two steps.
Follow-up: a single used tile reads at about half strength toward its edges, because levels interpolate between cell centres as in the prototype, and Jack judged 4x3 blocks there; a felled tile at level 0.8 thins its cell's tree cover by about a third. Worth Jack's eye on the `used-close` shots.
Revised (review): SurfaceDto's new 0-1 fields broke the Level suffix rule (principles-code.md naming table) → WorkedLevel, GrazedLevel, FelledLevel, PickedLevel, read by ground-state.js into the cell state's worked, grazed, felled, picked.
Revised (review): SeenSign.Level is new saved state but the fixture never held one → SampleWorld grazes camp's ground before the look; the fixture now holds a grazed sign at 0.5 and the worked signs' levels.
Revised (review): the scenario named kinds by strings, with a silent fallback for an unknown one → it uses SignKind, and lives in its own method.
Follow-up: the Slow tests Phase3GateTests.MixedRun_SavedAndLoadedEveryFewSteps_IsByteIdenticalToAStraightRun ("nothing butchered") and Phase2GateTests.ThirtyDays_SaveAndLoadAtDay15_MatchesAStraightRun (strings differ) fail the same way on origin/main (cc32c01b); not this change.
Follow-up: felled trees now count on every stand, so a chopped terrain forest keeps a Felled sign (stumps) for good and the tile sheet lists it; no NPC/food bench was run for it (`NPC_BENCH=1` NpcBenchReport against baselines' npc-bench.txt would show any shift).
