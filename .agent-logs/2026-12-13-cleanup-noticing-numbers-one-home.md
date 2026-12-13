# Cleanup: noticing's numbers kept in two places

Hypothesis: two numbers noticing reads each had a second copy. `Noticing.MetresPerTile` was a
second `100` beside `Map.MetresPerTile`, which the ground and combat flight already read. And
`Fauna.PreyNotices`, combat's notice roll, wrote Noticing's four attention factors again as
literals and a private `OffHoursVigilanceFactor`, with a comment on Noticing admitting the copy.
Both copies hold the same values, so pointing the readers at the one home changes no number: the
constants are the same doubles, inlined the same.

Change: Noticing reads `Map.MetresPerTile`; PreyNotices reads `Noticing.FleeingAttentionFactor`,
`LyingUpAttentionFactor`, `JustRanAttentionFactor` and `OffHoursAttentionFactor`. The comment
naming the copy goes, and so does the comment copying the tile's "hundred metres".

Survey also found, left alone: `ArchitectureTests.ExposureRules` still allows `Trip.StepMinutes`
to read the sky, though it no longer does (`MinutesNow` does); and `SpeciesNamedInCode` is an
exception list with debt but no `documentation/ratchets.md` section.
