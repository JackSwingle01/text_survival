#!/usr/bin/env python3
"""Parentheticals in the rebuild's code comments and the active docs.

Only the rebuild: its code under rebuild/, the root docs, documentation/'s top level and the rebuild's
READMEs. The old game's code and docs, and dated docs, are left alone.

A parenthetical there is nearly always a copy of something that lives elsewhere, and it goes stale
silently when that changes. MESSAGE says which kinds, and what to do instead. Each file may hold
at most its allowance in ALLOWED, a ratchet that only shrinks; a file not listed may hold none.

  parentheticals.py check [PATH...]   fail where a file holds more than its allowance
  parentheticals.py lower [PATH...]   lower each allowance, or those of PATHs, to what its file holds now
  parentheticals.py remaining docs|code   the docs or the code files with an allowance, most first
  parentheticals.py show PATH...      every parenthetical in the files
"""

import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ALLOWED = ".github/parentheticals-allowed.txt"
CODE = re.compile(r"^rebuild/.*\.(cs|js|mjs)$")
SKIP = re.compile(r"(^|/)(obj|bin|node_modules)/")
ROOT_DOCS = {"AGENTS.md", "CLAUDE.md", "README.md", "GLOSSARY.md", "principles.md", "principles-code.md"}
DOCS = re.compile(r"^documentation/[^/]+\.md$|^rebuild/(.*/)?README\.md$")

MESSAGE = """\
A parenthetical in a comment or an active doc is nearly always a copy of something that lives
elsewhere: members of a set that will grow, a value a constant holds, a name or number from another
file, a measurement, or an answer to a review point. Each goes stale silently when its source changes.

Don't move it out of the parentheses into a colon, a dash or a new sentence: that keeps the aside.
Ask what it was doing for its reader. Some asides carry a signal that deleting would erase:
- It says what a name means: the name is wrong. Rename the thing so the name says it.
- It justifies or excuses the code, such as a guard, a special case or a magic number: that is a
  smell. Fix the cause, or where that changes behaviour, leave the code and record the smell where
  open work goes.
- It qualifies the sentence: the sentence was not quite true. Rewrite it so it is.
The rest are copies, and the copy goes:
- Examples of an open set: delete them, or name the one place that lists them.
- A number or name the code or another file holds: delete it, and keep only the why.
- An answer to a review point, or how the code came to be: put it in the commit message.
- A rules doc states the rule and names where its cases live, never a catalogue of them.
- A real why with no other home, such as a source or a physical reason: write it as plain prose.
See principles-code.md, "Self-documenting"."""


def in_scope(path):
    if SKIP.search(path):
        return False
    return bool(CODE.match(path) or DOCS.match(path) or path in ROOT_DOCS)


def scope():
    listed = subprocess.run(
        ["git", "ls-files", "--cached", "--others", "--exclude-standard"],
        cwd=ROOT,
        capture_output=True,
        text=True,
        check=True,
    ).stdout.splitlines()
    return sorted(p for p in listed if in_scope(p) and (ROOT / p).is_file())


def opens(text):
    """Where text opens a parenthetical: a "(" outside code spans that follows no name, call or link."""
    found, tick = [], False
    for i, c in enumerate(text):
        if c == "`":
            tick = not tick
        elif c == "(" and not tick:
            before = text[i - 1] if i else " "
            if not (before.isalnum() or before in "_]$.>'\"`!?"):
                found.append(i)
    return found


# The characters after which a JavaScript "/" opens a regex rather than dividing.
REGEX_AFTER = "(,=:[!&|?{};+-*%<>~^"


def skip_regex(source, i):
    """The index just past the JavaScript regex literal whose opening slash is at i, its flags included."""
    n, k, cls = len(source), i + 1, False
    while k < n and source[k] != "\n":
        if source[k] == "\\":
            k += 1
        elif source[k] == "[":
            cls = True
        elif source[k] == "]":
            cls = False
        elif source[k] == "/" and not cls:
            k += 1
            while k < n and source[k].isalpha():
                k += 1
            return k
        k += 1
    return k


def skip_template(source, i):
    """The index just past the JavaScript template literal whose opening backtick is at i, nested
    templates and strings inside its ${} included."""
    n, k = len(source), i + 1
    while k < n:
        c = source[k]
        if c == "\\":
            k += 2
            continue
        if c == "`":
            return k + 1
        if source[k : k + 2] == "${":
            k, depth, last = k + 2, 1, "{"
            while k < n and depth:
                c = source[k]
                if c == "`":
                    k, last = skip_template(source, k), c
                    continue
                if c == "/" and last in REGEX_AFTER:
                    k, last = skip_regex(source, k), c
                    continue
                if c in "'\"":
                    k += 1
                    while k < n and source[k] not in (c, "\n"):
                        k += 2 if source[k] == "\\" else 1
                elif c == "{":
                    depth += 1
                elif c == "}":
                    depth -= 1
                if not c.isspace():
                    last = c
                k += 1
            continue
        k += 1
    return n


