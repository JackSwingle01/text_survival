# Ratchet enum-catch-all: Map.Step, Names.Wound, Narration.Change/EncounterResult/Of (#1117)

Hypothesis: five catch-alls become explicit arms or are deleted; behaviour unchanged for named values.

- Map.Step, Narration.Change, Narration.EncounterResult, Narration.Of(WashedIn): every value had an arm, catch-all deleted.
- Names.Wound: catch-all became `InjuryKind.Internal`.
- Removed five entries from EnumCatchAll. EnumCatchAllTests pass; fast suite 3436 passed.
