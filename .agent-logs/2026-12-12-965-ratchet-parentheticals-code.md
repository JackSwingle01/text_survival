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

## Checks

- `parentheticals.py show` prints nothing for the ten files; `remaining code` lists none of them;
  `./run lint` passes except for ruff, actionlint and shfmt, which are not installed here and have
  no changed file to read. The `CommentHygiene` tests pass, and so does `node --test page.test.mjs`
  (56/56).
- `cleanup_proof.py --base origin/main --acorn <acorn 8.14.0>` ran on a throwaway commit without the
  allowance file, since the proof refuses `.github/`. Sim.dll and Sim.Tests.dll are byte-identical,
  and page.test.mjs parses the same with comments ignored.

Revised, from the forks: the forage golden's comment in PoolsTests gave a first-hour food figure
(0.3264) that the asserts no longer hold (0.5508); its copied numbers and their history went.
Food.cs's roam comment said "hyena" where the code checks for any scavenger; it now says scavenger.
WeatherTests' dead "(decision 2026-11-21)" link went: no record of that day covers tile wind.
Revised: the code review found about fifteen asides moved behind a comma or "as X has it", not
decided. Among them were Gens' Sim.Surroundings, Update and loader asides, Fire's Items.AddKg,
Refusal and cold-pit asides, Make's §3.7, and the ui-rules and cells notes in page.test.mjs. The
second commit deletes them or rewrites them as plain prose. The "old game: ..." test comments in
PoolsTests now state the rule each test checks, not the old bug. Gens' wind level names
Exposure.WindAt, where its scale is set. The proof passes again on the second commit.
Follow-up: CarcassTests keeps "Old 78.90653121028166 kg of the careful ledger", a copied number
outside any parentheses, so this ratchet does not reach it. Left as it is, outside the ticket's items.
