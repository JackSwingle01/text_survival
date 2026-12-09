#!/usr/bin/env python3
"""Replays a playtest from its seed and commands (playtest.yml):

  playtest_replay.py check PLAY_DIR CLI
      Runs the CLI once on the play's seed and commands.txt and compares each command's output with
      the transcript's. Prints a markdown line: the replay matches, or the first turn that differs,
      what the play printed and what the replay did. A difference is a bug in the `play` wrapper (or a
      game that does not replay), for the write-up to report.

  playtest_replay.py dev PLAY_DIR CLI TURN [COMMAND...]
      Replays the commands the game ran up to and including TURN under --dev, then the COMMANDs
      (e.g. report, look), and prints it all: the --dev event records with the play's own lines. For
      the write-up to check a note or a death against the sim.

PLAY_DIR holds `seed`, `commands.txt` and `transcript.txt` (see playtest_play.py).
"""

import itertools
import os
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.realpath(__file__)))
from playtest_metrics import parse  # noqa: E402


def run(cli, seed, commands, dev=False):
    """The CLI's output for the commands, one process, as the lines before the first echo and one
    list of lines per command echoed."""
    args = [cli, *(["--dev"] if dev else []), "--seed", seed]
    out = subprocess.run(
        args, input="".join(c + "\n" for c in commands), capture_output=True, text=True, timeout=1800
    ).stdout
    blocks, current = [], []
    pending = list(commands)
    for line in out.splitlines():
        if pending and line == f"> {pending[0]}":
            blocks.append(current)
            current = []
            pending.pop(0)
        else:
            current.append(line)
    blocks.append(current)
    return blocks


def ran(play_dir):
    """The turns the game ran, the opening first."""
    with open(os.path.join(play_dir, "transcript.txt")) as f:
        return [t for t in parse(f.read()) if t.status == "ok"]


def seed(play_dir):
    with open(os.path.join(play_dir, "seed")) as f:
        return f.read().strip()


def check(play_dir, cli):
    turns = ran(play_dir)
    blocks = run(cli, seed(play_dir), [t.command for t in turns[1:]])
    for i, t in enumerate(turns):
        got = blocks[i] if i < len(blocks) else ["(the replay stopped before this command)"]
        if got != t.lines:
            played, replayed = next(
                (a, b) for a, b in itertools.zip_longest(t.lines, got, fillvalue="(nothing)") if a != b
            )
            return (
                f"Replay differs at turn {t.number} (`{t.command}`): the play printed `{played}` where "
                f"the replay printed `{replayed}`."
            )
    return f"Replay matches: {len(turns) - 1} commands from seed {seed(play_dir)} give the same transcript."


def dev(play_dir, cli, turn, extra):
    commands = [t.command for t in ran(play_dir)[1:] if t.number <= turn] + extra
    blocks = run(cli, seed(play_dir), commands, dev=True)
    lines = blocks[0]
    for command, block in zip(commands, blocks[1:], strict=False):
        lines += [f"> {command}", *block]
    return "\n".join(lines)


if __name__ == "__main__":
    a = sys.argv[1:]
    if len(a) == 3 and a[0] == "check":
        print(check(a[1], a[2]))
    elif len(a) >= 4 and a[0] == "dev":
        print(dev(a[1], a[2], int(a[3]), a[4:]))
    else:
        sys.exit(__doc__)
