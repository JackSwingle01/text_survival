# Nightly #215: triage and fixes (#414, #415, #416)

Hypothesis: the eight nightly failures share one or two causes, each with a small fix.

Revised: three causes. The camper script (six failures) still fed and counted branches; since #143, axe work yields
firewood as pieces, so its fire died and it died of thirst on day 4 (#414, ported by a forked agent; its own log is
`2026-11-29-camper-firewood.md`). The populated month's cost doubled with #404's idle weighing, 11,289 → 21,624 MB,
39,265 → 84,229 moves on seed 17 (#415). Seed 123's mammoth test failed on a mammoth dying with no killer (#416).

Revised: #416 was going to narrow the assertion to kills by an agent. Jack: no test should say mammoths are not hunted;
that pins the IsQuarry special case, which #386 and #379 remove. Both tests that pinned it are deleted
(SettleTests.Seed123_Mammoths_OutliveTwoYearsOfPacks, RenewalTests.A_Pack_LeavesMammothsAlone).

Revised: #415 was going to drop omnivores from idle weighing (a third of its cost). Measured on seed 17, 30 days, MB a
day: off 328, prey only 466, ravens out 557, main 729. Foxes and ravens never thin a tile (1.1 and 0.33 kcal a minute;
forage under them stayed at 1.00 for 15 days), so the weighing never moves them. Jack kept it for every grazer and
raised both budgets past the old 12,192 MB ceiling: HerdTests.ThirtyPopulatedDays_StayCheap 26,300 MB (21,871
measured), Phase2GateTests.ThirtyDays_Headless_CompletesAliveAndSmall 31,000 MB (25,826 measured).

Follow-up: omnivores and scavengers need food that runs out (#387, #388) before idle weighing moves them; carrion
search (a value for tiles not seen lately) has no ticket.
Follow-up: bison move 5x more with idle weighing (20 vs 4 tiles an animal-day). Suspected, not verified: GrazeAt rates
a destination by the load on it now, not counting the herd that follows, so an over-capacity herd hops every tick.
Follow-up: the nightly report said quick-durations wrote no results although its job passed; likely the report's reader.
