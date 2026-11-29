# #397: Grazers move off thinned ground while not hungry

Hypothesis:
- Changes: rebuild/Sim/Fauna.cs (Idle), rebuild/Sim/Needs.cs (the food ask, PlanFor, reused at Want)
- Affects: idle grazing (Fauna.Idle grazes its own tile above StartsEatingHunger, never compares tiles); caribou have no plan ~80% of the time, so a median caribou moves 0 tiles a day (spec 2026-11-29-animal-behaviour-from-the-body, "today"). Food plans at Need and Planner.Choose are untouched.
- Stays green: FoodTests, IndividualsTests, HerdTests (Gate_HerdsMoveGrazeAndWearTrails), PlannerTests, AnimalMindTests, the fast suite; cohesion gate and ThirtyPopulatedDays_StayCheap by name.
- First red: a new FoodTests test, a sated-ish caribou herd (food at Want) grazing a grazed-down tile beside fresh pasture, stays on its tile (moves 0) instead of stepping onto the fresh ground.

Design: on the sensing tick (minute % SenseEveryMinutes), an idle prey animal that would graze (hunger past Idle's graze threshold) and can move runs PlanFor(Food, Want): the same Planner.Choose ask a food plan makes (RoomKcal, graze rate as earn, cohesion, KinAt, StayFactor). If the plan walks away it takes the first step; else it grazes. No plan is kept: a kept food plan would make AnimalFoodPriority's seeingTo raise food to Need below AnimalFedPct, turning idle grazers into food planners. Each tile it reaches is weighed again on the next tick.
Revised (review): a step sets Choice to Travel, so Idle's grazing hysteresis (Choice is Graze) would end the bout on arrival, stopping it eating between 0.2 and 0.5 hunger → for prey, a Travel choice keeps the bout going as Graze does (no new state, no save change).
Revised (review): every animal of a herd weighing each tick costs a Planner.Choose per animal, and Cohere's Following already takes a tile's kin along with any that leaves → only the first of its kin on its tile in id order weighs (Roam's rule), the rest follow it.
Revised (review): weighing where nothing here grazes (GrazeRefusal) makes stay infinite and the search run out to MaxRouteMinutes → it weighs only where it would graze.
Revised (review): a herd above one tile's capacity may hop each tick, its load moving with it → kept, as it is the planner's own weighing (food plans do the same); measured by the cohesion gate's moves per animal-day band.
Revised: the new weighing alone (no step taken) raised allocation 542→725 MB a day (seed 123) and 599→859 (seed 42); StoreAt listed every pile and cache by LINQ (Caches.At over all caches, Stations.On) on each tile weighed before checking any was sensed → it checks the sightings first (same result); now 511 and 498 MB a day, below main.
Revised: Planner.Choose started a route search even when its own bound refused the first tile → it returns Stay before searching then (same result); no measurable saving, kept as it is the same rule.
Revised: the early return saves nothing measurable → reverted, Planner.cs unchanged.
Revised: no report measured median tiles a day → added GrazeMovesReport (GRAZE_MOVES=1): caribou median 0,0,1,0 → 4,3,9,5 tiles a day (seeds 17,23,42,123, 30 days).
Follow-up: HerdTests.ThirtyPopulatedDays_StayCheap is already red on main (11,142 MB against its 8,200 cap); this branch measures 11,927 MB, 22.7 s, save 955 KB (main 696 KB, the cap is 1 MB). Only Jack re-baselines it.
Follow-up: the save grows 696 → 955 KB on that probe with twice the moves (tracks, planner streams); it nears the 1 MB tripwire.
Follow-up: omnivores (bears, fox, raven) still graze their own tile however thin: their food weighing counts sensed carcasses, so idle weighing for them is a scope choice.
Follow-up: bison move 25-35 tiles an animal-day in the gate (main 5-6) and mammoths 42 (over the 40 band, main 34): a herd above one tile's capacity hops with its own load; caribou counts on seed 123 fell (501 → 396 animal-days in 30 days). For #387's capacity work.
Revised (review): `Choice is Travel && IsPrey` kept a bout going after any prey step (a water trip, a flight, a step to kin), lowering the threshold to start grazing → HerdMind.Grazing, set by Decide: grazing, or a step taken while grazing; anything else ends the bout. Idle's hysteresis reads it for every species (the old `Choice is Graze` is the same rule without the steps), and GrazeOn's leader rule reads it. Saved, written only when true; the fixture is unchanged.
Revised (review): the two StoreSensed overloads read alike → the tile-wide one is AnyStoreSensed.
Revised (review): "stays when it doesn't" was tested only on fresh ground → a case thinned by 0.1, under the stay bias, stays.
Revised: re-measured after the bout fix: caribou median 6,3,7,7 tiles a day (seeds 17,23,42,123); gates pass at 399, 393, 557, 447 MB a day (main 448, 437, -, 690); ThirtyPopulatedDays_StayCheap 13,818 MB, 60.7 s under parallel load, save 787 KB (main 11,142 MB, already over its 8,200 cap): reported, not redesigned, as that test's comment asks.
Follow-up: ThirtyPopulatedDays_StayCheap: Jack decides whether the cost buys what the player sees and re-baselines (main is already red at 11,142 MB).
