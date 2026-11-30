# #429: Carried food spoils

Hypothesis:
- Changes: `Effects.cs` (kernel grows an effect from its row's curve, the air's band and the thing's rate factor; Spoiling
  kind appended), `effects.json` (Spoiling row: holders Item, curve and bands from `Carcasses.DecayLevel`/`DecayFactor`),
  `items.json` (`spoilingRateFactor` per food and raw fat), `Items.cs` (per-piece and per-amount effects replace
  `DecayLevels`; amounts mix by weight, split copies), new `Things.cs` (the minute pass over packs, piles, caches,
  stations and racks), `Exposure.cs` (Packed cover; standing things keep the fire's air heat apart), `Stations.cs`
  (a transformation's input carries its effects, results inherit them, continuous results too), `Carcass.cs` (cut meat
  takes the carcass's decay as Spoiling), `Nausea.cs`, `Names.cs` ("x% spoiled", ranges), `Sim.cs` (`Scheduler.Minute`
  runs the pass first), the save fixture, GLOSSARY's Decay entry.
- Affects: cut meat's decay (no longer frozen at cutting), nausea's chance (reads Spoiling, same numbers), the pack line
  ("going off" becomes "x% spoiled"), dried berries and tallow (carry the input's level), the save format.
- Stays green: `NauseaTests` (reworded only for the new state, the "keeps its decay hours later" test flips to spoils),
  `ConservationItemsTests`, `StationTests`, `RackTests`, `StationSteppingTests`, `ActionSequenceTests`, `CarcassTests`,
  `CacheTests`, `EffectsPropertyTests`, goldens.
- First red: a new `SpoilingTests` acceptance test (meat carried a day in warm air against hard frost) fails because the
  carried meat's Spoiling never rises.

Design:
- Kernel: `Effects.Next` gains `growths` (kind, air °F, rate factor): after the fade, each grows by its row's curve over
  severity (piecewise rate per hour, integrated across breakpoints so minutes split freely) times the row's air band
  times the rate factor. Rows with a `growth` must hold only Item.
- State: `Inventory.PieceEffects` (by resource, per piece, parallel to `Pieces`, null when none) and
  `Inventory.AmountEffects` (by resource, one set per continuous stack). `Piece(Kg, Effects)`. Primitives are the only
  writers, as `DecayLevels` was.
- Stepping: `Things.Minute(world, events)` first in `Scheduler.Minute`; per holder, skip when nothing in it can grow;
  otherwise one exposure per holder and one kernel call per piece or stack.
- Air for a thing: surface air plus the fire's warming of the air (`Warmth.AirHeatF`), from `Exposure.At` (Packed),
  `Exposure.Standing` (piles, racks, fire stations) and `Exposure.InCache` (caches).
- Out of this ticket (their own tickets): the carcass on the effect (#430), scent rising with rot, NPC eating order,
  Frozen, Wet, choosing pieces.

Revised (review): reading a fire at the top of the minute throws (`RequireCurrent`) and catching it up before `Stations.Minute` hides its stop → the pass runs after `Stations.Minute`, and catches up only the fires beside a holder that has something to grow (a pit on a pile's tile, a carrier's fires), as the body step does.
Revised (review): `Items.Without` matches pieces by record equality, which an effects array breaks → `Piece` compares its effects by value.
Revised (review): continuous amounts taken and re-added by callers (a rack's berries) lose their effects → `Items.Take` hands back the stack's effects to callers that re-add.
Revised (review): `Next` allocates per call and a year is 525,600 minutes → skip a piece whose rate factor is 0 or whose Spoiling is whole; measure before adding any fast path.
Revised (review): air passed once per step, not per growth → `Next` takes the thing's air and its rate factor per growing kind.
Follow-up: meat waiting on a carcass (`Carcass.Pending`) does not step and `PutBack` averages its pieces, and raw fat cut from a carcass starts fresh: the carcass's own ticket (#430).
Follow-up: a half-made project's materials (`MakeProject.Materials`, in a pack or on a tile) do not step; no ticket lists them as a holder.
Revised: the first save fixture moved the bodies' core heat, because catching a fire up for the pass before someone fuels it changes the fire → merged main, where #437 steps every fire each minute before the stations, and the pass reads fires without catching any up.
Revised: the holder laws' kind generator (`Gens.Kind`) drew Spoiling, which a body refuses → it draws only the kinds a body holds; Spoiling's laws (bounds, time-splitting, direction, the carcass curve) are their own property tests.
Revised: the regenerated fixture moved three core-heat lines → main's own fixture regenerates to the same three lines (stale since #437 and #447 merged), so they ride along.
Revised: `EveryEffectKind_HasADefinition` added every kind to a body, Spoiling included, which the kernel refuses → it adds every kind a body holds (pre-existing test changed).
Revised: a simulated year (CLI `report 365`, seeds 1 and 2, four processes side by side, Release) takes 743.9 s and 818.7 s against main's 742.2 s and 818.8 s, and the curves match line for line: the year's world carries next to no food that spoils, so that measures the pass's overhead → also measured the cost per piece: 1000 raw pieces (500 packed, 500 on a pile) for three days cost 2.10 s against 1.83 s for dried meat, about 63 ns a spoiling piece a minute (some 33 s a year per thousand pieces); no fast path added.
Revised: the hypothesis's first red was never seen first: the kernel, state and pass were written before the acceptance tests → checked the tests instead by turning the minute pass off, which sends 8 of them red (every spoiling test, and the butchered-meat nausea test).
Follow-up: Stryker on the kernel (`stryker-config.json`, Effects.cs at 90%) was not run here; the growth code (`Effects.Grown`, `AirFactor`, `CheckGrowth`) is its new input, and the daily mutation run reads it.
Revised (review): the fixture held no continuous amount's Spoiling (save-format.md: extend `SampleWorld` for new saved state) → `SampleWorld` carries spoiled berries.
Revised (review): `Names` listed Spoiling by hand as the item effects → it reads the effect rows that hold items (lazily: Content loads through Names).
Revised (review): GLOSSARY's Spoiling "rises every minute wherever the food is", but cut meat waiting on its carcass does not step yet → the entry names that exception.
Revised (review): `ItemEffects.Spoiled(level)` read like a check → `SpoilingAt(level)`.
Revised (review): caching and eating had no world test of a piece's Spoiling going with it → one test caches, takes back and eats a spoiled piece; the generated-move property stays over the inventory primitives that every verb moves through.
Revised (review): a range with a fresh piece reads "0–65% spoiled", where the spec's example is "5–60%" and "nothing is shown at zero" → kept: the line's lower end says a fresh piece is there, and nothing is shown only when every piece rounds to 0.
Revised (review): unlogged changes to pre-existing tests → `ExposureTests.CoverForThings_IsNamed_ButNotBuiltYet` drops Packed (now built); `GameHostTests` expects "5–60% spoiled" from the nauseous scenario, whose fresh cut is now at 5%; NauseaTests' cooked-meat test reads 0.70–0.72, since the meat spoils a little more on the fire and in the pack.
Revised (review): nausea now reads an eaten continuous amount's Spoiling (spoiled berries can sicken), which the spec does not spell out → kept, as the same rule for a stack as for a piece, with its numbers unchanged; tallow and dried berries carry their input's level, which no longer rises (factor 0).
Revised: the plan's `Things.cs` became `ItemEffects.cs`: identifiers may not use "Thing" (`BannedGlossaryWords_Ratchet`).
Follow-up: Spoiling's curve and bands live in `effects.json` and still in `Carcass.cs` (`DecayLevel`, `DecayFactor`) for the carcass's lazy clock, two homes until #430 moves the carcass onto the effect.
Follow-up: the parent spec's Spoiling section also asks for scent rising with Spoiling and NPCs eating their most spoiled safe piece first; #429 leaves both out and no open ticket names them.
