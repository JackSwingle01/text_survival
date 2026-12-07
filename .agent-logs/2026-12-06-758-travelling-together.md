# #758: People travelling together follow each other, as herds do

Hypothesis:
- Changes: `Core/Agent.cs` (PersonMind.TravellingWith, saved; Agents.Remove forgets it), new `Minds/Travelling.cs` (agree, end, holds, the look that ends it, the person's cohesion constant), `Animals/Fauna/Kin.cs` + `Needs.cs` (KinAt, Following, KinComing, Cohere read one predicate `KeepsWith`: kin for an animal, those it travels with for a person; a shared `Destination` and `SettingOut`), `Minds/Npc.cs` (Follow before OnTheWay; Ask's going-alone cost; march's KinCohesion becomes the one constant), `Core/Sim.cs` (Scheduler: company setting out stops the activity, the Opinion look also keeps the agreements), save fixture.
- Affects: nothing without an agreement (no code creates one in play yet): animals' cohesion reads the same predicate (IsKin for any HerdMind), the march keeps its kin rule. The save gains an optional field (null when empty), so the fixture changes only if SampleWorld sets it.
- Stays green: OpinionTests, IndividualsTests, FoodTests (cohesion), SettlingTests, NpcPlanTests, NpcNeedTests, SaveTests; fingerprint unchanged (no agreement exists in a new world).
- First red: TravellingTests.ASleeperWakes_AndFollowsTheOneWhoSetOut fails on the sleeper staying on its tile.

Revised: Destination of a person is its first plan step off its tile (NpcMind.Steps), of an animal its plan's At → the lead's destination is shared through Fauna.Destination, used by Needs' KinLeaving replan too.
Revised: the issue's rule 3 says only Critical comes first, and "nothing stops a person eating, drinking or warming up" → following when a lead leaves holds below Critical; the interrupt spares an activity that serves food, water or warmth; the alone rule (go to the nearest, wait for one coming) holds only with nothing at Need, as an animal's Cohere runs only when no need is due; a Need plan is weighed with the going-alone cost instead.
Revised (review): an alone person waited on a companion whose stale steps named its tile, so two could wait on each other → it waits only on one under way onto its tile (Fauna.ComingOnto, as Cohere), and reads a companion's destination only while that one is crossing.
Revised (review): a person on a plan at Need would follow one setting out on a Want trip; the animals replan with `only: theirs`, which no NPC plan has → a plan at Need (or a Critical stat) is seen to first and not interrupted; its trips pay the going-alone cost instead (Ask).
Revised (review): Following's on-tile count read Combat.OnSide, which is kin only → it reads KeepsWith and not held; OnSide and combat sides are unchanged.
Revised (review): LastLeft is set only for animals → a person's setting out is read from its crossing alone; a person's LastLeft stays unsaved and unset.
Revised (review): sparing an eating or drinking person by its last decision would read an unsaved field → the interrupt reads the saved plan and activity; InHand runs before Follow, so a drink or a meal is taken first on any decision.
Revised (review): a person asleep where it dropped is never asked to decide → the interrupt skips it.
Revised: WhereThingsGoTests lets Npc call only public Fauna members → CompanyNear, ComingOnto, Destination, SettingOut, Following and KinAt are public reads.
Revised: the bench's baseline on `baselines` is at d7d08030 and 60 days, older than this branch's base and the bench's 30-day default → before is this branch's base (d73c6598) run the same way; the 20 seeds are identical.
Follow-up: the player as one travelled with (no NpcMind steps, so a follower takes one step their way and then goes to the nearest) is untested; #760's proposal verbs should add that test.
Follow-up: a lame lead stuck at a crossing's start keeps ElapsedMinutes at 0, so it reads as setting out every minute; nothing makes an agreement in play yet, so no run shows it. Check when #760 or the settling households make agreements.
Follow-up: two people with different Want plans may pull each other back and forth; no world holds an agreement yet, so the bench cannot show it. Measure with the settling households' ticket (a bench line for distance between those travelling together).
