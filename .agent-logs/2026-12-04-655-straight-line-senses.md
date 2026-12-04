# #655: Every sense measures straight-line distance, and a blind animal sees nothing

Hypothesis:
- Changes: Senses (Land/Scent.cs), Fauna.Sense's carcass, pile and cache loops (Animals/Needs.cs), Nearby (a straight-line scan beside the Manhattan Within)
- Affects: which tiles an animal sees (Manhattan pre-cut before the ray goes), how far it smells (Manhattan → straight line, a circle), the scan for other animals (Manhattan diamond of AnimalScanTiles → disk), a blind animal seeing its own tile
- Stays green: SightTests, ScentTests (but the every-direction smell test), CacheTests, BuiltCacheTests, RotSmellTests, Pile/StationFeedingTests, DirtyTests
- First red: a new ScentTests test, a full scent smelled at (4, 4) in calm air (5.7 straight, 8 Manhattan), fails on Manhattan reach

Revised (review): MapGen.Distance is single precision while Sight's rays measure in double, so a tile at the edge of a budget could be seen by the ray yet cut by the pre-filter → MapGen.StraightLine (double), used by Sight.CanSee, Senses.Smells, the three loops and Nearby.InReach
Revised: seams decided without a person: Senses.Sees/Smells for sight, smell and blindness, Fauna.Decide's sightings for the scan; Senses carries Vision (default 1, so existing test constructions stand)
Follow-up: Scavenging's carrion sense (Nearby.Within(CarrionRangeTiles), MeatSensed) and Kin's KinSenseTiles still measure Manhattan; they don't go through Senses and the issue doesn't name them — fold them in with #656's noticing module
Revised: the every-direction smell test's out-of-reach offsets (4,3) and (-3,-4) are 5 tiles in a straight line, now within a full scent's 6 → (5,4) and (-4,-5)
Revised: CommentHygieneTests' 10% ratchet failed on Scent.cs → cut the comments I added to one clause on the Senses summary
Revised (review): the new SightTests test landed under AnUnconsciousBody_HasNothingInView's comment, and Nearby.InReach's doc named MapGen.Distance → comment moved back, doc names StraightLine; Sight.CanSee keeps its own sqrt (it needs dx, dy anyway)
Revised (review): the blindness rule lives in Sight.Visible and in Senses.Sees, and Senses' Vision defaults to 1 → kept: Sight.Sees takes no vision, and one place deciding who notices is #656's noticing module; the default keeps existing test constructions as they are
Revised (review): Nearby.InReach repeats Within's index-or-scan-all shape → kept as two short methods, the shape differing in the tile walk and the measure
