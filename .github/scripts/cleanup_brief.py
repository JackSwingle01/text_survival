#!/usr/bin/env python3
"""Writes the cleanup agent's brief: what it must leave alone and what it must not propose again.

  cleanup_brief.py <repo> <out.md>

- Busy files: changed by an open PR, or named in an open issue an agent or a person is working
  (`agent-working`) or a ratchet batch is burning down (`ratchet`). A cleanup never touches these.
- Turned down: the fingerprints of cleanup PRs closed without merging and of `arch-review` issues closed
  as not planned. A fingerprint is the `<!-- cleanup: ... -->` line each PR and issue body carries.
- Open: the fingerprints of cleanup PRs and `arch-review` issues still open, and every open issue's
  title, so known debt is cited rather than filed again.
"""

import json
import re
import subprocess
import sys

TRUSTED = {"OWNER", "MEMBER", "COLLABORATOR"}
FINGERPRINT = re.compile(r"<!--\s*cleanup:\s*(.+?)\s*-->")
FILE_NAME = re.compile(r"[\w./-]+\.(?:cs|js|mjs|css|html|md|json)\b")


def gh(path):
    """Every page of a REST list (gh's --paginate can stop after the first page)."""
    items, page = [], 1
    while True:
        sep = "&" if "?" in path else "?"
        batch = json.loads(subprocess.check_output(["gh", "api", f"{path}{sep}per_page=100&page={page}"], text=True))
        items += batch
        if len(batch) < 100:
            return items
        page += 1


def main(repo, out):
    open_prs = gh(f"repos/{repo}/pulls?state=open")
    # Every open PR's files count as busy, but only trusted PRs' bodies are read for fingerprints.
    trusted_prs = [
        p
        for p in open_prs
        if p["author_association"] in TRUSTED or p["user"]["login"] in ("claude[bot]", "github-actions[bot]")
    ]
    busy = set()
    for pr in open_prs:
        busy |= {f["filename"] for f in gh(f"repos/{repo}/pulls/{pr['number']}/files")}

    # Only what people with write access (or this repo's workflows) wrote reaches the agent: the repo is public.
    open_issues = [
        i
        for i in gh(f"repos/{repo}/issues?state=open")
        if "pull_request" not in i
        and (i["author_association"] in TRUSTED or i["user"]["login"] == "github-actions[bot]")
    ]
    claimed = [i for i in open_issues if {"agent-working", "ratchet"} & {label["name"] for label in i["labels"]}]
    named = set()
    for issue in claimed:
        # By name alone: issue bodies give paths, links and bare names alike.
        named |= {m.rsplit("/", 1)[-1] for m in FILE_NAME.findall(issue.get("body") or "")}

    closed_prs = [
        p
        for p in gh(f"repos/{repo}/pulls?state=closed")
        if not p.get("merged_at") and "cleanup" in {label["name"] for label in p["labels"]}
    ]
    declined = [
        i for i in gh(f"repos/{repo}/issues?state=closed&labels=arch-review") if i.get("state_reason") == "not_planned"
    ]
    turned_down = sorted({m for x in closed_prs + declined for m in FINGERPRINT.findall(x.get("body") or "")})
    in_flight = sorted({m for x in trusted_prs + open_issues for m in FINGERPRINT.findall(x.get("body") or "")})

    def section(title, lines, empty="(none)"):
        return [f"## {title}", ""] + ([f"- {line}" for line in lines] or [empty]) + [""]

    text = ["# Cleanup brief", ""]
    text += section("Busy files: never touch", sorted(busy))
    text += section(
        "Files named by claimed issues (`agent-working`, `ratchet`): never touch a file of this name", sorted(named)
    )
    text += section("Turned down: never propose again", turned_down)
    text += section("In flight: already proposed", in_flight)
    text += section(
        "Open issues: known work, cite instead of filing again", [f"#{i['number']} {i['title']}" for i in open_issues]
    )
    with open(out, "w") as f:
        f.write("\n".join(text))


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2])
