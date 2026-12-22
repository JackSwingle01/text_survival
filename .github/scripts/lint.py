#!/usr/bin/env python3
"""Every formatter and lint in the repository, behind one command: ./run lint.

  lint.py                    check everything; change nothing
  lint.py --fix              format what a formatter can, then check everything
  lint.py --fix --staged     the pre-commit hook: format the staged files, stage the result, check them
  lint.py --fix --since REF  CI on a PR: as --fix, with the docs' dates set for the docs changed since REF

Each step formats or checks one kind of file. A step whose tool is missing is skipped with a warning,
except under CI outside the hook, where it fails: the CI job is the gate, and an agent's commit on a
runner without the tool must not be stuck behind it. A staged file with unstaged changes as well is checked but not
formatted, so the hook never stages work you left out.
"""

import os
import shutil
import subprocess
import sys
from collections.abc import Callable
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SCRIPTS = ".github/scripts"
# Ratchet lists a fix step may lower: the hook stages them with the files it formatted.
ALLOWED = (".github/parentheticals-allowed.txt", ".github/comment-share-allowed.txt")
IN_CI = os.environ.get("CI") == "true"


@dataclass
class Step:
    name: str
    tool: object  # one command name, or a tuple of them
    applies: Callable[[str], bool]
    check: Callable[[list | None], list]
    fix: Callable[[list | None], list] | None = None


def dotnet_whitespace(verify):
    def command(files):
        include = ["--include", *files] if files is not None else []
        return [
            "dotnet",
            "format",
            "whitespace",
            ".",
            "--folder",
            *(["--verify-no-changes"] if verify else []),
            *include,
        ]

    return command


def python(*commands):
    def command(files):
        paths = files if files is not None else git("ls-files", "*.py")
        return [[*c, *paths] for c in commands]

    return command


BIOME = str(ROOT / "node_modules" / ".bin" / "biome")


def biome(write):
    def command(files):
        return [
            BIOME,
            "check",
            *(["--write"] if write else []),
            "--no-errors-on-unmatched",
            "--files-ignore-unknown=true",
            *(files if files is not None else ["."]),
        ]

    return command


def is_doc(path):
    return path.startswith("documentation/")


def is_workflow(path):
    return path.startswith(".github/workflows/") and path.endswith((".yml", ".yaml"))


def is_shell(path):
    """A shell script: named .sh, or with no extension and a sh or bash shebang."""
    name = path.rsplit("/", 1)[-1]
    if name.endswith(".sh"):
        return True
    if "." in name:
        return False
    try:
        with open(ROOT / path, "rb") as f:
            first = f.readline(200).decode("utf-8", "replace")
    except OSError:
        return False
    return first.startswith("#!") and bool({"sh", "bash"} & set(first.split("/")[-1].split()))


def shell_files(files):
    return files if files is not None else [p for p in git("ls-files") if (ROOT / p).is_file() and is_shell(p)]


STEPS = [
    Step(
        "C# whitespace",
        "dotnet",
        lambda p: p.endswith(".cs"),
        check=dotnet_whitespace(verify=True),
        fix=dotnet_whitespace(verify=False),
    ),
    Step(
        "JS, JSON and CSS",
        BIOME,
        lambda p: p.endswith((".js", ".mjs", ".json", ".css")),
        check=biome(write=False),
        fix=biome(write=True),
    ),
    Step(
        "Python",
        "ruff",
        lambda p: p.endswith(".py"),
        check=python(["ruff", "format", "--check"], ["ruff", "check"]),
        fix=python(["ruff", "format"], ["ruff", "check", "--fix"]),
    ),
    Step(
        "docs' dates",
        "python3",
        is_doc,
        check=lambda files: ["python3", f"{SCRIPTS}/doc_dates.py", "check", *(files or [])],
        fix=lambda files: ["python3", f"{SCRIPTS}/doc_dates.py", "fix", "--since", SINCE, *(files or [])],
    ),
    Step("workflows", "actionlint", is_workflow, check=lambda files: ["actionlint", "-color", *(files or [])]),
    Step(
        "shell",
        ("shfmt", "shellcheck"),
        is_shell,
        check=lambda files: [["shfmt", "-d", *shell_files(files)], ["shellcheck", *shell_files(files)]],
        fix=lambda files: ["shfmt", "-w", *shell_files(files)],
    ),
    Step(
        "parentheticals",
        "python3",
        lambda p: True,
        check=lambda files: ["python3", f"{SCRIPTS}/parentheticals.py", "check", *(files or [])],
        fix=lambda files: ["python3", f"{SCRIPTS}/parentheticals.py", "lower", *(files or [])],
    ),
    Step(
        "Sim comments",
        "python3",
        lambda p: p.startswith("rebuild/Sim/") and p.endswith(".cs"),
        check=lambda files: ["python3", f"{SCRIPTS}/comment_hygiene.py", "check", *(files or [])],
        fix=lambda files: ["python3", f"{SCRIPTS}/comment_hygiene.py", "lower", *(files or [])],
    ),
]
SINCE = "HEAD"


def git(*args):
    return subprocess.run(["git", *args], cwd=ROOT, capture_output=True, text=True, check=True).stdout.splitlines()


def run(command):
    """A command, or a list of commands run in turn: nonzero when any of them fails."""
    if command and isinstance(command[0], list):
        return max(run(c) for c in command)
    return subprocess.run(command, cwd=ROOT).returncode


def main(args):
    global SINCE
    fix, staged = "--fix" in args, "--staged" in args
    if "--since" in args:
        SINCE = args[args.index("--since") + 1]
    unknown = [a for a in args if a not in ("--fix", "--staged", "--since", SINCE)]
    if unknown or (staged and not fix):
        sys.exit(__doc__)

    files = whole = None
    if staged:
        files = [p for p in git("diff", "--cached", "--name-only", "--diff-filter=ACMR") if (ROOT / p).is_file()]
        partly = set(git("diff", "--name-only"))
        whole = [p for p in files if p not in partly]
        whole += [a for a in ALLOWED if a not in partly and git("ls-files", a)]

    failed = []
    for step in STEPS:
        mine = None if files is None else [p for p in files if step.applies(p)]
        if mine == []:
            continue
        tools = (step.tool,) if isinstance(step.tool, str) else step.tool
        missing = [tool for tool in tools if not shutil.which(tool)]
        if missing:
            print(f"lint: {step.name}: {', '.join(missing)} not installed, so this step did not run")
            if IN_CI and not staged:
                failed.append(step.name)
            continue
        if fix and step.fix:
            to_fix = None if whole is None else [p for p in whole if step.applies(p)]
            if to_fix != []:
                run(step.fix(to_fix))
        if run(step.check(mine)) != 0:
            failed.append(step.name)

    if staged and whole:
        git("add", "--", *whole)
    if failed:
        print(
            f"\nlint: failed: {', '.join(failed)}. ./run lint --fix formats what a formatter can; "
            "the rest is yours to fix."
        )
        return 1
    print("lint: all clean")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
