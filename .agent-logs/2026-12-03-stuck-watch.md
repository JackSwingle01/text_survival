# Stuck-work watcher

Hypothesis:
- Changes: a new workflow (`stuck-watch.yml`) and script (`stuck_watch.py`, rules pure and tested in
  `stuck_watch_test.py`, run in CI's actionlint job), a CLAUDE.md section. No game code.
- Affects: issues it unparks or closes, PRs it pushes a fix to, nightly and triage dispatches.
- Stays green: actionlint, the script's tests; the other agents' workflows are unchanged.
- Check: the scan run read-only against the live repo, and the report in `DRY_RUN`.

Revised: grounded the checks in the repo's history first (Jack asked): 2,532 issue events, 1,000
Actions runs since 11-27, CI failure logs. Blocked chains turned out healthy (all 62 `blocked` spells
cleared within a minute of the last blocker closing), so they get only a backstop.
Revised: "answered but parked" first matched any trusted comment containing "decision", which flagged
8 grilling tickets whose newest comment is a pointer; it now needs the comment to open with
Decided/Decision/Answer, which leaves the four real ones (#379, #384, #386, #387).
Revised: a failed fix no longer lingers as its own item; the scan reports every non-draft PR with
`needs-user`, which also covers the resolver's give-ups (#481 sat 25 hours).
Checked: 24 tests pass; the live scan finds #489 and #78 to judge, no PR to fix, and the report lists
the four answered tickets and the 9-run nightly streak.
Revised (CI): actionlint's shellcheck flagged backticks inside single-quoted printf formats (SC2016); a
file-wide directive doesn't reach them because actionlint wraps each script, so the Markdown label is
passed as an argument (`LABEL_MD`). Checked with shellcheck from shellcheck-py on the extracted scripts.
Follow-up: the fix and judge steps use the Claude app token, so they are proven only on main, by the
first run after the merge.
Revised (first run on main, 47025039771): scan and judge worked (closed #489 and #78 as done), but the
report created the standing issue (#575) and then looked it up by label, which GitHub doesn't list for
some seconds, so the mention comment went to "(new)" and failed. The report now takes the number from
`gh issue create`'s URL. #575's item state was cleared by hand so the next run mentions them.
Revised (second run, 47025396221): with no judge, the report's download held only the scan, which
download-artifact puts straight in the path, not under `stuck-scan/`; the report read no scan, took it
as empty and rewrote #575 to "Nothing". The report step now finds each file wherever it landed, and a
missing scan fails the report instead of wiping the list.
