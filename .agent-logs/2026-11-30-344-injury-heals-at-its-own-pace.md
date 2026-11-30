# #344: Each kind of injury heals at its own pace

Hypothesis:
- Changes: `Sim/Body.cs` (`Body.Heal` per injury, `Region.Heal`), `Sim/BodySurvival.cs` (`ProcessRegeneration`: tissue healing in normal days, blood unchanged), `Sim/Injuries.cs`, a new content table `Sim/Content/injuries.json` (heal days per `InjuryKind`), `Content.Tables.cs`.
- Affects: today `Body.Heal(body, amount)` mends the worst region only, tissue by tissue, divided by toughness and size, so a shattered leg mends in under an hour of good sleep. Blood regrows at `BaseHealingPerHour × BloodHealingShare`; that stays. Animals mend through `Fauna.Mend` at a flat 0.0002 a minute; that stays (not named in this ticket). A fractured leg's speed is read from bone condition (`TissueReads.LayerMultiplier`, Moving = c²), which is read from its injuries, so it stays weak until the fracture heals with no new code.
- Stays green: combat goldens, herd tests on animal mending, `SurvivalTests` deprivation-healing ratios (#336), save fixture (no new saved field).
- First red: a new `InjuryHealingTests` normal-day test fails: a full-depth fracture heals in under a day instead of 14–21.

Revised (review): a design review found `Names.Wound` already calls a wound "deep" once it reaches past the skin, and the spec gives a shallow cut or puncture 2–3 days → each kind has one full-depth time (Cut, Puncture, Burn 6; Bruise 3.5; Fracture 17.5) and skin heals in `skinPct` 0.4 of it, so a skin-only cut closes in 2.4 days. Puncture's full depth is 6, like a cut.
Revised (review): the start camp's "Sleeping area" and the sleeping bag have bedding quality 1.0, the best, so a normal day on them would leave no better bed for the acceptance criterion → a normal day's bed is the moss-padded bed (0.9), read from shelters.json: a camp sleeper heals about 10% faster than the table, inside every spec range for fractures and cuts (bruise 3.2 days).
Revised (review): adding `InjuryKind.Frostbite` would need its own wording, open rule and names row with nothing to make one → the frostbite row (10 days) is left for the ticket that adds frostbite as an injury.
Revised: internal harm has no time in the spec → 6 days at full depth, a choice in injuries.json; the NPC bench shows its cost.
Revised: animals stay on `Fauna.Mend`'s flat pace through `Region.Mend` (the ticket names only people; story 74 keeps the hunt's pace) → the spec's "one healing path" is a follow-up.
Revised: nearly all healing comes at night (sixtyfold), so a short heal's calendar days hang on when the first night falls: a 3-day heal begun at waking took 3.5 → the normal-day test hurts its body 8 h into the waking day, as a fight would.
Revised: a hurt liver slows its own healing through digestion (1.23× the table) → the internal-harm check hurts a kidney, which supplies nothing.
Revised: the new tests each take under a second in Release → none is tagged LongRun.
Revised: `BodyTests.Heal_MendsTheWorstRegion_IncludingOrgans` pinned the liver's toughness slowing it → re-pinned as `Heal_MendsAnOrganAtItsKindsPace_WhateverItsToughness`.
Revised: `InjuryParityTests` recorded a day of `Body.Heal(person, 0.004)` from before #343, which this ticket changes on purpose → its 25 heal lines and their generator go; regenerating rewrote other lines' last float digits, so the lines were deleted from the recorded fixture instead.
Revised: `SurvivalDelta.HealAmount` becomes `HealDays` (normal days of healing) → the #336 tests in `SurvivalTests` read the new name; their ratios are unchanged.
Follow-up: animals onto `Body.Heal` with their flat pace as a per-kind time (spec "Animals ... one healing path").
Revised: every layer of an injury now heals together, where the worst region's skin healed first, so a leg destroyed whole is a minute later above zero and walks at `Running.MinSpeedPct` (10%), as any nearly destroyed leg already did → `CrippledVerbsTests.AnNpcWithBothLegsDestroyed_AwayFromCamp_PlansOnlyOnItsOwnTile` keeps the legs destroyed each minute, so it still checks the planner.
Revised: `WorkSlowingTests.FellingWithABadLegAndAWorseArm_TakesTheArmsTime` and `WorkTests.ImpairedChopping_IsSlower_AndInterruptedChoppingKeepsItsProgress` held a wounded body's chop time to 12 and 9 places, true only while healing went to skin the faculty did not read → held to 4 places, as every injury now heals a little during the work.
Revised: the comment ratchet counts trailing comments → the new doc comments were cut to keep Body.cs, BodySurvival.cs and Injuries.cs at 10%.
Follow-up: a destroyed leg is lifted to the 10% speed floor by its first minute of healing (`Species.cs` `MinSpeedPct`): a person may want a destroyed region to stay unusable until it heals past some level.
