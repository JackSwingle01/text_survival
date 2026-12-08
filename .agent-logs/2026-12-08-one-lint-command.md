# One lint command, the parenthetical rule and its ratchet

- Hypothesis: stale docs and comments come mostly from asides that copy a fact from elsewhere. Sentence-level history of the evergreen docs: edits land in parentheses 1.27 times as often as their share of the text; the worst cases are lists of an open set that stop being updated, such as the scenario list in rebuild/Web/README.md and ./run's help, 8 names against about 30 in Scenarios.cs.
- Built: .github/scripts/lint.py behind ./run lint, with C# whitespace, the docs' dates, actionlint and the new parenthetical check as its steps. One CI job runs it, formatting and pushing on a PR as the old format job did; the pre-commit hook runs it on staged files, and a SessionStart hook turns that hook on in Claude Code sessions.
- Parenthetical check: comments in rebuild/ C# and JS, and the evergreen docs. Calls, links and code spans are not asides. 3443 in 384 files today, held by a per-file allowance that `--fix` lowers; the ratchet takes one file a day, docs first.
- Revised: the hook staged the allowance file while it was untracked; it now stages it only when tracked and fully staged.
- Checked: parentheticals_test.py, ./run lint on main and on this branch, the hook on a staged file with bad whitespace and a new aside, which it formatted and then refused, and ratchets.py run --dry-run.
- Follow-up: Biome, ruff and shfmt with shellcheck come as their own PRs, each adding a step to lint.py.
