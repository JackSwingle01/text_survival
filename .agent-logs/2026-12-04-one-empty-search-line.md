# One empty-search line (#680)

Light lane. foraging.json `failures` (five bands of lines) becomes one `failure` string, "You didn't find anything useful."
`FailureRow` and `Narration.FailureLine` are gone; the content check asks for a non-empty line. CharDeposit's article fixed.
Tests: WorkTests asserts the exact line; the forage-words test appends the one line. Fast suite green (2854 passed).
