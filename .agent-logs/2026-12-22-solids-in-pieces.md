# No ticket: solids stay in pieces

Hypothesis:
- Changes: `items.json` forms and piece weights, the tables and recipes that count them, and what picks a piece: a strike, embers, the NPC's kit
- Affects: every pack, pile, recipe, station and fire; the save
- Stays green: `NpcTests`, `ConservationItemsTests`, the fire and station tests
- First red: a test that wet tinder picked up leaves the dry tinder dry

Revised: a station holds one input's weight → it holds the pieces put on it, so seven handfuls of berries dry in one place, each keeping its rot
Revised: only the strike picks its tinder → every fuel is a piece now, so the fire's rule for a sliver of an amount is gone and the loader refuses a continuous fuel
Revised: an NPC finds the raw dressings by their dose in kilos → by no recipe making them, as moss and amadou are pieces with no dose
Revised (test `HaulReportTests.HaulNeeds_EachIsGatheredOnSomeGround`): the report counted a find as one piece → as one of the pieces it splits into
Revised (test `WorkTests.AnAxe_AddsTenPercentToForaging_EvenForAHealthyForager`): an axe's tenth was read off a weight → off pieces found over 30 seeds, as nothing found there is an amount
Revised (test `FireTests.StartFire_KeepsWhatThePitHasNoRoomFor`): a brimming pit took part of the tinder → it needs room for a whole handful, or refuses
Revised (test `HaulReportTests.FoodRows_GiveOneFactorMoreKgAnHourThanBefore_InSmallerFinds`): each food row's least and greatest find were pinned → its mean yield is, as a find under a whole piece was raised to one
Revised (test `NpcOpinionTests.ACompanion_KeepsThePlayersCamp_AndItsFirewood_ThroughDayOne`): seed 5's companion relit the embers of a fire it had lit while a threat held the camp → a fire lit then may be kept going once the threat is gone
Revised: wood was read as any fuel in pieces → the data names what is wood, or tinder and bark would soak and dry by thickness
Follow-up: what is made from wet materials comes out dry, as resin tinder from wet tinder does
Follow-up: what an NPC remembers of a pile's wetness is its mean, so it can pass over a pile holding a dry handful among wet ones
Revised (review): loot scale cut the pieces a roll split into → it scales the kilos before the split, as before pieces
Revised (review): what an NPC leaves was budgeted by the lightest pieces → by the whole spare weight, so no dry handful goes
