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
