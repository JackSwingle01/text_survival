# No ticket: carried water freezes

Hypothesis:
- Changes: water's share of water in `items.json`, `ItemEffects.TakeWater`, `Work.DrinkTakes` for every drink, wash and pour out
- Affects: every pack, pile, cache and fire holding water; how NPCs time a drink
- Stays green: `StagnantWaterTests`, `WaterContainerTests`, `FrozenTests`
- First red: a skin left in the cold comes up frozen, and only its liquid is drunk at a drink's usual pace

Revised: a drink took water and ice as mixed → what is liquid comes away first, so ice costs only who drinks into it
Revised: a pack beside a fire had 1 of its radiant heat where the body carrying it had 2, too little to thaw at 0 °F → the pack sits as near as its carrier
Revised: where a drink came from was worked out twice, in Work and on the page → both read Work.DrinkTakes
