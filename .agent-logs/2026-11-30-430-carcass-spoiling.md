# #430: Carcasses spoil by the same effect, every minute

Hypothesis:
- Today: a carcass's rot is a lazy clock (`Carcass.EffectiveHours` as of `LastUpdatedMinute`), caught up from the sky's
  air at the top of each clock hour (`DecayTimeline`, no fire, no shelter) by `Carcasses.CatchUp` (butchering) and read
  lazily by `EffectiveHoursNow`/`DecayLevelNow` (staging, `Tags.Fresh`, report lines). Cut meat takes `DecayLevel(c)` into
  `PendingMeatDecayLevel`, which never steps; raw fat comes off fresh. The carcass line is the animal's name alone.
  `FrozenThrough` (frozen scavenge find) makes a carcass dead a day that rotted one minute.
- Changes: `Carcass.cs` (`Effects` held, `LastUpdatedMinute`, `PendingMeatDecayLevel`, `CatchUp`, `DecayLevel`,
  `DecayFactor`, `EffectiveHoursNow`, `DecayLevelNow` go; `Step` advances effective hours and Spoiling a minute),
  `ItemEffects.cs` (the minute pass steps carcasses, one air per carcass tile), `Remains.cs` (staging reads the stored
  hours; a dead person's lazy timeline reads Spoiling's air bands), `Tags.cs`, `Report.cs`, `Verbs.cs` + `Names.cs`
  ("Hare, 40% spoiled"), `Work.cs` (no catch-up before a cut), the lazy catch-up ratchet, architecture allowances,
  the save fixture.
- Affects: carcass air (now the tile's standing air at each minute, a fire's air heat and shelter included, as a pile's;
  was the open sky at the top of the hour), meat waiting on a carcass (now spoils as the carcass), cut raw fat (now
  starts at the carcass's Spoiling), a carcass made with a past death minute (starts fresh; only `FrozenThrough` did
  this on purpose).
- Stays green: `KillChainTests` staging (same hours under fixed weather), `CarcassTests` butchering, `NauseaTests`,
  `SpoilingTests`, goldens.
- First red: `CarcassSpoilingTests`: a carcass under steady air holds no Spoiling at all today.

Design:
- One minute of a carcass = `Carcasses.Step(c, airF)`: `EffectiveHours += AirFactor(Spoiling's bands, air) / 60`,
  `LastKnownTempF = air`, `Effects = ItemEffects.Next(RawMeat, …)` while Spoiling < 1. Spoiling and effective hours agree
  by construction (dS/dt = r(S)·b(t) gives S = curve(∫b)), and staging stays on hours, which go past full Spoiling.
