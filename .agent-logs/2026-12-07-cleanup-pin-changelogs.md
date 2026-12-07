# Cleanup: pinned numbers say why, not how they moved

## Hypothesis

`principles-code.md` ("Self-documenting") puts history in commits. The golden and pinned-value tests
(`GoldenTests`, `ExposureTests`, `ShelterTests`, `CombatGoldenTests`, and one line each in
`StoneToolsTests`, `SurvivalTests` and `CombatTests`) still carry a changelog over their pins: a
"rebuild: <change> (date or #issue)" line for each change that moved a value, then "Old → new" with
every earlier value to sixteen digits. About 70 comment lines, most of them numbers no test reads. Each
block becomes the reason the pin leaves the old game's capture, in a line or three, with no earlier
values, dates or round tags. #649 swept the tests' "Old:" notes but left these blocks. Comment-only,
in test files, so the proof's class is comments.

## Revisions

(none)

## Left alone

- "Old" notes that name where a golden number came from (the old game's classes, harness paths): the
  source of a pinned value, which #649 kept too.
- "(bug, fixed)" and "old game:" notes in `ShelterTests`: they name the old bug a test guards against.
- `ExposureTests.FactorOneTile_IsBitForBitThePinnedWiring`'s summary still names the commit it was
  captured from (f0223c0): the source of the capture.
- Members only the tests call (`Body.TemperatureChangeFPerHour`, `Body.SevereHypothermiaThresholdF`,
  `Effects.GrowthOf`): tried first and dropped, as earlier runs had left the last two on purpose.

## Follow-ups

- `CommentHygieneTests.SimComments_RecordNoHistory` reads only the Sim; nothing holds the tests to the
  history rule, which is how these changelogs grew.
