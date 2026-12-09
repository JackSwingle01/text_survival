#!/usr/bin/env python3
"""The playtest issue's body (playtest.yml):

  playtest_issue.py BODY_FILE
  playtest_issue.py fallback PLAYS_DIR REASON

The first checks a body before it is filed. The second prints the body a run files when the write-up
wrote none (REASON says why): the plays, the measurable proxies, and every other section saying it was
not written, so a run still files its one issue.

The check prints what is wrong, one line each, and exits 1; prints nothing and exits 0 when the body has:
- the eight sections, as `## ` headings named as in SECTIONS, each once and in that order;
- in each finding section, every item (a top-level `- ` bullet) tagged `checked`, `observed` or
  `taste` (in backticks), checked items before observed before taste, and the finding sections' items
  naming their seed and turn (`seed N`, `turn T`) so they replay. A section with no items says so in a line of its own.
"""

import glob
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.realpath(__file__)))
import playtest_metrics as pm  # noqa: E402

SECTIONS = [
    "Plays",
    "Bugs",
    "Text or UI that contradicts the sim",
    "Legibility",
    "Expectation gaps",
    "Quality of life",
    "Measurable proxies",
    "Fun verdict",
]
TAGGED = {
    "Bugs",
    "Text or UI that contradicts the sim",
    "Legibility",
    "Expectation gaps",
    "Quality of life",
    "Fun verdict",
}
REPLAYED = TAGGED - {"Fun verdict"}
TAGS = ["checked", "observed", "taste"]
TAG = re.compile(r"`(checked|observed|taste)`")


def sections(body):
    """The body's `## ` sections in order, as (name, lines)."""
    found = []
    for line in body.splitlines():
        if line.startswith("## "):
            found.append((line[3:].strip(), []))
        elif found:
            found[-1][1].append(line)
    return found


def problems(body):
    found = sections(body)
    names = [name for name, _ in found]
    out = []
    if names != SECTIONS:
        out.append(f"The sections are {names}; they should be {SECTIONS}, in that order.")
    for name, lines in found:
        if name not in TAGGED:
            continue
        last = 0
        for item in (line for line in lines if line.startswith("- ")):
            tag = TAG.search(item)
            if not tag:
                out.append(f"{name}: an item has no confidence tag: {item[:80]}")
                continue
            rank = TAGS.index(tag.group(1))
            if rank < last:
                out.append(f"{name}: `{tag.group(1)}` comes after `{TAGS[last]}`: {item[:80]}")
            last = max(last, rank)
            if name in REPLAYED and not (re.search(r"\bseeds? \d", item) and re.search(r"\bturns? \d", item)):
                out.append(f"{name}: an item names no seed and turn: {item[:80]}")
    return out


def fallback(plays_dir, reason):
    links = dict(
        line.split(": ", 1) for line in pm.read(os.path.join(plays_dir, "artifacts.txt")).splitlines() if ": " in line
    )
    played = sorted(
        d for d in glob.glob(os.path.join(plays_dir, "playtest-play-*")) if pm.read(os.path.join(d, "transcript.txt"))
    )
    plays = []
    for d in played:
        m = pm.measure(pm.parse(pm.read(os.path.join(d, "transcript.txt"))))
        link = links.get(os.path.basename(d))
        plays.append(
            f"- seed {pm.read(os.path.join(d, 'seed'), '?')}, {pm.read(os.path.join(d, 'goal'), '?')}: "
            f"{pm.read(os.path.join(d, 'ended'), '?')}, {m['days_survived']:.1f} days"
            + (f" ([artifact]({link}))" if link else "")
        )
    sections = {"Plays": plays, "Measurable proxies": [pm.table(played)]}
    out = [f"> The write-up did not run: {reason}. The plays are in the run's artifacts.", ""]
    for name in SECTIONS:
        out += [f"## {name}", *sections.get(name, ["Not written: the write-up did not run."]), ""]
    return "\n".join(out)


if __name__ == "__main__":
    a = sys.argv[1:]
    if len(a) == 3 and a[0] == "fallback":
        print(fallback(a[1], a[2]))
    elif len(a) == 1:
        with open(a[0]) as f:
            found = problems(f.read())
        print("\n".join(found))
        sys.exit(1 if found else 0)
    else:
        sys.exit(__doc__)
