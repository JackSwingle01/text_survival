# #470: One declaration per activity

Hypothesis:
- Changes: a new `ActivityDef` (Sim/Activity.cs) and an `Activities` registry; one declaration per activity in
  Fire.cs, Travel.cs, Work.cs, Shelter.cs, Make.cs, Stations.cs, Fauna.cs, Combat.cs and the idle ones (Wait,
  Rest, Sleep) beside the registry; Sim.cs's Start, ActivityRefusal, Live, LivePersonsMinute, Stop, HoldOf and
  Step's fight tests read the declaration; Save.cs registers Activity's subtypes from the declarations (a
  resolver modifier) and the `JsonDerivedType` lines go; Verbs.Ready's per-activity dressing (odds, trip,
  outcomes, risk, durations, progress, remedy, resource, gear, variants) moves into the declarations;
  ViewBuilder.KindOf and GameHost's chunked/held-work tests read the declaration.
- Affects: nothing a player or NPC sees. Same refusals in the same order (asleep first, then the owner's),
  the same minute order (body, drop asleep, the activity's minute unless dead, a fight round's end even when
  dead), the same holds, the same page kinds, the same save discriminators. Save.Format's hash changes,
  because Activity's derived types are listed in declaration order; the fixture holds only the "rest" kind.
- Stays green: StepRulesTests, StepOutcomeTests, VerbsTests (EveryVerb_AtTheStart_IsRefusedExactlyWhenStepRefusesIt),
  SaveFixtureTests, SaveTests, ActionSequenceTests, Host.Tests' GameHostTests, the fast suite.
- First red: ActivityDeclarationTests.EveryActivity_IsDeclaredExactlyOnce fails: no declarations exist; and
  ActivityDeclarationTests.Sim_TestsNoActivityType fails on Sim.Start's `is Travel`.

Revised (review): Web/Host has no internal access to Sim → the declaration's page kind and steps facets are public.
Revised (review): Save.Format need not change: the save's derived types follow the declarations' order → the owners' arrays and the registry keep the old attribute order (idle, fire, work, combat, travel, fauna, shelters, making, stations), so the format and fixture stay as they are.
Revised (review): removing [JsonPolymorphic] would blind the saved-type tests → Activity keeps [JsonPolymorphic("kind")]; only the [JsonDerivedType] lines go, and the tests read the derived types from the save's options.
Revised (review): Looks has no world for Gather's hold → it reads the declaration's constant hold (Sleep's is asleep).
Revised (review): Work's minute and end run only with a work session; Hunt declares no minute (Fauna.Minute did nothing for it, and persons never called it) → kept so.
Revised (review): the registry is built lazily and keeps the first of a duplicate, so the declared-once test reports duplicates instead of a type-initialiser error; Doing caches its declaration for the per-minute lookup.
Revised (review): suggested dropping the verb dressing facet → kept: the issue names the verb offer, and Verbs.Ready's per-type arms are that offer's per-activity part; Verbs.At still builds the menus by feature.
Revised: the drop-asleep exemption (Wait, Rest, Sleep, any Fight) is AsleepMay or a fight round, not a third facet.
Revised: the declarations' order matches the old attribute order exactly → Save.Format stays 5c41c1aeec0d (Describe's output diffed byte for byte before and after); the fixture is untouched.
Revised: with derived types added by the save's resolver, a serializer with default options now throws on any Activity (it saw them through the attributes before) → three tests that serialized a world or an agent with their own options use Save.Options: SaveTests.Describe, ArchitectureTests.ABusyWorld_HasNoObjectReachableTwice, CrossingTests.Crossed_TheRunIsOver.
Revised: WhereThingsGoTests.EveryActivity_HasEveryFacet read HoldOf's and KindOf's source text → it reads the declarations (HasHold, HasPageKind), ratchets unchanged; EverySavedPolymorphicType_IsRegistered and ArchitectureTests.EveryActivity_IsRegisteredForTheSave read the save options' derived types.
Revised: the comment ratchet (10%) caught Activity.cs and Verbs.cs once their switches and attribute lines left → the declaration type lives in Activity.cs beside the records, and Verbs' longest doc comments were tightened.
Revised: the owners' Handles functions had no callers left → removed.
Revised: the first-red test named Sim_TestsNoActivityType shipped as Sim_DispatchesNoActivityByItsType → name only.
Revised: the NPC bench run against current main, not baselines (baselines were taken at an older main, c20c1b6c): seeds 1, 5, 101, 404, 606, 1212 over 60 days give identical lines on main and the branch → a pure refactor matches exactly, tighter than "within its noise".
Revised (review): the verb facet's name "Dress" clashed with the glossary's Dressed (a wound) → renamed Offer (the issue's "verb offer").
Revised (review): the enum Steps read like Sim.Step and named its own property → Chunking; the minute facet's base name Lives → LivesMinute.
Revised (review): the architecture doc claimed the page never asks which activity it is → it names what still tests the type (ViewBuilder's make, uses and job totals; GameHost's sleep and fight log; ActionGen).
Revised (review): Abandon's minute facet runs Making.Minute, which returns at once for it → kept, as the old Start/Live did, so nothing changes.
Revised (review): PutDown, Bury and PickUp repeat one offer shape and the owners now call Verbs' variant helpers → kept: each needs its own record's `with`, and the helpers are the one place the choices are built.
Follow-up: ViewBuilder (MakeOf, Uses, Does, JobOf's totals) and GameHost (Sleep receipts, Fight log) still test activity types: facets for the page's details, if the page should be closed to new activities too.
Follow-up: ActionGen (Act, Resolve, Splittable) does not read the declarations; Splittable could read Chunking.
Follow-up: the remaining 14 bench seeds were not run (12 minutes for 6 on 4 cores): NPC_BENCH=1 NPC_BENCH_DAYS=60 dotnet test rebuild/Sim.Tests -c Release --filter NpcBenchReport, on main and the branch.
