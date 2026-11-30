# #350: Nausea from bad meat

Hypothesis:
- Changes: Items (Inventory gains `Decay`, each discrete piece's decay at Pieces' index, kept by every Items primitive), Carcass (cut meat waits in Pending with its kg-weighted decay; TakeReady and PutBack carry it), Stations (a Transformation keeps its input's decay into what it makes: cooked meat keeps the decay), new Nausea (the chance from a meal's pieces, onset, the eating refusal), Work (Eat rolls on `world.Rng("eat", who)`; Refusal for Eat), Remedies (an easing remedy: juniper, no injury, one minute, one Would for preview and outcome), effects.json `Nauseous`, items.json (RawMeat `rawNauseaChance`, JuniperBerry `eases`, a `spoilage` block), Names (item line "going off"), Web ViewBuilder and Cli (the line), Npc (waits out a severe nausea instead of being refused each minute), save fixture.
- Affects: butchering (meat yield already falls with decay; now its pieces carry it), eating (today certain and without risk; now a meal can bring nausea), NPC eating (same Eat activity, so benches' kcal may fall a little where NPCs eat raw or late-cut meat), remedy use (#346 is injury-only today), cooking at a fire.
- Stays green: CarcassTests, FoodTests, RemedyTests, StationFeedingTests, SaveTests, the fast suite.
- First red: a new NauseaTests test that cuts meat from a carcass aged past 12 h fails on the pack's meat having no decay.

Revised (review): a parallel decay list drifts from Pieces if any path inserts or removes one without the other → every piece insert and removal in Items goes through one private inserter and one remover that change both lists; Bite re-adds a part-eaten piece with its own decay; Make's material moves use a decay-keeping Items helper.
Revised (review): one kg-weighted decay per resource was offered as simpler → kept per piece: a mean would let fresh meat dilute rotten meat in one pack, and the item line could not say which pieces are going off.
Revised (review): a second bad meal while mildly nauseous would empty the stomach again → only an onset (no Nauseous before) loses stomach and water and raises EffectStarted; a later bad meal raises severity to the worse.
Revised (review): an NPC too sick to eat would go and fetch food it cannot eat → its food need waits until the nausea falls below severe, both for food in hand and for the pursuit.
Revised (review): UsedRemedy and RemedyEffect are bleeding-only → UseRemedy's Region becomes optional (null for a remedy with no injury), RemedyEffect gains the eased effect's severity before and after, and narration and the verb line get an easing branch.
Revised: the tests were written after the code, not before: the seams were the issue's own (butcher, eat, use a remedy, save), so NauseaTests drives them through Sim.Step and the Items primitives.
Revised: a Transformation's decay read as the taken piece's kg-weighted mean lost the last bit (0.7 came back 0.6999…) → PutOn takes the piece itself.
Revised: the comment ratchet (10% per Sim file) failed on six touched files → trimmed the new comments; the numbers' meanings live in effects.json's and items.json's comments.
Revised: juniper's use finished with the reason "dressed" → a new finishing reason, Work.Eased.
Revised: the stomach the issue names is BodyState.CaloriesKcal, the store Priorities calls the stomach → onset multiplies it by 1 − stomachLostPct.
Revised: the pack's item line was off screen in the plain pack shot → a `nauseous` page scenario, its Host test, and shots `nauseous-pack`, `nauseous-carried` (scrolled to what is carried) and `nauseous-body`.
Revised: the NPC bench differed from baselines' npc-bench.txt (seed 42 dead of the cold at day 16.6) → main at 8cfd3f0d gives the same lines on seeds 1, 3, 7, 11, 17, 42 and 777, so the difference is main's since b16f9d93, not this change.
Follow-up: an NPC never chews juniper, and a person cannot choose which piece of meat to eat (Eat takes the lightest first, fresh or going off); both are outside this ticket.
Follow-up: the pack screen's amount column wraps "2 cuts of raw meat, 1 going off" over five lines; a wider column or the state on its own line would read better.
Follow-up: the onset's numbers (severity 0.7, half the stomach, 300 ml, refused above 0.5, −0.2 an hour) and the chance curve (0 below decay 0.3, 0.9 at 1; raw 3%) are starting values for the treatment spec's tuning probe.
Revised: SaveFixtureTests.SampleWorld's existing half-cooked meat now carries decay 0.5, so the fixture covers a Transformation's decay; its doc comment names the new state.
Revised (review): principles-code.md's suffix table makes a 0-1 value with baseline 0 a Level → Inventory.DecayLevels, Piece.DecayLevel, PendingMeatDecayLevel, InputDecayLevel, goingOffDecayLevel, stomachLostLevel; juniper's "by" became severityDelta −0.3 (a Delta adds).
Revised (review): abandoning a project still moved its pieces as bare kilos → it moves them with their decay.
Revised (review): Work told a chewed remedy by Region == null while Remedies told it by EasingOf → Work and Narration ask EasingOf / Eased too.
Revised (review): the dressing-or-easing branches repeat across Remedies (Would, Refusal, HasADose, DoseKg, Use) → kept: two kinds, one file; a third kind (the spec's cleanser) is the time to split them into one row type.
Revised (review): the parallel DecayLevels list was flagged again as tracked state → kept, as decided before code; RemovePieces and AddPiece are the only writers, and PiecesKeepTheirDecay_ThroughEveryMove checks the moves.
Revised (review): Verbs.At offered every remedy with a dose for each bleeding wound, and HasADose now counts juniper, so a bleeding agent carrying juniper threw "JuniperBerry is no dressing" building its verbs → the wound loop takes dressings alone; RemedyTests.Juniper_IsNeverOfferedForAWound_ToTheBleedingAndNauseous.
