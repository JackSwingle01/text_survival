# #501: Ratchet: comments — Ground.cs, Items.cs

Hypothesis:
- Changes: comments only in `rebuild/Sim/Ground.cs` (69 comment lines of 635 non-blank, 10.9%) and
  `rebuild/Sim/Items.cs` (93 of 646, 14.4%); their two entries in `CommentHygieneTests.OverCommentLimit`.
  Ground needs at least 6 comment lines gone, Items at least 29.
- Affects: no behaviour. Renames, if any, are private or local; public names are read across the Sim, Web and tests.
- Stays green: the fast suite with no test changed but the list; `CommentHygieneTests`.
- Check: `CommentHygieneTests` and a Release build after each file; the fast suite before the PR.

Revised: no scout or adversarial design review sub-agents: the change deletes and shortens comments in two files
and touches no code path; the ratchet test and the fast suite are the whole risk, and the code review at the
end challenges which whys were kept (as #488 did).
Revised: no new test (tdd skipped): the ratchet test is the red (it fails once a file is under the limit and still
listed) and green.
Revised: every change is a comment deleted or shortened, no renames: section headers, restated defaults and returns,
and field docs that point at other modules went; kept the reasons (ledger conservation, frozen pore water as a solid,
the never-dropped sliver, CanBeWornTo's wasm initializer, sorted dictionaries, the reversed removal). Ground 10.9% →
9.0% (56 of 622), Items 14.4% → 9.8% (60 of 613).
Checked: `CommentHygieneTests` and `ArchitectureTests` pass (22); fast suite 2712 passed, 2 skipped; the ratchet's
remaining command prints neither file.
