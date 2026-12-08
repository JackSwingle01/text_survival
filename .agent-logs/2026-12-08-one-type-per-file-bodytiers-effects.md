# One type per file: BodyTiers.cs and Effects.cs (#904)

## Hypothesis

Today (scouted by hand: a mechanical move, so no scout or design-review agents): `Sim/Body/BodyTiers.cs` holds
`TissueReads`, `BloodAndBreath`, `Faculties`, `Fitness`, `Alive` and `BodyReadOut`, plus the bodiless
`AbilityContext` and the enums `Faculty`, `CrippledBy`, `Impairment`; no type is named `BodyTiers`.
`Sim/Body/Effects.cs` holds `BodyEffect`, `EffectDrive`, `EffectDef` and `Effects`, plus bodiless records and enums.
References: `OneTypePerFileTests.MultiTypeFiles`, two comments in `BodyTierTests`, one in
`ConditionsArchitectureTests`, `stryker-config.json`'s `mutate`, `clean-room-architecture.md` and
`verification.md`. Behaviour must not change: the world fingerprint checks it.

Plan: split by line ranges with a script (text kept byte for byte), into `Body/BodyTiers/` (the old file goes) and
`Body/Effects/` (keeps `Effects.cs`), then point the references at the new paths.

## Revised

- Revised: satellites. `AbilityContext`, `Faculty`, `CrippledBy`, `Impairment` go with `Faculties` (every use in the
  old file is there). `EffectKind`, `EffectHolder`, `HeldEffect`, `EffectGrowth` stay with `Effects` (its step reads
  them most). `GrowthDef`, `FreezingDef`, `GrowthStep`, `AirBand`, `NauseaDef` go with `EffectDef`, whose fields they
  are typed by.
- Revised: BodyTiers.cs's file comment ("Each tier reads only those below...") goes at the top of `TissueReads.cs`,
  the lowest tier, as the comment was at the top of the old file. Decided unattended.
- Revised: the comment ratchet failed on three new files (`EffectDef.cs` 24 %, `Fitness.cs` 14 %, `TissueReads.cs`
  11 %): the same comments over fewer lines. Added them to `OverCommentLimit`, as the job allows, rather than edit
  comments the job says to keep.
- Revised: `verification.md`'s Stryker lines now name `Body/Effects/` (the glob widened to it); its dated
  2026-11-21 score is history and stays. `mutation.yml`'s step name ("Effects.cs") and `mutation-paths.txt`'s
  comment still read true and stay.

## Follow-ups

None.
