# Ratchet one-type-per-file: Core/Agent.cs, Core/Ids.cs (#1019)

Hypothesis: a pure move. `Core/Agent.cs` becomes `Core/Agent/` with `Agent.cs` and `Agents.cs`; `Core/Ids.cs`
names no type, so it goes, and each of its 18 types gets a file in `Core/Ids/`. No reference to either path
outside the ratchet's own list, `.github/parentheticals-allowed.txt` and dated docs; `OneMindArchitectureTests`
matches `Agent.cs` by file name, and the file keeps that name and the `FromInput` it allows. The world
fingerprint stays the same.

Revised: the unattended run skipped the scout, design-review and tdd sub-agents: the job is a mechanical move
the issue spells out, with no seam and no behaviour, and its checks (the ratchet test, the fingerprint, the
fast suite) are the gate.

Revised: `CommentHygieneTests` failed once `Agent.cs` held only `Agent`: 4 comment lines are 13% of the
smaller file. Added `["Agent.cs"] = 13` to `OverCommentLimit`, the list entry the job allows, rather than
deleting comments, which the job forbids.

Revised: the parenthetical allowance for the two old paths split across the new files, by what
`parentheticals.py show` counts in each: Agent 3, Agents 2, CacheId 2, RackId 2, SnareId 2, StreamName 1.
