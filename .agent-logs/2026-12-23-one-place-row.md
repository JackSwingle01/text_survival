# cleanup: a tile's ground values are chosen by one rule

Hypothesis:
- Changes: `Map` in `rebuild/Sim/Land/Map.cs`: `PlaceRowAt` picks the row, and `TerrainHazardLevel`, `WindFactor`, `OverheadCover` and `Visibility` read it
- Affects: every reader of a tile's hazard, wind, cover or visibility; no value changes
- Stays green: the fast suite, with no test changed, and the world fingerprint
- First red: none, a refactor

