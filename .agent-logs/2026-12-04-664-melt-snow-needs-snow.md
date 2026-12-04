# #664: Melting snow needs snow on the tile

Hypothesis:
- Changes: Land/Ground.cs (a per-tile hollow of snow taken, read in Ground.Within; Ground.TakeSnow), Land/Map.cs (TileState.SnowTaken; MetresPerTile lifted from CombatFlight), Fire/Stations.cs (FromNothing renamed FromSnow; PutOn refused without snow; each litre takes the tile's snow; a melt waits while there is none; its forecast is null), Core/Verbs.cs (Melt snow offered only on snow; Lack.SnowM), Minds/Npc.cs (no melt plan where camp has no snow), Content/recipes.json and its loader's words, the save fixture.
- Affects: melt_snow anywhere at any season (today free); NPC water plans at a snowless camp; Ground.Within's snow depth on a tile melted from (by microns: a litre over a 100 m tile).
- Stays green: StationTests, StationSteppingTests, ConservationMakeTests, MakeTests, VerbsTests, Phase2GateTests, SaveTests/SaveFixtureTests, GameHostTests, the fast suite.
- First red: a new StationTests case, melting snow on a snowless tile, fails as PutOn is not refused.

Revised: scouted inline rather than by a sub-agent: the blast radius was a handful of greps (melt_snow, FromNothing, Ground.Within, NPC MeltHere) → carried on.
Revised: Ground is per ground class, derived and never saved; a tile's own snow needs per-tile state → a SnowTaken hollow on TileState (depth taken over the tile, refilled by snow that falls after), the DigOut pattern, read in Ground.Within ("where people work").
Revised: a tile's area is not stated outside combat (CombatFlight: 100 m a tile) → Map.MetresPerTile = 100, shared; a litre melted lowers the tile's mean depth by microns, so "enough" snow is Work.MinSnowM (the depth eating and washing in snow already ask), not a balance number of its own.
Revised: "the page offers melting snow only where it can happen" → the fire menu lists Melt snow only where Stations.SnowToMelt, as Put on lists only carried inputs; PutOn still refuses with a reason (the CLI and NPCs reach it).
Revised (review): an NPC's planner view reads its own tile as default (no snow), and FinishMinute knows nothing of snow, so ForWater would plan a melt a snowless camp refuses, forever → Npc reads camp snow through one helper (Stations.SnowToMelt at Here, remembered ground elsewhere) and ForWater prices a melt at a snowless camp as never.
Revised (review): snow running out mid-melt left an NPC tending the fire for a forecast that never comes → MeltHere stops a melt with no snow under it.
Revised (review): the hollow kept as depth would drift as snow settles → SnowTaken holds water equivalent and the snow fallen since refills it as water equivalent; read as depth at the snow's packing.
Revised (review): a stalled melt said only the fire's state → Slowed.NoSnow, worded in Narration.
Revised (review): renaming FromNothing to FromSnow makes any future no-input station recipe melt snow → kept the rename, and the loader now requires a no-input station recipe to make Water, so the rule is stated where content is checked.
Revised: the code went in before its tests (StationTests' three #664 cases, GameHostTests' snowless menu); each case was read against the old code: the snowless one offers and allows a melt there, the taking one finds no hollow.
Revised: nine pre-existing tests melted snow on ground with none (fixed skies start bare): StationTests' melt cases, ForecastTests.AMeltsForecast, StationSteppingTests, NpcFireTests (two), NpcTests (two water cases), GameHostTests' melt → each lays snow on the camp first (TestKit.SnowOn, lifted from NpcWashTests); StationTests' save round trip re-lays it on the loaded world, as the seam's snow is unsaved.
Revised: ContentStrictTests named the loader's old words ("makes grams of a continuous resource") → now "makes grams of Water".
Revised: CommentHygiene ratchet put Npc.cs and Verbs.cs over 10% → cut the new doc lines to fit.
Revised: a new game starts with no snow at camp, so melting is no longer offered at the start; that is the ticket's intent (summer water a real problem).
Revised: the page check needed a lit winter fire in shots.mjs → added the state 'nightfire-open' (the nightfire scenario with the camp drawer open); summer's 'lit' shows no Melt snow, 'nightfire-open' shows it.
Revised: NPC bench (60 days, 14 of 20 seeds inside 30 minutes) shows 2 thirst deaths where main's baseline has none: seed 42 (day 4) walks to water at 2,39, drops it for "a predator close by", turns back and re-plans it every five minutes for two days; seed 505 (day 26) steps north and south between camp and the tile beside it while water lies a tile off. Both loops predate this change; melting at a summer camp hid them → shipped, with the loops filed as follow-ups, not fixed here (NPC travel, outside #664).
Follow-up: an NPC whose water trip is dropped for a predator near the water re-plans the same trip at once, and dies of thirst going back and forth (NPC bench seed 42, NPC_BENCH_TRACE).
Follow-up: an NPC steps between camp and its neighbour with water a tile off until it dies of thirst (NPC bench seed 505, day 23 onward, NPC_BENCH_TRACE).
Follow-up: six NPC bench seeds (7, 11, 101, 606, 1111, 1212) did not finish in the 30-minute budget; the nightly bench on this branch (`gh workflow run nightly.yml --ref 664-melting-snow-needs-snow-on-the-tile`) gives the whole set.
Follow-up: washing in snow and burying a cache read Ground.Underfoot, not the melted tile (Ground.Within); by microns a litre it changes nothing yet, but the reads differ.
Revised (review): MeltHere still fed embers back to flame for a melt at a snowless camp before PutOn refused it → it returns nothing there when no melt is under way; NpcTests.AnNpc_ShortOfWater_AtASnowlessCamp_DoesNotTendTheFireToMelt, red without the line.
Revised (review): a comment restating the no-snow guard in Stations.Work, and SnowToMelt splitting the FromSnow overloads → comment cut, SnowToMelt moved after them.
Revised (review): SnowTaken is never cleared once snowfall fills the hollow, so a melted-from tile stays in World.Tiles → kept, as SnowFallenWhenDugM is; one tile per camp.
Revised (review): ConservationMakeTests (FromNothing renamed FromSnow) and SaveTests (SampleWorld melts snow at camp, per save-format.md) changed with no line of their own → this line.
Follow-up: SnowTaken and SnowFallenWhenDugM are never cleared once fresh snow covers them; Map.Tidy asks owners to null their fields when nothing differs.
