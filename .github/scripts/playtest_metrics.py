#!/usr/bin/env python3
"""A playtest's transcript, and the measurable proxies read from it (playtest.yml):

  playtest_metrics.py PLAY_DIR...

Each PLAY_DIR holds what one play left: `transcript.txt` (written by playtest_play.py), `seed`,
`goal` and `ended`. Prints one markdown table, a row per play and one over all plays.

The transcript is every turn, each opened by a header line and followed by what the game printed:

  === turn 3 [ok]: do Forage for fuel

The status is `ok` (the game ran it), `error` (the game refused the command itself), `blocked` (the
`play` wrapper refused it: save, load, --dev...) or `crash` (the game stopped). Turn 0 is the opening.

How each proxy is read:
- An action is a turn that runs game time: `do`, `wait` or `sleep`. `verbs`, `status`, `help`, `inv`,
  `body` and `map` only look, and are no verb. An action's verb is the label on the job's result line
  (`  Forage for fuel: finished after 30 min`), so `do 3` counts under its label; refused actions use
  no verb.
- Game minutes come from the status clock (`time: day D HH:MM`): a turn's minutes are the clock after
  it less the clock before. A turn's game day is the day it started on.
- Idle is game time in a `wait` or `sleep` the player chose: a turn where the body took over
  (`your body takes over`) is forced, and not idle. A stretch is consecutive idle turns, looks between
  them not breaking it.
- Refused: the game said no, as an `error` turn or a `refused:` result. Retried: the next command that
  is not a look differs from the refused one but shares a word with it (`do`, `try` and numbers aside):
  the player asked again in other words.
"""

import collections
import os
import re
import sys

HEADER = re.compile(r"^=== turn (\d+) \[(ok|error|blocked|crash)\]: (.*)$")
CLOCK = re.compile(r"^time: day (\d+) (\d\d):(\d\d)")
RESULT = re.compile(r"^  ([^\[\]():]+): (refused: |\w+ after \d+ min)")
REFUSED = re.compile(r"^  [^\[\]():]+: refused: ")
LOOKS = {"verbs", "status", "help", "inv", "body", "map"}
IDLE = {"wait", "sleep"}
FORCED = "your body takes over"


def header(turn, status, command):
    return f"=== turn {turn} [{status}]: {command}"


def without_try(words):
    """A command's words with any leading `try` taken off: `try` only stops a refusal ending the script."""
    while words and words[0].lower() == "try":
        words = words[1:]
    return words


class Turn:
    def __init__(self, number, status, command, lines):
        self.number, self.status, self.command, self.lines = number, status, command, lines
        self.before_minute = self.after_minute = None  # set by parse

    @property
    def words(self):
        return without_try(self.command.split())

    @property
    def is_look(self):
        return bool(self.words) and self.words[0].lower() in LOOKS

    @property
    def is_action(self):
        return self.status == "ok" and bool(self.words) and self.words[0].lower() in ("do", "wait", "sleep")

    @property
    def refused(self):
        return self.status == "error" or any(REFUSED.match(line) for line in self.lines)

    @property
    def verb(self):
        """The action's verb, lower case; None for a look, or an action refused."""
        if not self.is_action or self.refused:
            return None
        first = self.words[0].lower()
        if first in IDLE:
            return first
        for line in self.lines:
            m = RESULT.match(line)
            if m and m.group(1) != "Asleep":
                return m.group(1).strip().lower()
        words = self.words[1:]
        while words and words[-1].isdigit():
            words = words[:-1]
        return " ".join(words).lower() or None

    @property
    def idle(self):
        return self.verb in IDLE and not any(FORCED in line for line in self.lines)

    @property
    def minutes(self):
        return self.after_minute - self.before_minute

    @property
    def day(self):
        return self.before_minute // 1440


def parse(text):
    """The transcript's turns, in order, each with the game clock before and after it."""
    turns = []
    for line in text.splitlines():
        m = HEADER.match(line)
        if m:
            turns.append(Turn(int(m.group(1)), m.group(2), m.group(3), []))
        elif turns:
            turns[-1].lines.append(line)
    clock = None
    for t in turns:
        t.before_minute = clock
        for line in t.lines:
            m = CLOCK.match(line)
            if m:
                clock = int(m.group(1)) * 1440 + int(m.group(2)) * 60 + int(m.group(3))
        t.after_minute = clock
        if t.before_minute is None:
            t.before_minute = clock
    return turns


def content_words(command):
    return {w for w in command.lower().split() if w not in ("do", "try") and not w.isdigit()}


def most_repeated(tokens, shortest=3, longest=6):
    """The sequence of `shortest` to `longest` commands seen most often (twice at least), longer
    winning ties, as (sequence, count); None when no sequence comes twice."""
    best = None
    for n in range(shortest, longest + 1):
        counts = collections.Counter(tuple(tokens[i : i + n]) for i in range(len(tokens) - n + 1))
        for seq, count in counts.items():
            if count >= 2 and (best is None or (count, n) > (best[1], len(best[0]))):
                best = (seq, count)
    return best


