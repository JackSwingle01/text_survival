# cleanup: a tile's ground values are chosen by one rule

Hypothesis:
- Changes: `Map` in `rebuild/Sim/Land/Map.cs`: `PlaceRowAt` picks the row, and `TerrainHazardLevel`, `WindFactor`, `OverheadCover` and `Visibility` read it
- Affects: every reader of a tile's hazard, wind, cover or visibility; no value changes
- Stays green: the fast suite, with no test changed, and the world fingerprint
- First red: none, a refactor

Follow-up: `Combat.RunDetection`'s `huntingSkill` is always 0 in the game, and no caller passes `DetectionChance`'s `failedAttempts` or `ThrownOdds`' `manipulationPenalty`: terms that read as rules and do nothing. Their tests are in files other work holds.
Follow-up: `RouteMap.Kcal` is read only by tests, yet every `Trip.Routes` works out its burn rate.
