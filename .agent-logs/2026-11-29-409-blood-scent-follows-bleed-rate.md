# #409: Blood scent follows how fast a body bleeds

Hypothesis:
- Changes: Sim/Scent.cs only (`Of`: the flat `BleedingLevel` whenever `Bleeding.IsBleeding` becomes `Scent.OfBleeding(body)` = 0.9 × √(`Bleeding.MlPerHour` ÷ `ReferenceBleedMlPerHour`), the reference being a 68 kg person at Bleeding 0.5, 1500 ml/h); Sim/Bleeding.cs exposes its full-bleed rate to Scent (internal).
- Affects: every reader of `Scent.Of` (Needs.Sense, Fauna's predator scan) and `Scent.StrongestAgent` (the scan radius). Bloody, Dirty, body and food unchanged.
- Today: any bleed adds 0.9. After: a person at 0.5 still 0.9, at 0.125 0.45; a caribou (heavier than a person) at 0.5 reads more than 0.9, a hare far less. A bleed level is capped at 1 per body, so a person tops out at 0.9 × √2 = 1.27.
- Stays green: the world-through ScentTests (bleeding caribou only gets stronger, its geometry still holds); person tests (0.5 at 68 kg reads 0.9).
- Expected to move: AnAnimal_SmellsOfItsBlood_AndDirt_AsAPersonDoes (reads Scent.BleedingLevel flat for a caribou bleeding at 1) and the soaked caribou test's comment numbers.
- First red: ScentTests, a baseline person at Bleeding 0.125 reads 0.45.

Revised: scouted inline rather than by a sub-agent: one function, every caller found by one grep (Scent.Of, IsBleeding, BleedingLevel); the code review is the independent read.
Revised: the issue names `Effects.BleedMlPerHourIn(body, 0)`; since #345 that is `Bleeding.MlPerHour(body)` → used that.
Revised: seam is `Scent.OfBleeding(BodyState)`, public beside `OfBody`, so the criteria test the blood level alone; `Bleeding.FullBleedMlPerHour` goes internal so `ReferenceBleedMlPerHour = 0.5 × FullBleedMlPerHour` reads off the one rate (the full bleed is at the baseline weight already).
Revised: AnAnimal_SmellsOfItsBlood_AndDirt_AsAPersonDoes read the flat 0.9 for a 110 kg caribou bleeding at 1 → reads `Scent.OfBleeding` and checks it exceeds 0.9 (1.52). The world-through caribou tests pass unchanged; their comments' numbers are updated (bleeding at 0.5: 1.08 of blood, 1.11 total, 33 tiles; soaked: 1.74, 52 tiles).
Revised: Scent.cs went over CommentHygieneTests' 10% → the constant has no comment of its own; `Of`'s comment says blood goes as √ of the bleed rate.
Revised: `baselines` are from b16f9d93, before #407 → main (ea86a7d8) rerun beside the branch in a separate worktree, both benches 20 seeds × 60 days.
Revised: NPC bench, main vs branch: 4 deaths each, the same seeds and causes; only seeds 11 and 505 differ (alive both ways, small shifts in fat and fires).
Revised: food bench, main vs branch: hyena encounters 0.15 → 0.12 a day, hyena → caribou 0.26 → 0.25, wolf → bison 0.12 → 0.11, wolf → caribou 0.06 → 0.05; mean counts within 1% (caribou 21.15 → 21.28). Reported, not retuned.
Revised (review): GLOSSARY's Scent sentence read ambiguously ("blood" beside "bleeding") → semicolons, and names Bloody and Bleeding.
Revised (review): the bison test's reach assertion passed on body scent alone (0.70 vs 0.05), so proved nothing about blood → dropped; the OfBleeding comparison is the check.
Revised (review): a test comment's "√(110/68)^0.75" → "√((110/68)^0.75)".
Revised (review): Scent reads Bleeding's internal FullBleedMlPerHour (Feature Envy) → kept: one rate defined once; a Bleeding method to normalise against a reference would be a wrapper for one caller.
Revised (review): `OfBleeding` returns above 1 against principles-code's 0-1 Level suffix → kept: scent has been uncapped since #407 (decision "Scent from body mass"); the name is the ticket's and the existing `scentLevel` parameters'.
Revised: fast suite (Release) 2,365 passed, 2 skipped, after the review fixes.
