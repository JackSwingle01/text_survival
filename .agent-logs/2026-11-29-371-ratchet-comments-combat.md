# 371: comments ratchet — CombatFlight.cs, CombatObserver.cs

**Hypothesis:** Both files are over the 10% comment share (23% and 25%) because of long summary
headers and doc comments that restate their method names. Cutting them to the reasons the code can't
give (why every second is checked, why caught chasers stop, the observer's read-only contract, the
chase-round charge) takes both to 10% or under with no code change beyond comments. Only the two
`OverCommentLimit` entries change in tests.

Revised: no scout or design-review sub-agents. The change is comment-only in two files with a test
that measures it exactly; a scout would read the same 264 lines this log's author read.
Revised: kept the header's rule-of-flight numbers out of comments; they live as named constants.
Revised: one extraction beyond comments: Drift's swerve order became `AheadThenLeftThenRight(heading)`,
so its comment could go. Same array, same order.

Checks: `CommentHygieneTests` and the Combat tests pass (184); the fast suite passes (2290, 2 skipped);
`dotnet format whitespace --verify-no-changes` clean; the ratchet's remaining command no longer lists
either file.
