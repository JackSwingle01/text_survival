# #517: Close EffectDef.BodyFunctions to the body's types

Hypothesis:
- Changes: Sim.Tests/Architecture/BodyTierTests.cs (a rule test); Sim only if making the member internal is cheaper than a rule
- Affects: nothing at runtime; only BodyTiers (Faculties/Alive) and EffectsPropertyTests read EffectDef.BodyFunctions
- Stays green: BodyTierTests, EffectsPropertyTests, the quick suite
- First red: OnlyTheBodysTypes_ReadAnEffectsBodyFunctions fails if a read is added outside the body's types (shown by AnyOtherReadOfBodyFunctions)

Revised: EffectDef is a positional public record, so an internal BodyFunctions would need a rewrite of the record's shape → added a read-out style rule over the compiled code instead, with EffectsPropertyTests.Readouts_AreSeverityScaledSumsOfTheTable listed as the one outside reader
