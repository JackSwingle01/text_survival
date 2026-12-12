# Work log: #965 Ratchet parentheticals-code, ten files

## Hypothesis

The ten files hold about 200 parentheticals in comments, by `parentheticals.py show`. Each goes one
of three ways under principles-code.md "Self-documenting": deleted (a copy of a name, number, issue,
review or history held elsewhere), rewritten as plain prose (a real why with no other home), or the
comment goes whole. Code is untouched: `cleanup_proof.py --base origin/main` proves it. No
behaviour changes, so there are no tests to write. The checks are the proof, `./run lint`, and
`show` printing nothing.

Revised: no scout or design-review sub-agent. The change is comments only, and the scout's whole
report would be the `show` output. The cleanup proof and the closing code review stand in for the
adversarial review. Decided alone, as an unattended run, following #949's log.
Revised: no tdd seams. Nothing behaves differently, so there is nothing to test first.
Revised: the files split over five forks working side by side, two files each. Each fork touches
only its own files. The lint fix and the proof run once, after all of them finish.
