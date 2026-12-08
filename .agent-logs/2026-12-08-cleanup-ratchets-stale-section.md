# Cleanup: ratchets.md lists a retired ratchet

Hypothesis: `documentation/ratchets.md` still has a `## middle-dot-facts` section although #867
retired that ratchet (`MiddleDotLines` is gone from `PlayerTextTests.cs`). #868, retiring
not-in-actiongen, was based on the file before #867 and its merge put the section back. Its
`remaining` command now prints nothing, so the daily ratchet run would file a "retire" issue for a
ratchet already retired. Deleting the section is the whole fix; nothing in code reads it.

Checked: `ratchets.py run --dry-run` on main's file prints "Ratchet: middle-dot-facts — retire";
on the fixed file it prints only comments, enum-catch-all and one-type-per-file.

Follow-up: stale pointers in `documentation/rebuild/2026-12-04-code-cleanup-backlog.md`
(`HerdBehaviorProblem` is now `SpeciesBehaviorProblem`, `Animals/Fauna.cs` is
`Animals/Fauna/Fauna.cs`) and `documentation/verification.md` (`BleedMlPerHour` is no longer an
effect readout).
Follow-up: `Work.DoneKg` is saved and never written or read.
