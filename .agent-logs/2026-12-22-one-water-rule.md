# No ticket: one water rule for every resource

Hypothesis:
- Changes: `items.json` (two numbers for two flags), `ItemEffects.Next`, `Wetness.ItemNext`, `LitterWet`, and a recipe for shaved tinder
- Affects: every pack, pile, cache, rack and carcass; what forage finds; the save, by one renamed level
- Stays green: `FrozenTests`, `WetTests`, `SunAndWetTests`, `StationTests`
- First red: a test that usnea, moss, fibre and feathers wet in the rain and then freeze

Revised: carried water froze too, and slowed drinking → left out, as `2026-12-22-anything-holding-water-freezes.md` says it does not freeze yet and what ice blocks is undecided
Revised (test `FrozenTests.MeatCutFromAFrozenCarcass_StartsAsFrozenAsTheCarcass_AndSoDoesTheHide_ButNotTheBone`): a hide came off a frozen carcass thawed → frozen, as a raw hide is more than half water
Revised (test `FrozenTests.ACutCarcasssWaitingMeat_FreezesAsAPieceOfItsWeight`): a carcass felt the air alone → the sun and a fire's own heat too, as everything else does
Revised: an NPC shaved whenever it held no tinder → only when the fire forecast names tinder and it has a starter, and a stick on a far camp's pile counts as tinder there
Revised (test `CarcassSpoilingTests.UnderSteadyAir_ACarcasssSpoilingAndHours_AreTheReferenceCurve`, `InRealWeather_HoursAndSpoiling_MatchTheHourlyReference`): the reference reads the air alone → up to 4% and 3% over it, for the sun on the carcass
Revised (test three `NpcFireTests` on fetching tinder): a person with a blade and sticks went for tinder → the tests take its blade, as it now shaves some
Follow-up: whether carried water freezes, and what that blocks: drinking, pouring, melting it back at a fire
Follow-up: an NPC leaves its fire with no dry tinder in hand: of 12 lone winter ones, two froze carrying 17 wet handfuls they had not dried
Revised (review): a dried product kept Frozen if it could ever hold water → only if it holds enough now
Revised (review): an NPC shaved tinder only for warmth → wherever it lights a fire, and the plan counts the minutes
