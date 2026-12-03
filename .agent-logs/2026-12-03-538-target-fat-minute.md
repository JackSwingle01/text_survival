# #538: Step an NPC's target fat every world minute

Hypothesis:
- Changes: Sim/Npc.cs (AdaptTargetFat steps one minute, TargetFatMinute removed, Decide no longer adapts), Sim/Sim.cs (LivePersonsBody steps an NPC's target fat), LazyCatchUpTests.NotCatchUps, NpcTests, sample-save.json
- Affects: the saved NpcMind (format changes); an NPC's target fat now follows its body minute by minute, not at its decisions
- Stays green: NpcTests, LazyCatchUpTests, SaveFixtureTests, the fast suite
- First red: LazyCatchUpTests (stale NotCatchUps entry) once TargetFatMinute is gone; NpcTests no longer compile against the old signature
