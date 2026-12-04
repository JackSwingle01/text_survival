#!/usr/bin/env python3
"""Checks a playtest issue's body before it is filed (playtest.yml):

  playtest_issue.py BODY_FILE

Prints what is wrong, one line each, and exits 1; prints nothing and exits 0 when the body has:
- the eight sections, as `## ` headings named as in SECTIONS, each once and in that order;
- in each finding section, every item (a top-level `- ` bullet) tagged `checked`, `observed` or
  `taste` (in backticks), checked items before observed before taste, and the finding sections' items
  naming their seed and turn (`seed N`, `turn T`) so they replay. A section with no items says so in a line of its own.
"""

import re
import sys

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
TAGGED = {"Bugs", "Text or UI that contradicts the sim", "Legibility", "Expectation gaps", "Quality of life",
          "Fun verdict"}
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


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    with open(sys.argv[1]) as f:
        found = problems(f.read())
    print("\n".join(found))
    sys.exit(1 if found else 0)
