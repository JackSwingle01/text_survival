# #1049: A frozen cut beside a lit fire is never cooked, and loops between pack and pile

Hypothesis:
- Changes: `Deciding` (Food.cs `EatToHand`, `ToCook`; Kit.cs `PackKit`), a new predicate beside `MeltHere` in Cooking.cs
- Affects: a hungry person at a lit fire with raw food the fire as it stands would not finish (frozen cuts above all): today it never puts it on, never feeds the fire for it, finds no fire in `ToCook`, explores, and packs the cut onto the pile, then takes it back off the pile while the fire burns
- Stays green: NpcCookingTests, the other Minds tests touching food and warmth, the fast suite
- First red: NpcCookingTests.AtNeed_AFrozenCutBesideAShortFire_ItFeedsTheFireAndCooksIt fails on no cooked meal and raw meat put on the pile (put down at 2, 40, 80, picked up at 39, 78)

Revised: the issue's "about 51 minutes" fire, built by hand, finishes a 0.9-frozen cut (fresh fires burn hot); the frozen cut fails only below ~1 kg of sticks (45 min) → the test uses 0.9 kg of sticks at -15 °C and asserts the condition itself: the thawed cut would finish, the frozen one would not
Revised: skipped the separate scout sub-agent: the issue's investigation names every line, and I read them all before the hypothesis; one adversarial design review sub-agent instead
Revised: the fire part of `EatToHand` moved into `CookHere` beside `MeltHere`, which `ToCook` also uses for the fire here (`CookHere() ?? Tend(hours)`), so the two read one predicate, `CooksHere`, and one feed, `FeedToCook` (`Tend(∞)`, as `MeltHere` feeds a melt)
Revised: with the camp pit cold, the frozen-cut NPC put its fuel on the pile (Pack), walked off for berries and struck a fire elsewhere: `EatToHand` never struck, and `ToCook` comes after the meal's gather trip → `CookHere` strikes a cold pit here for the carried raw food, as the issue's comment asks
Revised: with nothing to feed the fire, the planner's gather (not `EatToHand`'s pile take) takes the frozen cut off the pile once as meal food → that test asserts at most one take and no put-down, the loop, rather than no take
Revised: the Pack step's keep: a plan whose goal is Food keeps `ForTheFire()` (raw food carried for the fire), since `ForFood` counted it against the meal (`shortKcal`) when it planned the trip; no other goal changes
Revised: CommentHygieneTests failed on Cooking.cs and Food.cs over 10 % comments → cut the new comments to one line each, dropped FeedToCook's and ForTheFire's (their names say it), reflowed ForFood's four lines to three
Revised: the issue's seed-12 regression case (jobs Hunt, Forage, Trap, Water, minute 44771) does not reproduce on today's main: a probe over 6 days shows no member putting raw meat down at all → checked by the probe on both builds rather than kept as a test
Revised (review): `CookHere` struck and fed for every carried cook input, so at Critical a cook at a cold camp pit struck a fire for its frozen cut instead of eating it raw → strikes and feeds only for `ForTheFire()` food; putting on a piece the fire already finishes stays for all; new test AtCritical_BesideAColdPit_ItEatsItsFrozenCutRaw fails on the first commit
Revised (review): `CookHere` struck at any cold pit, skipping the planner's weighing of fires away from camp → strikes only at camp, as Jack's comment asks
Revised (review): `CookHere()` in `ToCook` is always null there, since `ToCook` runs only after `EatToHand` found nothing to do at this fire in the same decision → reverted `ToCook` to `Tend(hours)`; the issue's ToCook ask is met through `EatToHand`, which comes first at Need
Revised (review): `CookHere` fed for the first frozen piece before putting on a second that already cooks, and fed with the station full → puts on every piece that cooks first, and feeds only when no put-on was refused for room
Revised (review): the Pack keep held at Want too, where `StockCamp` never counted the meat → only a Food plan at Need keeps it
Revised (review): `FeedToCook` only forwarded to `Tend(∞)`, which `MeltHere` spells inline → inlined
Follow-up: a pack too full to take fuel off the pile can still take a frozen cut up for a fire it means to feed, then put it back at Want (`StockCamp`'s unload); and a fire whose fuel alone never finishes a frozen cut is fed until the fuel runs out, as `MeltHere` feeds a melt. Neither seen in the reports; a probe with a near-full pack at camp would check the first
