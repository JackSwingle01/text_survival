#!/usr/bin/env python3
"""Comment hygiene in the Sim's C#: comments say why the design is what it is, and stay few.

Two rules, for every .cs file under rebuild/Sim (principles-code.md, "Self-documenting"):
- No comment records history: what the old game or an earlier version of the code did, which seed
  showed a bug, which review round changed it. History goes stale the moment the code changes; it
  belongs in commits and decision records. HISTORY names each kind.
- Comment lines stay at or under LIMIT of a file's non-blank lines, or ALWAYS_ALLOWED lines whatever the
  share. A line holding any comment text counts as a comment line. A file over the limit today is held
  at its share in ALLOWED, in whole percent, a ratchet that only goes down.

Run by ./run lint, so the pre-commit hook catches a file over the limit when it is committed, not when
the test suite runs.

  comment_hygiene.py check [PATH...]   fail on history, or a file over its limit
  comment_hygiene.py lower [PATH...]   lower each ceiling, or those of PATHs, to its file's share now,
                                       and drop files under the limit or gone
  comment_hygiene.py remaining         the files with a ceiling, highest share first
"""

import math
import re
import subprocess
import sys
from pathlib import Path

from parentheticals import comment_lines

ROOT = Path(__file__).resolve().parents[2]
ALLOWED = ".github/comment-share-allowed.txt"
SIM = re.compile(r"^rebuild/Sim/(?!(.*/)?(obj|bin)/).*\.cs$")
LIMIT_PCT = 10
ALWAYS_ALLOWED = 3

MAKE_ROOM = (
    "make room by deleting comments that restate the code, narrate it or record history "
    '(principles-code.md, "Self-documenting"), and keep every why the code can\'t show'
)

# History, not design. Each pattern is matched against one line of comment text.
HISTORY = [
    ("a seed number", re.compile(r"\bseeds? \d", re.I)),
    ("the old game", re.compile(r"\bold game\b", re.I)),
    ("an 'old:' note", re.compile(r"\bold\s*[:(]", re.I)),
    ("a name from the old code", re.compile(r"\b[Oo]ld [A-Z][a-z]+[A-Z]\w*")),
    ("this rebuild", re.compile(r"\bthis rebuild\b", re.I)),
    ("a port note", re.compile(r"\b(port of|not ported|kept as ported)\b", re.I)),
    (
        "'was ... before'",
        re.compile(
            r"\bwas\b[^.;]*\bbefore\b\s*[,(]|\bwas\b[^.;]*\bbefore (the|this) (rebuild|review|change|fix)\b", re.I
        ),
    ),
    ("'before,'", re.compile(r"\b[Bb]efore,")),
    (
        "a review, round, stage, phase or step number",
        re.compile(r"\b(review|round|stage|phase|step|roadmap) [A-Z]?\d", re.I),
    ),
    ("a review", re.compile(r"\b(body review|review round|species round)\b", re.I)),
    ("a plan decision", re.compile(r"\bplan decision\b", re.I)),
    ("a date", re.compile(r"\b20\d\d-\d\d-\d\d\b(?!-[a-z])")),
    ("'decided' and a date", re.compile(r"\bdecided \d", re.I)),
    ("a fixed bug", re.compile(r"\(fixed\)|\bbug, fixed\b|\(bug\b", re.I)),
    ("'used to'", re.compile(r"\bused to\b", re.I)),
    ("'previously'", re.compile(r"\bpreviously\b", re.I)),
    ("parity with the old code", re.compile(r"\bparity\b", re.I)),
]

# "is used to", "get used to": the phrase means accustomed, not history.
ACCUSTOMED = re.compile(r"\b(is|are|be|been|get|got) $", re.I)


def in_scope(path):
    return bool(SIM.match(path))


def scope():
    listed = subprocess.run(
        ["git", "ls-files", "--cached", "--others", "--exclude-standard", "rebuild/Sim"],
        cwd=ROOT,
        capture_output=True,
        text=True,
        check=True,
    ).stdout.splitlines()
    return sorted(p for p in listed if in_scope(p) and (ROOT / p).is_file())


