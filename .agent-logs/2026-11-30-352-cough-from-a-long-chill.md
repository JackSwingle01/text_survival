# #352: Cough from a long chill

Hypothesis:
- Changes: Effects (EffectKind Cough, Soothed; EffectDef.FadeFactors; ActsOn/IsBenign read it), effects.json, BodySurvival (ProcessCough beside ProcessBloody; sleep quality read by healing and sleep-debt repayment), items.json (PineNeedles draught, PineNeedleTea), recipes.json (pine_needle_tea), names.json, foraging.json, Content.Tables load check, GLOSSARY.
- Affects: sleep healing (wet's penalty unchanged); sleep-debt repayment while sleeping (today unscaled for a person); the draught list offered (pine needles now a draught); Effects.Decay unchanged (Cough is tick-owned like Bloody, severityPerHour 0).
- Stays green: DraughtTests, SurvivalTests, EffectsPropertyTests, ContentTests, SaveTests/SaveFixtureTests, RemedyTests, the fast suite.
- First red: CoughTests.ALongChill_BringsACough fails on EffectKind.Cough not existing.

Design: Cough builds each minute by CoughPerHypothermiaHour (0.5) x Hypothermia severity and fades at 0.02/h, times Soothed's fadeFactors {Cough: 3} (scaled by Soothed's severity), all in the survival tick as Bloody is; set with Effects.Set. Sleep quality x (1 - 0.5 x cough), applied to sleep healing and to sleep-debt repayment. Breath -0.1 at full cough.

Revised: unattended run, seams chosen without asking → the body's minute (Body.Update/Process with a SurvivalContext) for build, sleep, breath and fade; the world stepping UseRemedy for the pine remedies (DraughtTests' pattern); the content load for the fadeFactors rule.
Revised (review): narration will say "You are coughing." in the first minute of any hypothermia, the cough being set however faint as Bloody is → kept: a gate would restart it from zero each minute; reading the lagging Hypothermia effect (not the core) keeps a brief chill's speck for an hour or so, so it does not flicker on and off. Logged as a Follow-up for a playtest.
Revised (review): "rests less" scales a person's sleep-debt repayment, which an NPC forecasts in ForRest (Npc.cs) → the forecast's repay rate takes the same CoughSleepPct.
Revised (review): a fadeFactors map that only the tick reads would load for any effect and do nothing → load check: only Cough, by 1 or more.
Revised (review): build of 0.5 per hypothermia-hour barely shows at mild hypothermia (0.09 after 3 h at core 94 °F) → 1.0; fade 0.02/h.
Revised (review): suggested reading the core temperature instead of the Hypothermia effect → kept the effect: the glossary's measure of how hypothermic a body is, and its lag stops a brief chill's cough flickering.
Revised: wet lowers only sleep healing, not sleep-debt repayment; the ticket says a cough's sleep "heals and rests less" → cough scales both; wet left as it was.
Revised: DraughtTests.PreviewEqualsOutcome_ForEveryDraught sets Cough too (the pine remedies are offered only for a cough), and ATea_NeedsAFireAndAWaterContainer gains a pine_needle_tea row: both extend #351's tests to the new draughts.
Follow-up: playtest whether "You are coughing." beside the first "You are hypothermic." reads as too soon; a narration gate by severity would need the event to carry it.
Revised: BodyTierTests forbids tests reading BodyReadOut (the screen's) → dropped the breath test; the Breath -0.1 row is covered by EffectsPropertyTests' readout-as-table-sum property.
Revised: WhereThingsGoTests forbids Npc calling internals → Body.CoughSleepPct public.
Revised: the comment ratchet put BodySurvival.cs at 11% → trimmed the new comments.
Revised: the CLI run (seed 5, stripped, -1 °C) told "You are coughing." 24 min after "You are hypothermic.", not in the same minute: the fade (0.02/h) outruns the build below Hypothermia 0.02, so a mild chill's speck never starts → the narration worry above is smaller than the review feared; the Follow-up stands for a playtest.
Revised: the change reaches the page (new effect names, pine remedies in the pack) → a "cough" scenario in Web/Host/Scenarios.cs, a GameHostTests check, and cough-pack / cough-body states in shots.mjs, following #351's "teas".
Revised (review): effects.json's Cough note named Body.SleepQualityPct, which does not exist → Body.CoughSleepPct.
Revised (review): CoughSleepPenaltyPct is a 0-1 applied as 1-x, a Level by principles-code.md's naming → CoughSleepLevel.
Revised (review): breath cost has no direct test, and the capacities a test could read are private (BodyReadOut is the screen's alone) → left untested in Sim; the page's body panel shows Breath 95% at a cough of 50% (cough-body screenshot).
Revised (review): the review suggested one "how restful is this sleep" read in place of CoughSleepPct at three call sites → kept: wet deliberately cuts only healing, so the reads differ, and CoughSleepPct is already the one rule.
Follow-up: a body-level way for tests to read breath (and blood) without the screen's BodyReadOut.
