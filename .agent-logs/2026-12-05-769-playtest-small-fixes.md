# #769: Playtest 2026-12-05: small fixes

Hypothesis:
- Changes: main.js, style.css, util.js, cues.js, terrain-core.js (page); Narration, Travel/Moved, BodyTiers (capacities' read-out), ViewBuilder, Sim.Feels, BodySurvival, names.json (Sim and host)
- Affects: the pack bar, the light chip, keys, the click cue, the Body tab gauges, move narration, the impaired chip, the food tip, the felt air by a fire, the front's glyph, lone-pool art, the trail tier's word
- Stays green: fast suite, web node suites
- First red: FeelsTests.TheFiresShare_IsOnlyTheHeatTheBodyTakes fails on a radiant fire share above zero at 99.0 °F

Revised: item 6 (no move narration but a named place's first arrival) makes NarrationTests.EveryLineOfARealDay_IsASentence and two GameHostTests asserts on "You reach" fail; the task's rule says not to edit tests a fix breaks → reverted item 6 and left it for Jack.
Revised: BodyTierTests.OnlyTheScreen_CallsTheReadOut forbids any test calling BodyReadOut → tested the impaired chip's causes through the view (GameHostTests) instead of the read-out directly.
Revised: the puddle's found text ("frozen over" in July) needs found lines and a name by the pool's state, more than a few lines → left out.
Follow-up: move narration (item 6), once Jack says the "You reach" asserts may go: Moved gains FirstArrival (from the mover's TileMemory.Visited before arriving), Narration tells only a named place's first arrival.
Follow-up: the puddle discovery's text and name should follow whether the water is frozen (discoveries.json frozen_puddle, forest_puddle).
Follow-up: the light chip's flicker, Space-to-wait and the click's loudness can't be seen in a screenshot; check them by hand in a browser.
Revised: Jack decided item 6 in session → redid it (Moved.FirstArrival from the mover's TileMemory.Visited; Narration tells only a named place's first arrival); the three "You reach" asserts (NarrationTests.EveryLineOfARealDay_IsASentence, GameHostTests' fight and journal tests) now assert an ordinary step is untold; new NarrationTests.Walking_IsToldOnlyOnTheFirstArrivalAtANamedPlace checks first and second arrival.
Revised: regenerating the save fixture changed nothing: the sample world's journal files no Moved (Journal.Files leaves it out) → no fixture diff to commit.
Revised: "trail" for the faint tier matched the worn tier's word → Jack chose "faint trail".
Follow-up: Phase2GateTests.ThirtyDays_SaveAndLoadAtDay15_MatchesAStraightRun and Phase3GateTests.MixedRun_SavedAndLoadedEveryFewSteps_IsByteIdenticalToAStraightRun (Slow) fail on main 476fac4b too ("nothing butchered"), with or without this branch.
Revised: CliTests.A_run_split_over_processes_appends_to_one_log asserts the walk leaves a journal line, a fourth test of the old rule outside the three I may change → stopped before pushing and reported.
Revised: CliTests.A_run_split_over_processes_appends_to_one_log checked the walk's journal line → it now checks the second process's status is logged at the walk's place (coordinator approved).
