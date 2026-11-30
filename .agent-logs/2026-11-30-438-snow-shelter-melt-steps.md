# #438: Snow-shelter melt steps every minute

Hypothesis:
- Changes: `Shelters` (rebuild/Sim/Shelter.cs) gets a per-minute step called from `Scheduler.Minute`, right
  after `Remains.Hour`, before anything reads cover. At the top of each clock hour it melts every snow shelter
  for the hour just ended, at the tile's surface air at that hour's start, as `Melt` does today, and removes
  one that is gone (a `ShelterCollapsed` at that minute) and stands a waiting find. `MeltedToHour` goes; a
  bool says whether the shelter stood at the hour's start (a shelter placed mid-hour skips that hour, as
  `MeltedToHour = ceil(minute/60)` does today). With nothing owed on read, `Shelters.At` (settling) and
  `Shelters.Peek` (copy) become one plain lookup, and `CoverFor` folds into `CoverNow`.
- Affects: snow-shelter levels and collapse timing (unchanged on every path that steps the world: the read
  happens after the minute's step, so the same hours are melted); tests that jump `w.Minute` without stepping
  now must step (`Sim.Advance`); the save loses `MeltedToHour` (fixture regenerated).
- Stays green: GoldenTests, HerdGoldenTests, MemoryTests, ReportTests, the fast suite; NPC and food bench
  identical to `baselines`.
- First red: LazyCatchUpTests fails on "ShelterState.MeltedToHour is fixed" once the field goes (expected);
  ShelterTests' snow tests that jump the clock see no melt.

Revised: no scout or design-review sub-agents before code → the change is one module's catch-up and its
read sites; I read every caller (grep of `Shelters.At|Peek|CoverFor|MeltedToHour`) and the scheduler instead.
An adversarial review runs on the diff at the end.
Revised: with nothing owed on read, `Shelters.Peek` and `CoverFor` had no reason left → one `Shelters.At(world,
tile)` lookup and `CoverNow`; `Sim.Surroundings` and `Shelters.Found` lost their now-unused events parameter, and
`ShelterState.Unplaced` (a find shown by Peek before it stood) went.
Revised: tests jumped `w.Minute` and read through the settling `At` → ShelterTests' snow tests step the clock
with `Shelters.Melt` alone (`MeltFor`); `SnowShelter_MeltsByTheHour_HoweverOftenItIsLookedAt` became
`SnowShelter_MeltsAtTheTopOfEachHour_AndBeingTurnedAwayWritesNothing` (no settle-or-not variant left to compare);
new `SnowShelter_PlacedPartWayThroughAnHour_MeltsFromTheNextWholeOne` pins the old `ceil(minute/60)` start.
Revised: MemoryTests' unseen-melt test compared reading hourly with reading late → one `Sim.Advance` over a day,
which also proves the scheduler wiring; it does not check the tile journal, since a tile with its shelter gone is
not staked (as before).
Revised: ReportTests' `A_melted_snow_shelter_is_not_reported` checked that reports melted on a copy → deleted, a
melted shelter is no longer in the world; `Reports_change_nothing_in_the_world`'s comment drops melt.
Revised: the save fixture regenerated with no diff → the sample world has no snow shelter, so neither
`MeltedToHour` nor `MeltsThisHour` is written.
Revised: `baselines`' npc-bench is from main at 2556bb8, before #443 and #450; this branch differed from it on
seeds 3, 5, 11, 17, 42, 777, 404, 707, 1111 → ran main at this branch's base (e8fd06e7) on the same seeds:
identical to this branch on all 14 compared (3, 5, 11, 17, 42, 777, 101, 202, 404, 707, 808, 1111, 1212, 2024),
plus seeds 1 and 7 equal to `baselines` itself. The baseline is the stale side, not this change.
Revised: by construction nothing in a bench can reach the change: NPCs make only remedies and sharpened gear,
and no discovery is a snow shelter, so no world in a bench ever holds one.
Follow-up: NPC seeds 303, 505, 606, 909 and the food bench were not run (each side over the 30-minute command
cap here). `NPC_BENCH=1 NPC_BENCH_DAYS=60 NPC_BENCH_SEEDS=303,505,606,909` and `FOOD_BENCH=1 FOOD_BENCH_DAYS=60`
on this branch and on main, compared line for line, close it.

Review (two sub-agents, standards and spec, against e8fd06e7):
Revised (review): deleting `A_melted_snow_shelter_is_not_reported` also took ReportTests' two fuel-floor tests
→ restored them unchanged.
Revised (review): `Melt`'s summary and the rate's comment restated the code → cut to the reasons; the local
`melted` → `stoodAllHour`; `Scheduler.Minute`'s comment names the melt.
Kept: `CoverNow` keeps its name (renaming touches every caller for no behaviour) and `Shelters.At` stays as the
owner's accessor.
Kept: a collapse nobody reads now reaches the minute's events when it happens, not when someone next keeps still
on the tile (same minute stamped as before, same `ShelterCollapsed`); a person walking onto the tile in that
minute is told. Named in the PR, not changed: the old timing was an artefact of reading late.
