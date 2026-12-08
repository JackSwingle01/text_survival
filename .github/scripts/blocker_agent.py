#!/usr/bin/env python3
"""The blocker agent's finding and reporting (.github/workflows/blocker-agent.yml). Every rule
here comes from a case that sat stuck in this repo; the workflow's header names them.

  blocker_agent.py scan               JSON on stdout: what is stuck, and what the workflow may act on.
  blocker_agent.py report SCAN JUDGED FIXED
                                    rewrites the standing "Blockers" issue from the scan and the
                                    judge's and fixer's results (JSON files; an empty or missing one
                                    counts as none), and mentions NOTIFY when an item is new or has
                                    passed 48 hours.

State between runs (which notes were judged, which PR heads a fix was tried on, when each item was
first seen and last mentioned) lives in a hidden block at the end of the standing issue's body, so
the watcher needs no branch or cache of its own.

Needs GH_TOKEN, GITHUB_REPOSITORY and, for report, NOTIFY (a GitHub login) and RUN_URL. DRY_RUN=1
prints report's writes to stderr instead of making them.
"""

import datetime as dt
import json
import os
import re
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from issue_queue import (  # noqa: E402
    MAIN_RED,
    NEEDS_USER,
    READY,
    REPO,
    TRUSTED,
    WORKFLOW_BOT,
    WORKING,
    Repo,
    api,
    gh_api,
)

LABEL = "blocker-report"
AGENT_LABEL = "agent:blocker"
TITLE = "Blockers"
STATE_RE = re.compile(r"<!-- (?:blocker-agent|stuck-watch)-state\n(.*?)\n-->", re.DOTALL)
# The footer every agent puts on the comment that parks an issue.
PARK_FOOTER = "remove `needs-user`"
# Agents write a decision taken with Jack as its first word ("Decided with Jack (date): ...").
DECIDED = re.compile(r"^\W*(decided|decision|answer)", re.IGNORECASE)
MERGE_OF_MAIN = re.compile(r"^Merge .*\bmain\b")
# How long each kind of stuck must last before it counts.
RED_FOR = dt.timedelta(hours=2)
ANSWERED_FOR = dt.timedelta(hours=24)
CLAIM_IDLE = dt.timedelta(hours=24)
NIGHTLY_GAP = dt.timedelta(hours=30)
NIGHTLY_STREAK = 3
BLOCKER_CLOSED_FOR = dt.timedelta(hours=2)
WAITING_FOR = dt.timedelta(hours=1)
RESOLVER_FAILS = 3
BUILD_SILENT = dt.timedelta(hours=12)
NAG_AFTER = dt.timedelta(hours=48)
RED_MAIN_UNBUILT = dt.timedelta(hours=2)


def when(s):
    return dt.datetime.fromisoformat(s.replace("Z", "+00:00")) if s else None


def iso(t):
    return t.strftime("%Y-%m-%dT%H:%M:%SZ")


def refs_in(text, number):
    """Issue and PR numbers a note names as #N, other than its own."""
    return sorted({int(n) for n in re.findall(r"(?<![\w/&])#(\d+)\b", text or "")} - {number})


# --- Rules. Each takes fetched data and returns findings; none calls GitHub. ---


def parked_candidate(issue, comments, ref_states):
    """Check 1: an issue an agent parked whose parking note names only issues and PRs that have since
    closed. Returns {number, title, key, note, refs} or None. `key` is the note's comment id: the
    judge reads each note once."""
    if NEEDS_USER not in labels_of(issue):
        return None
    notes = [c for c in comments if c["user"]["login"] == WORKFLOW_BOT and PARK_FOOTER in (c["body"] or "")]
    if not notes:
        return None
    note = notes[-1]
    if any(c["created_at"] > note["created_at"] and c["user"]["login"] != WORKFLOW_BOT for c in comments):
        return None  # a person has answered since: check 2's case, not ours
    refs = refs_in(note["body"], issue["number"])
    if not refs or any(ref_states.get(r, {}).get("state") != "closed" for r in refs):
        return None
    return {
        "number": issue["number"],
        "title": issue["title"],
        "key": f"note:{note['id']}",
        "note": note["body"][:1500],
        "refs": [{"number": r, **ref_states[r]} for r in refs],
    }


