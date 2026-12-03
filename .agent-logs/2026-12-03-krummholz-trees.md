# #533: Krummholz zone gets its own trees feature

Hypothesis:
- Changes: rebuild/Sim/Content/locations.json (krummholz_zone gains a trees feature), ContentTests
- Affects: krummholz_zone's TreePool (was the terrain's Forest Trees, 100 min); the map's wood supply on Forest/Hills tiles
- Stays green: ContentTests, PoolsTests, WoodTests, the quick suite
- First red: KrummholzZone_HasAStuntedStandOfItsOwn_NotTheForestsTrees fails on no SiteTrees feature

Revised: wood per tree is one global table (terrain.json felling), no per-tree knob on a trees feature → "little wood a tree" is met by a three-tree stand (trees: 3) with no code change.
Follow-up: a per-stand wood-per-tree scale (felling pieces) would let stunted trees give fewer pieces each; not in this ticket's content-only scope.
