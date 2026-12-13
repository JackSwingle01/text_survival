Last modified: 2026-12-13

# Forage yields come from the ground, not a luck roll per session (#1090)

## Hypothesis

`Work.Begin` rolls `Pools.RollLuck` once per forage (15% ×0.5, 60% ×1, 20% ×1.5, 4% ×2, 1% ×3; mean 1.085) into
`WorkSession.LuckFactor`; `Pools.Forage` multiplies every find chance by it; `Work.Mood` turns its `LuckTier` into a
`foraging.json` line, which `ViewBuilder` puts on the forage DTO (`Mood`, `Luck`), the page colours (`main.js`) and the
CLI tags `(Jackpot luck)`. `Gathered` carries the tier, read by nothing. `ExpectedKgByMinute` averages over the bands.
`HaulReport` rolls one luck per sampled hour.

Plan: replace the factor with a constant, `Pools.MeanLuck = 1.085`, folded into the find chance in `Forage` and the
forecast; delete the table, roll, tier, enum, session field, event field, DTO fields, mood line, content lines and
content check. The kg forecast is linear in the factor, so the first hour's forecast is unchanged to the digit; the
thinning term (`findsPct`, nonlinear) moves a little, so the day figures move slightly, well under 1%.
Seam: `Pools.ExpectedForage` for the new test; the existing forage tests for the rest.

Revised: the scout was a sub-agent; the design review was done inline. The change is a deletion with one constant,
every reader was found by grep and by the scout, and there is no new structure for a reviewer to challenge.

Revised: the constant is named `FindChanceFactor`, not `MeanLuck`: once the roll is gone, "luck" names nothing in the
game. Its comment says where 1.085 came from.

Revised: `WorkSession.LuckFactor` and `Gathered.Luck` are saved, so the format hash changes; the fixture holds neither,
regenerated per `documentation/save-format.md`.

Revised: `ViewBuilder` used `LuckFactor > 0` as "this session is a forage"; it now asks whether the session's pool is a
`ForagePool`.

## Verify
- `ForageRestoreTests.TwoSearches_OfOneLength_OnLikeGround_ExpectTheSameYield_TodaysMean`: two worlds of different
  seeds, same ground, same density, `ExpectedForage` equal; against the old band-averaged forecast, 1 minute exact,
  30 min 3.5858 vs 3.5909 kg, 60 min 6.5643 vs 6.5789 kg (thinning is the nonlinear part).
- Fast suite: 3398 passed, one failure, the comment ratchet on `Pools.cs`, fixed (below). Host.Tests 202 passed; node 252 passed.
- `HAUL_REPORT`: every forecast hour and day figure of 20 g or more within 0.91% of main's; food focus hour 460 → 459,
  day 3218 → 3210 kcal. The sampled column moves by its own noise (rows' sampled/forecast spread 6.1% before, 5.6% after,
  no bias).
- CLI seed 7, `do Forage for food 30`: no mood or luck line. Page: `forage-running` and `forage-done` shots show finds, no mood.

Revised: `FindChanceFactor` carries no comment: `Pools.cs` went over the 10% comment ratchet with it, and the only thing
it said was history (the old roll's mean), which the commit message and the test's `MeanOverTheOldLuck` hold.

Revised: the save fixture's numbers move, as the sample world's people forage on dice that no longer draw a luck first.
Its structure lost nothing, since it held neither `LuckFactor` nor a `Gathered`.

Revised: dated docs that mention the luck mood line, such as the roadmap and short-loop plan, are left as the history
they are; `rebuild/Web/README.md` is brought up to date.

## Review

Revised: the hypothesis said the first hour's forecast is unchanged to the digit. Only the first minute is: the ground
thins within the hour, by the chance of a find, which was not linear in the luck. Hours move by under 1%, 0.2% on the
test's ground.

Revised: pre-existing tests changed with the roll. `ASearch_RollsItsLuckOnce_HoweverItsStepsAreCut` keeps its other half
as `ASearch_CutIntoSteps_IsToldOnce`. `Luck_IsSwingierBySearch_ThanMinuteByMinute` and the mood line test go with what
they tested. The comments in `NarrationTests` and `WorkTests` that blamed luck now leave it out.

Revised, from the review: `FindChanceFactor` is private and keeps its why. The room under the comment ratchet comes from
deleting `Pools.Search`'s comment, which restated its name. "Is this session a forage" is `Work.IsForage`, shared by
`Work.End` and `ViewBuilder`, not a third copy. The test splits into same-yield and old-mean tests, and the old-mean helper
says it is frozen on purpose.

Revised, review declined: folding ×1.085 into every forage row's abundance in content. That rewrites the rows #1078's open
PR (#1094) is retuning, and the constant is one line. No decision record: the issue holds the decision, and removing a
roll is easy to put back.

Revised, review declined: the sampled column moving over 1% (Forest Berries 461 → 494, food day 3204 → 3044). It is the
mean of 1000 hours on the seed's dice, and every draw after the removed luck roll moved. Rows' sampled/forecast spread is
6% either side, with no bias, before and after. The issue's "hour and day figures" are read as the forecast columns.
