# #407: A body's scent is read from its mass and its species' base scent

Hypothesis:
- Changes: Sim/Content/species.json (`scentLevel` → `baseScent`, D), Sim/Species.cs and Content.Tables.cs (the row field and its check, `baseScent > 0`), Sim/Scent.cs (`Of`: body level 0.46 × (kg/400)^0.375 × baseScent from the body's current weight; sources combine root-sum-square, capped at FullLevel), GLOSSARY (Scent, Base scent), a decision record.
- Affects: every reader of `Scent.Of` (Needs.Sense, Fauna's predator scan of people). `AnimalScanTiles` is unchanged (reach of a full scent). Tags' ScentSource reads food only, untouched.
- Today: a person is 0.1 (a wolf smells them 6 × 0.1 × 2.5 = 1.5 tiles in calm air); after, 0.36 (5.4 tiles), about 3.6× farther. Unhurt caribou 0.4 → 0.28. Sources add linearly today.
- Stays green: the world-through ScentTests (their geometry still holds: unhurt caribou 8.4 tiles < 14, bleeding 28; person with no food 10.8 < 14, with cooked meat 18.5); ContentStrictTests after the field rename.
- Expected to move: DirtyTests.ADirtyPerson_IsSmelledFromFurtherThanACleanOne (clean person now smelled at 3 tiles → move the nose to 6: clean 5.4, filthy 6.2); Caribou_FleeAPersonApproachingFromUpwind (a person now reaches a caribou farther).
- First red: ScentTests over every species' unhurt level at its weightKg.

Revised: scouted inline rather than by a sub-agent: one function and one content field, every caller found by one grep (ScentLevel, Scent.Of); the code review is the independent read.