def comment_lines(source, js):
    """(line number, text) of each comment in C# or JavaScript source, skipping strings and regexes."""
    out, i, line, n = [], 0, 1, len(source)
    last = ""  # the last significant character outside comments and strings, to tell a regex from a division

    def emit(start, end, first_line):
        for k, part in enumerate(source[start:end].split("\n")):
            out.append((first_line + k, part))

    while i < n:
        c = source[i]
        two = source[i : i + 2]
        if c == "\n":
            line += 1
            i += 1
        elif two == "//":
            end = source.find("\n", i)
            end = n if end < 0 else end
            emit(i + 2, end, line)
            i = end
        elif two == "/*":
            end = source.find("*/", i + 2)
            end = n if end < 0 else end
            emit(i + 2, end, line)
            line += source.count("\n", i, end)
            i = end + 2
        elif js and c == "`":
            end = skip_template(source, i)
            line += source.count("\n", i, end)
            i = end
            last = "`"
        elif (
            c in "\"'`"
            or (not js and c == "@" and source[i + 1 : i + 2] == '"')
            or (not js and c == "$" and source[i + 1 : i + 2] in ('"', "@"))
        ):
            j = i
            while source[j] in "$@":
                j += 1
            quote = source[j]
            if not js and source[j : j + 3] == '"""':
                k = j
                while k < n and source[k] == '"':
                    k += 1
                fence = source[j:k]
                end = source.find(fence, k)
                end = n if end < 0 else end + len(fence)
            else:
                verbatim = not js and "@" in source[i:j]
                k = j + 1
                while k < n and source[k] != quote:
                    if source[k] == "\\" and not verbatim:
                        k += 1
                    elif verbatim and source[k : k + 2] == '""':
                        k += 1
                    elif source[k] == "\n" and quote != "`" and not verbatim:
                        break
                    k += 1
                end = min(n, k + 1)
            line += source.count("\n", i, end)
            i = end
            last = quote
        elif js and c == "/" and (last == "" or last in REGEX_AFTER):
            i = skip_regex(source, i)
            last = "/"
        else:
            if not c.isspace():
                last = c
            i += 1
    return out


def doc_lines(text):
    """(line number, text) of a Markdown doc's prose: fenced code blocks left out."""
    out, fenced = [], False
    for number, line in enumerate(text.split("\n"), 1):
        if line.lstrip().startswith("```"):
            fenced = not fenced
        elif not fenced:
            out.append((number, line))
    return out


def findings(path):
    text = (ROOT / path).read_text(encoding="utf-8", errors="replace")
    lines = doc_lines(text) if path.endswith(".md") else comment_lines(text, js=not path.endswith(".cs"))
    return [(number, line.strip()) for number, line in lines for _ in opens(line)]


def read_allowed():
    allowed = {}
    for row in (ROOT / ALLOWED).read_text(encoding="utf-8").splitlines():
        if row.strip() and not row.startswith("#"):
            count, path = row.split(None, 1)
            allowed[path.strip()] = int(count)
    return allowed


def write_allowed(allowed):
    head = [row for row in (ROOT / ALLOWED).read_text(encoding="utf-8").splitlines() if row.startswith("#")]
    rows = [f"{count} {path}" for path, count in sorted(allowed.items()) if count > 0]
    (ROOT / ALLOWED).write_text("\n".join(head + rows) + "\n", encoding="utf-8")


def check(paths):
    allowed = read_allowed()
    over = []
    for path in paths:
        found = findings(path)
        if len(found) > allowed.get(path, 0):
            over.append((path, found, allowed.get(path, 0)))
    for path, found, limit in over:
        print(f"{path}: {len(found)} parentheticals, allowed {limit}")
        for number, line in dict(found).items():
            print(f"  {path}:{number}: {line}")
    if over:
        print()
        print(MESSAGE)
        print()
        print(f"Allowances are in {ALLOWED}; they only go down. A moved file takes its entry with it.")
    return 1 if over else 0


def lower(paths):
    allowed = read_allowed()
    lowered = {
        path: count
        if paths and path not in paths
        else min(count, len(findings(path)))
        if (ROOT / path).is_file()
        else 0
        for path, count in allowed.items()
    }
    if lowered != allowed:
        write_allowed(lowered)
        for path in sorted(allowed):
            if lowered[path] != allowed[path]:
                print(f"{ALLOWED}: {path} {allowed[path]} -> {lowered[path]}")
    return 0


def remaining(kind):
    allowed = read_allowed()
    for path in sorted(allowed, key=lambda p: (-allowed[p], p)):
        if path.endswith(".md") == (kind == "docs"):
            print(path)
    return 0


def main(args):
    if args[:1] == ["check"]:
        paths = [p for p in args[1:] if in_scope(p) and (ROOT / p).is_file()] if args[1:] else scope()
        return check(paths)
    if args[:1] == ["lower"]:
        return lower(set(args[1:]))
    if args[:1] == ["remaining"] and args[1:] in (["docs"], ["code"]):
        return remaining(args[1])
    if args[:1] == ["show"] and args[1:]:
        for path in args[1:]:
            for number, line in dict(findings(path)).items():
                print(f"{path}:{number}: {line}")
        return 0
    sys.exit(__doc__)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
