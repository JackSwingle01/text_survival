# #542: Fire verbs name the dry stick

Hypothesis:
- Changes: Activity.cs (AddFuel, StartFire gain Pieces), Fire.cs (refusal, PutOn, TakeTinder pass chosen pieces; verbs offer PieceWays variants), Wetness.cs (wetness of chosen pieces), Work.cs (NotHeld internal)
- Affects: saved Activity shape (fixture), NPC fire tending (Pieces null, unchanged), fire verb Variants in the web page
- Stays green: FireTests, WetTests, PieceChoiceTests, NpcFireTests, SaveFixtureTests (after regenerating)
- First red: a new FireTests case adding a named dry stick fails to compile (AddFuel has no Pieces)

Revised: Fire.cs may not call Work (ArchitectureTests.Fire_DoesNotDependOnWork) → a local NotHeld in Fire.cs; Work.NotHeld stays private
Revised: Activity.cs and Wetness.cs went over the 10% comment limit → dropped the two new doc comments
