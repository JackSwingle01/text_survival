# #656: One noticing module for every watcher at map scale

Hypothesis:
- Changes: new `Sim/Minds/Noticing.cs` (one watcher's noticing from where it stands: sight and smell as a list of senses, attention, stealth, the herd memo, the scan bounds and strongest-scent cache); `Senses` and `Scent.Farthest*`/`StrongestHerd` go; `Fauna.Sense`/`SensePiles`/`SenseCaches`/`PeopleSensed` and `Memories.Glance`/`Seen` call it; ArchitectureTests gains `OnlyNoticing_DecidesWhoNotices`; docs (architecture table, species.json header, a DR).
- Affects: what animals sense (attention scales reach: lying-up 0.6, fleeing 1.3, off-hours 0.7; stealth divides sight, bears 0.7 seen farther, wolves 1.2 and cats 1.3 nearer); what a person sees of agents (stealth now counts, and their nose 0.3 finds herds on their own tile, so a blind or caved person notices someone underfoot); a sleeping person notices nothing (as today).
- Stays green: HerdGoldenTests.PreyVigilance_MatchesOld, CombatGoldenTests.DetectionChance_MatchesOld (combat untouched); scent-level tests in ScentTests; the fast suite apart from tests pinned to exact sensing reach.
- First red: NoticingTests.ALyingUpAnimal_MissesAPredatorAnAlertOneSees fails to compile (no Noticing).

Revised: no scout sub-agent → read the sensing code (Scent.cs, Needs.Sense, Fauna.PeopleSensed, Memory.Glance/Seen, Sight.cs, ArchitectureTests exposure rules) directly; the blast radius is the callers grep finds for Senses and the factors.
Revised: Noticing is one watcher's snapshot (`Noticing.Of(world, watcher)`), not static calls per target → the watcher's reaches are worked out once per Sense, and the herd memo lives on the instance, as `Senses` and `herdFound` did.
Revised: the scan takes a filter (`Agents(of)`) asked before the senses → a prey animal does not spend rays on every grazing herd near it, as `Consider` spared them before.
Revised: piles and caches stay found by nose or underfoot, never by eye (as `SensePiles`/`SenseCaches` did) → a target carries `Visible: false` for those; underfoot needs attention above 0 (a sleeping person finds nothing).
Revised: the agent scan bound divides sight by the least stealthy kind (bears 0.7) → a bear past plain sight is still within the scan.
Revised: no "Sight.cs" allowance in `OnlyNoticing_DecidesWhoNotices` → no line in Sight.cs matches any rule (`Sight.Sees(` is only called, never written with its class name, inside it); an allowance nothing uses would hide a later breach.
Revised: Content.Tables.cs needs two allowances, `ToStats` (loading) and `SpeciesProblems` (the table's checks of `smellFactor`) → both under "the species table's loading".
Revised: ScentTests' `Smells` helper and ScentTests' and RotSmellTests' `Scent.ReachTiles`/`WindFactor` checks stay on Scent's formula → they test how far a scent carries, not who notices it; tests are not scanned by the rule.
Revised: removed ScentTests.ABlindAnimal_SeesNotEvenItsOwnTile_ButSmellsWhatIsOnIt, ScentTests.WhatIsSeen_IsSensed_ThoughItGivesNoScent and SightTests.AnAnimal_SeesADiagonalTile_AsAPersonWithTheSameBudgetDoes → their cases are in NoticingTests at the interface (a blind wolf smells a person underfoot; a caribou sees exactly what a person on its tile sees).
Revised: SightTests.AFreshPersonAndAFreshWolf_SeeAsFarAsWholeEyes pinned the wolf's budget (11) → it now checks the wolf, in its hours, sees exactly the person's view.
Revised: StationFeedingTests (two), PileFeedingTests.AWolf_DownwindOfAMeatPile and ScentTests.TwoPeopleOnATile ran at night, off the watcher's hours, and their reach numbers no longer held at x0.7 → each moves the clock to the watcher's active hours (TestKit.ToActiveHours, five minutes at a time to keep the sensing clock), so the numbers in their comments stand.
Revised: DirtyTests' raw nose six tiles off → a blind wolf six tiles off, across the wind, in its hours.
Revised: ScentTests.APack_HasAQuarryHerdInStraightLineSight_ThoughManySteps_Away asserted `AnimalScanTiles` and a raw `Smells` → it now asserts the pack notices the caribou and sees its tile, and moves the clock to the wolves' hours (at night their 0.7 no longer reaches 10.6 tiles); the scan is Noticing's own now, so its bound is not asserted from outside.
Revised: SightTests.AnUnconsciousBody_HasNothingInView asserted the wolf's budget is 0 → it asserts the wolf does not see its own tile (the interface's question).
Revised: the scan for people now bounds people by the same scan as animals, interleaved in id order (prey once read every person after the animals) → a threat list may be in another order; every person in reach is still read.
Revised: a person's glance at agents is now gated by attention (Sim.Looks) everywhere, where `Glance` itself did not check → an NPC deciding while still in its sleep notices no agents, as the spec's "notices nothing asleep" asks.
Revised (review): attention constants and the least stealth renamed with the Factor suffix (principles-code.md naming) → `FleeingAttentionFactor`, `LyingUpAttentionFactor`, `JustRanAttentionFactor`, `OffHoursAttentionFactor`, `LeastStealthFactor`.
Revised (review): `sightM = -1` stood in for "cannot see" → a `sees` flag.
Revised (review): `FoodTiles`/`Caches` repeated "underfoot or in reach" before `Underfoot` checked it again → the scan keeps only the reach check (distance 0 is always within it).
Revised (review): GLOSSARY "Scent" still said "an animal's nose" → "a nose, an animal's or a person's".
Revised (review): declined: PreyNotices reading Noticing's constants (the spec says it keeps its own copy until the combat rebuild), StrongestHerd moving to Scent (the spec moves the cache inside Noticing), and tiles inside in place of metres (the spec asks for metres inside).
Revised: the bench's defaults are 30 days (NPC: also random seeds), the baselines 20 fixed seeds over 60 → ran the NPC bench as two 10-seed halves at 60 days (each fits the 30-minute cap) and the food bench at 60 days.
Follow-up: the baselines on `baselines` are main at f14a511d (2026-12-03), before #655 and #667 merged, so the bench deltas mix those changes with this one; the next nightly baseline after merge separates them.
Follow-up: the page was not screenshotted: a sighting now also comes from stealth and a person's nose, which shows only in rare states (a blind person, a sabre-tooth between 8.5 and 11 tiles); no shots.mjs state covers it.
