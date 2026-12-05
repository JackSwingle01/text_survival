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