- Today's curve (`DecayLevel`, `DecayFactor`) moves into the tests as the reference model; production reads only the
  effects row (closes #429's "two homes" follow-up).
- Pending pieces are part of the carcass until taken: they take its Spoiling when they come off (`TakeReady`), meat and
  fat alike (any resource with a spoiling rate).
Revised (design review): `Remains.Hour` runs before the item pass, so stored hours would stage an hour late → a minute's carcass step covers the minute just lived and runs, with the carcass half of the hourly settling, right after `ItemEffects.Minute` (fires are current there); persons and dropped torches stay where they are.
Revised (design review): a dead person's hours come from the same lazy `DecayTimeline`, listed as "not a catch-up" under `BodyState.DiedMinute` → dead persons step their hours in the same pass (`BodyState.HoursDead`), and `DecayTimeline`, `World.DecayCache` and their ratchet entry go: the ticket says the lazy rot clock goes, and that clock serves both.
Revised (design review): "x% spoiled" in `NameOf` changes a name every minute and leaves no slot for "% frozen" → a non-blocking `Condition`, as `Verbs.Conditions`' comment planned; shown only while there is soft tissue, and Spoiling grows only then (old bones never "spoil").
Revised (design review): `FrozenThrough` must still read frozen at once → it sets the carcass's last air from its tile now; no other carcass needs the air before its first step (`IsFrozen` also asks two raw hours).
Revised (design review): tests that set `EffectiveHours` to age a carcass would stop aging its meat → one test seam (`CarcassRot.Age` in the tests) sets hours and the reference Spoiling together.
Revised (design review): `Exposure.Standing` reads wind, precipitation and shelter every call → one air per carcass tile per minute through the same `StandingAirF` piles use; measured below rather than optimised ahead.
Follow-up: Frozen (#431) multiplies Spoiling's rate by (1 − Frozen); staging hours would then part from Spoiling. That ticket decides which one staging follows.
Revised: the first red was the new `CarcassSpoilingTests` failing to compile (no `Carcass.Effects`) rather than failing an assert; the steady-air reference test was written from today's curve before the step existed.
Revised: the lazy-clock tests (`Decay_CatchesUpLazily_…`, `Decay_InRealWeather_DoesNotDependOnHowOftenYouLook`) went with the clock → `InRealWeather_HoursAndSpoiling_MatchTheHourlyReference` checks the stepped hours against the old hourly-top sampling in the seed's weather (LongRun: it steps ten days). Within four warm hours or 1%: a spell can change mid-hour, which the old clock read only at the top.
Revised (pre-existing tests): `NauseaTests.MeatWaitingOnTheCarcass_…_KeepsTheDecayItWasCutAt` deleted (the spec reverses it; `CarcassSpoilingTests.MeatWaitingOnTheCarcass_SpoilsWithIt` replaces it); `SubstrateTests.Carcass_Tags_…` and `ReportTests.Look_changes_nothing` moved the clock by hand to age a carcass → the first ages it through the test seam, the second drops its decay check (it was vacuous: P0 prints "0 %"); `ArchitectureTests`' example of an allowed member moves from `Remains.At` (gone) to `Scent.Now`; `CarcassTests.AFrozenCarcass_ButchersSlower` no longer sets the gone clock.
Revised: comment ratchet: `Carcass.cs` and `Remains.cs` comments trimmed; `World.cs` lost a code line (`DecayCache`), so two "Owned by Tracks" caches share one declaration.
Revised: a simulated 120 days (CLI `report 120`, seeds 1 and 2, four processes side by side, Release): 251.5 s and 278.5 s against main's 247.0 s and 299.1 s, so stepping every carcass costs nothing measurable. Outcomes move (seed 1's hyenas, dead-matter finds 54 against 37): rot now reads each minute's air and a fire's air heat, which shifts when carcasses stage, and the world is chaotic past that. Not a gate (spec: balance is out of scope).
Follow-up: the NPC and food benches against `baselines` were not run here (`NPC_BENCH=1`, `FOOD_BENCH=1`); the nightly run reads them.
Revised: the page had no way to show a carcass without a hunt → a `carcass` dev scenario (a hare dead eight hours, its state written as it stands) and a `carcass` state in `shots.mjs`; the screenshot shows "35% spoiled" beside the hare.
Revised (review): "decay" stayed in names and report lines that now read Spoiling (GLOSSARY avoids it) → `FreshSpoilingLevel`, `meatSpoiledPct`, report lines read "x% spoiled".
Revised (review): the rot-hours step was written twice, and `ItemEffects` stepped dead persons' hours, a `Remains` concern → `Remains.HoursPerMinute` serves both, and `Remains.Minute` steps the dead, right after the item pass.
Revised (review): `Names.EffectsOf` repeats part of `Names.Held`'s loop → kept: `Held` reads ranges over pieces, a carcass is one thing; folding them would make `Held` harder to read for one shared line.
Follow-up: the parent spec's "a carcass's fresh-blood scent curve takes the same factor" (scent rising with Spoiling) has no ticket: `Carcasses.Scent` still reads raw hours; same gap #429 logged for food.
