# #396: Remove the unused Aggression stat

Hypothesis:
- Changes: species.json (13 `aggression` fields and the header comment), Content.Tables (SpeciesRow, ToStats, the
  range check), Species.cs (SpeciesStats), ContentStrictTests (its aggression range case), Tune's
  specs/combat.json (the wolf and bear aggression parameters, which would no longer resolve).
- Affects: nothing in play; no code reads `SpeciesStats.Aggression` (grep across rebuild/). The old game's
  `Aggression` (Actors/, Combat/) is a different codebase and stays.
- Stays green: ContentTests, ContentStrictTests, Tune.Tests' TheShippedSpecs_Load_AndStartAtTodaysValues.
- First red: with the row field gone, the loader (UnmappedMemberHandling.Disallow) refuses species.json's
  leftover `aggression` fields: all 189 content tests fail.

Revised: no separate scout or design-review sub-agents: the grep for `aggression` is the whole blast radius
(four code/data files, one test row, one Tune spec), decided here unattended as not worth a fresh context.
Revised: ContentStrictTests' "aggression in 0-1" case was the only test of that range check → replaced with a
negative boldness case so the remaining check (boldness and cohesion not below 0) keeps one; its message now
says "not below 0" rather than a dangling "not below".
Revised: Tools/Tune/runs/2026-11-21-shakedown/ still names wolf.aggression and bear.aggression → left: it is
a past run's record, not read by any test or tool default.
Revised: documentation/clean-room-architecture.md's row "`Aggression` | nothing: never read | removed" already
states the outcome → left as is.
Revised (review): Standards and Spec reviews found no violation and nothing missing. Standards noted species.json's
header calls threat, boldness and cohesion "the morale numbers" while GLOSSARY.md avoids "morale" → kept: the
wording is older than this change and names the group, not Boldness; out of this ticket's scope.
Follow-up: Threat, Boldness and Cohesion travel together through SpeciesRow, ToStats and SpeciesStats (a data
clump, as Motion once was); bundling them is for whoever settles "boldness sits on the species row and in
temperament both" (#386).
