#!/usr/bin/env python3
"""The playtest's scripts: python3 .github/scripts/playtest_test.py

Oracle: issue #652's promises. The metrics' expected values are worked out by hand from the fixed
transcript below, by the rules in playtest_metrics.py's header; `play` runs against a stub CLI that
speaks the real one's protocol (an echo `> COMMAND` before each command's output, `try` turning a
refused command into `(skipped: ...)`, an `Error:` line and exit 1 for the rest, no save after death).
"""

import os
import shutil
import subprocess
import sys
import tempfile
import textwrap
import unittest
from unittest import mock

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import playtest_issue  # noqa: E402
import playtest_metrics as pm  # noqa: E402
import playtest_replay  # noqa: E402

TRANSCRIPT = """\
=== turn 0 [ok]: (start)
  [day 1 09:00] You wake by the fire.
time: day 1 09:00, Summer, day, dark at 20:41
=== turn 1 [ok]: verbs
    1. Forage for fuel [30 min]
=== turn 2 [ok]: do 1
  Forage for fuel: finished after 30 min
time: day 1 09:30, Summer, day, dark at 20:41
=== turn 3 [error]: eat berries
Error: No command 'eat'. Commands: ...
=== turn 4 [ok]: do Eat berries
  Eat berries: finished after 5 min
time: day 1 09:35, Summer, day, dark at 20:41
=== turn 5 [ok]: wait 60
  Wait: finished after 60 min
time: day 1 10:35, Summer, day, dark at 20:41
=== turn 6 [ok]: status
time: day 1 10:35, Summer, day, dark at 20:41
=== turn 7 [ok]: sleep 480
  Sleep: finished after 480 min
time: day 1 18:35, Summer, day, dark at 20:41
=== turn 8 [ok]: do Forage for fuel
  Forage for fuel: refused: too dark to see
time: day 1 18:35, Summer, day, dark at 20:41
=== turn 9 [ok]: do Start a fire
  Start a fire: finished after 1 min
time: day 1 18:36, Summer, day, dark at 20:41
=== turn 10 [blocked]: save
play: 'save' is not part of this playtest.
=== turn 11 [ok]: wait 600
  Asleep: your body takes over
  Asleep: finished after 600 min
time: day 2 04:36, Summer, night, light at 05:10
=== turn 12 [ok]: do Forage for fuel
  Forage for fuel: finished after 30 min
time: day 2 05:06, Summer, night, light at 05:10
=== turn 13 [ok]: do Eat berries
  Eat berries: finished after 5 min
time: day 2 05:11, Summer, day, dark at 20:41
=== turn 14 [ok]: wait 60
  Wait: finished after 60 min
time: day 2 06:11, Summer, day, dark at 20:41
=== turn 15 [ok]: do Forage for fuel
  Forage for fuel: finished after 30 min
time: day 2 06:41, Summer, day, dark at 20:41
=== turn 16 [ok]: do Eat berries
  Eat berries: finished after 5 min
time: day 2 06:46, Summer, day, dark at 20:41
=== turn 17 [ok]: wait 60
  Wait: finished after 60 min
time: day 2 07:46, Summer, day, dark at 20:41
"""


