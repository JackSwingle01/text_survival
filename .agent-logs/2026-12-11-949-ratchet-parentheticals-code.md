# Work log: #949 Ratchet parentheticals-code, ten files

## Hypothesis

The ten files hold 261 parentheticals in comments, by `parentheticals.py show`. Each goes one of
three ways under principles-code.md "Self-documenting": deleted (a copy of a name, number, issue,
review or history held elsewhere), rewritten as plain prose (a real why with no other home), or the
comment goes whole. Code is untouched: `cleanup_proof.py --base origin/main` proves it. No
behaviour changes, so no tests to write; the checks are the proof, `./run lint` and `show`
printing nothing.

Revised: no scout or design-review sub-agent. The change is comments only and the scout's whole
report is the `show` output; the adversarial review is the cleanup proof plus the code review at
the end. Decided alone, as an unattended run, following #935's log.
Revised: no tdd seams. Nothing behaves differently, so there is nothing to test first.
Revised: the files split over five forks working side by side, two files each, each touching only
its own files; the lint fix and proof run once, after.

## Checks

- `parentheticals.py show` prints nothing for the ten files; `remaining code` lists none of them;
  `./run lint` passes but for actionlint and shfmt, which are not installed here and have no
  changed file to read. `CommentHygiene` tests pass.
- `cleanup_proof.py --base origin/main --acorn <acorn 8.14.0>`, on a throwaway commit without the
  allowance file, since the proof refuses `.github/`: Sim, Sim.Tests and Host byte-identical; the
  world fingerprint the same on seeds 1-4. shots.mjs alone is "more than comments": one comment
  sits inside the `PHONE_LAYOUT` template string, JS that Chrome evaluates. With that one line put
  back, `same_syntax.mjs` passes the file; and the template's text, parsed by acorn before and
  after, gives the same syntax tree. So the change is a comment in the evaluated code too.

Revised: the aside in PHONE_LAYOUT's comment goes anyway. Keeping it would leave `show` printing
one line, which the ticket forbids; the in-string comment changes nothing Chrome runs, as above.
Follow-up: the proof with `--chrome` did not finish in 28 minutes here and was stopped, so the
page's shots were not compared. `python3 .github/scripts/cleanup_proof.py --base origin/main --out
/tmp/proof --acorn <dir> --chrome /usr/bin/google-chrome` runs it.
Follow-up: ShelterTests' "(decision 2026-11-21)" link names no decision record; WeatherTests.cs
still carries the same dead link, outside this batch.

Revised, from the forks: Verbs.cs's Make comment said structures came after recipes "until Make
takes building over"; Made() has no separate structures list, so it now says what Made lists.
IndividualsTests said "company to a caribou" over a test that spawns mammoths; it says mammoth.
Fauna's FieldMetabolismFactor cites the species-stats research doc in place of "(research §1;
Nagy 1999)".

Revised: the code review found asides moved behind a comma that still copied what the code holds
(Fauna's 0.0001 / 110 kg / 13 kcal, Scavenging.cs, Body.Eat), and four sentences that read badly
(Verbs' MissingFaculty, two ShelterTests tenses and connectives, the SCENES tile move, the worker
cost line). The second commit fixes them; the proof again gives identical assemblies and
fingerprint, and shots.mjs passes `same_syntax.mjs` but for the one PHONE_LAYOUT line.
Revised: the WeatherTests dead decision link is left to that file's own batch of this ratchet,
where it is listed in `remaining code`; no issue filed.
