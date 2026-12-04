# #674: Companions keep the camp of someone they're bonded to

Hypothesis:
- Changes: `rebuild/Sim/Minds/Npc.cs` (NpcMind.Bonds, Companion's bond to the player, ChooseSite keeps a bonded person's camp while safe), the save fixture.
- Affects: a warmth plan's site choice (ChooseSite) for an NPC with a bond above the threshold; today every NPC weighs the camp against up to six nearby treed tiles and moves when one is clearly quicker, so the companion moves to a neighbour tile with the camp's firewood in minutes 1-3. NPCs without bonds (the bench's lone NPC, Spawn) are unchanged.
- Stays green: NpcTests, NpcNeedTests, SaveTests/SaveFixtureTests (after regenerating the fixture), the fast suite.
- First red: a new test on World.Start(7/11/3/21) fails on the companion's Camp leaving Map.Camp within day 1.

Revised (review): "the core forecast there falls below the sleep safety margin" read as the core forecast on arriving at that camp (the walk there) against HypothermiaCoreF + ColdSleepBufferF, not a fireless night's sleep there (SleepHere's check), which fails on almost every cold night and would make the bond do nothing; on the camp itself it is the core now, so it only guards a bonded person far from that camp → kept the walk-arrival reading.
Revised (review): an unsafe camp through `plan.Missing` alone cannot happen when the companion stands at the camp (every site's sources are the same set) → the unsafe-camp test stands the companion on trees 8+ tiles off, chilled at -35 °C, the camp pile empty and no forage near it: carrying fuel to the camp fails the survival filter there, so the camp's plan lacks fuel.
Revised: a firewood check by resource type failed on seeds 3 and 11 on firewood the companion chopped itself and set down at a berry patch → the test keeps a ledger of firewood picked up at the camp less what it put back or burned there, and fails only if it walks off holding some.
Revised: Npc.cs went over the comment ratchet (11 %) → trimmed the new doc comments to one clause on ChooseSite and one on Bonds.
Revised: the baselines branch's npc-bench.txt is from f14a511d, before #672 and others → ran the bench (20 seeds, 60 days) on current origin/main and on this branch: identical, as the bench's lone NPC has no bond.
Follow-up: a person carries firewood it chopped on trips for food or water and sets it down where it makes room (seen on seeds 3 and 11, day 1), not at camp.
Revised (review, term): GLOSSARY.md's Familiarity ("how well one agent knows another") lists "bond" under Avoid, and HerdMind already keeps it as `Familiar` → renamed NpcMind.Bonds to NpcMind.Familiar, the constants and BondedCamp to CompanionFamiliarity, KeepCampFamiliarity and FamiliarCamp, the test class to NpcFamiliarityTests, and added the kept camp to the glossary entry.
Revised (review): SampleWorld's NPC (SaveTests) now has familiarity 0.8 with the player, so the save fixture carries the new field → regenerated the fixture.
Revised (review): checked which guard the unsafe-camp test exercises: with the walk-arrival check removed it still passes, so it is the fire plan's Missing (no fuel it can bring there and live) → kept the test as the spec's "no fuel within reach" case.
Follow-up: the walk-arrival half of the safety check (core on reaching the camp above HypothermiaCoreF + ColdSleepBufferF) has no test of its own; it needs a scene where the camp's fire plan lacks nothing but the walk there chills the body past the margin.