class Metrics(unittest.TestCase):
    def setUp(self):
        self.m = pm.measure(pm.parse(TRANSCRIPT))

    def test_commands_count_every_turn_but_the_opening(self):
        self.assertEqual(self.m["commands"], 17)

    def test_distinct_verbs_a_day_and_over_the_play(self):
        # Day 1: forage for fuel (by number), eat berries, wait, sleep, start a fire; the refused forage
        # and the looks are no verb. Day 2: forage for fuel, eat berries, wait.
        self.assertEqual(self.m["verbs_per_day"], [5, 3])
        self.assertEqual(self.m["verbs"], {"forage for fuel", "eat berries", "wait", "sleep", "start a fire"})

    def test_top_verb_share_of_actions(self):
        self.assertEqual(pm.top(self.m["counts"]), "wait (33%)")  # 4 waits of 12 actions

    def test_most_repeated_sequence_prefers_the_longer_at_equal_count(self):
        self.assertEqual(self.m["repeated"], (("wait", "forage for fuel", "eat berries", "wait"), 2))

    def test_idle_is_chosen_wait_and_sleep_from_the_clock(self):
        # 60 + 480 + 60 + 60 chosen; the 600 the body took over is forced. 22 h 46 min passed.
        self.assertEqual(self.m["idle_minutes"], 660)
        self.assertEqual(self.m["elapsed_minutes"], 1366)
        self.assertEqual(pm.share(self.m["idle_minutes"], self.m["elapsed_minutes"]), "48%")

    def test_longest_idle_stretch_runs_through_looks(self):
        self.assertEqual(self.m["longest_idle_minutes"], 540)  # wait 60, status, sleep 480

    def test_refusals_and_retries_in_other_words(self):
        # `eat berries` (no such command), then `do Eat berries`: retried. The refused forage is
        # followed by a fire: not retried.
        self.assertEqual((self.m["refused"], self.m["retried"]), (2, 1))

    def test_days_survived(self):
        self.assertAlmostEqual(self.m["days_survived"], 1366 / 1440)

    def test_table_has_a_row_per_play_and_one_over_all(self):
        with tempfile.TemporaryDirectory() as d:
            for i, ended in enumerate(["died", "day limit (day 6)"]):
                os.makedirs(f"{d}/{i}")
                for name, text in [
                    ("transcript.txt", TRANSCRIPT),
                    ("seed", str(40 + i)),
                    ("goal", "Survive"),
                    ("ended", ended),
                ]:
                    with open(f"{d}/{i}/{name}", "w") as f:
                        f.write(text)
            table = pm.table([f"{d}/0", f"{d}/1"]).splitlines()
        self.assertEqual(len(table), 5)
        self.assertIn("| seed 40: Survive | died | 0.9 | 17 | 5, 3 | 5 | wait (33%) |", table[2])
        self.assertIn("48% (longest 9.0 h) | 2 (1 retried) | 0 |", table[2])
        self.assertIn("| **All plays** | - | 1.9 | 34 | 5, 3, 5, 3 | 5 | wait (33%) |", table[4])


STUB = textwrap.dedent("""\
    #!/usr/bin/env python3
    import os, sys
    seed = sys.argv[sys.argv.index("--seed") + 1]
    log = open(os.environ["STUB_LOG"], "a")
    clock = 9 * 60
    def time():
        print(f"time: day {1 + clock // 1440} {clock % 1440 // 60:02}:{clock % 60:02}, Summer")
    print(f"  [day 1 09:00] Seed {seed}.")
    time()
    for line in sys.stdin:
        line = line.rstrip("\\n")
        log.write(line + "\\n"); log.flush()
        print(f"> {line}", flush=True)
        tried = line.startswith("try ")
        cmd = line[4:] if tried else line
        if cmd == "help":
            print("Commands: stub")
        elif cmd.startswith("bad"):
            if not tried: print(f"Error: No command '{cmd}'"); sys.exit(1)
            print(f"  (skipped: No command '{cmd}')")
        elif cmd == "err":
            print("Error: boom"); sys.exit(1)
        elif cmd == "crash":
            print("Unhandled exception. System.Exception: kaboom")
            print("   at Survival.Secret.Code() in /src/Secret.cs:line 9"); sys.exit(134)
        elif cmd == "die":
            print("You are dead (Cold). The run is over."); sys.exit(0)
        elif cmd.startswith("sleep "):
            clock += int(cmd.split()[1]); print(f"  Sleep: finished after {cmd.split()[1]} min"); time()
        else:
            clock += 1; print(f"  {cmd}: finished after 1 min"); time()
        sys.stdout.flush()
    """)


