# NPCs leave Stagnant water until Critical (follow-up to #1000)

Hypothesis:
- Changes: a `stagnantDrunkFrom` on Nauseous's nausea row (effects.json, NauseaDef), read as `Nausea.StagnantDrunkFrom`, the
  water Priority at which someone with hands takes Stagnant water, as items.json's eatenRawFrom is for raw meat. Deciding's
  `DrinksStillNow` gates four ways water comes: a drink here (`DrinkHere`, over `Allowed<Drink>`), the pile's water in
  InHand, the planner's water (WaterSource, through a static `Work.StillWaterAt`) and a water gather (`Offers`, through
  `Pools.DrawsStagnant`). `Work`'s Drink names its source once (`DrinkSource`), and `Work.DrinkStagnant` reads it.
- Affects: NPCs with hands, below Critical water: no drink from a still site or from Stagnant carried water, no plan to
  walk to still water, no camp stock drawn from a still pool. Animals drink as before.
- Stays green: StagnantWaterTests, the water and planner tests in Minds, NpcCookingTests.
- First red: an NPC at Need standing at a still site's water drinks it.

Revised: with Stagnant water carried, a person at the river would refuse its drink, since Drink took the pack's water
first → a drink takes the water where it stands when that is fresher than the pack's; the player's drink does the same.
Revised: the first camp-stocking test went for fuel, as warmth ranks first → the camp fire fed for days and a fuel pile, so water stocking comes next.
Revised: checked the tests fail with stagnantDrunkFrom None (four failed), then restored Critical.
Follow-up: the pile's water seen from afar (ForWater's pileMinutes, WaterForTrip) is taken without asking whether it is Stagnant; only an NPC or the player puts Stagnant water there, and the drink gate still holds it until Critical.
Revised (review): with Stagnant water carried, DrinkSource took the pack over a fire's fresh melt, so an NPC at Need at a fire
with snow melted, poured the melt into its Stagnant pack and melted again until Critical → melt waiting at the fire beats
Stagnant water carried, as fresher water underfoot does; `DrinkSource` and `DrinkStagnant` take the agent for
`Stations.WaterHereKg`. Red first: the decision was TakeFinished, and 90 minutes at the fire melted eight litres and drank none.
Follow-up: stocking camp, an NPC puts its carried Stagnant water on the camp pile (Unload), so the camp's stock reads Stagnant.
