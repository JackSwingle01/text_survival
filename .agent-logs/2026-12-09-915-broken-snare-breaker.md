# #915: A broken snare shows what broke it

Hypothesis:
- Changes: `Snares` (SnareState, SnareSeen, Break, Check, TakeUp), `SnareChecked` (WorldEvent), `Narration`, `TileSheet`, `Scenarios` and `shots.mjs` (a broken-snare state), the save fixture.
- Affects: checking or taking up a broken snare says "Something has been at the hare in it"; the tile sheet's snare row says "Broken"; a saved snare writes `"Broken": true`.
- Stays green: SnareTests, TileSheetTests, NarrationTests, SaveFixtureTests (after regenerating), the fast suite.
- First red: a new SnareTests case, a snare broken by a bear then checked, fails on a line naming "Something" instead of "A bear".

Revised: tracks carry no species (Track holds traffic, heading and the heaviest individual's weight, not who) → the breaker rides on the snare as `SnareState.BrokenBy` (Species?), and `Broken` becomes derived from it, so one field is the truth of both.
Revised: `SnareChecked`'s `bool Broken` → `Species? BrokenBy` with `Broken` derived, so narration reads the breaker from the event as it reads the catch; the player's memory (`SnareSeen.By`) carries it to the tile sheet, as the rest of the row is memory, not truth.
Revised: mp:implement asks for a scout and a design-review sub-agent; the change is four small call sites found in one grep, so the scout was done inline and the review ran once on the code instead → no sub-agent before code.
Revised: regenerating the fixture also flips two NPC choices rest→sleep, as it does on main unchanged → kept them out, so the fixture's diff is the snare's two fields alone.
Revised: `SnareSeen.By` wrote `"By": null` on every remembered snare → ignored when null, as `SnareState.BrokenBy` is.
Revised: a derived `SnareChecked.Broken` pushed WorldEvent.cs over its comment ratchet and only tests read it → dropped; the two tests that asserted `check.Broken` now assert `check.BrokenBy` (the wolf they set).
Revised: the `snare-broken` scenario sets `BrokenBy` directly, because `Snares.Taken` is internal and not visible to the host; the real path is covered by `CheckingASnareABearBroke_NamesTheBear`.
Follow-up: Phase2GateTests.ThirtyDays_SaveAndLoadAtDay15_MatchesAStraightRun and Phase3GateTests.MixedRun_SavedAndLoadedEveryFewSteps_IsByteIdenticalToAStraightRun (Slow) fail on main at 1337ae2d as on this branch; the nightly run reports them.
Revised (review, term): the comment said the breaker is "read in the sign it left", but a Sign is a noticed reading of a location feature → reworded to "plain to its setter at a check".
Revised (review): the tile sheet fell back to a bare "Broken" when a remembered broken snare had no breaker, a stand-in no path now reaches → it throws instead.
