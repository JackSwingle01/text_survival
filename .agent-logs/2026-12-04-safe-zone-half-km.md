# Camp's safe zone shrunk to 0.5 km

Jack asked, after a playtest, for the "safe zone" to be 0.5 km in radius. In the rebuild that is one
mechanic: `Population.SafeZoneTiles`, the Manhattan distance from camp inside which no herd is put at world
creation and no arrival comes in (`Populate`, `ArrivalLand`). It was 24 tiles (2.4 km); it is now 5 (0.5 km,
100 m a tile). Wolf dens were already exempt.

Every world's population reshuffles with it, which exposed two placement gaps that the old draws missed by luck:
- Prey starts could land on a tile already holding a group of the same species, merging two groups (seed 17's
  land, populate stream 125: two megaloceros threes became a six). A taken start tile now leaves `preyLand`.
- A bear start boxed in by ravines was skipped, not redrawn, so seed 17 got two bears (the valley is meant to
  have three to five). A boxed-in start is now struck off and another drawn, as the hyena loop already does.

The fast suite passes. `ThirtyPopulatedDays_StayCheap` (Slow) is over its 6,000 MB budget on main already
(24,929 MB measured here); with this change it is 28,598 MB.
