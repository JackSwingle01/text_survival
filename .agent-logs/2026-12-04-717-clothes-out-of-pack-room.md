# #717: Worn clothes take no pack room; load counts them against a clothing allowance

Hypothesis:
- Changes: `Items` (`PackRoomKg`, `Receive`'s gear check, `EncumbrancePct`, new `ClothingAllowanceKg`), the page's `PackDto` and `Observer`'s Carrying line.
- Affects: pack room is capacity less the pack's own weight, so a dressed person holds about 2.95 kg more; the load that slows walking, running and perception is (pack + worn) / (capacity + allowance), so the starting outfit with a full pack is exactly today's full pack and walks at the same speed; the Overloaded alert and the pack bar read pack over capacity.
- Stays green: `LameTests` (full pack = load 1), `CrossingPaceTests`, `CacheTests`, `StationTests`, `CampBuildsTests`; the save format (no saved type changes).
- First red: `ItemsTests` fails on `PackRoomKg` shrinking when a piece is worn.

Revised: scouted inline (grep of every `PackRoomKg`, `CarriedKg`, `EncumbrancePct` caller) rather than in a sub-agent → the design review sub-agent was given the call sites to challenge instead.
Revised (review): `PackRoomKg` no longer reads the agent → dropped its `Agent` parameter at every caller, `Make.cs`'s `NoRoom` included.
Revised (review): Wear and TakeOff move a piece between pack and body, so they do change pack room → the "unchanged" criterion is tested on what is worn (a piece put on or off the body directly); TakeOff onto a full pack may now leave it over capacity, raised as an open question.
Revised (review): `ClothingAllowanceKg` is a static field initialised from content → declared after `GearKinds`, which `Def` reads.
Revised: `ItemsTests.StartingKit_MatchesOld_CloWeightAndLoad` pinned the load at 4.13 / 15 → now 4.13 / (15 + `ClothingAllowanceKg`).
Revised: `ItemsTests.Receive_FillsThePack_ThenDropsTheRestOnTheTile` and `CarcassTests.AFullPack_LeavesYieldOnTheCarcass_AndSessionsEventuallyFinishIt` read room as capacity less `CarriedKg` → read `PackRoomKg`; the carcass test's bag comment no longer says the hide needs it to fit beside the clothes.
Revised: `ItemsTests.AHeavyPack_SlowsTheCrossing` gave 15 kg of stone, now a load of 1.07 that rounds to the same crossing minutes → gives 1.5 × `LoadLimitKg`.
Revised: `LameTests.AFullPack_OnABodyTooWeakToCarryIt...` fills pack room on a body that wears nothing, now a load of 0.84 → fills to `LoadLimitKg` less what is carried.
Revised: `CliTests.A_job_stops_at_a_new_alert_while_stops_are_on("wait 600")` went red: with 3 kg more pack room Sura brings fuel and lights the camp fire, so the winter night has no cold alert → the test removes the NPCs first, since it is about a night with no fire.
Revised: `VerbsTests.APile_OffersTakingEachThingInIt` and `TheFire_IsATileVerbToLight_ThenAPitWithAMenu` carried `TestKit.Supply`'s load past walking before; at the new limit (load 1.5 to 1.6) the walk is allowed, and a 39-minute crossing at that speed takes 40 because each minute is priced for the body as it tires on the way, while the verb quotes the first minute's price → both tests add a large bag so their walks are quick, as #288 did for snow.
Revised: `CommentHygieneTests` put `Items.cs` over 10% with the allowance's why → deleted the comment on `StartingClothes` ("New items each call"), which restates a factory method.
Follow-up: a slow, heavily loaded walk's listed minutes can be one short of the walk Step makes (the verb prices the first minute; `Travel.Advance` re-prices each minute as the body tires). Now reachable at loads 1.0 to 1.8 that used to be refused. Needs a forecast that integrates the body's drift, or a check that tolerates it.
Revised (review): `Work.PieceRefusal`, `Work.PackRoomRefusal` and `Make.NoRoom` kept an `Agent` parameter only for `PackRoomKg` → dropped.
Revised (review): the Overloaded alert's "X kg carried" sat beside a pack bar of pack contents only → it says "clothes included".
Revised: Jack decided (PR #722) that taking a piece off onto a pack with no room drops it on the pile → TakeOff hands the piece to `Items.Receive`, which packs it if it fits and otherwise drops it with a `Dropped` event ("No room in the pack: … left on the ground."); Wear is unchanged.
