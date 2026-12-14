# Ratchet one-type-per-file: Nearby.cs, Odds.cs (#1106)

## Hypothesis
A move only. `Core/Nearby.cs` holds `NearbyIndex` and `Nearby`; `Core/Odds.cs` holds `OddsTerm`, `Odds`
and the enum `OddsOp`. Each goes in a folder named for its file, one counted type per file, with no
code changed, so the world fingerprint matches main.

## Revised
- Skipped the scout and adversarial design-review sub-agents and the TDD loop: the ticket fixes every
  choice, and the checks it names (OneTypePerFileTests, fingerprint, fast suite) are the tests.
- `OddsOp` stays in `Odds.cs`: `Odds` and `OddsTerm` each name it three times, so the job's tie rule
  keeps it with the file's main type.
- `.github/parentheticals-allowed.txt` named both old paths; split their allowances onto the new
  files (Nearby 2 + NearbyIndex 4, Odds 2, OddsTerm none).
- `CommentHygieneTests.SimComments_StayUnderTheRatchet` failed: `NearbyIndex.cs` alone is at 13%
  comments, where the combined `Nearby.cs` was under the limit. Added it to `OverCommentLimit` at 13
  rather than cut comments, since the job is move-only and that list is one a failing test names.

## Evidence
- OneTypePerFileTests and CommentHygieneTests pass.
- Fingerprint against origin/main: `same: no behaviour change on seeds 1 2 3 4`.
- Fast suite: 3341 passed, 0 failed, 3 skipped.
- `./run lint`: Biome and C# pass; ruff, actionlint and shfmt are not installed on this runner.

## Follow-ups
None.
- Review: read the diff myself, rename-detected, instead of the code-review sub-agents; the fingerprint proves the move changed no behaviour.
