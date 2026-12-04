# #674: Companions keep the camp of someone they're bonded to

Hypothesis:
- Changes: `rebuild/Sim/Minds/Npc.cs` (NpcMind.Bonds, Companion's bond to the player, ChooseSite keeps a bonded person's camp while safe), the save fixture.
- Affects: a warmth plan's site choice (ChooseSite) for an NPC with a bond above the threshold; today every NPC weighs the camp against up to six nearby treed tiles and moves when one is clearly quicker, so the companion moves to a neighbour tile with the camp's firewood in minutes 1-3. NPCs without bonds (the bench's lone NPC, Spawn) are unchanged.
- Stays green: NpcTests, NpcNeedTests, SaveTests/SaveFixtureTests (after regenerating the fixture), the fast suite.
- First red: a new test on World.Start(7/11/3/21) fails on the companion's Camp leaving Map.Camp within day 1.
