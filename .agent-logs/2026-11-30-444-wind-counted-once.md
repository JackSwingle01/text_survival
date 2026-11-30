# Wind counted once (#444)

Hypothesis: wind reaches a body three ways today. `Exposure.FeltAirF` puts NWS wind chill into the body's air
(only when the regional wind is over 0.1). `Body.ConvectiveCoefficient` takes h from 5 to 15 by a gale. The clothing
loses up to 40% of its clo. The only reader of `Weather.WindChillF` is `FeltAirF`, so wind chill goes completely,
with its tests and its architecture rule. Things (meat, snow, racks, caches) never read it.

Measured on main with the starting body (`BodyState.BaselineHuman`: 68 kg, 1.15 clo, fat 12%, core 98.6, skin
90.2 °F), standing still at 32 °F, sensible loss against still air: ×1.37 at 9 mph, ×1.81 at 22 mph and ×2.60 at
45 mph. Those are the spec's ratios, so the spec measured at 32 °F. Convection and clothing alone give ×1.21, ×1.49
and ×2.02.

ISO 9920 source: ISO 9920:2007, eq. for CorrIT (clothed, Icl ≥ 0.6 clo), as quoted in Ueno, "Comparison of
correction factor for both dynamic total thermal insulation and evaporative resistance between ISO 7933 and ISO
9920", J Physiol Anthropol 2020, https://pmc.ncbi.nlm.nih.gov/articles/PMC7446225/ (Table 1, eq. 2.3):
CorrIT = exp(−0.281(Var−0.15) + 0.044(Var−0.15)² − 0.492Vw + 0.176Vw²), with Var 0.15–3.5 m/s and Vw 0–1.2 m/s. At
3.5 m/s standing it is 0.639, which confirms the spec's "about 64%".

The fit, by grid search over h = 5(1 + a·w^p) and clothing cut c·ConvectiveWind(w) capped at a share, with
heavier clothing required to lower the loss ratio (so that the Wind share shrinks) at every wind and fat level: h =
5(1 + 2.7√w), and the clothing loses 0.55·ConvectiveWind(w) of its clo, half at most. The starting body gets ×1.47,
×1.79 and ×2.37 (+7%, −2%, −7%). ISO, which corrects clothing and boundary insulation but not tissue, gives ×1.21,
×1.40, ×1.50 and ×1.51 at 1, 2, 3 and 3.5 m/s. The fit gives ×1.25, ×1.33, ×1.40 and ×1.43, all within 6%. Past a
gale, h on √w keeps the coefficient's 2.5:1 ratio at 1.42, inside ConvectionTests' 1.3–1.45.

The Wind share: `Body.StillAirEquivalentF(body, ctx)` gives the still air that would take the same sensible heat
from this body as the context does. `Sim.Feels` adds that shift to its "Wind and sky" term, so FeltF is the still
air the body lives by. Feels builds the context from the same `Forecast` the NPCs use, so it reads only.

Revised: convection on √w from zero → √w − √w₀, with w₀ ISO's 0.15 m/s still air. The design review found that √w
rises with unbounded slope at zero, which gave a −11 °F Wind share in a sealed snow shelter's 0.45 mph and jumped near
calm. With ISO's reference subtracted, 0.34 mph gives ×1.003. The refit (with the past-gale ratios against today in the
search): h = 5(1 + 3.5(√w − √w₀)), clothing cut 0.5·ConvectiveWind(w), capped at 65%. The starting body at 32 °F gets
×1.47, ×1.80 and ×2.47 at 9, 22 and 45 mph. Against ISO (raw CorrIT inverse, tissue left out, which makes it a little
higher than a whole-body ratio): ×1.21/1.23, ×1.32/1.45, ×1.40/1.56 and ×1.43/1.56 at 1, 2, 3 and 3.5 m/s, all
within 10%.
Revised: the clothing cut was floored at 20% of clo → capped at 65% (a 35% floor). Above the cap, the boundary layer has
to shrink proportionally faster than the clothing, or a warmer coat would raise the loss ratio. With the old 0.2
floor, more clothing gave a bigger Wind share past about a gale.
Revised: the seam for the Wind share is `Body.WindFeltF(body, ctx)` (the still-air equivalent, less the air with fire
and torch). `Sim.Feels` builds the context from the read-only `Forecast` it shares with NPC forecasts, and now passes
`AsLived(activity)` (review finding). It is computed as −(skin − air)·(R₀/R − 1), so a calm gives exactly 0, not a
rounding residue. The label "Wind and sky" now follows that share being non-zero, not `WindLevel > 0.02`.
Revised: `Exposure.FeltAirF(sky, wind, overhead, delta)` → `Exposure.WeatheredAirF(sky, overhead, delta)`. Dropping
the wind parameter from the old name would have let old 4-argument calls compile with the wind read as overhead
cover. A new name makes every stale call fail to build.
Revised: the sun's warming reads `Clamp((50 − t)/30, 0.5, 1)` against the air after wind chill. With no chill, t is
the real air, so on a sunny windy day the sun adds a little less than before. Kept as is: the spec leaves the sun's
addition unchanged and only removes the chill. Recorded here as a consequence.
Revised: old-parity goldens re-baselined with "rebuild: wind counted once (#444): Old → new" notes, not deleted:
GoldenTests (ProcessCases, two fire goldens), ShelterTests (ShelterStep and CampOverhang snowy rows), ExposureTests
FactorOneTile, and WeatherTests' exposed-air cases (now a calm one still matching the old, and a theory that wind leaves
the air unchanged). WindChill_MatchesOld and WindChill_IsContinuous went with WindChillF. The architecture rule for
WindChillF went too.
Revised: pre-existing tests changed because their numbers moved:
- SurvivalTests.Cold_Kills: the lower core bound at death went from 74 to 72, naked in a 2.5 wind (73.9).
- Shelter dig: 70 → 69 min.
- Ground stone axe: 240 → 241 and 140 → 141.
- Mammoth hide tent: 240 → 241.
- Sleeping bag: 195 → 196. Dexterity paces the work, and the hands cool by the new curve.
- ConvectionTests: the 2.5:1 coefficient ratio is 1.48, so the range went from 1.3–1.45 to 1.3–1.55. It is still well
  short of linear.