def history(source):
    """(line number, kind, source line) of each comment that records history."""
    lines = source.split("\n")
    found = []
    for number, text in comment_lines(source, js=False):
        for kind, pattern in HISTORY:
            for m in pattern.finditer(text):
                if kind == "'used to'" and ACCUSTOMED.search(text[: m.start()]):
                    continue
                found.append((number, kind, lines[number - 1].strip()))
    return found


def share(source):
    """(comment lines, non-blank lines, whole percent rounded up, whether the file is within the limit)."""
    lines = source.split("\n")
    comments = len({n for n, _ in comment_lines(source, js=False) if lines[n - 1].strip()})
    non_blank = sum(1 for line in lines if line.strip())
    pct = math.ceil(comments * 100 / non_blank - 1e-9) if non_blank else 0
    within = comments * 100 <= LIMIT_PCT * non_blank or comments <= ALWAYS_ALLOWED
    return comments, non_blank, pct, within


def read(path):
    return (ROOT / path).read_text(encoding="utf-8", errors="replace")


def read_allowed():
    allowed = {}
    for row in (ROOT / ALLOWED).read_text(encoding="utf-8").splitlines():
        if row.strip() and not row.startswith("#"):
            pct, path = row.split(None, 1)
            allowed[path.strip()] = int(pct)
    return allowed


def write_allowed(allowed):
    head = [row for row in (ROOT / ALLOWED).read_text(encoding="utf-8").splitlines() if row.startswith("#")]
    rows = [f"{pct} {path}" for path, pct in sorted(allowed.items())]
    (ROOT / ALLOWED).write_text("\n".join(head + rows) + "\n", encoding="utf-8")


def problems(paths, whole_tree):
    allowed = read_allowed()
    out = []
    for path in paths:
        source = read(path)
        for number, kind, line in history(source):
            out.append(f"{path}:{number}: {kind}: {line}")
        comments, _, pct, within = share(source)
        ceiling = allowed.get(path)
        if ceiling is None:
            if not within:
                out.append(
                    f"{path} is at {pct}% ({comments} comment lines), over the {LIMIT_PCT}% limit "
                    f"(comment lines / non-blank lines; {ALWAYS_ALLOWED} lines are always allowed): {MAKE_ROOM}"
                )
        elif within:
            out.append(f"{path} is at {pct}%, under the limit: take it off {ALLOWED}, or run ./run lint --fix")
        elif pct > ceiling:
            out.append(f"{path} is at {pct}%, above its ceiling of {ceiling}% in {ALLOWED}: {MAKE_ROOM}")
    if whole_tree:
        for gone in sorted(p for p in allowed if not (ROOT / p).is_file()):
            out.append(f"{gone} no longer exists: take it off {ALLOWED}, or run ./run lint --fix")
    return out


def check(paths):
    found = problems(paths or scope(), whole_tree=not paths)
    for line in found:
        print(line)
    if found:
        print(
            "\nComments say why, never history, and stay few. A moved file takes its ceiling with it. "
            'See principles-code.md, "Self-documenting".'
        )
    return 1 if found else 0


def lower(paths):
    allowed = read_allowed()
    lowered = {}
    for path, ceiling in allowed.items():
        if paths and path not in paths:
            lowered[path] = ceiling
        elif (ROOT / path).is_file():
            _, _, pct, within = share(read(path))
            if not within:
                lowered[path] = min(ceiling, pct)
    if lowered != allowed:
        write_allowed(lowered)
        for path in sorted(allowed):
            if lowered.get(path) != allowed[path]:
                print(f"{ALLOWED}: {path} {allowed[path]} -> {lowered.get(path, 'off')}")
    return 0


def remaining():
    allowed = read_allowed()
    for path in sorted(allowed, key=lambda p: (-allowed[p], p)):
        print(path)
    return 0


def main(args):
    paths = [p for p in args[1:] if in_scope(p) and (ROOT / p).is_file()]
    if args[:1] == ["check"]:
        return 0 if args[1:] and not paths else check(paths)
    if args[:1] == ["lower"]:
        return lower(set(args[1:]))
    if args == ["remaining"]:
        return remaining()
    sys.exit(__doc__)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
