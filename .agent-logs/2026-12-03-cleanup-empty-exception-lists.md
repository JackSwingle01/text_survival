# Cleanup: retire the empty exception lists

Hypothesis: four architecture checks still carry an exception list that their burn-down emptied:
`NotYetSwept` (CommentHygieneTests), `NoBodyProfileYet` and `NoUiKindYet` (EveryActivity_HasEveryFacet)
and `ClockHourNights` (OneNightRule). None has a `dev/ratchets.md` section, so no run will ever retire
them. An empty list is an invitation to add a breach back, and the ratchet code around it (`SetRatchet`,
`CountRatchet`, `SweptFiles`) is a layer that only forwards. Each check now reports every hit directly,
with the same fix text. Passing runs are unchanged; only a failure's message differs. Tests, not Sim, so
the proof's class is refactor (identical Sim assemblies, same fingerprint).

Left alone:
- `BurnTimeOutsideFire` is empty too, but it has a `dev/ratchets.md` section: the ratchet run files its
  "When empty" issue, so this PR stays out of its way.
- `TierBreachesToday` (BodyTierTests) is empty, but `AReadOfAHigherTier_IsFound...` asserts the ratchet
  messages of `TierProblems`; dropping the list means changing those assertions, which a cleanup doesn't do.

Survey notes for later: `SpeciesNamedInCode` (Combat.cs SelectFormation, Population.cs 26) is debt on a
count ratchet with no `dev/ratchets.md` section, so nothing burns it down.
