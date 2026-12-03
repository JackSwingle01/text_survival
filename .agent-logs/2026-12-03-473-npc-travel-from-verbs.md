# #473: NPC travel chooses from the verbs, and the NPC builds no activity

Hypothesis:
- Changes: `rebuild/Sim/Minds/Npc.cs`: the walk (StepTo) picks the offered `Travel` from `Verbs.At` (Quick in every direction, Careful where Trip.PaceMatters, which is what it built itself), priced by the verb's own Trip and Risk. Every other activity it built was a forecast probe, never run: the survival filter's legs (WalkLegs, Survives, the Drink and Wash it judges trips by, Explore's Wait at the edge), the able-bodied probes (Able, Gathers, Butchers) and the work forecasts (BodyTimeFactor, ExpectedGather). Those go to activity-free asks: forecast legs by Hold (`Activities.HoldOf<T>()`, `Work.GatherHold`), `Work.GatherNeeds`/`ButcherNeeds`, `Work.GatherTimeFactor`/`ButcherTimeFactor`, `Work.ExpectedGather(world, agent, PoolId, focus, minutes)`.
- Affects: nothing the NPC does is meant to change: the same holds reach the same forecast, the same walk is taken. Cost: a decision that only walks now builds Verbs.At (most already did).
- New: `NpcArchitectureTests`: the IL of Npc, every type nested in it (closures, iterators, the Mind) and NpcMind holds no `newobj` of an Activity type. No exception list.
- Stays green: NpcTests, NpcFireTests, NpcNeedTests, NpcHealthTests, NpcWashTests, ForecastTests, WorkSlowingTests, FeelsTests, the fast suite; the NPC bench as on `baselines`; the world fingerprint unchanged.

Revised: no scout sub-agent: the mind is one file (Npc.cs, read whole), as for #472; the design review sub-agent was briefed with the construction sites instead.
Revised (design review): a first design had a closed `TripGoal` set (Walk, Wait, Rest, Gather, Butcher, Drink, Wash) that Trip turned into acts → the review read it as the activity list under another name, the mind still choosing and parameterising acts → dropped: forecasts take holds and pools, which name no act, and the walk is the offered one.
Revised (design review): "trip goals" in the spec are destinations, which the mind already plans (the planner's At, the leaf's tile) → no new goal type.
Revised (design review): a `with` copy compiles to `<Clone>$`, not `newobj` → the test allows it, as #472 does: an amount set on an offered act, the way a verb's own ways set one. Said in the test's comment.
Revised (design review): `Work.ExpectedGather` keeps its own Gather for its refusal: given a pool and focus, Work builds it, so a focus the pool's offers lack still forecasts as main does.
