# Small-game report (#700)

Hypothesis: a `ReportFact` over `TestWorlds.Bare` worlds, driving the player's hunt and a set snare, tallies the three tables; no Sim change.

Revised: the player died in the idle waits (the bare valley's herds arrive at midnight and kill them), so tables 1 and 2 clear animals each hour and top the body up; table 3 keeps them in `TestWorlds.New`.

Revised: the player is given the snare by writing `SnareState` directly (one set, a day's checks as a reset) rather than walking set/check activities; those are tested in SnareTests.

Follow-up: no NPC shows in the valley table in 14 days on seeds 17,23,42; whether NPCs hunt small game in a full valley is worth a look in the NPC bench.
