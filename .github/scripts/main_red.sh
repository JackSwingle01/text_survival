#!/usr/bin/env bash
# Keeps one issue open while main's CI is red (ci.yml's main-red job, on each push to main):
#
#   main_red.sh    reads NEEDS (the job's `needs` context as JSON), GITHUB_SHA, GITHUB_REF_NAME, RUN_URL,
#                  GITHUB_REPOSITORY
#
# A check failed: opens the issue, labelled `main-red`, or comments the new run on the one already open.
# Every check passed: closes it. Anything else (a check skipped or cancelled) changes nothing.
# While the issue is open, issue-build.yml builds nothing but that issue: any other build branches from
# main, so its PR would carry main's red check.
# The issue is a ticket for the issue agent, and its body is the agent's rule: find the cause and open a
# PR, a draft when the fix is a person's call; it is never parked for want of a diagnosis (issue-build.yml,
# "Red main"). Triage marks it ready without a call. An issue opened with GITHUB_TOKEN starts no
# workflows, so this dispatches triage for it; the hourly triage covers a dispatch that fails.
set -euo pipefail
failed=$(jq -r '[to_entries[] | select(.value.result == "failure") | .key] | join(", ")' <<< "$NEEDS")
green=$(jq -r 'all(.[]; .result == "success")' <<< "$NEEDS")
open=$(gh issue list --repo "$GITHUB_REPOSITORY" --state open --label main-red --limit 1 --json number --jq '.[0].number // empty')
sha=${GITHUB_SHA:0:7}
if [ -n "$failed" ]; then
  line="CI failed on main at $sha: $failed. $RUN_URL"
  if [ -n "$open" ]; then
    gh issue comment "$open" --repo "$GITHUB_REPOSITORY" --body "$line"
  else
    gh label create main-red --repo "$GITHUB_REPOSITORY" --color B60205 \
      --description "main's CI is failing; the issue build builds only this" 2>/dev/null || true
    gh label create agent:ci --repo "$GITHUB_REPOSITORY" --color 5A5A5A \
      --description "Opened by CI's red-main watch" 2>/dev/null || true
    url=$(gh issue create --repo "$GITHUB_REPOSITORY" --title "CI is red on main" --label main-red --label agent:ci --body "$line

Every PR branched from main inherits the failing check, and the issue build builds nothing else while this issue is open. The next green push to main closes it; closing it by hand lets the builds go on.

## For the issue agent

Make the failed checks pass on main again. The failed jobs' log is at the end of your brief.

- **Always a pull request.** Find the cause: run the failing tests on main, and when the log does not show which merge broke it, find the merge between the last green run and this one.
- **A ready PR** when the fix only restores what the failing check expects: for example, two merged PRs that disagree (one renamed what the other reads), or a formatting failure.
- **A draft PR** when the fix is a person's call: it changes what the game does, picks between two merged PRs' intents, or changes a test's setup. Jack reviews it instead of driving the issue.
- **Never** skip, delete or loosen an assertion to get green.
- **The PR body** says which merge broke main and why, and names the fix it did not take.
- **Acceptance:** the tests that failed pass, and so does the fast suite (\`AGENTS.md\`, Build and Test).")
    echo "$url"
    gh workflow run issue-triage.yml --repo "$GITHUB_REPOSITORY" --ref "$GITHUB_REF_NAME" -f issue="${url##*/}" ||
      echo "Triage was not dispatched; its hourly run picks the issue up."
  fi
elif [ "$green" = "true" ] && [ -n "$open" ]; then
  gh issue close "$open" --repo "$GITHUB_REPOSITORY" --comment "Green again at $sha. $RUN_URL"
fi
