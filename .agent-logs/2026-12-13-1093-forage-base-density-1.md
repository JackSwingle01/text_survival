# #1093: Every terrain's forage base density is 1: the table alone says what a terrain grows

Hypothesis:
- Changes: Content/terrain.json (every terrain and cave forage density 1.0), its comment and forage.json's
- Affects: every terrain tile's ForagePool density (Pools.TerrainForage, drawn around the base), caves' pools, quality words, HaulGrounds rows, Fauna.TileCapacity and Population.ForageScore through densities, NPC choice of where to forage (TheJob)
- Stays green: fast suite except tests pinned to a base density (PoolsTests cave 0.52) and seed-pinned goldens that move with the draws
- First red: a new ForageBaseDensityTests test, a plain tile's base forecasts Open's table at density 1, fails reading 0.52

Revised: the NPC bench does not say where NPCs forage → added "gathering off forest" to its line (share of Gather minutes on non-Forest tiles), copied into main's build for the before run
Revised: GRAZE_MOVES and ANIMAL_DECIDES do not say where herds graze → GrazeMovesReport steps minute by minute and prints grazers' Eat-from-forage minutes by terrain; moves figures came out identical to the day-step run
Revised: baselines is 14 commits behind main (before #1094's food trickle) → ran every report on main at 396e6012 as the before, and give baselines only as reference
Revised: HAUL_REPORT flags Marsh WillowBark (178 g vs 100) and Rock Flint (100 g vs 50) HIGH at base 1 → left the tables and Report.HaulTargets as they are (the issue keeps tables unscaled), said so in forage.json's #152 note
Revised: the unattended run has no person to confirm seams → seams are the content row and Pools.ExpectedForageByMinute, as the acceptance test names
Follow-up: Marsh WillowBark and Rock Flint read twice their HaulTargets at base 1: either the targets or the Wetland/Rocky rows want a decision
Follow-up: named sites set at the old 0.52 base (plain, standing_stones, herd_crossing, eagles_crag, young_growth, dry_chamber, damp_passage) and rich-named sites below 1 (tall_grass 0.92, deer_meadow 0.6, game_trail 0.6) now read poorer than ordinary ground of their terrain
Follow-up: seed 606 in the NPC bench now starves on day 45.7 where main keeps it alive; seed 42 starves later (day 33 vs 18.5)
Revised: the test class shipped as TerrainForageTests, not ForageBaseDensityTests → kept, it covers terrains and caves
Revised (review): forage.json and terrain.json comments copied measurements and history, with parentheticals → cut to the rule and named homes
Revised (review): the density field that must be 1 everywhere reads as dead configuration → kept: the acceptance criteria name every forage density in terrain.json, and caves and the report read it
Revised (review): GrazeMovesReport read the terrain twice and NpcBenchReport ActivityOf three times a minute → each read once
