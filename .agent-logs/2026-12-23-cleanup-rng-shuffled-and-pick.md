# Cleanup: a weighted pick and a shuffle are Rng's, not each caller's

Hypothesis:
- Changes: `Rng` gains `Shuffled`; `Pools`, `SmallGameDens`, `Combat.SendSide` and `Body.SiteOf` call `Rng.Shuffled` and the existing `Rng.Pick` in place of their own loops
- Affects: what a named place, a find, a den, a side and an arm or leg wound draw; every draw stays in its order, so every seed's world stays as it was
- Stays green: the fast suite with no test changed, and the world fingerprint
- First red: none, a refactor

Follow-up: `SmallGame.Roll`, `Deciding.Drawn` and `Body.RandomRegionByCoverage` hand-roll `Rng.Pick` too; other open work holds their files, so they wait.
Revised: three lines fewer put `SmallGameDens.cs` over the 10% comment limit → its odds comment drops the old game's history, which a line break had hidden from the check, and keeps what the names can't say
