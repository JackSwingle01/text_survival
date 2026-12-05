# Ratchet: no catch-all arm in an enum switch expression

Hypothesis: a catch-all arm (`_ =>` or `var x =>`, no `when`) on a switch expression over an enum defeats
Sim.csproj's CS8509-as-error, so a new enum value silently takes the catch-all (or its throw, at run time).
Only the semantic model knows a switch's governing type (about half of Sim's catch-alls are over classes,
tuples or ints), so the check needs Roslyn. Plan: an architecture test, `EnumCatchAllTests`, that builds a
`CSharpCompilation` of Sim's sources and reports through `WhereThingsGoTests.CountRatchet` against an
exception list keyed `File.cs:Member` with a count, so the ratchet's `remaining` command reads it with awk
like the other lists. No Sim code changes, no Sim.csproj change.

Mechanism, (a) over (b): an analyzer project would run on every build, could not report a stale entry
without a compilation-end action and an AdditionalFiles list outside the test convention, and adds a
project for one rule. The test fits the existing ratchets (list in a test file, `CountRatchet`'s messages
for new and stale entries) and is cheap enough: measured in Release on 4 cores, 2.37 s single-threaded,
then 1.3-1.5 s (trx duration) once parsing and binding run per file in parallel. Binding dominates (about
1.8 s of 2.3 s before parallelising); parse 0.45 s.

The compilation references the running runtime's directory (Sim has no package references) and adds the
SDK's implicit usings as a tree. A switch whose governing type fails to resolve fails the test rather than
being skipped, so a missing reference or using cannot hide a catch-all.

Revised: `Microsoft.CodeAnalysis.CSharp` was not in Sim.Tests; added 5.0.0 (C# 14). The container's SDK
compiler is 5.9.0, so `LanguageVersion.Latest` covers what Sim uses.

Revised: a catch-all arm whose expression is itself a switch printed the whole nested switch; the hit's text
is the arm's first line.

Found: 79 enum catch-alls in 73 members; 25 are `throw` arms, 54 give a value. 2 are `var x` arms (both
`throw`). 43 other catch-alls are over classes or structs (tuples) and are not flagged; none is over a
nullable enum.

Red: with an empty list the test fails with 73 "has N enum switch catch-alls (allowed 0)" entries, each
with its line (e.g. `CombatAI.cs:StateAllows:218: FighterState: _ => action == CombatAction.Wait`). With
`Clues.cs:Holds` raised to 2 and a made-up `Body.cs:Gone`, it fails with "is down to 1 ... lower its count"
and "has no enum switch catch-alls left: take it off EnumCatchAll". With the list, green.

Ratchet section `enum-catch-all` in `documentation/ratchets.md`, batch 5 (about 15 PRs). Job checked
against `StateAllows` (`Gone or Down => action == CombatAction.Wait`) and `Clues.Holds` (every
`ClueWhen` has an arm, so the throw is deleted).

Follow-up: `doc_dates.py fix` in this worktree rewrote the `Last modified` line of 93 other docs (dates
from history this checkout reads differently); reverted, only `ratchets.md` kept.
