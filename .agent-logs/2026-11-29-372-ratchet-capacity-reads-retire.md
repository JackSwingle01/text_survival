# #372: Ratchet: capacity-reads — retire

Hypothesis:
- Changes: Sim/BodyTiers.cs (Capacities private, nested in Faculties; Alive reads TissueReads and BloodAndBreath; Vitality reads Faculties' one read of all five; BodyReadOut reads Faculties' read-out), Sim/Body.cs (GetCapacities and RegionCapacities go; Capacity enum becomes BodyFunction), Sim/Effects.cs (CapacityDeltas goes into the capacities; EffectDef.Capacities becomes BodyFunctions), Content.Tables.cs and effects.json (the row's `capacities` key becomes `bodyFunctions`), names.json, Names.cs, Web/Host (CapacityDto becomes BodyFunctionDto), the save fixture, GLOSSARY.md, clean-room-architecture.md, dev/ratchets.md, CapacityReadTests and BodyTierTests.
- Affects: no sim behaviour. The only callers of Body.GetCapacities, Body.RegionCapacities and the public Effects.CapacityDeltas are CapacityReadTests' breaching sample. The save's shape changes only in the enum's name (Tissue.Provides), so the format hash moves and the fixture is regenerated.
- Stays green: the fast suite; BodyTierTests; SaveFixtureTests after regenerating; ContentStrictTests (its expected message names BodyFunction).
- First red: CapacityReadTests no longer compiles against a hidden Capacities, so its reads are deleted with it.

Revised: scouted inline rather than by a sub-agent: the hidden reads had no callers but the sample, found by one grep → no separate scout agent.
Revised: a private nested type cannot appear in an internal member's signature (CS0051), so Capacities cannot be shared by Faculties, Vitality, Alive and BodyReadOut as siblings → nested in Faculties, the one type that reads it; Vitality takes one internal read of all five faculties from Faculties, Alive reads TissueReads and BloodAndBreath (BloodAndBreath gains the consciousness scale both use), BodyReadOut forwards to Faculties.ReadOut, which BodyTierTests' read-out rule also guards.
Revised: TissueReads and BloodAndBreath stay internal, so the compiler does not hold "nothing outside reads the tiers below the capacities" → CapacityReadTests keeps that scan with no exception list, and a breaching sample of those reads alone, so the rule is still shown to find a read.
Revised (review): Tiers names typeof(Capacities), and a nested type would fall into Faculties' tier by its name → Capacities stays at rank 2, found by GetNestedType, listed before Faculties.
Revised (review): BodyTierTests' read-out rule looks only for BodyReadOut, so Faculties.ReadOut would be an open door → the rule also counts a call to Faculties.ReadOut from outside the body's types.
Revised (review): CapacityCount, TissueCapacities, WholeTissueCapacities, RegionCapacities and CapacityDeltas name the eight functions → renamed for body functions; the unused double[] RegionCapacities overload goes.
Revised (review): WhereThingsGoTests' saved-enum list, EffectsPropertyTests, ContentStrictTests' message and prose comments name Capacity → renamed with the enum.
Follow-up: EffectDef.BodyFunctions stays public, so an effect's per-function deltas can still be read outside the body; the ticket does not close that door.
Revised: the effects.json row key `capacities` names blood and breath too, so it is a member named for the eight → renamed `bodyFunctions`, with EffectRow, EffectDef and the content check's messages (ContentStrictTests' two expected messages change with it).
Revised: Effects.CapacityDeltas moved into the capacities as EffectDeltas, reading Content.Tables.Effects (Effects.DefOf is private); the public list overload, unused, goes.
Revised: the regenerated save fixture is byte-identical: the enum is saved by number, so only Save.Format's hash moves → nothing to commit for the fixture.
Revised: CommentHygieneTests failed on BodyTiers.cs (11%) and Effects.cs (13%), the code that left having carried few comments → shortened comments until both are back under.
Revised: CapacityReadTests' sample read of BloodAndBreath's const was inlined by the compiler and left no dependency → the sample calls BloodAndBreath.Conscious instead.
Revised (review): the code review called BodyReadOut a Middle Man over Faculties.ReadOut and Alive's fill-then-feed a duplicate → kept: the screen needs a public type and a private Capacities cannot leave Faculties, and the shared arithmetic is BloodAndBreath.Conscious; the architecture doc's tier sentence reworded and rewrapped.
