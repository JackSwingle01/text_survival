# Ratchet one-type-per-file: Injuries.cs, Remedies.cs (#933)

Hypothesis: a move only. `Injuries.cs` sits in `Sim/Body/` and holds a part of the partial `Body`,
so it keeps that part (`Blow`, `InjuryFor`, `SiteOf`, `SetCondition`) and `Injury` and `InjuryHealing`
get their own files beside it, with no folder. No type is named `Remedies` there but `Remedies`, so
`Remedies.cs` keeps it and moves into a new `Body/Remedies/` with `RemedyEffect.cs`. No behaviour
changes; the world fingerprint proves it.

- Revised: no scout or design-review sub-agents, as in #863's run. The ticket fixes every placement
  rule, and the fingerprint and the fast suite check the result.
- Revised: `InjuryKind`, `InjurySite` and `Dressed` go with `Injury`, the type in the file that uses
  them. `InfectionRates` is used by none of the file's types (`Infection` and `Content` read it), so
  the call is unclear and it stays in `Injuries.cs` with the file's main type. Moving it to
  `Infection.cs` would touch a file outside the batch.
- Revised: `EffectChange` stays in `Remedies.cs`: `RemedyEffect` and `Remedies` name it once each, so
  it stays with the main type.
- `Injuries.cs` lost its `using System.Text.Json.Serialization;`; `Injury.cs` carries it.
- Revised: the comment ratchet failed for `Injury.cs` (13%); its comments were within the limit inside
  `Injuries.cs`. It goes on `OverCommentLimit` at 13, as the job's "any list a failing test names"
  says. No comment was edited.
- `.github/parentheticals-allowed.txt`: `Injuries.cs` 7 splits into `Injuries.cs` 1 and `Injury.cs` 6;
  `Remedies.cs` 1 follows the file to `Body/Remedies/Remedies.cs`.
- `injuries.json`'s header names `InjuryKind (Injuries.cs)`; it now says `Injury.cs`.
- No other references: no stryker glob, `mutation-paths.txt` line, `SimFile` lookup or current doc
  names either path. `EnumCatchAll`'s `Injuries.cs:InjuryFor` and `Injuries.cs:SetCondition` keys stay
  true: both members stay in `Injuries.cs`.
- Checks: the fast suite passes after the `OverCommentLimit` entry (3085 passed and the one comment
  failure before it; the three architecture classes rerun green). The fingerprint is the same on seeds
  1 to 4. The ratchet's remaining command no longer prints either file.
- Revised: no `mp:code-review` pass. The diff is a line-for-line move plus list entries, and the
  fingerprint is a stronger check of a move than a read.
