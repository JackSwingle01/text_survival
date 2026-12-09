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
Revised: plays run one at a time (`max-parallel: 1`), as resolve-conflicts.yml does, and each play and the write-up probe plan usage before they start: the plan is shared with Jack's own sessions.
Revised (review): a refused first call made the transcript before the game started, so the opening was never recorded and the replay check compared the opening with the first command → every call starts the game first, refused or not.
Revised (review): a write-up that failed, or was held back by plan usage, filed no issue, against "one run files exactly one issue" → `playtest_issue.py fallback` writes a body with the plays and the metrics and says the write-up did not run.
Revised (review): minute and second counts named without units (`before`, `idle`, `timeout`) → `before_minute`, `idle_minutes`, `timeout_seconds`, `days_survived`; the `try` stripping is one function, `without_try`.
Revised (review): every failed play step was labelled `timeout` → Claude's turn limit is told apart, and the rest says the step may have failed.
Revised (review): a seed past 32 bits passed the input check and crashed the CLI → seeds are 1 to 9 digits.
Revised (2026-12-08, finishing on main after the bot could not push workflow files): `playtest_test.py`'s Play tests failed 10 and errored 1 on macOS → not a CLI change: `alive()` read `/proc/PID/stat`, which macOS lacks, so every call took the game for dead. The game a call started is polled through its Popen, which reaps it; one an earlier call started is checked with `kill(pid, 0)`, init having reaped it. On main's CLI the wrapper, the replay check, the `--dev` replay and the metrics still read the output as built: help, verbs, `Error:` lines, the `time:` clock, the death line.
Revised (2026-12-08): ruff joined `./run lint` after the build → the scripts take its format, `contextlib.suppress` in `stop()`, `zip(..., strict=False)` in the `--dev` replay; AGENTS.md's playtest paragraph drops its parenthetical, the file being at its allowance.
Revised (2026-12-08): the scripts now use 3.14's `except A, B` and the runner's own `python3` is older → every job sets up `.python-version`'s Python, as the other workflows do; in the play job before the checkout is deleted.
Revised (2026-12-08): workflow drift from main → claude-code-action takes the other workflows' pin from #792, download-artifact v8 as in blocker-agent.yml. download-artifact puts a lone match straight in its path, so a one-play run found no play folder → the write-up moves a lone play into the folder its artifact names.
Follow-up: the play job leaves Claude an empty git repository with no commits; whether claude-code-action accepts it shows only on the first dispatched run on main.
Follow-up: a command that throws a non-ArgumentException part-way through a job (after it changed the world) is left out of `commands.txt`, so the restarted game differs from the one played; the replay check reports it, but the wrapper does not prevent it.
Follow-up: the player's `Write` is not confined to its directory; it cannot read the play's files, but could overwrite them if it guessed their path.
