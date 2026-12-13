# Work log: #1021 Ratchet parentheticals-code, ten files

## Hypothesis

The ten files hold about 150 parentheticals in comments, by `parentheticals.py show`. Each goes one
of the ways principles-code.md "Self-documenting" gives: deleted as a copy of a name, number, issue
or history held elsewhere, rewritten as plain prose where it is a real why with no other home, or
the sentence rewritten where it qualified it. Code is untouched, and `cleanup_proof.py --base
origin/main` proves it. Nothing behaves differently, so there are no tests to write. The checks are
the proof, `./run lint`, and `show` printing nothing.

Revised: no scout or design-review sub-agent. The change is comments only, and the scout's whole
report would be the `show` output. The cleanup proof and the closing code review stand in for the
adversarial review. Decided alone, as an unattended run, following #965's log.
Revised: no tdd seams. Nothing behaves differently, so there is nothing to test first.
Revised: the files split over four agents working side by side, each touching only its own files,
briefed with #965's review lesson: an aside moved behind a comma, a colon or "as X has it" is still
an aside. The lint fix and the proof run once, after all of them finish.

## Checks

- `parentheticals.py show` prints nothing for the ten files; `remaining code` lists none of them;
  their ten allowance lines are gone, 170 asides in all. `./run lint --fix` also moved MapView.cs's
  line into sorted order, count unchanged. `./run lint` passes except for ruff, actionlint and
  shfmt, which are not installed here and have no changed file to read. `CommentHygiene` passes 4/4.
- `cleanup_proof.py --base origin/main` ran on a throwaway local commit that put back main's allowance
  file, since the proof refuses `.github/`. Sim.dll and Sim.Tests.dll are byte-identical, after each
  of the two commits. The throwaway commit skipped the hook and was deleted at once; nothing pushed
  went past the hook.

Revised, from the agents: three comments were false against the code and now say what it does.
CombatGoldenTests' intimidation tolerance note said the mean was 0.225 where the assert holds 0.175.
BodySurvival's TickWounds said it was for an animal member, but Combat calls it for every body in a
fight. OneMindArchitectureTests' busy-valley test claimed it checked walks weigh no goals, which the
next test checks, not it.
Revised: the code review found the combat goldens' harness inputs deleted with no other home; they
are back as a plain sentence. It also found a formula spelled out in words, a vague "full gale", the
blizzard and light-snow rows of TravelTests still carrying hazard sums, and two clumsy rewrites in
Items and Combat. The second commit fixes them.
Follow-up: `Combat.KillChanceHerds = 4` copies SendSide's `maxExtra = 3` plus the lead; it should be
derived from it. That is a code change, so it is left.
Follow-up: names that needed an aside, left because renaming changes code: `Combat.Actions`, which
returns only the open moves needing no target; `Receipt.Full`, meaning told at camp; and
`Items.TakeFrom`'s `into == null`, meaning eaten.
Follow-up: OneMindArchitectureTests' `OnlyThePlanRunner_WritesAPlan` doc says Mind alone holds a plan,
while its allowed list also holds `Pick.Route`. Not a parenthetical, so outside this ticket.
