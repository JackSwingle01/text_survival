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
