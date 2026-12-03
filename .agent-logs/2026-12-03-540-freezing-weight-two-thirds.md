# #540: Frozen's rate by weight to the two thirds

Hypothesis:
- Changes: ItemEffects.Growths (Cbrt to Pow 2/3), CarcassRot.FrozenPerHour reference, FrozenTests
- Affects: Frozen rate of every piece and carcass; a 0.5 kg cut is unchanged (AtKg), heavier things freeze slower
- Stays green: FrozenTests, CarcassSpoilingTests, CarcassTests, the fast suite
- First red: new 300 kg carcass test fails on frozen through in about 8 h

Revised: a piece of meat is capped at 1 kg, so the 300 kg case needs a carcass → the test uses Carcasses.Create; its weight is the remaining meat, so it freezes through in about 5 days at 0 F, still days.
