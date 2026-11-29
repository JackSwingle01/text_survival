# #405 Ratchet: comments — Content.cs, Effects.cs

Hypothesis: both files sit just over the 10% limit (Content 40/364 = 11%, Effects 11/98 = 11.2%).
Deleting restated-code comments, merging two-line reasons into one, and extracting
`Effects.TreatmentFloor` (the floor was computed twice, once with a comment) brings both under with no
behaviour change. No scout or design-review sub-agent: the change is comment edits plus one pure
extraction in two files, and the suite is the check.

Revised: no seams to agree; the check is `CommentHygieneTests` plus the fast suite, unchanged.
Revised: the comment block above `ContentOverrides` described `Content` (load-time checks, never
saved); moved those lines onto `Content` itself and shortened both.
Revised: code review done inline rather than by sub-agent: the diff is 40 lines of comments and one
extracted expression, read line by line; no review fix commit.

Result: Content 32/356 (9.0%), Effects 9/96 (9.4%). Both off `OverCommentLimit`. The ratchet's
remaining command lists neither. Fast suite: 2311 passed, 2 skipped, 0 failed.
