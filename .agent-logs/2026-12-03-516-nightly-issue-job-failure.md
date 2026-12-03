# 516: nightly issue names a job that failed outside its tests

Hypothesis: the report job only reads results folders, so a job that fails after its tests passed (upload, build) leaves nothing to report and the script exits 3.

- Passed `toJSON(needs)` to the report job as NEEDS_JSON; the script takes each job's result and names any job that is not success/skipped and has no failing test or missing-results folder.
- The `test` job is a matrix, so JOB_FOLDERS maps it to its `slow` and `property-search` folders.
- Checks: `python3 .github/scripts/nightly_report_test.py` 7 tests OK; script driven on a stubbed results dir (output in the PR). actionlint not installed.
- The workflow wiring is proven only on main's next nightly.
