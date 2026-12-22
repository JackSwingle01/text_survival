# No ticket: conditions in plans

Hypothesis:
- Changes: `Conditions` answers for an item's wet and frozen by its use, and says what clearing costs; plans clear what blocks a source, and the trip kit counts only tinder that lights
- Affects: fire, crafting and rack refusals; NPC gathering, butchering and packing
- Stays green: `ConditionsTests`, `WetTests`, `NpcKitTests`, `FrozenWaterTests`
- First red: an NPC with a shovel digs out a buried find; one setting out from a fire dries its soaked tinder first

Revised: an NPC setting out put down the shovel its trip needed → the kit keeps what clears the sources' conditions
Revised (test ConditionsArchitectureTests): it listed only feature decisions, so refusals read wet and frozen levels themselves unseen → it lists those reads too
Revised (test WetTests, WaterInThingsTests): `Wetness.TooWetToLight`, `TooWetToWork` and `TakesASpark` are gone → they ask `Conditions.Blocked`
Revised (test NpcTests.OfTwoEqualSources_ItGoesToTheNearer): packing now takes dry tinder off the pile → its helper steps past that pick-up as it does the other packing
Revised (test EnumCatchAllTests): the verb list no longer has a catch-all over `ConditionKind` → its exception is gone
Follow-up: a fire's site is fixed when the plan is made, so an NPC planned to fetch tinder and wood from its camp to light a fire five tiles away
Follow-up: an NPC short of a remedy leaves a warm camp for it in deadly cold, with no wood carried for a fire on the way
Follow-up: an NPC does not plan with a shovel or blade that lies on its camp pile, only with one it carries
