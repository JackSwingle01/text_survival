Last modified: 2026-12-13

# #1012: NPCs eat raw meat; cook in batches

Hypothesis:
- Changes: raw meat is food for an eater who cooks only at its `eatenRawFrom` food priority, data on the item in
  `items.json` (Critical for raw meat), read by the food planner through `Deciding.EatsRawNow`: `EatToHand`'s raw
  fallback and the in-hand bite go quiet below it. The Need trip gathers what the raw food carried falls short of a
  meal (`ForTheFireKcal`), then `ToCook` takes it to a fire the planner picks with `Planner.Choose`: a fire remembered
  burning past the walk and the cooking, the camp's from what is remembered there, or one struck here from the pack and
  the pile underfoot, the strikes as `SetupMinutes`. A meal's `Req` (`MealReq`) credits what a fire cooks at what its
  quickest cook recipe makes of it (`KcalCookedPerKg`, `CookFor`), the hunt leaf's units too, and charges the cooking
  as the source's setup. `Light` is `Strike` behind the warmth site's gate, so cooking strikes where it stands.
- Affects: people's eating and food trips; the companion's first day; the balance report's starvation table.
- Stays green: the mandated classes, lint.
- First red: `NpcCookingTests` (five of six): "it ate its meat raw"; the hunter took no cooked meal; the pile pick-up
  took the meal at raw kcal.
- Measurement: `RAW_MEALS` before and after; NPC bench 20 seeds × 60 days against `baselines`; `FOOD_BENCH` once.
Seams (no user to agree them; chosen here): `NpcCookingTests` through `Minds.Decide` and `NpcDriver.Live` on the bare
  world: away from a remembered fire, makings in hand and no fire, Critical, a carcass two tiles from the camp fire, a
  wolf at Want and Need on a carcass, and the kilos picked off a pile for a meal. Animals eat by their feeding, not the
  `Eat` verb, so the wolf's test reads its calories.
Decided: raw fish keeps no `eatenRawFrom`: the ticket names raw meat. A line in `items.json` adds it.
Decided: the cooking is charged in the gathering choice as setup, not only in the forecast, so a cooked kilo's credit
  comes with its cost.
Revised: `CookRecipes.FirstOrDefault` picked smoking's 360 minutes for raw meat once the cook site asked for hours →
  `CookFor`, the quickest recipe, in `CookMinutes`, the credit and `ToCook`.
Revised: a pre-existing test changed: `NpcOpinionTests.ACompanion_KeepsThePlayersCamp_AndItsFirewood_ThroughDayOne`
  asserted every fire is lit at camp; on seed 11 the companion, at Need with 0.7 kg of raw meat and 10 kg of its own
  pine firewood at night, struck a fire where it stood to cook, the design's choice. The assert now allows a fire off
  camp on a food plan; the firewood assert is unchanged and holds.
Review (done in this session: no sub-agent tool): scout, design, adversarial review and code review by hand.
Follow-up: the Butcher step runs until the carcass is done, so a hunter at a caribou takes 11 kg for a 2,000 kcal meal;
  pre-existing, it now carries it all to the fire.
Follow-up: the trip kit's food (`KitKg`) may keep raw meat, which is no food on the trip below Critical.
Measured: NPC bench, 20 seeds × 60 days against `baselines`: 14 alive against 15. Starvation deaths 3 → 1, but seed 808
  dies of thirst on day 3 and 606, 707 and 909 to wolves; main today keeps all four alive. Traced: 808 at Food Need in
  the dark on day 1.8 hunts small game at camp where main gathered berries a tile south; by daylight `Explore` finds no
  edge from camp, so Water Critical drops "with nowhere to look" each decision until it dies. 606 and 909 carried no raw
  meat for days before their wolf; 707 carried one cut, picked up at Want eleven minutes before.
Follow-up: `Explore` at Water Critical with water at zero can find nowhere to look from camp in daylight and the body
  waits there to die: seed 808 on this branch, day 2 onward. Pre-existing; this change only walks into it.