def finished_map(issue):
    """Check 1, maps: an open issue whose sub-issues are all closed."""
    s = issue.get("sub_issues_summary") or {}
    if s.get("total", 0) > 0 and s.get("completed") == s.get("total"):
        return {
            "number": issue["number"],
            "title": issue["title"],
            "key": f"map:{s['total']}",
            "note": f"All {s['total']} sub-issues are closed.",
            "refs": [],
        }
    return None


def answered(issue, comments, now):
    """Check 2: a parked issue whose newest comment is a person's decision, a day old or more."""
    if NEEDS_USER not in labels_of(issue) or not comments:
        return None
    last = comments[-1]
    if (
        last["user"]["login"] == WORKFLOW_BOT
        or last.get("author_association") not in TRUSTED
        or not DECIDED.search(last["body"] or "")
        or now - when(last["created_at"]) < ANSWERED_FOR
    ):
        return None
    return {
        "key": f"answered:{issue['number']}",
        "since": last["created_at"],
        "text": f"#{issue['number']} {issue['title']}: your decision of {last['created_at'][:10]} "
        f"is its newest comment, and it is still `{NEEDS_USER}`.",
    }


def red_from_merge(pr, head_commit, ci_runs, branch_busy, now):
    """Check 3: a PR whose CI failed on a commit that merged main in, red long enough that nobody is
    on it, with nothing running on its branch now. Returns {number, branch, sha, run} or None."""
    if pr["draft"] or pr["head"]["repo"]["full_name"] != REPO or NEEDS_USER in labels_of(pr) or branch_busy:
        return None
    if len(head_commit["parents"]) < 2 or not MERGE_OF_MAIN.match(head_commit["commit"]["message"]):
        return None
    ci = [r for r in ci_runs if r["name"] == "CI" and r["status"] == "completed"]
    if not ci:
        return None
    latest = max(ci, key=lambda r: r["created_at"])
    if latest["conclusion"] != "failure" or now - when(latest["updated_at"]) < RED_FOR:
        return None
    return {
        "number": pr["number"],
        "branch": pr["head"]["ref"],
        "sha": pr["head"]["sha"],
        "run": latest["id"],
        "since": latest["updated_at"],
    }


def parked_pr(pr, events):
    """A PR an agent gave up on (the resolver's conflicts, this watcher's failed fix), or that a person
    parked: it waits on Jack until the label comes off."""
    added = [
        e["created_at"] for e in events if e["event"] == "labeled" and (e.get("label") or {}).get("name") == NEEDS_USER
    ]
    return {
        "key": f"pr-parked:{pr['number']}",
        "since": added[-1] if added else pr["updated_at"],
        "text": f"PR #{pr['number']} {pr['title']} is `{NEEDS_USER}`: its last agent comment says why.",
    }


def nightly(runs, now):
    """Check 4: (dispatch, report). Dispatch when no nightly started on main for NIGHTLY_GAP; report
    a red streak of NIGHTLY_STREAK or more finished runs."""
    runs = sorted(runs, key=lambda r: r["created_at"], reverse=True)
    dispatch = not runs or now - when(runs[0]["created_at"]) > NIGHTLY_GAP
    done = [r for r in runs if r["status"] == "completed" and r["conclusion"] != "cancelled"]
    streak = 0
    for r in done:
        if r["conclusion"] != "failure":
            break
        streak += 1
    report = None
    if streak >= NIGHTLY_STREAK:
        report = {
            "key": "nightly-red",
            "since": done[streak - 1]["created_at"],
            "text": f"The nightly has failed {streak} runs in a row, the last [here]({done[0]['html_url']}).",
        }
    return dispatch, report


