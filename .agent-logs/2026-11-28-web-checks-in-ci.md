# Web checks in CI: the page's node tests on every PR, shots.mjs nightly

Hypothesis:
- Changes: `.github/workflows/ci.yml` (`rebuild quick` runs `node --test rebuild/Web/tools/*.test.mjs`), `.github/workflows/nightly.yml` (a `web` job: AOT publish, `shots.mjs --run --replay`, `shots.mjs --all --phone`, screenshots as an artifact; the `report` job reads it), `.github/scripts/nightly_report.py` (reads a check's result besides trx), docs (`rebuild/Web/README.md`, `documentation/verification.md`, `CLAUDE.md`).
- Affects: no CI job runs any web check today (no `node`, `.mjs` or Chrome in any workflow); `rebuild quick` measures 72 s of its 120 s; the nightly issue lists only trx failures, with a `dotnet test` replay each.
- Stays green: the five `.mjs` suites (65 tests, 36 s here, all but 1 s of it `terrain.test.mjs`); `shots.mjs --run --replay` passes here on Linux as root against a non-AOT publish (100 s); `nightly_report.py`'s existing trx output unchanged.
- First red: a fixture job folder holding only a failed web check's result file is reported as "failed before any test ran" instead of naming the check and its replay command.

Revised (review): a waiter on a background step that never wrote its exit code would hang `rebuild quick` to GitHub's 6 h limit (no `timeout-minutes`) → the start step has an id, the waiter runs only when it succeeded and gives up after a bound; node gets `--test-timeout`.
Revised (review): `nohup … &` keeping the step's pipes open, and a half-written exit file → the wrapper's output goes to /dev/null, the exit code is written to a temp file and moved, both in `$RUNNER_TEMP`.
Revised (review): `dotnet workload install` into setup-dotnet's root-owned `/usr/share/dotnet` may be refused on a hosted runner → the `web` job builds with `render-build.sh`, which installs the SDK and wasm-tools into its own DOTNET_ROOT and publishes AOT: the build Render serves.
Revised (review): the page suites contend with the dotnet build for the runner's four cores → they start right after checkout, before setup-dotnet, to overlap the SDK install and restore.
Revised (review): shots.mjs has no timeout of its own, so a page that never gets ready would hold the `web` job to its limit and leave no .check → each check runs under `timeout 25m` and records the timeout; the job's limit is 75 min (the interpreter build's `--all --phone` took over 20 min here).
Revised (review): nothing ran nightly_report.py's new parsing before a real failing night → `.github/scripts/nightly_report_test.py` (4 cases; 3 fail on main's script), run in CI's `actionlint` job beside the workflow lint, not as a new check.
Revised (review): the waiter after the timing screen let its serial re-run share the cores with node → the waiter runs right after the dotnet tests, and gives up 90 s after them.
Revised (review): a check headed `run` or `states` in the issue says little → the checks are `shots-run-replay` and `shots-all-phone`; the agent rule says tests and checks.
Follow-up: the replay line names Chrome at /usr/bin/google-chrome, right on the hosted runner and the issue agent's, wrong on a Mac; render-build.sh installs a whole SDK each replay.
Follow-up: (pre-existing) a nightly job that fails outside its tests (an upload) files no issue: nightly_report.py finds no failure, exits 3, and the report job just fails.
Follow-up: terrain.test.mjs has tests over 5 s (up to 7 s here), past the quick-test bar that gates the C# tests; no gate holds the node suites to it.
Revised: CI's actionlint runs shellcheck, which flagged the single-quoted `bash -c` script (SC2016) the start step handed nohup → a backgrounded `{ …; } &` group instead: no inner shell, no quoting; shellcheck installed here so actionlint checks what CI checks.
Follow-up: the report job runs only on main, so a failing web check's issue is proven only by the first failing nightly there; a watch on the first nightly after the merge reads it.
