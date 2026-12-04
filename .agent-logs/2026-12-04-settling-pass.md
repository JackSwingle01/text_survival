# No ticket: a settling pass at world generation, off by default

Hypothesis:
- Changes: a new `Sim/Minds/Settling.cs` (the pass: band, households, slices, who crossed); `Npc.cs` (the march, read from the pass the world holds); `Trip.Routes` (a route over ground not yet seen); `World` (an unsaved reference to the pass under way); `GameHost` (begin and advance a settling); the CLI (`--settle`); the page (`?settle=1`, a progress bar on the loading plate).
- Affects: nothing with settling off: `World.Start`, `GameHost.NewGame`, the save format and the fixture are untouched, and the fingerprint against main is the same. With it on, the player's game begins at 09:00 on day 11 with strangers, bodies, pits and piles in the valley.
- Stays green: the fast suite, Host.Tests (CLI tests included), the page's node suites, `SaveFixtureTests` with no fixture change.
- First red: `SettlingTests` fails to compile on `SettlingPass`.

Revised: the prototype kept the march as flags on `NpcMind` (`[JsonIgnore]`), sound only if something clears every one → the march is state of the pass, which the world holds unsaved while it runs (`World.Settling`); `Finish` drops the one reference and `Save.ToJson` refuses a world mid-pass.
Revised: the prototype ended each person's march at midnight after the last day unless they stood on a pass tile, which needs a per-person end and a pass that outlives its last day → the pass is exactly ten days (the player starts at 09:00 on day 11) and nobody starts into the pass with under nine hours of it left.
Revised: the prototype took those on the far side out of the world every ten minutes, so the result hung on the frame → the far side is looked at every minute inside `Advance`, and a pass cut into any slices ends as the same world.
Revised: `GameHost.NewGame` named every NPC in the world as having "made it to the camp with you" → it names those familiar with the player (the companion); a plain new game reads the same.
Revised: `WhereThingsGoTests.NpcUsesOnlyThePublicInterface` refuses a mind reading `World.Settling` → the pass publishes `SettlingPass.MarchOf`, `ToExit` and `MayEnterThePass`, and the mind reads those.
Revised: the band takes the camp's starting firewood, so the player arrived to an empty camp (seed 11) → `Finish` lays the camp's starting pile again for the player.
Revised: the page's client was to keep five operations → `newSettledGame` is a sixth beside `newGame`, since the pass must come back in slices for a bar; the playtest log records and replays it as one call.
Revised: `AfterThePass_NobodyMarches_AndASavedWorldGoesOnAsTheOneInMemory` steps four people for an hour after the pass and takes 2 to 4 s → tagged LongRun rather than cut further.
Follow-up: the pass was not watched to its end in a browser: the interpreter build reached 4% in two minutes. An AOT build left running, or a short pass behind a dev parameter, would let an agent see the page hand over to the game.
Revised (Jack): the day-one fuel tutorial and the gentle first week were tied to the world's clock, so a settled game's player got neither → the world saves when the player's game began (`World.PlayerBeganMinute`, set when the pass begins); the tutorial shows on that day and the gentle weather runs to 7 days after it, 17 in all, through the pass too. The new saved field changes the save format, so saves from before it stop loading.
Follow-up: the three who lived on at seed 11 were the last of their households, so no household is left together in the valley; whether settlers should end up in company is a design question for the optimization pass.
Follow-up: the pass costs about 2 minutes natively for 10 days and 20 people; it comes on by default only when that is seconds in the browser (#731 is the first step).
Revised: the camp was not empty on seed 11: `look` lists no pile on main either, and the save showed the first pile whole with the second laid on top of it → `Finish` lays nothing; what the band leaves or takes at the camp is what the player finds.
Revised (review): `--settle` with `--load` loaded the save and said nothing → refused with an error.
Follow-up: on seed 11 the player sees nothing of the band from the camp: the nearest of its 84 fire pits and 81 piles lie along the way east, and its prints at the camp have faded in ten days. Whether the start should show a trace is a design question.
Follow-up: the screenshot of the loading plate is not on `pr-evidence`: this session could push only to its own branch.