- SnowShelter_MeltsInAWindyThaw and Carcass Decay: their "the person feels below freezing" assertion went, because the
  air no longer holds wind.
Revised: the BalanceReport had no wind cases → added `ReferenceBodies.Wind()`: the starting player at night, 32 °F and
0 °F, open at 9, 22 and 45 mph, the camp tile, the Wind Gap, and sheltered awake and asleep. Main was measured by
running the same table on main, with `WeatheredAirF(sky)` swapped for main's `FeltAirF(sky, wind)`.

Balance (BALANCE_REPORT wind section, main → branch, hours to a 95 °F core):
- Open air: within ±0.3 h at every wind and temperature.
- Sheltered with an 80% wind cut, 22 mph outside (4.4 mph at the body): 6.0 → 4.5 h at 32 °F and 3.3 → 2.8 h at 0 °F.
  Asleep: 3.5 → 3.0 and 2.4 → 2.1.
This is ISO 9920's steep low-wind curve, which the spec chose for 8 mph and below. The shelter still beats the open
(BOD-19 test).
By a fire in wind, the fire warms from the real air, constants unchanged as the spec says, so a body there is warmer
than before. FactorOneTile's fire row went from −0.19 to +0.62 °F/h at 27 mph.

NPC bench (20 seeds, 30 days, against main's 60-day baseline): 16 alive at day 30.
- Seed 5 dies of the cold on day 10.9, as on main (10.2).
- Seed 1212 is killed by wolves on day 0.5, as on main.
- Seed 17 is killed by a wolf pack on day 3.4. It was alive on main, and the divergence is chaotic.
- Seed 505 dies of the cold on day 21.0. Its trace shows a livelock: from 17:00 to death it re-drinks a 2.6 g puddle
  every 3 minutes ("water met first from what is in hand") while its core falls from 98.6 to 83.
Follow-up: NPC livelock. With warmth Critical, the NPC drinks a 2.6 g trickle on the next tile forever (seed 505, day
20.3–21, this branch; trace via NPC_BENCH_TRACE). It is AI behaviour, not the heat model.
Follow-up: sheltered sleepers lose about 15% more heat than before at low body winds, from ISO's curve. Re-tune shelter
values if play says shelters feel weaker.
Follow-up: the NPC bench was run for 30 days, not the baseline's 60, to fit the run's time limit.
Web page: published (interpreter) and screenshotted; the felt-air number shows (40 °F feels like at the start). The
shares popup is #445.

Review (mp:code-review against origin/main):
Revised: renamed `MaxWindCutPct` → `MaxWindCutLevel` (a cut applied as 1 − x is a Level, per principles-code.md) and
`ConvectiveWind` → `ClothingWind` (only the clothing reads it now). Stale comments fixed in Sim.Feels and Fire.cs.
`FactorOneTile_IsBitForBitTheOldWiring` → `…ThePinnedWiring`, since neither row is the old wiring's now.
Revised: a pre-existing FeelsTests assertion changed. `FeltF == BodyGets` became "a body loses the same heat in still
air at FeltF", because the felt air now carries the body's wind share. ConvectionTests' header no longer says
convection is linear up to a gale. Decision 2026-11-21 (convection past a gale on √w) still holds: past a gale it is
still the square root.
Kept: in a wind below ISO's still air the clothing term still trims a hair, so "Wind and sky" can show for a few
hundredths of a degree. It is truthful, and #445 owns the shares.
Kept: inside a shelter, the Wind share is the sheltered body's, so part of a shelter's effect (its wind cut) shows under
"Wind and sky". This is what the issue asks ("stays inside today's term"); #445 splits it.
Kept: the 2.23694 m/s→mph literal in BodySurvival's still-air constant and in WindTests (one in Sim, one in a test).
