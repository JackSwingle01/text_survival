# #513: Sensed kind and Populate start sizes from arrival rows

Hypothesis:
- Changes: Needs.cs (Sensed gains a SensedKind, readers switch on it), Population.cs (start sizes read ArrivalRow), the tests that build a Sensed, sample-save.json
- Affects: the saved shape of a sighting (a kind is written), so Save.Format changes; Populate's rng draws stay the same only if each row's bounds equal the old literal
- Stays green: SaveFixtureTests, SaveTests, HuntGateTests, PileFeedingTests, CacheTests, the fast suite
- First red: a Sensed test that reads Kind fails to compile (no Kind), then SaveFixtureTests fails on the new "Kind" property

Revised: the quick suite's NoSpeciesNamedInCode ratchet counted Species.X twice per start group with StartSize(Species.X, rng) → SpawnStart(world, species, start, rng) names it once
Follow-up: Population.Renew still repeats the arrival-size formula inline (line 268); Members now holds it
