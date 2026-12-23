Last modified: 2026-12-23

# Conditions are derived, never stored

What an action sees about a thing (buried, frozen to the ground, occupied, shut, wet) is a condition read from the thing's effects, its place and the minds near it, never a stored flag. A blocking condition has one clearing action, which changes the world (digging lowers the snow over it) rather than the condition, so a thaw or a fire beside it also clears it with no special action. Conditions replace the tags of build step 2. Occupied blocks; it clears through an encounter with the occupant (the hunt opens one, and the occupant does not bar a fight against itself), by waiting until the occupants leave, or by fire raising their fear until they stop attending; there is no Contest verb and no "guarded" gate. The layering runs one way: effects are stored state on bodies and things, stepped every minute; conditions are read from effects, place and nearby minds, in one module (`Conditions`), never stored; verbs and refusals read conditions and never re-derive them.

Amended 2026-12-03 (#469): Frozen in is read from a carcass's Frozen and how long it has lain still since it was last broken free or cut (`Carcass.LooseMinute`, a fact about the carcass, not the condition), so breaking it free, butchering it, or a thaw clears it. Like Shut, it holds for some agents and not others: it bars hands, and an animal feeds on a frozen carcass where it lies.

Amended 2026-12-02 (#467, from the spec `documentation/specs/2026-11-30-architecture-refactors.md`): Occupied clears through the encounter, waiting or fire, not Contest; the layering is stated.

Amended 2026-12-22: an item's wet and frozen now come from `Conditions` too, by what the item is wanted for (`ItemUse`): damp tinder takes no spark, while the same damp stick has a dry heart. They have no clearing verb; `Conditions.ClearMinutes` forecasts the wait where the thing lies. Minds plan by one rule: clearing what blocks a source is part of its work, and what cannot be cleared is passed over.