def resolver_repeats(failed_jobs):
    """Check 5: PRs the conflict resolver failed on RESOLVER_FAILS times in the window. `failed_jobs`
    are job names (`#N`) of failed resolve jobs."""
    counts = {}
    for name in failed_jobs:
        if m := re.fullmatch(r"#(\d+)", name):
            counts[int(m[1])] = counts.get(int(m[1]), 0) + 1
    return [
        {"key": f"resolver:{n}", "text": f"The conflict resolver failed on #{n} {c} times in a day."}
        for n, c in sorted(counts.items())
        if c >= RESOLVER_FAILS
    ]


def build_silent(runs, now):
    """Check 5: no issue build has succeeded for BUILD_SILENT although some ran (usage stops heal
    themselves within hours; this is the case where they didn't)."""
    recent = [r for r in runs if now - when(r["created_at"]) <= BUILD_SILENT and r["status"] == "completed"]
    if len([r for r in recent if r["conclusion"] == "failure"]) >= 3 and not any(
        r["conclusion"] == "success" for r in recent
    ):
        return {
            "key": "build-silent",
            "since": iso(now - BUILD_SILENT),
            "text": "No issue build has succeeded in 12 hours, and at least three failed.",
        }
    return None


def stale_claim(issue, labeller, labelled_at, branch_pushed_at, now):
    """Check 6: `agent-working` set by a person or agent outside the build, with nothing pushed for
    CLAIM_IDLE. Reported only: the claim is theirs to drop."""
    if WORKING not in labels_of(issue) or labeller in (None, WORKFLOW_BOT):
        return None
    last = max(t for t in (when(labelled_at), when(branch_pushed_at)) if t)
    if now - last < CLAIM_IDLE:
        return None
    return {
        "key": f"claim:{issue['number']}",
        "since": iso(last),
        "text": f"#{issue['number']} {issue['title']}: held with `{WORKING}` by {labeller} since "
        f"{labelled_at[:16]}, nothing pushed for a day.",
    }


def waiting_run(run, now):
    """Check 7: a run waiting for approval. Approving is the owner's."""
    if run["status"] not in ("action_required", "waiting") or now - when(run["created_at"]) < WAITING_FOR:
        return None
    return {
        "key": f"waiting:{run['id']}",
        "since": run["created_at"],
        "text": f"[{run['name']} on `{run['head_branch']}`]({run['html_url']}) is waiting for approval.",
    }


def unblocked(issue, blockers, now):
    """Backstop: a `blocked` issue whose blockers all closed BLOCKER_CLOSED_FOR ago. Triage clears
    these within a minute; this catches a missed event."""
    if "blocked" not in labels_of(issue) or not blockers:
        return False
    if any(b["state"] != "closed" for b in blockers):
        return False
    return now - max(when(b["closed_at"]) for b in blockers) >= BLOCKER_CLOSED_FOR


def red_main(issue, pr_url, agents_busy, now):
    """Check 8: ci.yml's `main-red` issue, which holds every other build. Returns (item, dispatch):
    the item heads the report from the first scan, its key changing as it moves (open, a PR to review,
    parked) so each move is mentioned; dispatch is "build" or "triage" when it has waited
    RED_MAIN_UNBUILT with no PR, nobody working it and nothing parking it, else None."""
    labels = labels_of(issue)
    if MAIN_RED not in labels:
        return None, None
    n = issue["number"]
    held = f"#{n} {issue['title']}: every other build waits on it"
    if pr_url:
        return {
            "key": f"main-red:{n}:pr",
            "since": issue["created_at"],
            "text": f"{held}, and its fix is waiting for you: {pr_url}",
        }, None
    if NEEDS_USER in labels:
        return {
            "key": f"main-red:{n}:parked",
            "since": issue["created_at"],
            "text": f"{held}, and the build parked it without a PR: its last comment says why.",
        }, None
    item = {
        "key": f"main-red:{n}:open",
        "since": issue["created_at"],
        "text": f"{held}. The issue agent is on it; a PR comes back to you.",
    }
    if WORKING in labels or agents_busy or now - when(issue["created_at"]) < RED_MAIN_UNBUILT:
        return item, None
    return item, "build" if READY in labels else "triage"


