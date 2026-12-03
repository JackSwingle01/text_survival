# Cleanup: the tests' comments record no history

## Hypothesis

`principles-code.md` ("Self-documenting") puts history in commits and decision records, and
`CommentHygieneTests.SimComments_RecordNoHistory` holds the Sim to it. The tests were never swept:
about 45 comments in `Sim.Tests` and `Web/Host.Tests` describe what an earlier version of the rebuild
did ("Old: ...", "Old (pinned here)", "(old: ...)", "used to", "Old (this rebuild)", a "Rebuild:"
prefix). A reader learns nothing about the test from them and has to work out that they no longer
hold. Each now says what the test checks and why, or is deleted where the test's name already says
it. Comment-only, so the proof's class is comments.

## Revisions

- Two `#336` summaries only restated their test names once the "Old:" half went; deleted.
- `GameHostTests`' "gaps the page used to work around" first became "works around no gap", which
  claims more than the test checks; it now says the page reads those three things from the Sim.

## Left alone

- "Old" notes that give the source of a golden number (the old game's values in `ItemsTests`,
  `MapTests`, `WeatherTests.Opening_DistributionMatchesOldSettledStart`, `CombatGoldenTests`' body
  table): parity with the old game is those tests' subject.
- "(bug, fixed)" and "old game:" notes on the old game's bugs (about 35): they name the bug a test
  guards against, which is a why, though worded as history.
- "Body review A2"-style tags: they point at `documentation/body-review-2026-11-21.md`, the source of
  the decision.

## Follow-ups

- No check holds the tests to the history rule; `SimComments_RecordNoHistory` reads the Sim alone.
