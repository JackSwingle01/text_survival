# #447: Sore and Stiff

Hypothesis:
- Changes: `EffectKind` (append Sore, Stiff), `effects.json` rows, `names.json`, `SurvivalContext` (gains `Contact`), `Sim.Surroundings`, `Body.Process` (ProcessSore, ProcessStiff, people only), `Body.Update` (Set, like Wet), the save fixture and sample world, `GLOSSARY.md`, `Gens.Contexts`.
- Affects: every person's survival minute (two new effects that cost Moving and Manipulation); CLI `status` and the web conditions list show them by name with no display code; animals untouched (they never run Body.Process through the world, and Process gates on BodyKind.Human).
- Stays green: SurvivalTests, BodySurvivalPropertyTests (its bounds property now covers both), SaveFixtureTests after regeneration, ContentTests; possibly FrostbiteTests' allow-lists of effects.
- First red: a new SoreAndStiffTests fails on `EffectKind.Sore` not existing.

Revised (review): design review found `EveryInput_IsListed` reflects over SurvivalContext → added `Contact` to its Inputs; Gens.Contexts sets it from sleep.
Revised (review): Sore starts with any walk and Stiff with any night, so EffectStarted/EffectEnded would narrate "You are sore." on every trip → Narration tells neither (as for Dirty); both still show in the conditions. Decided unattended: the spec says only that they show among the conditions.
Revised (review): the bounds property's bodies start with no Sore or Stiff → a dedicated property (SoreAndStiffTests.Severity_StaysWithinZeroAndOne) starts both anywhere in 0..1.
Revised: kept `Contact` on SurvivalContext although Sleep is always RestingOnGround in Sim.HoldOf (the reviewer's simpler option was IsSleeping alone) → the spec says the context gains how the body touches the ground; Stiff builds only asleep and resting on the ground.
Revised: "an hour builds the spec's amount" read as the build above an idle hour from the same start, since the awake fade runs every minute too (walking nets +0.5%/h) → tests compare with idle from 0.5.
Revised: the code went in before its tests in one pass, not red first → the tests were run against it after; each asserts the spec's exact numbers.
Revised: Sore costs from its first point, so every working person now slows a little as they work. Pre-existing tests that pinned exact minutes moved by one: WorkTests (chop 100→101, 40→41, healthy step 100→101, salvage 45→46), WoodTests (39..41→39..42), CarcassTests (butchered 267→268; frozen first minute 9→4 places), StoneToolsTests (120→121), WorkTests.ImpairedChopping and WorkSlowingTests (ratios to a tolerance; a strong body's spare strength hides soreness, 1e-4), WorkSlowingTests.FelledMinute_AsForecast (stepped may be one minute after the forecast).
Revised: CrossingPaceTests' Weak body (one leg at a hundredth) loses all moving to a few minutes' soreness → the forecast test uses a new Limping body (other leg at 0.2, still at the speed floor); Weak stays for the floor test.
Revised: the save fixture's diff also moves three trees' MinutesWorked → the sample world's sore workers chop slower; nothing else changed.
Revised: added a `sore` web scenario and a `sore-body` shot state → to check the conditions on the page.
Follow-up: work and crossing forecasts read the body as it starts, so soreness built on the way makes long work up to about a minute later than forecast (a 120-minute fell takes 121). Projecting Sore in the forecasts, or a dead zone below which it costs nothing, is a balance-pass question for Jack.
Revised (review): ProcessSore, ProcessStiff and ProcessDirty repeated one clamped drift → extracted Body.Drift.
Revised (review): the architecture doc's Effect row listed only Wet and Bloody as set by bespoke code → added Dirty, Sore and Stiff to its debt note.
Revised (review): collapsing asleep was covered only through Sim.AsLived, untested → SoreAndStiffTests.CollapsingAsleep_StiffensAsSleepDoes.
Revised (review): Stiff's glossary entry had no _Avoid_ line → added.
Revised (review): the reviewer read the fixture's tree-minute changes as missing "only the new state" → kept: they are the sample world's chopping slowed by the new state, explained in the PR.
