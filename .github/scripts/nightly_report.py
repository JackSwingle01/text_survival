#!/usr/bin/env python3
"""The body of the nightly run's one issue: every failing test of the run, by job.

  nightly_report.py RESULTS_DIR    prints the issue body; exits 3 when no test failed
                                   and no job failed

NEEDS_JSON (the workflow's `toJSON(needs)`) holds each job's result. A job that failed with no failing
test or check, say on a build or an upload step, is named in the issue; without it the run files nothing.

RESULTS_DIR holds one folder per nightly job (its name is the job's), each with the trx files that
job's `dotnet test` wrote, or the .check files of a job whose checks are not dotnet tests (the web job's
shots.mjs runs): one per check, its first line `passed` or `failed`, its second the command that
replays it, the rest what it printed. A job folder with neither means the job failed before any check ran.

One issue for the whole run, not one per test: the issue agent builds each issue on its own branch,
so an issue per test had several agents fixing one cause in the same code.
"""

import glob
import json
import os
import re
import sys
import xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
# GitHub refuses a body over 65,536 characters; past the budget a test keeps its name and replay only.
BODY_BUDGET, MESSAGE_CHARS, STACK_CHARS = 55_000, 3_000, 2_000


# The issue is a ticket for the issue agent (issue_queue.py lets the bot's `nightly` issues through),
# and this is its rule. ci.yml's `main-red` issue carries the same one (.github/scripts/main_red.sh).
AGENT_RULE = """## For the issue agent

Make the failing tests and checks below pass on main again.

- **Ready** only when every failure's message shows its cause and the fix is small and obvious: a few \
lines that restore what the test expects. For example, a test that reads something a merged PR renamed.
- **Needs a person** otherwise: a message does not show the cause, a failure may be flaky or depend on \
the seed alone, the fix changes what the game does or takes a number (a budget, a rate, a balance \
value), or it would skip, delete or loosen a test.
- **Acceptance:** each test passes when replayed by its command, and so does the fast suite \
(`AGENTS.md`, Build and Test).
- The build answers needs_user, with no pull request, if a fix turns out not to be small and obvious.

"""


# The result folders a needs job id writes, where they differ from the id (the test job is a matrix). Any other
# matrix job writes one folder per entry, named for the job, a dash and the entry.
JOB_FOLDERS = {"test": ["slow", "property-search"]}


def cut(text, limit):
    return (
        text if len(text) <= limit else text[:limit] + f"\n... (cut at {limit} characters; the run's log has the rest)"
    )


def dotnet_replay(name, message):
    replay = f'dotnet test text_survival.sln -c Release --filter "FullyQualifiedName~{name.split("(")[0]}"'
    seeds = re.findall(r"CsCheck_Seed=([\w-]+)", message)
    return f"CsCheck_Seed={seeds[0]} {replay}" if seeds else replay


def failures(job_dir):
    """(name, replay command, message, stack) for each failed result, or None when the job wrote no results."""
    trxs = glob.glob(f"{job_dir}/**/*.trx", recursive=True)
    checks = glob.glob(f"{job_dir}/**/*.check", recursive=True)
    if not trxs and not checks:
        return None
    failed = [
        r
        for trx in sorted(trxs)
        for r in ET.parse(trx).getroot().iterfind(".//t:UnitTestResult", NS)
        if r.get("outcome") == "Failed"
    ]
    found = []
    for r in failed:
        name, message = r.get("testName"), r.findtext(".//t:ErrorInfo/t:Message", "", NS)
        found.append((name, dotnet_replay(name, message), message, r.findtext(".//t:ErrorInfo/t:StackTrace", "", NS)))
    for check in checks:
        with open(check, encoding="utf-8") as f:
            outcome, replay, *printed = f.read().split("\n", 2) + ["", ""]
        if outcome.strip() == "failed":
            found.append((os.path.splitext(os.path.basename(check))[0], replay.strip(), printed[0].rstrip(), ""))
    return sorted(found)


def section(name, replay, message, stack, full):
    out = f"### `{name}`\n\n```bash\n{replay}\n```\n\n"
    if not full:
        return out + "(Message left out for length; the run's log has it.)\n\n"
    if message:
        out += f"```\n{cut(message, MESSAGE_CHARS)}\n```\n\n"
    if stack:
        out += f"<details><summary>Stack trace</summary>\n\n```\n{cut(stack, STACK_CHARS)}\n```\n</details>\n\n"
    return out


def failed_outside_tests(needs, tests_failed, broken):
    """Ids of the jobs that failed (or were cancelled) though none of their folders shows a failing test or a missing result."""
    out = []
    for job, info in sorted(needs.items()):
        if info.get("result") in ("success", "skipped"):
            continue
        folders = JOB_FOLDERS.get(job, [job])
        if not any(f in folders or f.startswith(f"{job}-") for f in tests_failed | set(broken)):
            out.append((job, info.get("result")))
    return out


def main(results, needs=None):
    sha, run = os.environ.get("GITHUB_SHA", "(unknown commit)"), os.environ.get("RUN_URL", "")
    jobs = sorted(d for d in os.listdir(results) if os.path.isdir(os.path.join(results, d)))
    parts, total, broken, tests_failed = [], 0, [], set()
    for job in jobs:
        failed = failures(os.path.join(results, job))
        if failed is None:
            broken.append(job)
            parts.append(f"## {job}\n\nNo results were written: the job failed before any check ran. See its log.\n\n")
        elif failed:
            total += len(failed)
            tests_failed.add(job)
            parts.append(f"## {job}: {len(failed)} failing\n\n")
            parts += failed
    outside = failed_outside_tests(needs or {}, tests_failed, broken)
    if not total and not broken and not outside:
        return 3
    if outside:
        parts.insert(
            0,
            "## Jobs that failed outside their tests\n\n"
            + "".join(
                f"- `{job}` ended {result}, with no failing test or check: look at its log for the step that failed.\n"
                for job, result in outside
            )
            + "\n",
        )
    body = (
        f"The nightly run failed {total} test(s) or check(s) at {sha}.\n\nRun: {run}\n\n"
        "Each test below has the command that replays it. Several may share one cause: find the causes "
        "first, then fix them together. The next failing nightly run rewrites this issue with its own failures.\n\n"
        + AGENT_RULE
    )
    for part in parts:
        body += part if isinstance(part, str) else section(*part, full=len(body) < BODY_BUDGET)
    print(body)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1], json.loads(os.environ.get("NEEDS_JSON") or "{}")))
