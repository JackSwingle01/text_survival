# Nightly issue: a clean quick-durations night reads as a job that never ran

Hypothesis:
- Changes: `.github/scripts/test_durations.py` (`--failed-trx` writes the file even with no breach), `.github/scripts/quick_durations.sh` (a clean screen writes it too), `.github/scripts/nightly_report_test.py`.
- Affects: the nightly `quick-durations` job writes `breaches.trx` only when a test breaches 5 s, so on a clean night its results folder is empty and nightly_report.py files "No results were written: the job failed before any check ran" (issue #215, run 46262919770, where the job passed).
- Stays green: nightly_report_test.py's 4 cases; a breach is still filed with its message.
- First red: a clean quick-tier trx run through test_durations.py `--failed-trx`, then the report, yields a `## quick-durations` section.
