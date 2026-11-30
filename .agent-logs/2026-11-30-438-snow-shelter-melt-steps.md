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
