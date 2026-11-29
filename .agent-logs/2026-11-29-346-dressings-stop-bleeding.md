# #346: Dressings stop bleeding

Hypothesis:
- Changes: `Injuries.cs` (an injury's `Dressed`: the remedy and minutes left), `Bleeding.cs` (one per-injury clot rule, 3x while dressed, shared by the minute step and the forecasts), new `Remedies.cs` (`Remedies.Would`, the one rule for preview and outcome; `Remedies.Use`), `Activity.cs` (`UseRemedy(Who, Remedy, Region, Injury)`), `Work.cs` (refusal, begin, minute), `Verbs.cs` (offer, worst bleeding first, `Verb.Remedy` preview), `Items.cs`/`items.json` (four made remedies; a `dressing` block on remedy rows), `recipes.json` + `MakeCategory.Medicine`, `names.json`, `Names.Injury` (dressed, h left), event + narration, Web `ViewBuilder`/`Dto`/`main.js`, CLI `do`, `ActionGen`, save fixture.
- Affects: clotting (`Region.Clot`, `Bleeding.Clot`), `Bleeding.MlPerHourIn` and `HoursUntilStops` forecasts (they assume one flat clot rate), the body screen's injury words, the pack verb list, the make menu (new category), the save format.
- Stays green: BleedingTests, InjuryTests, InjuryParityTests, SurvivalTests bleeding, MakeTests, ContentTests, VerbsTests, SaveFixtureTests (after regenerating), ForecastTests, WhereThingsGoTests, ArchitectureTests.
- First red: RemedyTests.AMossBandage_IsOffered_AndCutsTheBleedingItShows fails to compile: no `UseRemedy`.
Revised (review): Amadou has no dressed time, and always replacing would let 20 g of amadou strip a sealed bandage's hours → a remedy with dressed hours replaces the dressing; one with none (amadou) leaves any dressing on, and Would reports the hours that will be left.
Revised (review): Injury is changed only through its region → clotting and dressing go through `Region` methods, which drop healed injuries.
Revised (review): an open injury that has stopped bleeding gains nothing from a dressing in this ticket → UseRemedy refuses it, matching the offer.
Revised (review): the hours shown must match what will happen → the body screen's hours left are read at the current wetness from the same wear rule as the minute step.
Revised: "wetness wears a dressing out twice as fast" → wear factor is 1 + Wet severity (a soaked body twice, a dry one once), not a threshold; continuous like every other Wet reader.
Revised: seams decided without a person (unattended run) → `Verbs.At` + `Sim.Step` (offer, preview equals outcome, refusals), `Body.Update` minute step (dressed clotting, wear, bleeding out), `Sim.Step` with Make (recipes), the save round trip.
Revised: a blow severing an arm on the world's player did not bleed 1.0 (0.39 through clothing) → the survival test sets a full bleed on an open cut directly (`Injury.Bleed`).
Revised: foraging.json's hints table needs a row for every resource → the four made remedies get the hint "dressings".
Revised: the host's event icons need every narrated event → `UsedRemedy` gets the medicine icon.
Revised: verb labels read "…on the right thigh, bleeding" → `Names.Wound` is the injury without its state; `Names.Injury` adds the bleeding to it.
Revised: the property-test kit gains a moss bandage and 100 g sphagnum, so `Act.UseRemedy` reaches its success path.
Follow-up: the web page itself was not looked at in Chrome (no wasm-tools SDK or Chrome in this runner); the `bleeding` scenario and `A_bleeding_player_is_offered_dressings_and_sees_the_wound_dressed` drive the host. `node tools/shots.mjs <out>/wwwroot --shot body` after `?scenario=bleeding` would show it.
Follow-up: NPCs do not use dressings yet (treatment spec, "NPCs"; later tickets of #56).
Revised (review): a raw remedy under one dose was still listed (refused) → the offer lists only a remedy with a dose held (`Remedies.HasADose`); the first cut of it let any discrete item through, caught by the host tests, fixed and covered.
Revised (review): Work looked the injury up again for the event's words → `Remedies.Use` returns the wound's words with the effect.
Revised (review): unit-less names in the clot rule (`dressed`, `fast`, `wet`) → `dressedHours`, `dressedClotLevelPerHour`, `wetLevel`.
Revised (review): wear-off and stopped-bleeding cases untested → the wear theory covers the polypore poultice and sphagnum; a test for an open injury that has stopped bleeding, and for less than a dose.
Revised (review): an injury named by its index can shift if an earlier one heals between listing and start → kept: the verb list and the step are built in the same minute for the player, and Refusal re-reads the target; a stable injury id is for the NPC ticket if it needs one.
Revised (review): the page's stack icon guesses medicine from the resource name → kept, as the existing icon map does for every other kind; the stack carries no category.
Follow-up: the page's `stackIcon` reads resource names by regex; a category on the stack DTO would let it read items.json's category instead.
