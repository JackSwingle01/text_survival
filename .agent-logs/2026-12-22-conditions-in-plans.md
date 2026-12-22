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
Revised (review): packing asked the conditions of a carcass someone had finished, and threw → it asks only of sources still there
Revised (review): a buried find on the NPC's own tile was forecast to give nothing → a gather that waits on clearing is forecast as one that starts later
Revised (review): after a dig it gathered for the digging minutes too → clearing comes off the step's minutes
Follow-up: a trip is judged by the core it ends with, never by the hands: at -37 °F and below NPCs lose the use of them in about two hours with the core still normal, and then cannot strike a fire
Follow-up: an NPC short of a remedy leaves a warm camp for it in deadly cold, with no wood carried for a fire on the way
Follow-up: an NPC does not plan with a shovel or blade that lies on its camp pile, only with one it carries
