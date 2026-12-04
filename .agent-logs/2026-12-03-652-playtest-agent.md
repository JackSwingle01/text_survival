# #652: Playtest agent: on-demand blind playthroughs, one findings issue per run

Hypothesis:
- Changes: new `.github/workflows/playtest.yml`; new `.github/scripts/playtest_play.sh` (the blind `play` wrapper), `playtest_metrics.py` (transcript parsing and the proxies), `playtest_replay.py` (the replay check and the write-up's `--dev` replays), `playtest_issue.py` (the body's section and tag check), their tests; `ci.yml` runs the new tests; `CLAUDE.md` gets the label and a paragraph.
- Affects: nothing in the game. The CLI stays as it is: `--seed S "load F" CMD "save F"` per call keeps each `play` O(1); the output of CMD is the lines between its `> CMD` echo and the next `> ` echo. A CLI `Error:` exits 1 before the save, so a refused command leaves the state as it was; a death ends the run before the save.
- Stays green: ci.yml's actionlint job and its script tests.
- First red: `playtest_play_test.py` fails on `play "save x"` running the stub CLI instead of refusing.

Revised (review): `GameHost.Load` clears the receipt-after-sleep mark, the fight log and the view log, so load/save per call is a different game from one process, and a full replay per call costs about 5 s a game day (seed 7: 11 sleeps, 19 s), too slow for 400 calls → `play` keeps one CLI process per play alive on a FIFO, sends `try CMD` then `help` as a sentinel, and cuts the lines between the two echoes; a process that exits on an uncaught error is restarted by replaying `commands.txt`. The game stays unchanged.
Revised: the wrapper is Python (`playtest_play.py`), not the spec's example `.sh`: it parses the CLI's output and keeps state, which bash does badly.
Revised (review): notes through `Write` mean re-sending the whole file each time → `play note "..."` appends a note stamped with the turn; `Write` stays allowed as the spec says, and a `notes.md` the model writes in its directory is kept too.
Revised (review): an empty matrix fails the run → the plan job outputs `go`, and the play and write-up jobs run only on it.
Revised (review): idle time from the job's result line misses interrupted waits → each turn's game minutes come from the change in its status clock; a turn where the body takes over counts as forced, not idle.
Revised (review): a crash's stack trace would show the blind player the code → the player sees only its first line; the transcript keeps it all, marked `[crash]`.
Revised: given `seeds`, the run plays one per seed (up to 5) and `plays` is ignored: the two can disagree, and the seeds are the more specific ask.
Revised: the workflow writes the issue's title (`Playtest: N plays, <date>`), the model only the body: N and the date are facts the workflow has.
Revised: the tests go in one `.github/scripts/playtest_test.py`, after the repo's `*_test.py` convention that ci.yml lists, not the spec's `test_playtest_metrics.py`.