def measure(turns):
    """The proxies of one play's turns."""
    played = [t for t in turns if t.number > 0]
    actions = [t for t in played if t.verb]
    per_day = collections.defaultdict(set)
    for t in actions:
        per_day[t.day].add(t.verb)
    counts = collections.Counter(t.verb for t in actions)

    idle = longest = stretch = 0
    for t in played:
        if t.idle:
            idle += t.minutes
            stretch += t.minutes
            longest = max(longest, stretch)
        elif t.is_action or t.status == "crash":
            stretch = 0

    refused = [i for i, t in enumerate(played) if t.refused]
    retried = 0
    for i in refused:
        later = [t for t in played[i + 1 :] if t.status != "blocked" and not t.is_look]
        if later:
            nxt, old = later[0], played[i]
            if nxt.command.strip().lower() != old.command.strip().lower() and content_words(
                nxt.command
            ) & content_words(old.command):
                retried += 1

    tokens = [t.verb or (t.words[0].lower() if t.words else "") for t in played if t.status != "blocked"]
    clocks = [t.after_minute for t in turns if t.after_minute is not None]
    elapsed = clocks[-1] - clocks[0] if clocks else 0
    return {
        "commands": len(played),
        "verbs_per_day": [len(per_day[d]) for d in sorted(per_day)],
        "verbs": set(counts),
        "counts": counts,
        "repeated": most_repeated(tokens),
        "idle_minutes": idle,
        "longest_idle_minutes": longest,
        "elapsed_minutes": elapsed,
        "refused": len(refused),
        "retried": retried,
        "crashes": sum(t.status == "crash" for t in played),
        "days_survived": elapsed / 1440,
    }


def share(part, whole):
    return f"{100 * part / whole:.0f}%" if whole else "-"


def hours(minutes):
    return f"{minutes / 60:.1f} h"


def top(counts):
    if not counts:
        return "-"
    verb, n = counts.most_common(1)[0]
    return f"{verb} ({share(n, sum(counts.values()))})"


def sequence(repeated):
    return f"{' → '.join(repeated[0])} (×{repeated[1]})" if repeated else "-"


def row(name, m, ended):
    per_day = ", ".join(map(str, m["verbs_per_day"])) or "-"
    return (
        f"| {name} | {ended} | {m['days_survived']:.1f} | {m['commands']} | {per_day} | {len(m['verbs'])} | "
        f"{top(m['counts'])} | {sequence(m['repeated'])} | {share(m['idle_minutes'], m['elapsed_minutes'])} "
        f"(longest {hours(m['longest_idle_minutes'])}) | {m['refused']} ({m['retried']} retried) | {m['crashes']} |"
    )


def combine(ms):
    counts = sum((m["counts"] for m in ms), collections.Counter())
    repeats = [m["repeated"] for m in ms if m["repeated"]]
    return {
        "commands": sum(m["commands"] for m in ms),
        "verbs_per_day": [n for m in ms for n in m["verbs_per_day"]],
        "verbs": set(counts),
        "counts": counts,
        "repeated": max(repeats, key=lambda r: (r[1], len(r[0])), default=None),
        "idle_minutes": sum(m["idle_minutes"] for m in ms),
        "longest_idle_minutes": max((m["longest_idle_minutes"] for m in ms), default=0),
        "elapsed_minutes": sum(m["elapsed_minutes"] for m in ms),
        "refused": sum(m["refused"] for m in ms),
        "retried": sum(m["retried"] for m in ms),
        "crashes": sum(m["crashes"] for m in ms),
        "days_survived": sum(m["days_survived"] for m in ms),
    }


def read(path, default=""):
    try:
        with open(path) as f:
            return f.read().strip()
    except OSError:
        return default


def table(play_dirs):
    lines = [
        "| Play | Ended | Days | Commands | Distinct verbs a day | Distinct verbs | Top verb (share of actions) "
        "| Most repeated sequence | Idle share of game time | Refused | Crashes |",
        "|---|---|---|---|---|---|---|---|---|---|---|",
    ]
    ms = []
    for d in play_dirs:
        m = measure(parse(read(os.path.join(d, "transcript.txt"))))
        ms.append(m)
        name = f"seed {read(os.path.join(d, 'seed'), '?')}: {read(os.path.join(d, 'goal'), '?')}"
        lines.append(row(name, m, read(os.path.join(d, "ended"), "?")))
    if len(ms) > 1:
        lines.append(row("**All plays**", combine(ms), "-"))
    return "\n".join(lines)


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    print(table(sys.argv[1:]))
