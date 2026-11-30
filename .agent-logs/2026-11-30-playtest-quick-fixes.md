# Playtest quick fixes: forage screen, pack order, trends, sleep lengths, eat and drink detail

Ask (Jack, playtest notes 2026-11-30): of fifteen notes, make the quick ones here. Sleep in increments; Wait stays
as #446 has it.

Hypothesis: most are the page alone (`main.js`). The forage bar and finds move under the Search button with the pack's
weight and a line when the search ends; the pack lists what is carried before what to do with it; a short verb shows
its minutes, not "a moment"; each vital gets an arrow from the change between the last two views at different minutes
(old `SurvivorPanel`), the rate in the Body drawer. Sleep gets `Verbs.SleepDurations` through the mechanism forage's
durations use, and a small drawer to choose. Eat and Drink fill the verb's `Does` line in `ViewBuilder`.

Chosen without asking: sleep lengths 1, 2, 4, 6, 8, 10 h; "a moment" becomes the real minutes; trend thresholds an hour
(0.2 °F, 10 kcal, 0.02 L, 1% rest).
Follow-up: tinder yield is too high since #152 (Jack); needs a number. Not done: choosing the tinder, richness before
a first search, a food mushroom, #446's Wait.
Follow-up: trends live on the page, so a reload shows none until time passes.
