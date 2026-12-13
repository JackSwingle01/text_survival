# #1093: Every terrain's forage base density is 1: the table alone says what a terrain grows

Hypothesis:
- Changes: Content/terrain.json (every terrain and cave forage density 1.0), its comment and forage.json's
- Affects: every terrain tile's ForagePool density (Pools.TerrainForage, drawn around the base), caves' pools, quality words, HaulGrounds rows, Fauna.TileCapacity and Population.ForageScore through densities, NPC choice of where to forage (TheJob)
- Stays green: fast suite except tests pinned to a base density (PoolsTests cave 0.52) and seed-pinned goldens that move with the draws
- First red: a new ForageBaseDensityTests test, a plain tile's base forecasts Open's table at density 1, fails reading 0.52
