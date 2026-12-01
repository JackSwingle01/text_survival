# #436: Choose which piece

Hypothesis:
- Changes: `Sim/Items.cs` (Move and TakeFrom take the pieces named, a `Chosen` set of pieces with value equality), `Sim/Activity.cs` (Eat, PutDown, PickUp, Bury, PutOn carry an optional `Chosen`), `Sim/Work.cs` and `Sim/Stations.cs` (refuse a named piece not held, move the named ones), `Sim/Verbs.cs` (a variant per piece where the pieces' effects differ), `Cli/Program.cs` (name a piece by its index in the stack), the save fixture.
- Affects: every person's and NPC's eat, put down, cache put, bury, pick up, cache take and station put-on; today all move lightest-first (`Items.Move`, `Items.MovePieces`). With no piece named nothing changes; NPCs never name one.
- Stays green: ItemsTests, WorkTests, CacheTests, StationTests, VerbsTests, SpoilingTests, NauseaTests, NpcTests, SaveTests, GameHostTests, the fast suite.
- First red: a test that eats a named heavier, more spoiled cut fails on the lightest cut being eaten instead.

Revised (review): a named piece's effects step every minute, so exact value matching goes stale between the view and the act → each named piece matches a held piece of its very kilos, the nearest in its effects (`Items.Match`).
Revised (review): the room refusals read the lightest named piece but a move in named order could start from a heavier one → named pieces move lightest first, the same fit rule as unnamed ones, and kg is ignored when pieces are named.
Revised (review): record equality on an array field is by reference, and `Sim.Step` compares held work with `==` → `ChosenPieces` has value equality over its pieces.
Revised: the design review suggested `Piece?` on PutOn → kept `ChosenPieces?` on every activity (PutOn puts on the first named), so one refusal and one move path serve all; decided unattended.
Revised: PieceChoiceTests were written in one go with the code rather than one red at a time → checked each still bites by disabling the chosen-piece move (10 of 18 go red); three that passed by coincidence with lightest-first were rewritten to name a non-lightest piece.
Revised: the choice's label is "the 0.4 kg cut of raw meat, 30% spoiled" (Names.OnePiece, the piece words table) rather than the shorter "the 0.4 kg cut": the piece words are a table, not a split word.
Revised: pieces are offered one by one only where their labels differ and some piece has an effect (so not sticks of different weights), most affected first, at most 8 (the 4 most and 4 least); a design choice the spec leaves open, decided unattended.
Revised: the save fixture needs no regeneration: `SaveFixtureTests` stay green, since no sample activity names pieces and a null field is the only change; `PieceChoiceTests.AnEatWithNamedPieces_KeepsThemThroughASave` covers the round trip.
Revised: the CLI's choice is generic: `verbs` lists each verb's ways and `do N K` does the Kth, rather than a piece argument on `eat`.
Follow-up: adding fuel (`AddFuel`) and the tinder a fire start takes still move lightest first; the ticket's list leaves them out. Once wet fuel lands (#435) a person may want to choose the dry stick.
Revised (review): the verbs repeated one projection from a piece choice to an activity four times → one `Each` helper.
Revised (review): a chosen piece not held moved nothing silently (`?? []`) → `Items.MoveChosen` throws; every act is refused first when a named piece is gone.
Revised (review): the station put-on passed every named piece's kilos to a move of the first → it passes that piece's own.
Revised (review): the review asked for the save fixture to cover `ChosenPieces` → not extended: only a person's activity names pieces, a person's activity is never in a save (`Agent.Doing` is null for the player), and NPCs never name them; the round-trip test covers the type.
Follow-up: the page offers one piece per chip; caching several chosen pieces at once (story 51's "pieces") takes one action per piece. A multi-select would let a person name several in one move; the Sim already takes them.
Follow-up: pieces with no effects (sticks of different weights) are not offered one by one, and of more than 8 different pieces the middle ones are not offered; decide whether either matters once wet fuel (#435) and frozen pieces land.
