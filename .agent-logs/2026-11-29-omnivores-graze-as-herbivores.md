# Omnivores graze a tile down as herbivores do

Hypothesis:
- Changes: `Fauna.GrazeMinute` drops `dietFactor` (5 for an omnivore, else 1), so every grazer takes `GrazedLevelPerKcal` off a pool per kcal eaten.
- Affects: bear, cave bear, fox and raven strip their foods (berries, nuts, roots, fungi, honey) a fifth as fast; their intake per minute is unchanged, but since `GrazeAt` scales intake by what is left, their tiles feed them longer and they move less. Capacity (`Renewal.ForageScore`) reads ungrazed forage, so populations should not move. No saved type changes.
- Stays green: FoodTests, PoolsTests, HerdTests, RenewalTests, the fast suite.
- First red: a new FoodTests case: a bear and a caribou, each alone on fresh pasture, graze their tiles down by the same amount per kcal; fails at 5x.

Revised: the factor came from the old game's `ForageFeature.GetDietMultiplier` ("omnivores are more efficient foragers"), where depletion was by herd mass and minutes; the rebuild charges depletion by kcal eaten, where a multiplier per eater has no meaning → removed, not re-derived. If foods should differ, it is per resource (kcal per kg), which #387 and #390 own.
Revised: `HerdTests.ThirtyPopulatedDays_StayCheap` (Slow) fails, but fails on main too: 11,300 MB allocated on main, 11,018 MB here → not this change; already a follow-up of #122.
Revised: the animal-behaviour spec listed "the omnivore's hidden five-times faster grazing" under Diet as the gut (#390) → that line now says it is gone.
