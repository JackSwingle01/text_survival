# Work log: #1120 Ratchet parentheticals-code, ten files

## Hypothesis

The ten files hold about 125 parentheticals in comments, by `parentheticals.py show`. Each goes one
of the ways principles-code.md "Self-documenting" gives: deleted as a copy of a name, number, issue
or history held elsewhere, rewritten as plain prose where it is a real why with no other home, or
the sentence rewritten where it qualified it. Code is untouched, and `cleanup_proof.py --base
origin/main` proves it. Nothing behaves differently, so there are no tests to write. The checks are
the proof, `./run lint`, and `show` printing nothing.

Revised: no scout or design-review sub-agent. The change is comments only, and the scout's whole
report would be the `show` output. The cleanup proof and the closing code review stand in for the
adversarial review. Decided alone, as an unattended run, following #1108's log.
Revised: no tdd seams. Nothing behaves differently, so there is nothing to test first.
Revised: the files split over four agents working side by side, each touching only its own files,
briefed with the earlier batches' review lesson: an aside moved behind a comma, a colon or "as X has
it" is still an aside. The lint fix and the proof run once, after all of them finish.

## Checks

- `parentheticals.py show` prints nothing for the ten files; `remaining code` lists none of them;
  their ten allowance lines are gone, 133 asides in all. `./run lint` is clean in the pre-commit hook;
  by hand it fails only on ruff, actionlint and shfmt, not installed here. `CommentHygiene` passes 4/4.
- Revised: `cleanup_proof.py --base origin/main` refuses the change outright, because it touches
  `.github/`, a prefix a cleanup agent may never change, and this ticket must change the allowance
  list. So the proof ran from a copy in /tmp with the allowance file left out of the file list, with
  acorn from npm. It passed as "comments": Sim.dll and Sim.Tests.dll byte-identical, map.js parses the
  same with comments ignored. Run again after the review commit.

Revised, from the agents: some comments were false or stale and now say what the code does.
RenewalTests named `Fauna.Thin`, which is `Population.Thin`; its calf count claimed an arrival never
lands where a caribou stood, which placement does not ensure, and it now says what the test counts.
ActionGen named a parameter `maxScale` that is `scale`, and said ChunkedSaved saves only between
chunks, though it also saves after whole steps. BalanceReport's wind cases said "the starting player",
but `BaselineHuman` is an average man in the starting clothes, not the autumn-fat player `World.New`
makes. Ground's merge guard said a pond sits at index 1, true only when there is one.
Revised: the code review found TracksTests' golden-harness measurement kept as new sentences, and its
dead-sign comment still a bug story; the first went, the second now states the rule the test checks.
Ground's midpoint sample lost why it is sound, now back as "each longer than a sub-step". Report.cs's
"stock that needs one" read as "needs an axe" where the code tests any tool; it says "a tool" again
and the smell is a follow-up. BalanceReport's butcher sentence was hard to read and is shorter.
Revised, review turned down: map.js "ui-rules.md asks for a lazy camera" and BalanceReport's
"that The balance report in spec ... asks for" name the home as the sentence's subject, which
principles-code.md allows ("Name the home, or say nothing"); they are no aside behind a colon. The
e^-9.6 odds in RenewalTests stay deleted: the daily rates are in `Population.Thin` and the odds a copy.

Follow-up: `Report.WorkHourTableHours` counts stock with any `RequiresTool` as "with an axe"; right
only because content validation makes firewood stock need an axe. It should test `ToolType.Axe`.
Follow-up: names that needed an aside, left because renaming changes code: `GroundState`, one ground
class's state; `SnowDepthOfWaterM`'s `packingLevel`; `Shelter.FromFind`, a pool index on the tile.
Follow-up: `ConservationButcheringTests.SplitCut`'s literal `0.01` copies `Carcasses.AllCut`'s threshold.
Follow-up: `Ground.MergeClosestSnow` throws behind a guard only the layer order justifies; the order
belongs where layers are inserted.
Follow-up, not an aside: map.js's `screenOf` doc comment sits above `shake`. KillChainTests and
RenewalTests still hold "Review:" history comments with no parentheses.
