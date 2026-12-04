# #695: Content that waited on small game

Hypothesis:
- Changes: Content/foraging.json, Land/Clues.cs (ClueKind.Game, ClueDef.Game, Place.GameNear go), Content/discoveries.json (five waitsFor draws become finds; FrozenSmallGame's carcass draws from the tile's mix), Things/Pools.cs (a SmallGameFind pool; Make takes the tile's small-game animals), Things/SmallGame.cs (GroundAt raised by the tile's small-game finds), Content/Content.Tables.cs (loader checks), the pool-type switches in Verbs, Work, Conditions, Report.
- Affects: the forage clue draw (no Game clue drawn; weights of the rest unchanged, so which clue is drawn shifts where a Game clue had weight); hidden pools on Forest, Clearing, Plain, Hills and Rock tiles where the five draws spawn (a new pool, shifting later pools' indexes on that tile); small-game density there; the frozen find's species on Plain and Hills.
- Stays green: ContentTests, PoolsTests, ForageRestoreTests (but its GameClues test), ForageFollowupTests, SmallGameTests, ForecastTests, SaveTests.
- First red: a test that a generated small-game find raises its tile's density fails on GroundAt ignoring it.

Revised: the spec leaves open whether a hotspot raises density only once found or from the start → the raise is physical, there from generation whoever finds it: game doesn't appear because someone looked (immersion), and the find is what tells you it's there. It is raised once found, as the criterion asks, because it is raised throughout.
Revised: the raise is a balance number the spec doesn't give → each find states it in content as a share of the tile's density (0.45: the old discoveries' density, ~0.15-0.7 on terrain densities of 0.8-1.2, is about +45%). Three finds: Game Trail (Forest, Clearing), Burrows (Plain, Hills), Rock Burrows (Rock).
Revised: the frozen find's name was "Frozen Hare" → "Frozen Carcass"; once found, the carcass's own row names its species.
Revised (review): the frozen find needs the tile's mix at generation, and GroundAt now reads the pools → SmallGame.BaseAt(seed, map, tile) holds the old GroundAt body; generation and GroundAt both call it, generation only when it makes a small-game carcass.
Revised (review): the web page keeps only StockPool discoveries on the map and tile sheet (MapView, TileSheet) → a found SmallGameFind is kept there too, so the find tells you something; Work refuses Gathering it.
Revised (review): the loader lets a small-game carcass or find sit only in a terrain's draws (never cave, cavePerMap, details or a site's finds), where generation has a mix.
Revised: ForageRestoreTests.GameClues_AreNoticedOnlyWithHerdsNear tested ClueKind.Game, which is gone → deleted; that no Game clue is drawn now holds by there being no such kind.
Revised: the page path had no test → TileSheetTests.A_found_small_game_hotspot_is_named_under_Here_and_marked_on_the_map; the CLI's look (the same sheet) shows "Burrows" under Here once, after a search on seed 5's 6,47.
Follow-up: no page screenshot of a found hotspot: no scenario starts with one found. A `?scenario=` with a found Game Trail would let shots.mjs show it.
Revised (review): the raise was a bare share (Raise, density × (1 + raise)), against principles-code.md's multiplier suffixes → DensityFactor / smallGameFactor 1.45, multiplied.
Revised (review): the frozen find's test called Make with a made-up mix, so it missed generation's wiring → OnTheMap_EveryFrozenSmallGameFind_IsOfAKindInItsTilesMix checks every one on a generated map against its tile's mix.
Revised (review): TileSheet filtered the discoveries twice → one pass; GLOSSARY's Small game says a hotspot makes the ground richer.
Revised (review): the hypothesis named Conditions among the switches to change → left as is: a hotspot has no verbs, so snow burying it bars nothing (PlacementHeightM null).
Revised (review): the spec review asks whether the raise should wait for the find → kept physical (see the first Revised line); the PR names it as a call for Jack to confirm.
