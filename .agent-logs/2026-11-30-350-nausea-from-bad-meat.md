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
