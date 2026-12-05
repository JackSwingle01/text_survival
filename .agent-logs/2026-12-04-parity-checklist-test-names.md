# Cleanup: the parity checklist names tests that exist

Hypothesis: `documentation/rebuild/2026-11-20-feature-parity-checklist.md` is the Phase 5 gate, and its
evidence column names about thirty tests renamed or deleted since the snapshot, plus three members
(`Fire.CatchUp`, `Items.StashAt`, `NpcMind.Places`) and one (`NpcMind.Opinions`) said to exist. A reader
checking a row finds nothing under the name. Fix: each stale name becomes the test that replaced it, traced
with `git log -S` to the commit that removed it (most were renamed in place, as in #334's sleep debt, #121's
pile and #106's trodden edges). Where a test went with no successor (`HeadlessOutcomes_MatchOldStatistically`,
`APatrollingPack_RangesAcrossItsLand`), its name is dropped and the row keeps the tests that remain. No status
changes. Proof class: docs.

Revised: chose this over deleting `Priorities.VitalityPriority`, which nothing calls, not even a test. Main
does not compile (`Npc.cs`, #746), so a code change cannot pass the proof's base build; a Markdown-only change
can.

Follow-up:
- `Priorities.VitalityPriority` has no caller anywhere; delete it once main builds. `Work.DoneKg` (busy file)
  and `Map.TerrainProps` (claimed file) are the same.
- The checklist's line references (`Map.cs:114`, `Work.cs:344`, `Fauna.cs:654`, `Npc.cs:55-57`...) point at
  moved code, and rows such as tile visibility (Missing, "No tile visibility yet") and wind chill (Done, though
  #444 removed wind chill) describe the game as it was. Fixing them changes statuses: a re-audit, not a rename.
- `documentation/rebuild/2026-11-21-body-review.md` names seven tests that no longer exist; left alone as a
  dated review.
