# Cleanup: multipliers named by the naming table

Hypothesis:
- Changes: names of unsaved multipliers and offsets that use Modifier, Multiplier or Scale, which the naming
  table in `principles-code.md` does not have, renamed to its suffixes: `BodyTiers.cs` (`LayerMultiplier`,
  `LostBloodScale`, `ShortBreathScale`, `CirculationScale`, `LoadScale` are 0-1 with baseline 1: Pct;
  `muscleModifier` is added: Delta; `sizeModifier` is a multiplier around 1: Factor), `Map.TraversalModifier`
  (0.8-1.2, multiplied: `TileTraversalFactor`, since `Surface.TraversalFactor` is another thing), and
  `Pools.MaxRevealMultiplier` (Factor).
- Affects: no behaviour. One test reads `Map.TraversalModifier`.
- Check: build, the world fingerprint (cleanup_proof.py), the fast suite.

Revised: `CombatUnit.BoldnessModifier` and `SignalModifier` are the worst offenders (added: Delta), but they
are saved fields of an encounter, and a cleanup run may not change the save format. Left as they are.
Follow-up: rename `BoldnessModifier` and `SignalModifier` to Deltas with the save fixture regenerated.
