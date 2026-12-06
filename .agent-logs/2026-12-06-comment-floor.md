# Comment limit: a floor of comment lines every file may have

Hypothesis: the coming one-type-per-file ratchet splits small types into their own files. A split-off
record of 8 non-blank lines with a one-line `///` why is at 14%, over `CommentHygieneTests`' 10% limit, so
the split would force deleting good comments. A floor of comment lines any file may have, whatever its
share, removes that pressure without loosening the limit on real files. Measured on Sim: the comment
blocks directly above top-level types run 0 lines (258 types), 1 (209), 2 (64), 3 (22), 4+ (14), so a
floor of 3 covers about 95% of them.

Evidence:
- `CommentHygieneTests` green; no `OverCommentLimit` entry drops under the floor today.
- probe file (deleted): 3 comment lines in 9 lines passes; 4 fails with the new message.
