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
