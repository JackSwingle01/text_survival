# Work log: #935 Ratchet parentheticals-code, ten files

## Hypothesis

The ten files hold 477 parentheticals in comments, by `parentheticals.py show`. Each goes one of
three ways under principles-code.md "Self-documenting": deleted (a copy of a name, number or member
of an open set held elsewhere), rewritten as plain prose (a real why with no other home), or the
comment goes whole. Code is untouched: `cleanup_proof.py --base origin/main` proves it, with
identical assemblies for the C# and identical syntax for the JS. No behaviour changes, so no
tests to write; the checks are the proof, `./run lint` and `show` printing nothing.

Revised: no scout or design-review sub-agent. The change is comments only and the scout's whole
report is the `show` output; the adversarial review is the cleanup proof plus the code review at
the end. Decided alone, as an unattended run.
Revised: no tdd seams. No behaviour changes, so there is nothing to test first; the cleanup proof
is the check.
Revised: the files split over four forks working side by side, each touching only its own files;
the lint fix and proof run once, after.
