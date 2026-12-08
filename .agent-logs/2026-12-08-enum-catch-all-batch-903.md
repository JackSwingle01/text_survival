# #903 enum-catch-all batch (light lane)

Hypothesis: replace each catch-all with explicit enum arms, or delete it where all names are covered.
- Carcass.MinimumKg: listed every Resource but Feather.
- Clues.Holds, Clues.WeightedPool: all names covered, catch-all deleted.
- Combat.Awareness, Combat.DefenceChance: listed the uncovered FighterState values.
Removed the five entries from EnumCatchAll. Build and fast suite green (3058 passed).