def labels_of(item):
    return {label["name"] for label in item["labels"]}


# --- Fetching. ---


def standing_issue():
    found = api(f"repos/{REPO}/issues?state=open&labels={LABEL}&per_page=10")
    return found[0] if found else None


def read_state(issue):
    if issue and (m := STATE_RE.search(issue["body"] or "")):
        return json.loads(m[1])
    return {"judged": {}, "fixed": {}, "items": {}}


def listed(path, key):
    """A list endpoint that wraps its items in an object (`workflow_runs`, `jobs`), every page."""
    return items_of(gh_api(path), key)


def items_of(out, key):
    """The items under `key` in each page of `gh api --paginate`'s output, which is one JSON object per
    page back to back. (api() flattens pages as lists, which turns these objects into their keys.)"""
    items, decoder, i = [], json.JSONDecoder(), 0
    while i < len(out):
        if out[i].isspace():
            i += 1
            continue
        doc, i = decoder.raw_decode(out, i)
        items += doc[key]
    return items


def runs(path):
    return listed(path, "workflow_runs")


def scan(now):
    state = read_state(standing_issue())
    issues = [i for i in api(f"repos/{REPO}/issues?state=open&per_page=100") if "pull_request" not in i]
    prs = api(f"repos/{REPO}/pulls?state=open&per_page=100")
    active = runs(f"repos/{REPO}/actions/runs?status=in_progress&per_page=100") + runs(
        f"repos/{REPO}/actions/runs?status=queued&per_page=100"
    )
    busy_branches = {r["head_branch"] for r in active}
    # The resolver and the build run from main and push to other branches: while either runs, leave
    # every PR alone.
    agents_busy = any(r["name"] in ("Resolve conflicts", "Issue build") for r in active)
    ref_cache, branch_cache = {}, []

    def branches():
        if not branch_cache:
            branch_cache.extend(api(f"repos/{REPO}/branches?per_page=100"))
        return branch_cache

    def ref_state(n):
        if n not in ref_cache:
            try:
                i = api(f"repos/{REPO}/issues/{n}")
                ref_cache[n] = {
                    "state": i["state"],
                    "closed_at": i.get("closed_at"),
                    "merged": bool((i.get("pull_request") or {}).get("merged_at")),
                }
            except subprocess.CalledProcessError:
                ref_cache[n] = {"state": "unknown"}
        return ref_cache[n]

    out = {
        "judge": [],
        "fix": [],
        "triage": [],
        "dispatch_nightly": False,
        "report": [],
        "red_main": None,
        "red_dispatch": None,
    }
    for issue in issues:
        n = issue["number"]
        labels = labels_of(issue)
        if LABEL in labels:
            continue
        if MAIN_RED in labels:
            triaging = any(r["name"] in ("Issue build", "Issue triage") for r in active)
            item, dispatch = red_main(issue, Repo().pr_for(n), triaging, now)
            out["red_main"] = item
            if dispatch:
                out["red_dispatch"] = {"issue": n, "workflow": dispatch}
        if NEEDS_USER in labels:
            comments = api(f"repos/{REPO}/issues/{n}/comments?per_page=100")
            refs = refs_in(" ".join(c["body"] or "" for c in comments if c["user"]["login"] == WORKFLOW_BOT), n)
            cand = parked_candidate(issue, comments, {r: ref_state(r) for r in refs}) or finished_map(issue)
            if cand and state["judged"].get(str(n)) != cand["key"]:
                out["judge"].append(cand)
            if a := answered(issue, comments, now):
                out["report"].append(a)
        elif cand := finished_map(issue):
            if state["judged"].get(str(n)) != cand["key"]:
                out["judge"].append(cand)
        if "blocked" in labels:
            blockers = api(f"repos/{REPO}/issues/{n}/dependencies/blocked_by")
            if unblocked(issue, blockers, now):
                out["triage"].append(n)
        if WORKING in labels:
            events = api(f"repos/{REPO}/issues/{n}/events?per_page=100")
            added = [e for e in events if e["event"] == "labeled" and (e.get("label") or {}).get("name") == WORKING]
            branch = next((b for b in branches() if b["name"].startswith(f"{n}-")), None)
            pushed = (
                api(f"repos/{REPO}/commits/{branch['commit']['sha']}")["commit"]["committer"]["date"]
                if branch
                else None
            )
            if added and (c := stale_claim(issue, added[-1]["actor"]["login"], added[-1]["created_at"], pushed, now)):
                out["report"].append(c)

    for pr in prs:
        if NEEDS_USER in labels_of(pr) and not pr["draft"]:
            events = api(f"repos/{REPO}/issues/{pr['number']}/events?per_page=100")
            out["report"].append(parked_pr(pr, events))
        if pr["draft"] or agents_busy:
            continue
        head = api(f"repos/{REPO}/commits/{pr['head']['sha']}")
        ci = runs(f"repos/{REPO}/actions/runs?head_sha={pr['head']['sha']}&per_page=50")
        cand = red_from_merge(pr, head, ci, pr["head"]["ref"] in busy_branches, now)
        if cand and state["fixed"].get(str(pr["number"])) != cand["sha"]:
            out["fix"].append(cand)

    dispatch, red = nightly(runs(f"repos/{REPO}/actions/workflows/nightly.yml/runs?branch=main&per_page=20"), now)
    out["dispatch_nightly"] = dispatch and not any(r["name"] == "Nightly" for r in active)
    if red:
        out["report"].append(red)

    day_ago = iso(now - dt.timedelta(days=1))
    failed = []
    for r in runs(
        f"repos/{REPO}/actions/workflows/resolve-conflicts.yml/runs?status=failure&created=>{day_ago}&per_page=50"
    ):
        failed += [
            j["name"]
            for j in listed(f"repos/{REPO}/actions/runs/{r['id']}/jobs", "jobs")
            if j["conclusion"] == "failure"
        ]
    out["report"] += resolver_repeats(failed)
    if b := build_silent(
        runs(f"repos/{REPO}/actions/workflows/issue-build.yml/runs?created=>{day_ago}&per_page=50"), now
    ):
        out["report"].append(b)
    for status in ("action_required", "waiting"):
        for r in runs(f"repos/{REPO}/actions/runs?status={status}&per_page=50"):
            if w := waiting_run(r, now):
                out["report"].append(w)
    return out


