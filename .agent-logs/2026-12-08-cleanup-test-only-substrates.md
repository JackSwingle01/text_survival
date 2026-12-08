# Cleanup: the Sim names only the substrates it reads

## Hypothesis

The Sim should hold only what the game runs (the concept of the earlier test-only-members cleanups).
`SubstrateProfile` names six substrates; play reads only `Rock` (`Ground.Substrate`, for stages and
caves). Every other ground comes from its terrain row's `substrate` (`SubstrateProfile.For`). `Loam`,
`ForestFloor`, `Slope`, `Peat` and `IceSheet` are read only by the ground, surface and conservation
tests, so they move into `TestKit`, read from `Content.Tables.Substrates` with no visibility widened
and no assertion changed.

Proof class: refactor.

## Revisions

- Revised: began also moving `Pools.ExpectedTree` into `TestKit`, but that widens the private
  `ExpectedChop` overload, which the 2026-12-07 run judged not worth it. Left as it was.
- Revised: also shrank the load check's `CodeSubstrates` to `rock`, but the proof refuses any change
  to `Content.Tables.cs`, so the list stays as it is.

## Left alone

- `Scent.FullLevel`: one of a named scale of levels; only tests read it, but deleting it splits the set.
- `Ground.Column.StandingWaterDepthM`, `Pools.ExpectedTree`: seams over private state.
- `CombatUnit.BoldnessModifier` and `SignalModifier` hold Deltas (naming table), but `CombatAI.cs` is claimed.

## Follow-ups

- `Content.Tables.CodeSubstrates` ("names the game's code asks for") lists six substrates the code no
  longer names (all but `rock`); every terrain row's substrate is checked to resolve anyway.
- Rename `CombatUnit.BoldnessModifier`/`SignalModifier` to `...Delta` once `CombatAI.cs` is free.
