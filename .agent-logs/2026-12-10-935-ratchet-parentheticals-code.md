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
Revised: the files split over five forks working side by side, each touching only its own files;
the lint fix and proof run once, after.

## Checks

- `parentheticals.py show` prints nothing for the ten files; `./run lint` clean on commit.
- `cleanup_proof.py --base origin/main`, run on a throwaway commit without the allowance file (the
  proof refuses `.github/`, which this ratchet must change): Sim, Sim.Tests, Host and Host.Tests
  byte-identical; the world fingerprint is the same on seeds 1-4. The JS was checked apart with
  `same_syntax.mjs` and acorn 8.14.0: identical syntax for main.js, util.js and terrain-core.js.

Revised: the code review found two false rewrites (bakeCell's range "ends excluded", SitePools
saying the site's other features are not pools), six sentences that read badly, and asides only
moved into a comma clause that still copied a name. The second commit fixes them.
