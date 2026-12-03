# Cleanup: "Where things go" names the checks that exist

Hypothesis: the architecture doc's "Enforcement to add" list is done (all twelve tests are Facts in
`WhereThingsGoTests`), and the notes it fed still say the work is missing: saves "store enums by name
(target state)", the Saved field row's "enum values save as numbers ... Mind and PoolDef registration is
untested", and the Species row's species names in `Fauna.cs` (the ratchet lists only `Combat.cs` and
`Population.cs`). Fix: delete the list, name each check in the rule or row it enforces, drop the stale
notes. Docs only, so the proof's class is docs.

Survey also found, not taken: about 25 Sim members only tests call (`CombatAI.WouldStand`,
`Travel.IsHazardous`, `Fire.ForecastLight`...), and two with no caller at all
(`BodySurvival.ClothingHeatStoredF`, `Ground.Impassable`); deleting the test-only ones means rewriting
tests.
