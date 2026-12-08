#!/usr/bin/env python3
"""The dates on the docs in documentation/.

Every doc is named yyyy-mm-dd-name.ext (the day it was written), except the evergreen ones at the
folder's top level (EVERGREEN). Every Markdown or text doc, evergreen or not, opens with the line
"Last modified: yyyy-mm-dd": the day of the last commit that changed it, read from git, following
renames. Two kinds of change don't count: a commit whose message has the line "Doc-dates: skip" (a
mechanical move, or links rewritten after one), and a change to that line or to blank lines alone.
An uncommitted change counts as today.

  doc_dates.py check [PATH...]               names and the opening line are well formed (CI)
  doc_dates.py fix [--since REF] [PATH...]   set each opening line from git: every doc, those changed
                                             since REF, or only the PATHs named
"""

import datetime
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DOCS = "documentation"
EVERGREEN = {
    "clean-room-architecture.md",
    "porting.md",
    "ratchets.md",
    "save-format.md",
    "ui-rules.md",
    "verification.md",
}
FOLDERS = {"decisions", "specs", "old", "rebuild", "review"}
DATED = re.compile(r"^\d{4}-\d{2}-\d{2}-")
HEADER = re.compile(r"^Last modified: \d{4}-\d{2}-\d{2}$")
SKIP = "Doc-dates: skip"
WITH_HEADER = {".md", ".txt"}


def git(*args):
    return subprocess.run(["git", *args], cwd=ROOT, capture_output=True, text=True, check=True).stdout


def docs(only=None):
    listed = git("ls-files", "--cached", "--others", "--exclude-standard", "--", DOCS).splitlines()
    return sorted(p for p in listed if (ROOT / p).is_file() and (not only or p in only))


def name_problem(path):
    parts = path.split("/")[1:]
    if len(parts) == 1:
        if parts[0] in EVERGREEN:
            return None
        return (
            "not evergreen: date it (yyyy-mm-dd-name) and move it into old/, rebuild/ or review/, "
            "or add it to EVERGREEN in .github/scripts/doc_dates.py once Jack approves"
        )
    if parts[0] not in FOLDERS:
        return f"documentation/{parts[0]}/ is not one of {', '.join(sorted(FOLDERS))}"
    if not DATED.match(parts[1]):
        return "not dated: name it yyyy-mm-dd-name, the day it was written"
    return None


def counts(diff_lines):
    for line in diff_lines:
        if line[:1] not in "+-" or line.startswith(("+++", "---")):
            continue
        text = line[1:].strip()
        if text and not HEADER.match(text):
            return True
    return False


def last_changed(path):
    try:
        git("cat-file", "-e", f"HEAD:{path}")
        in_head = True
    except subprocess.CalledProcessError:
        in_head = False
    if not in_head or counts(git("diff", "HEAD", "-U0", "--", path).splitlines()):
        return datetime.date.today().isoformat()
    log = git("log", "--follow", "-M", "-p", "-U0", "--format=%x1e%cs%x1f%B%x1f", "--", path)
    for chunk in log.split("\x1e")[1:]:
        date, body, patch = chunk.split("\x1f", 2)
        if SKIP in body:
            continue
        if counts(patch.splitlines()):
            return date
    return None


def with_header(text, date):
    lines = text.split("\n")
    if lines and HEADER.match(lines[0]):
        lines = lines[1:]
        if lines and not lines[0].strip():
            lines = lines[1:]
    return f"Last modified: {date}\n\n" + "\n".join(lines)


def check(only=None):
    problems = []
    for path in docs(only):
        problem = name_problem(path)
        if problem:
            problems.append(f"{path}: {problem}")
        if Path(path).suffix in WITH_HEADER:
            first = (ROOT / path).read_text(encoding="utf-8").split("\n", 1)[0]
            if not HEADER.match(first):
                problems.append(f"{path}: the first line is not 'Last modified: yyyy-mm-dd'")
    for p in problems:
        print(f"::error::{p}")
    if problems:
        print("Fix the opening lines with: python3 .github/scripts/doc_dates.py fix")
    return 1 if problems else 0


def fix(since=None, only=None):
    paths = docs(only)
    if since:
        changed = set(git("diff", "--name-only", f"{since}...HEAD").splitlines())
        changed |= set(git("diff", "--name-only", "HEAD").splitlines())
        changed |= set(git("ls-files", "--others", "--exclude-standard", "--", DOCS).splitlines())
        paths = [p for p in paths if p in changed]
    for path in paths:
        if Path(path).suffix not in WITH_HEADER:
            continue
        date = last_changed(path)
        if not date:
            continue
        file = ROOT / path
        text = file.read_text(encoding="utf-8")
        new = with_header(text, date)
        if new != text:
            file.write_text(new, encoding="utf-8")
            print(f"{path}: Last modified: {date}")
    return 0


if __name__ == "__main__":
    args = sys.argv[1:]
    if args[:1] == ["check"]:
        sys.exit(check(set(args[1:])))
    if args[:1] == ["fix"]:
        since = None
        if args[1:2] == ["--since"]:
            if len(args) < 3:
                sys.exit(__doc__)
            since, args = args[2], args[2:]
        sys.exit(fix(since, set(args[1:])))
    sys.exit(__doc__)
