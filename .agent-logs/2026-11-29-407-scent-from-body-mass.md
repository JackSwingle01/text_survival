# #407: A body's scent is read from its mass and its species' base scent

Hypothesis:
- Changes: Sim/Content/species.json (`scentLevel` → `baseScent`, D), Sim/Species.cs and Content.Tables.cs (the row field and its check, `baseScent > 0`), Sim/Scent.cs (`Of`: body level 0.46 × (kg/400)^0.375 × baseScent from the body's current weight; sources combine root-sum-square, capped at FullLevel), GLOSSARY (Scent, Base scent), a decision record.
- Affects: every reader of `Scent.Of` (Needs.Sense, Fauna's predator scan of people). `AnimalScanTiles` is unchanged (reach of a full scent). Tags' ScentSource reads food only, untouched.
- Today: a person is 0.1 (a wolf smells them 6 × 0.1 × 2.5 = 1.5 tiles in calm air); after, 0.36 (5.4 tiles), about 3.6× farther. Unhurt caribou 0.4 → 0.28. Sources add linearly today.
- Stays green: the world-through ScentTests (their geometry still holds: unhurt caribou 8.4 tiles < 14, bleeding 28; person with no food 10.8 < 14, with cooked meat 18.5); ContentStrictTests after the field rename.
- Expected to move: DirtyTests.ADirtyPerson_IsSmelledFromFurtherThanACleanOne (clean person now smelled at 3 tiles → move the nose to 6: clean 5.4, filthy 6.2); Caribou_FleeAPersonApproachingFromUpwind (a person now reaches a caribou farther).
- First red: ScentTests over every species' unhurt level at its weightKg.

Revised: scouted inline rather than by a sub-agent: one function and one content field, every caller found by one grep (ScentLevel, Scent.Of); the code review is the independent read.
Revised: Needs.Sense forgot a herd sighting where its species' ScentLevel would be sensed → it now reads Scent.OfBody at the species' weightKg (the unhurt member of that kind).
Revised: Scent.OfBody is capped at FullLevel too, so the mammoth row reads 1 as the ticket's table does; Of still caps the combination.
Revised: Caribou_FleeAPersonApproachingFromUpwind_SoonerThanFromDownwind lost its premise: a caribou gives way only from a threat beside it, and a person (0.36) now reaches 1.6 tiles downwind of a caribou, so it flees at one tile from either side → rewritten as Caribou_SmellAPersonApproachingFromUpwind_FartherThanFromDownwind: through Fauna.Decide it records the person 3 tiles upwind, not 2 downwind, and 1 downwind; beside it, it flees from either side. The game change (people smelled ~3.6× farther) is the ticket's; not retuned.
Revised: DirtyTests' wolf nose moves from 3 to 6 tiles: a clean person (5.4 tiles of reach) is now smelled at 3.
Revised: Scent.cs went to 11% comments (CommentHygieneTests) → the reference constants' comment is one line.
Revised: fast suite 2,327 passed, 2 skipped (Release).
Revised: `baselines` are from b16f9d93, 24 commits behind this branch's base → main (98fa2b37) was rerun for both benches in a separate worktree, 20 seeds × 60 days.
Revised: NPC bench, main vs branch: deaths 3 → 5 (seed 303 now killed by a wolf at day 26.0, 404 by a wolf pack at day 53.9; 202 still dies to a wolf pack, day 17.5 → 20.5; 5 the cold and 1212 a wolf pack at 0.5 unchanged); fights 4 → 4, injuries 142 → 143. The ticket expected more predator encounters; reported, not retuned.
Revised: food bench, main vs branch: wolf encounters 0.09 → 0.10 a day, wolf -> bison 0.08 → 0.12, hyena -> caribou 0.30 → 0.25, hyena encounters 0.16 → 0.18; caribou mean count 20.3 → 22.6, megaloceros 8.5 → 8.1.
Revised: HerdTests.ThirtyPopulatedDays_StayCheap, seed 17, Release: main 11,286 MB in 26.2 s, branch 10,778 MB in 25.7 s (-4.5%); both over its 8,200 MB cap, as on main already.
Revised (review): the decision record said it also reversed a line in "One noticing model for every agent", which has none → it names the spec only; the spec's line gets a Superseded note, and clean-room-architecture's noticing row says where `ScentLevel` went.
Revised (review): the person test's cooked meat 0.5 was copied from content → reads Scent.OfFood(CookedMeat).
Revised (review): `baseScent` lacks principles-code's Factor suffix for a 0-∞ multiplier with baseline 1 → kept: the ticket names the field `baseScent` and the GLOSSARY term "Base scent".
Revised (review): Needs.Sense forgets a sighting at the species' table weight, not the member's current weight → kept: a sighting holds a species, not a member; a heavier member smelled slightly past it is one more sighting, the pre-existing behaviour for a bleeding one.
Revised (review): the test name APerson_SmellsOfTheirBase_... kept, as the ticket names it; the rewritten caribou test checks sensing rather than flight timing, since flight at one tile no longer differs by side.
Revised (Jack, on #407 after the build started): no cap on scent → Scent.OfBody and Scent.Of no longer clamp at FullLevel (the mammoth reads 1.19); Senses.AnimalScanTiles(world) reaches the strongest agent scent in the world (Scent.StrongestAgent, cached once a minute on World), not a full scent's reach; AStarvingPack_SmellsASoakedCaribou_PastAFullScentsReach, red first (33 tiles downwind, past the old 30-tile scan); GLOSSARY and the decision record say so.
