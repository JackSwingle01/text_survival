Last modified: 2026-12-13

# #1067: New game: choose how many people start at your camp (0-10) and the starting season

Hypothesis:
- Changes: Sim `World.Start`/`World.New`/`World.Arrive` (a `GameStart` record: seed, people at camp, season),
  `Weather` (the start minute of a season), `SettlingPass` (begins at the season, carries the camp's count to `Finish`),
  Host `GameHost.NewGame` (one `NewGameDto`: seed, settle, days, band, camp, season; `NewSettledGame` folded in),
  App `Program.cs` (`NewGame(json)`), page `client.js`/`worker.js`/`main.js`/`util.js`/`playtest.js`, CLI
  (`--camp N`, `--season NAME`), `documentation/ui-rules.md`.
- Affects: today a new game is `World.Start(seed)`: the world made at minute 0 (July 1, 09:00, summer), one companion
  spawned by `Npc.Companion` (the `Npc.Spawn` body and kit, opinion 0.8 of the player); the settling pass makes the
  world at minute 0 and the player arrives `days` later with one companion; `?seed=` starts at once with the default
  world-gen choices. Weather before the player's start plus 7 days is drawn from gentle fronts (`PlayerBeganMinute`).
- Stays green: Host.Tests (GameHostTests, SettlingHostTests, CliTests), Sim.Tests fast suite, node suites
  (page.test.mjs, playtest.test.mjs), the default-start fingerprint (no change).
- First red: a Host test that `NewGame` with 0 at camp has no companion fails to compile (no options record), then
  with 10 finds 1.

Revised: no sub-agent tool in this session → scouted, designed and reviewed inline (Read/Grep), and say so in the PR.
Revised: "the season" for a date → the 09:00 of the day as far into that season as today's start (July 1) is into
summer (10 days), so Summer is exactly today's start: Winter → Jan 2 (game day 62), Spring → Mar 31, Fall → Oct 3
(rounded to the slow clock's whole game days by `Weather.MinuteOn`). The world is made at that minute (`World.Minute`
and `PlayerBeganMinute` set before anything is placed), not made in July and skipped ahead.
Revised: extra companions → each made by `Npc.Companion` as today's one (body, kit, 0.8 opinion of the player), names
kept distinct by Band.Start's rule (a repeat name is removed and another spawned), and each holds 0.8 of the other
companions too, as Band.Start's people do: they crossed together. One companion (the default) is unchanged.
Revised: a settled game with a season → the world (and the pass) begins at the season's start minute; the player
arrives `days` later, as today's settled start arrives 10 days after July 1.
Revised: weather before a late start → the existing rule kept: fronts drawn before the player's start plus the grace
week are gentle (as a settled start's are today), so a winter start's months before it are gentle fronts of their seasons.
Revised: seed 17's camp keeps 2 cm of the first front's snow on a July start (today's game too) → the snow test uses
seed 1, whose camp is bare in July (as TileSheetTests has it); seeds 1-5 all have 6-20 cm at camp on Jan 2.
Revised: the coordinator asked for the CLI flags as `--people N` and `--season NAME` (I had planned `--camp`) → named so,
listed in `help`'s options; out of range is an error as `--settle`'s is.
Revised: pre-existing test `SettlingHostTests.The_cli_refuses_to_settle_a_loaded_save` → its message now names all three
new-world options ("--settle, --people and --season make a new world; they do not go with --load").
Revised: pre-existing test `SettlingHostTests.The_days_and_band_size_shape_the_pass` → calls `NewGame(NewGameDto)` with
Settle, as `NewSettledGame` is folded into the one new-game path.
Revised: a settled game's replay stopped the pass at the first view's minute, which assumed the pass began at minute 0 →
the playtest log keeps `lived` (the pass's minutes when the game began) on the newGame entry; logs from before it
(a bare seed, or `newSettledGame`) still replay.
Revised: the opening line joined names with " and " → `Names.And` ("A, B and C"), moved from BandWords, so ten read as a list; one or two read as before.
Revised: pre-existing node tests `playtest.test.mjs` (every `newGame(N)` → `newGame({ seed: N })`, the fake game's
`newGame` takes the record and settles it, the settled tests call `newGame` with `settle`) and `page.test.mjs`
(`WORLD_GEN` gains `camp: 1, season: 'Summer'`) → follow the one new-game record.
Revised (review): `Npc.Acquaint` copied `Opinion.Acquaint`'s loop at another opinion → `Opinion.Acquaint` takes the
opinion, and the companions call it with `Npc.CompanionOpinion`.
Revised (review): the CLI checked season names apart from the host's parse → `GameHost.SeasonNamed` returns null for
no season, and both the CLI and `NewGame` read it.
Revised (review): no test held that a save keeps a season start → `GameStartTests` saves and loads a winter start with
ten at camp; the minute and people are already saved fields, so the save format is unchanged and no fixture regenerates.
Revised: no sub-agent tool in this session → the code review ran inline on both axes, standards and spec.
Revised: the fast suite's ratchets caught `Weather.FirstDayOf`'s catch-all arm and comments over the Sim's limit in
Names.cs, Opinion.cs and World.cs → the arm goes (every season is named), and the comments that restated the code go.
Revised (review): the PR's Claude review found that a Stop pressed during a pass's last slice, which then ends on its
own, logged `lived` one slice short, since the log read `signal.aborted` to tell a stop's report → `SettlingDto` carries
`Minutes`, the pass's minutes lived, and the log and replay read it; no guess from the stop signal.
