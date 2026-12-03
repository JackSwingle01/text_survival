# #539: Snow cache band: air at freezing counts as below 32

Hypothesis:
- Changes: Effects.AirFactor (band edge inclusive), effects.json comment, SpoilingTests, CarcassRot reference
- Affects: Spoiling and carcass decay at exactly 0, 15, 32, 50 F
- Stays green: SpoilingTests, CarcassTests, ItemEffectsPropertyTests
- First red: ThroughAThaw_MeatInASnowCache (40 F, 35 cm) fails: cached equals piled

Revised: the test-side CarcassRot.Factor reference used strict edges and failed Growth_FromFresh_IsTheCarcasssDecayCurve → made its edges inclusive to match
