# Ratchet: player text never joins facts with · (#609)

- Hypothesis: copy the em dash check in PlayerTextTests, with a per-file count of lines holding `·` (lines move, counts don't), so a new one fails naming file and line and a fixed one forces the count down.
- Counts taken from grep over the same roots, comments skipped: 4+3+3+1+27+2 = 40 lines (issue said about 30).
- Added `middle-dot-facts` to dev/ratchets.md (batch 3); dry run shows its first issue.
