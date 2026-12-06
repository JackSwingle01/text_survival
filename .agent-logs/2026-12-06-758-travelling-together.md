# #758: People travelling together follow each other, as herds do

Hypothesis:
- Changes: `Core/Agent.cs` (PersonMind.TravellingWith, saved; Agents.Remove forgets it), new `Minds/Travelling.cs` (agree, end, holds, the look that ends it, the person's cohesion constant), `Animals/Fauna/Kin.cs` + `Needs.cs` (KinAt, Following, KinComing, Cohere read one predicate `KeepsWith`: kin for an animal, those it travels with for a person; a shared `Destination` and `SettingOut`), `Minds/Npc.cs` (Follow before OnTheWay; Ask's going-alone cost; march's KinCohesion becomes the one constant), `Core/Sim.cs` (Scheduler: company setting out stops the activity, the Opinion look also keeps the agreements), save fixture.
- Affects: nothing without an agreement (no code creates one in play yet): animals' cohesion reads the same predicate (IsKin for any HerdMind), the march keeps its kin rule. The save gains an optional field (null when empty), so the fixture changes only if SampleWorld sets it.
- Stays green: OpinionTests, IndividualsTests, FoodTests (cohesion), SettlingTests, NpcPlanTests, NpcNeedTests, SaveTests; fingerprint unchanged (no agreement exists in a new world).
- First red: TravellingTests.ASleeperWakes_AndFollowsTheOneWhoSetOut fails on the sleeper staying on its tile.

Revised: Destination of a person is its first plan step off its tile (NpcMind.Steps), of an animal its plan's At → the lead's destination is shared through Fauna.Destination, used by Needs' KinLeaving replan too.
Revised: the issue's rule 3 says only Critical comes first, and "nothing stops a person eating, drinking or warming up" → following when a lead leaves holds below Critical; the interrupt spares an activity that serves food, water or warmth; the alone rule (go to the nearest, wait for one coming) holds only with nothing at Need, as an animal's Cohere runs only when no need is due; a Need plan is weighed with the going-alone cost instead.
