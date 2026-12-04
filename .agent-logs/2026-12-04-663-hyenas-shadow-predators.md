# #663: Hyenas shadow feeding predators and packs

Hypothesis:
- Changes: `rebuild/Sim/Animals/Scavenging.cs` (`Fauna.Scavenge` gains a hyena branch: on the carrion look clock, a predator of another kind holding a kill, or a pack, within `CarrionRangeTiles` draws it to a tile beside it, where it waits; the old game's "one tile away"); tests in `KillChainTests` and `HerdTests`.
- Affects: hyenas reach `Scavenge` when nothing is due or a food plan finds nothing (`Needs` returns null); today they stop at the `!= Opportunist` gate and idle. Moving in on the kill stays the planner's: once the predator leaves, the carcass is no longer held (`MeatAt`, `HeldKill`) and a hungry hyena plans to it. Ravens and foxes unchanged. `HeldKill`/`KeepOff` still turn a hyena off the kill tile itself.
- Stays green: `KillChainTests` (ravens, foxes), `OccupiedTests`, `RenewalTests` hyena starvation, `FoodBenchTests`, `HerdTests` but one.
- First red: a new `KillChainTests` test, hyenas six tiles from wolves on a kill, fails on the hyenas never coming within a tile of the wolves.
Revised (review): a hungry hyena that senses nothing roams (`PlanFor` → `Roam`) and never reaches `Scavenge` → the roam's target, for a hyena, is a tile beside what it shadows, and beside it already it plans nothing, so `Needs` falls through to `Scavenge`'s wait.
Revised (review): a sated hyena beside a kill had nothing to move it in once the pack left, and the pack clause would lead it off after the departing wolves → hyenas take `Attractor` whole, free flesh first (as the old game's carcass priorities 1 and 2), and eat it through `Idle`, not `Scavenge`'s raven `Feed`. A sated hyena now walks to free carrion within `CarrionRangeTiles`, which it did not before: the old game's order, flagged in the PR.
Revised (review): wolves are no threat to a hyena (`IsThreatTo`), so `GiveWay` never pushes it off the tile beside them → the old game's one tile off stands.
Revised: hunger 0.7 is only Want for a hyena (calories 30%, onset is below 30%) → the hungry case uses 0.8, as `AHungryHyena_GoesPastAKillAPackHolds` does.
Revised: on seed 17 hyenas walking east over the rock at (5..6, 42) stop on (6, 42) with a route still planned → the tests start them north of the kill, on clear ground.
Follow-up: hyenas on seed 17 (`KillChainTests.Bare`) spawned at (3, 42) with a carcass at (9, 42) reach (6, 42), a Rock tile, and stand there for two hours with a food plan whose route is (7, 42) on; no crossing starts. Not this ticket's; a probe that prints `Plan.Route` and `Crossing` a minute shows it.
Revised: `HerdTests.AHungryHyena_GoesPastAKillAPackHolds` asserted the hyena ends over 2 tiles from the held kill, the opposite of shadowing → renamed `AHungryHyena_WaitsBesideAKillAPackHolds`; it keeps the #441 guard (never plans to the kill), adds that it never stands on it, and ends a tile off.
Revised: the comment ratchet put `Needs.cs` and `Scavenging.cs` over 10% and flagged "the old game" as history → comments trimmed to one line each; the roam doc carries the wait.
Revised (review): the shadow rule (wait within a tile, else to the tiles beside) was written in `Scavenge` and in `Roam`, and only `Roam` dropped closed tiles → one helper, `BesideShadowed`, on `MapGen.Neighbors`, used by both.
Revised (review): test comments named #663 (history) → dropped.
Revised (review): a hungry hyena with a pack in range and nothing sensed roams beside the pack, not at random → kept: the old game's hyena shadowed packs while hunting, and the bench shows hyena starvation down (0.06 → 0.04 a day) and hunting level; flagged in the PR.
Revised (review): a sated hyena by day may trail a pack rather than lie up → kept: off-hours sleep debt raises Rest to Need (`Due`), which pre-empts `Scavenge`.
Follow-up: the bench ran at 674d9b59; the review commit also drops closed tiles from `Scavenge`'s goals beside a predator, so `FOOD_BENCH=1 FOOD_BENCH_DAYS=60` on the PR head may differ in the last digit.
Revised: `documentation/porting.md` asks a decided audit item to carry a `decision` → CMB-15 records the hyena half as restored, with the 10-tile range named as the change from the old 12.
