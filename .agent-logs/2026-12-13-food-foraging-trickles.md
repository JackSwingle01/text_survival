Last modified: 2026-12-13

# Food foraging is a steady trickle (#1078)

## Hypothesis

Food in the forage roll comes as rare large finds: `Pools.Forage` rolls each row once a minute at `density × abundance ×
focus 1.5 × luck / 60`, so a focused half hour on forest at density 1 and luck 1 finds no food 53.5% of the time, open
land 71%, wetland 74%. Splitting each ground's food rows by one factor, abundance up and `minKg`/`maxKg` down,
keeps the kg an hour and makes the finds steady.

The 2 in 10: the CLI check forages the camp tile, and `Pools.Drawn` gives the camp a fixed `ForagePool("forage", 0.38,
MixedForest)`, not the forest's density 1.0. It is the old game's `CreateCampLocation` value, the camp's picked-over
ground, so it is ported on purpose, not a bug. At 0.38 a focused hour expects 0.47 food finds, about 4 in 10 by the
formula, and 2 of 10 seeds found food. The companion, Hesk or another name, walks to a neighbouring tile and forages
there, so it does not thin the camp tile. No season factor applies to the forage roll.

Plan: scale every food row in `forage.json` and `locations.json`; a test over the content tables for the 10% bar and
the kcal an hour; the decision record; the header comment.

Revised: scouted and designed inline rather than with sub-agents. The change is data plus one score, and every
reader of `ForageItem.Abundance` was found by grep: `Pools.Forage`, the forecast, `Report`, and
`Population.ForageScore`.

Revised: a factor of 4 everywhere cannot meet the 10% bar on open land or wetland, which hold half the forest's food
finds. The bar is the spec's stated goal, so each ground takes the smallest whole factor that meets it: forest kinds
and the berry thicket 4, open land 7, wetland 8. Each ground's no-food chance is now 7.8%, 8.9% and 8.2%.

Revised: `Population.ForageScore` summed `density × abundance`, the finds an hour, of what a species grazes. Bears,
cave bears, foxes and ravens graze berries, nuts and roots, so the split would have tripled their valley capacity:
bear capacity went from 3.4 to 10.1 on seed 1. The score now sums kg an hour, which the split leaves alone. Each
renewal row's per-score figures carry their diet's finds per kg on the old tables: browse 2.948, grass 11.97,
forager 2.567. Measured on seeds 1-5, 17, 42 and 99, each ratio agrees to 0.3% across maps, so capacities and
arrivals stay as they were. HAUL_REPORT's seed-17 herd curves are the same as main's.

Revised: the forecast's first hour falls 2-5% on every row, and eight food-focused hours on open land or wetland about 12-14%, as the review measured. The ground thins for each minute that turns up
anything, and food now turns up in more minutes. The tables' kcal an hour is unchanged, as the spec asks. The thinned
first hour is not compensated.

Revised: three tests changed. `FoodRows_WeighOneFactorMoreThanBefore_AtTheirOldAbundance` (#286) pinned abundance to
the pre-#152 rows. It now checks the kg an hour, `abundance × kg`, against the pre-#152 rows times 2.16, with
abundance higher. `AForageThatOverflows_GathersOnlyWhatWentIn` compared the tell with the pack's description; berries
found early now spoil 2% by the end of 120 minutes, which the pack shows and the tell does not, so its pool has no
food. That test is about overflow, not food. `NoTinder_ItGathersThenLights_WithoutPingPonging` flagged a reversal
when a Rest need took over just as the NPC arrived at (2,44); on main the same need fell while it was working. The
check now flags a reversal only under one plan.

## Follow-ups

- `RenewalTests.A_PackLongUnfed_StarvesFromItsBodies_TheLeanestFirst`, a Slow test, fails on main at 719e5cda as well
  as here: agent95 starves before agent94.
- The camp tile's 0.38 density keeps the camp's food hour near 85%: 34 of 40 seeds found food in a focused hour, and
  9 of the issue's 10. Raising it is a balance choice for Jack.

Revised, from review: the NoTinder test's exemption compared whole plans, so a re-made plan for the same goal
would excuse a ping-pong. It compares goals now. The review's other points stay as they are. The 10% test leaves out
thinning, like the issue's own figures: with thinning, forest is at about 10.0%, Wetland 9.3% and Open 9.6%. Faster
thinning is a property of the thinning mechanic; the decision record states it, and the PR says so.