# --- Reporting. ---


def load(path):
    try:
        with open(path, encoding="utf-8") as f:
            text = f.read().strip()
        return json.loads(text) if text else []
    except FileNotFoundError:
        return []


def plan_report(scan_out, judged, fixed, state, now):
    """The issue body's sections, the new state, and the items to mention. Pure: no GitHub calls."""
    state = {
        "judged": dict(state.get("judged", {})),
        "fixed": dict(state.get("fixed", {})),
        "items": dict(state.get("items", {})),
    }
    keys = {c["number"]: c["key"] for c in scan_out.get("judge", [])}
    # A red main holds every build, so it heads the list.
    done, items = [], ([scan_out["red_main"]] if scan_out.get("red_main") else []) + list(scan_out.get("report", []))
    if d := scan_out.get("red_dispatch"):
        done.append(
            f"Started the {'build' if d['workflow'] == 'build' else 'triage'} for #{d['issue']}: "
            f"main has been red over 2 hours with no PR."
        )
    for j in judged:
        if j["number"] in keys:
            state["judged"][str(j["number"])] = keys[j["number"]]
        if j["verdict"] == "reason_gone":
            done.append(f"Unparked #{j['number']} for triage: {j['note']}")
        elif j["verdict"] == "done":
            done.append(f"Closed #{j['number']} as done: {j['note']}")
    for f in fixed:
        state["fixed"][str(f["number"])] = f["sha"]
        if f["outcome"] == "fixed":
            done.append(f"Pushed a fix to PR #{f['number']}, red after merging main: {f['note']}")
        else:
            # From the next run on, the scan reports it as a parked PR.
            done.append(f"Could not fix PR #{f['number']}, red after merging main, and parked it: {f['note']}")
    if scan_out.get("dispatch_nightly"):
        done.append("Started the nightly: none had run on main for 30 hours.")
    for n in scan_out.get("triage", []):
        done.append(f"Sent #{n} back to triage: its blockers all closed over 2 hours ago but it is still `blocked`.")

    mention, current = [], {}
    for item in items:
        seen = state["items"].get(item["key"])
        item["since"] = (seen or {}).get("since") or item.get("since") or iso(now)
        old = now - when(item["since"]) >= NAG_AFTER
        # Mentioned when it first shows, and once more when it passes 48 hours.
        if not seen or (old and not seen.get("nagged")):
            mention.append(item)
        current[item["key"]] = {"since": item["since"], "nagged": old}
    state["items"] = current
    return items, done, mention, state


