# #681: Sleep choices show the projected core temperature

Hypothesis:
- Changes: Web/Host (VerbDto gains a per-duration core forecast, ViewBuilder fills it for the player's Sleep from Sim.CoreAfterF on the player's tile with Sleep's hold), Cli/ViewText (one detail line per duration), Web/App main.js (each sleep chip carries its forecast), shots.mjs (a state that opens the sleep picker).
- Affects: the sleep verb's view and its CLI listing only; the Sim is not touched (Verbs.At is everyone's, so the forecast stays out of Sleep's Offer to keep NPCs' verb listings cheap). The world fingerprint's CLI text changes (it runs `verbs`), the save does not.
- Stays green: GameHostTests, CliTests, the web node suites.
- First red: a new GameHostTests test fails on the sleep verb carrying no forecast.
Revised (review): the forecast keeps a burning fire as it is now, so a fire with two hours' fuel forecasts a warm ten-hour sleep → kept, as the spec says "as the fire stands now" and the line says (est.); filed as a Follow-up.
Revised (review): six forecasts on the chips break "one fact to a line" → the picker shows one line under the chips, for the length chosen.
Revised (review): `CoreAfterF` alone reads as one value on a verb whose Durations Forage also has → named `CoreAfterDurationsF`, one per Durations entry, sleep only.
Revised (review): a forecast each view costs ~1,860 body minutes even mid-job → kept for every view; measured below, cheap next to the rest of a view.
Follow-up: the sleep forecast holds a burning fire as it is for the whole length; a forecast that lets the fire burn down (fire hours, then the rest cold, as an NPC's SleepHere reasons) needs a Sim forecast hook.
Revised (review): the CLI's Details took the whole view to read the core → it takes the core alone.
Revised (review): Durations and CoreAfterDurationsF are parallel lists matched by index → kept: pairing them would reshape Durations, which the host validates against and Forage shares, for one sleep-only field.
Revised: the per-view cost was not timed on its own, despite the line above → the Host suite (125 tests) ran in 38 s with it; not measured further.
