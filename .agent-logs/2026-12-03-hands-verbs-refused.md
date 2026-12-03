# #510: Hands verbs refused when Dexterity is at zero

Hypothesis:
- Changes: Work.Needs (Wash, PickUp, PutDown), Fire.Refusal (AddFuel, LightTorch, GatherCharcoal), Stations.Refusal (PutOn), CrippledVerbsTests
- Affects: what Verbs.At lists and Sim.Step refuses for a body with no working arm or unconscious
- Stays green: CrippledVerbsTests, VerbsTests, the fast suite
- First red: BothArmsDestroyed_RefusesTheOtherHandVerbs_ThroughRefusalAndStepAlike fails on Refusal being null (or not a MissingFaculty)

Revised: `activity is AddFuel` in Fire.cs binds to the AddFuel method, not the record → qualified as Survival.AddFuel.
