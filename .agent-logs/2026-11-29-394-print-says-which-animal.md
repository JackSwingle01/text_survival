# #394: A print says which animal made it

Hypothesis:
- Changes: Tracks (TrackMaker and MakerOf go; a tile's prints keyed by Species), TileState.Tracks, TrackSign.Maker,
  LocationFeatures (a Track's index is (int)Species), Verbs.NameOf, Memory (people's prints left out by Species.Human),
  Names/names.json, the save fixture; Web: ViewBuilder (species → print drawing and icon), TrackDto (a Print field
  beside Maker), terrain-core.js/terrain.js/main.js/terrain-preview.mjs read the print, a new hare print.
- Affects: a hare's prints are drawn and named as hooves today (MakerOf reads Role: Prey → Hoof); a fox's and a
  raven's on the ground as paws and bird. Two species with the same foot on one tile share one Track today (a
  wolf and a fox merge into "paw"); after, each species keeps its own sign. Sign text reads "Hare prints",
  not "Hoof prints".
- Stays green: TracksTests (by species instead of foot), SaveFixtureTests after regenerating, GameHostTests, the
  node terrain tests, MemoryTests, HerdTests, KillChainTests, TroddenTilesTests.
- First red: a new TracksTests case, a hare and a caribou crossing fresh ground, fails to compile (no Species key),
  then reads Hoof for the hare.

Revised: the scout and the design review were one pass in this session plus one adversarial review agent; no seams were pre-agreed, so the seam is Tracks.RecordMove/Tracks.Read (a sign's Maker is a Species) in Sim and ViewBuilder.PrintOf (species → drawing code) on the screen, decided here unattended.
Revised (review): the review flagged that prints now split by species (a wolf's and a fox's on one tile were one "paw" sign, with shared traffic and depth) → kept: it is what "a print records the species" means; no sim decision reads a print's maker (only Memory's Human filter), and seed 17's 30 populated days make the same 39,265 moves.
Revised (review): LocationFeatures.cs and Scenarios.cs, GameHostTests, ObserverTests, terrain-preview.mjs and Report.cs (which printed the raw enum, "CaveBear prints") also read the foot kind → each moved to the species, Report names it with Names.Of.
Revised: a Track location feature's index is now (int)Species (13 values) and desire paths started at 16 → TrailIndexBase raised to 64, with a test that every species sits below it.
Revised: the page's drawing key was the maker name (human/paw/hoof/bird) → TrackDto keeps Maker as the species' name for words and gains Print (boot, paw, hoof, hare, bird) for PRINTS and the icon; PRINTS.human renamed boot to match the icon; a hare shape and assets/pixelart/tracks/hare.pxa (rendered to icons/tracks/hare.png) added.
Revised: pre-existing tests used TrackMaker.Paw/Hoof/Bird → Species.Wolf/Caribou/Raven; KillChainTests' crossing fox asserts Fox; HerdTests' gate checks any herd species; NarrationTests expects "Wolf prints"; GameHostTests' trails scenario expects caribou, hare, human, wolf (the scenario adds one hare crossing).
Revised: a doc comment on TrailIndexBase tipped CommentHygieneTests' ratchet for LocationFeatures.cs → dropped it; the new test states the rule.
Revised: documentation/clean-room-architecture.md's "Role in tracks" row said foot type would replace it → it now says the species, drawn per species by the screen.
Follow-up: HerdTests.ThirtyPopulatedDays_StayCheap (Slow) fails on main too: 11,142 MB on origin/main vs the 8,200 MB cap; this branch 11,153 MB, same moves. Re-baselining it is Jack's call per the test's comment.
Follow-up: seed 17's world has no hares, so a hare's prints in a running world were checked by test and by the trails scenario only.
Revised (review): the Standards review flagged PrintOf as a switch on species names against "Code never switches on a species name" → kept per the issue's decision ("the screen decides how each species is drawn"), but moved with TrackIcon from ViewBuilder to Words.cs beside SpeciesIcon (the host's icon home) and listed Words.PrintOf in the Species row's touch points.
Revised (review): the architecture table's "(gone, #394)" was history in a design doc → dropped.
Revised (review): the Spec review found no save round-trip of prints and no sign-text check for a hare or raven → added Prints_LoadBackWithTheirSpecies (hare and raven) and a "Hare prints" check to the hare-and-caribou test.