class Play(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.mkdtemp()
        cli = os.path.join(self.tmp, "cli")
        with open(cli, "w") as f:
            f.write(STUB)
        os.chmod(cli, 0o755)
        self.dir = os.path.join(self.tmp, "play")
        self.env = {
            **os.environ,
            "PLAYTEST_CLI": cli,
            "PLAYTEST_SEED": "42",
            "PLAYTEST_DIR": self.dir,
            "PLAYTEST_MAX_DAYS": "2",
            "PLAYTEST_MAX_COMMANDS": "400",
            "PLAYTEST_TIMEOUT": "20",
            "STUB_LOG": os.path.join(self.tmp, "received.txt"),
        }

    def tearDown(self):
        try:
            with open(os.path.join(self.dir, "pid")) as f:
                os.killpg(int(f.read()), 9)
        except OSError, ValueError:
            pass
        shutil.rmtree(self.tmp)

    def play(self, *args, env=None):
        p = subprocess.run(
            [sys.executable, os.path.join(HERE, "playtest_play.py"), *args],
            capture_output=True,
            text=True,
            env={**self.env, **(env or {})},
            timeout=60,
        )
        return p.stdout, p.returncode

    def read(self, name):
        try:
            with open(os.path.join(self.dir, name)) as f:
                return f.read()
        except OSError:
            return ""

    def received(self):
        try:
            with open(os.path.join(self.tmp, "received.txt")) as f:
                return f.read().splitlines()
        except OSError:
            return []

    def test_refuses_dev_save_load_report_look_and_quit_without_reaching_the_game(self):
        # The first call starts the game, refused or not, so the opening is turn 0 and shown.
        out, _ = self.play("look")
        self.assertTrue(out.startswith("  [day 1 09:00] Seed 42."), out)
        for command in [
            "--dev",
            "save",
            "load x",
            "report 3",
            "look",
            "quit",
            "try save",
            "try try LOOK",
            "do Wait --dev",
            "status\nsave",
        ]:
            out, code = self.play(command)
            self.assertEqual(code, 2, command)
            self.assertTrue(out.startswith("play: "), out)
        self.assertEqual(self.received(), ["help"])  # the start's sentinel only
        self.assertEqual(self.read("commands.txt"), "")
        self.assertEqual(self.read("transcript.txt").count("[blocked]"), 11)
        out, _ = self.play("walk")
        self.assertEqual(out.splitlines(), ["  walk: finished after 1 min", "time: day 1 09:01, Summer"])

    def test_takes_one_command_per_call(self):
        out, code = self.play("status", "verbs")
        self.assertEqual(code, 2)
        self.assertIn("one command", out)

    def test_prints_the_opening_then_only_the_commands_output(self):
        out, code = self.play("forage")
        self.assertEqual(code, 0)
        self.assertEqual(
            out.splitlines(),
            [
                "  [day 1 09:00] Seed 42.",
                "time: day 1 09:00, Summer",
                "",
                "  forage: finished after 1 min",
                "time: day 1 09:01, Summer",
            ],
        )
        out, _ = self.play("walk")
        self.assertEqual(out.splitlines(), ["  walk: finished after 1 min", "time: day 1 09:02, Summer"])
        self.assertEqual(self.read("commands.txt").splitlines(), ["forage", "walk"])
        turns = pm.parse(self.read("transcript.txt"))
        self.assertEqual(
            [(t.number, t.status, t.command) for t in turns],
            [(0, "ok", "(start)"), (1, "ok", "forage"), (2, "ok", "walk")],
        )
        self.assertEqual(turns[2].lines, ["  walk: finished after 1 min", "time: day 1 09:02, Summer"])

    def test_one_game_process_keeps_the_state_between_calls(self):
        self.play("forage")
        self.play("walk")
        # The start's own sentinel, then each call's command and sentinel.
        self.assertEqual(self.received(), ["help", "try forage", "help", "try walk", "help"])

    def test_a_refused_command_is_an_error_turn_kept_out_of_the_commands(self):
        self.play("forage")
        out, code = self.play("bad idea")
        self.assertEqual((out.strip(), code), ("Error: No command 'bad idea'", 1))
        self.assertEqual(self.read("commands.txt").splitlines(), ["forage"])
        self.assertIn("=== turn 2 [error]: bad idea", self.read("transcript.txt"))

    def test_after_an_error_that_stops_the_game_it_restarts_and_replays(self):
        self.play("forage")
        out, code = self.play("err")
        self.assertEqual((out.strip(), code), ("Error: boom", 1))
        out, _ = self.play("walk")
        self.assertIn("time: day 1 09:02, Summer", out)  # the forage's minute replayed
        self.assertEqual(self.received()[-4:], ["try forage", "help", "try walk", "help"])

    def test_a_crash_shows_the_player_one_line_and_the_transcript_all(self):
        out, code = self.play("crash")
        self.assertEqual(code, 1)
        self.assertIn("The game stopped unexpectedly: Unhandled exception. System.Exception: kaboom", out)
        self.assertNotIn("Secret", out)
        self.assertIn("[crash]: crash", self.read("transcript.txt"))
        self.assertIn("Secret.cs", self.read("transcript.txt"))

    def test_death_ends_the_play(self):
        out, code = self.play("die")
        self.assertIn("You are dead (Cold)", out)
        self.assertIn("The play is over: died", out)
        self.assertEqual(self.read("ended").strip(), "died")
        out, code = self.play("forage")
        self.assertEqual(code, 3)
        self.assertIn("The play is over: died", out)

    def test_the_day_limit_ends_the_play(self):
        self.play("sleep 1440")
        self.assertEqual(self.read("ended"), "")
        out, _ = self.play("sleep 1440")
        self.assertIn("The play is over: day limit (day 3)", out)

    def test_the_command_limit_ends_the_play(self):
        self.play("forage", env={"PLAYTEST_MAX_COMMANDS": "2"})
        out, _ = self.play("look", env={"PLAYTEST_MAX_COMMANDS": "2"})
        self.assertIn("The play is over: command limit (2 commands)", out)

    def test_a_note_is_stamped_with_the_turn(self):
        self.play("forage")
        out, code = self.play("note", "I wanted to dry my boots and found no way to")
        self.assertEqual((out.strip(), code), ("Noted.", 0))
        self.assertEqual(self.read("notes.md"), "- turn 1: I wanted to dry my boots and found no way to\n")

    def test_the_replay_check_matches_the_play_and_finds_a_difference(self):
        self.play("forage")
        self.play("bad")
        self.play("walk")
        with open(os.path.join(self.dir, "seed"), "w") as f:
            f.write("42")
        cli = self.env["PLAYTEST_CLI"]
        self.enterContext(mock.patch.dict(os.environ, {"STUB_LOG": self.env["STUB_LOG"]}))
        self.assertTrue(playtest_replay.check(self.dir, cli).startswith("Replay matches: 2 commands"))
        with open(os.path.join(self.dir, "transcript.txt"), "a") as f:
            f.write("=== turn 4 [ok]: rest\n  rest: finished after 9 min\n")
        self.assertIn(
            "Replay differs at turn 4 (`rest`): the play printed `  rest: finished after 9 min`",
            playtest_replay.check(self.dir, cli),
        )


BODY = """\
## Plays
- seed 4, Survive: died on day 2. [artifact](https://example.com)
## Bugs
- `checked` seed 4 turn 12: the fire said 3 h of fuel and went out in 1 h.
- `observed` seed 4 turn 30: `do 3` named a verb the listing had dropped.
## Text or UI that contradicts the sim
None found.
## Legibility
- `checked` seed 4 turn 88: the player thought it starved; the sim says hypothermia.
## Expectation gaps
- `observed` seed 4 turn 41, seed 9 turn 12 (2 plays): drying boots by the fire.
## Quality of life
- `taste` seed 4 turn 7 (1 play only): the verb list is long.
## Measurable proxies
| Play | ... |
## Fun verdict
- `taste` seed 4: the first night pulled it forward.
"""


class Issue(unittest.TestCase):
    def test_the_fallback_body_passes_the_check_and_lists_the_plays(self):
        with tempfile.TemporaryDirectory() as d:
            os.makedirs(f"{d}/playtest-play-1")
            for name, text in [("transcript.txt", TRANSCRIPT), ("seed", "40"), ("goal", "Survive"), ("ended", "died")]:
                with open(f"{d}/playtest-play-1/{name}", "w") as f:
                    f.write(text)
            with open(f"{d}/artifacts.txt", "w") as f:
                f.write("playtest-play-1: https://example.com/a/1\n")
            body = playtest_issue.fallback(d, "plan usage at or above 0.8")
        self.assertEqual(playtest_issue.problems(body), [])
        self.assertIn("- seed 40, Survive: died, 0.9 days ([artifact](https://example.com/a/1))", body)
        self.assertIn("| seed 40: Survive | died |", body)

    def test_a_good_body_passes(self):
        self.assertEqual(playtest_issue.problems(BODY), [])

    def test_sections_out_of_order_or_missing(self):
        body = BODY.replace("## Legibility", "## Seen").replace("## Bugs", "## Plays again")
        self.assertIn("they should be", playtest_issue.problems(body)[0])

    def test_an_item_without_a_tag_seed_or_turn_or_out_of_order(self):
        body = (
            BODY.replace("- `checked` seed 4 turn 88", "- seed 4 turn 88")
            .replace("seed 4 turn 7", "turn 7")
            .replace("- `observed` seed 4 turn 30", "- `observed` seed 4 turn 30\n- `checked` seed 4 turn 31")
        )
        found = playtest_issue.problems(body)
        self.assertEqual(len(found), 3, found)
        self.assertTrue(any("no confidence tag" in p for p in found))
        self.assertTrue(any("comes after" in p for p in found))
        self.assertTrue(any("no seed and turn" in p for p in found))


if __name__ == "__main__":
    unittest.main()