def render(items, done, state, now, run_url):
    lines = [
        f"What the [blocker agent]({run_url}) found at {iso(now)}. It rewrites this list every hour;",
        "close the items, not this issue.",
        "",
        "## Needs you",
        "",
    ]
    lines += [f"- {i['text']} (since {i['since'][:16].replace('T', ' ')} UTC)" for i in items] or ["Nothing."]
    lines += ["", "## Done this run", ""]
    lines += [f"- {d}" for d in done] or ["Nothing."]
    lines += ["", f"<!-- blocker-agent-state\n{json.dumps(state, sort_keys=True)}\n-->"]
    return "\n".join(lines)


def gh(*args, stdin=None):
    if os.environ.get("DRY_RUN"):
        print(f"(dry run) gh {' '.join(args)}", file=sys.stderr)
        return "https://github.com/dry/run/issues/0"
    return subprocess.run(["gh", *args], check=True, input=stdin, text=True, capture_output=True).stdout


def report(scan_path, judged_path, fixed_path, now):
    with open(scan_path, encoding="utf-8") as f:
        scan_out = json.load(f)  # no scan, no report: an empty one would wipe the list
    issue = standing_issue()
    items, done, mention, state = plan_report(scan_out, load(judged_path), load(fixed_path), read_state(issue), now)
    body = render(items, done, state, now, os.environ["RUN_URL"])
    if issue is None:
        if not os.environ.get("DRY_RUN"):
            subprocess.run(
                [
                    "gh",
                    "label",
                    "create",
                    LABEL,
                    "--repo",
                    REPO,
                    "--color",
                    "BFD4F2",
                    "--description",
                    "The blocker agent's standing report",
                ],
                capture_output=True,
            )
            subprocess.run(
                [
                    "gh",
                    "label",
                    "create",
                    AGENT_LABEL,
                    "--repo",
                    REPO,
                    "--color",
                    "E99695",
                    "--description",
                    "Opened by the blocker agent",
                ],
                capture_output=True,
            )
        url = gh(
            "issue",
            "create",
            "--repo",
            REPO,
            "--title",
            TITLE,
            "--label",
            LABEL,
            "--label",
            AGENT_LABEL,
            "--label",
            NEEDS_USER,
            "--body-file",
            "-",
            stdin=body,
        )
        # Not from a label search: GitHub lists a new issue under its label only some seconds later.
        issue = {"number": int(url.strip().rsplit("/", 1)[-1])}
    else:
        gh("issue", "edit", str(issue["number"]), "--repo", REPO, "--body-file", "-", stdin=body)
    if mention:
        text = f"@{os.environ['NOTIFY']} blockers:\n\n" + "\n".join(f"- {i['text']}" for i in mention)
        gh("issue", "comment", str(issue["number"]), "--repo", REPO, "--body-file", "-", stdin=text)
    print(body)


def main(argv):
    now = dt.datetime.now(dt.UTC).replace(microsecond=0)
    if argv[:1] == ["scan"]:
        print(json.dumps(scan(now), indent=1))
    elif argv[:1] == ["report"] and len(argv) == 4:
        report(*argv[1:], now)
    else:
        print(__doc__, file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
