# #917: What an agent is seen doing comes from its plan; SeenActivity goes

Hypothesis:
- Changes: Sighting (Memory.cs) holds the plan's Stat, the current StepVerb, or an activity's save key in place of SeenActivity; Memories.SightingOf/ActivityOf read them (a held fighter reads "fight", one asleep "sleep", one with steps its plan's stat and step, else its activity or Choice); names.json gains Stat, StepVerb and an Activity table keyed by ActivityDef.Save; ActivityDef loses Seen/SeenWhere/SeenAs/HasSeen and every declaration its Seen; Names.Doing formats "Food · waiting"; Words.ActivityIcon keys off step (and stat for Food's wait) or the activity's key; save fixture regenerated.
- Affects: the map hover and tile sheet's Activity line for herds and people (#642, #775, #897); CarryingFuel goes (a fuel runner reads by its Fire step); an idle herd with no plan reads "Waiting", not "Resting"; prey the player fights reads "Fighting", not its stale Choice.
- Stays green: NamesTests, MemoryTests, TileSheetTests (rewritten lines), SaveFixtureTests after regen, WhereThingsGoTests (HasSeen check replaced by a name check).
- First red: SeenFromPlanTests.APackWaitingOnFood_ReadsFoodAndWaiting fails on a Sighting with no Stat/Step (it reads Resting).

Revised (review): Steps[0] names the act at the step's tile, not the walk there → walking (Travel, or no activity with a destination) to a step elsewhere reads Go, or Flee/Follow when that is the step; the step shows only at its tile.
Revised (review): a kept Wait step goes on while Decide eats, flees or takes carrion (Deciding.cs:173-186) → the Wait step shows only while the activity is Wait or Rest or none; otherwise the activity's own name, with no stat.
Revised (review): an idle animal by day chooses Wait, not Rest (Gathering.cs:335) → the wait activity's own name is "resting"; the Wait step's is "waiting", which is the split #917 asks for.
Revised (review): group[0] alone may have left the fight → a group reads fighting when any member is held.
Revised (review): a grazer waiting on snowed-over grazing runs WaitOn too → the target icon for a Food wait only for predators.
Revised: "never the plan's target or destination" (spec) against #897's "to camp" → the heading shows as a compass direction only; "to camp" goes, and Names.Doing loses its camp parameter.
Revised: CarryingFuel/BringingFuel read the pack and steps, not the plan → it goes; a fuel runner reads "Warmth · walking east". The "working" scenario gains its Warmth plan.
Revised: the tests went in before the code but their first red was the build (Sighting had no Stat or Step), not an assertion → kept; each case's reading is checked green after.
Revised: WhereThingsGoTests' HasSeen rule (a pre-existing test) → it now asks that each activity's save key be named in names.json Activity, and that the table names nothing else; the Content load checks only that its words are words, since the activities are code.
Revised: SeenActivityTests (pre-existing) goes for SeenDoingTests; PersonSeenTests, MemoryTests' grazing herd, TileSheetTests' walking and working cases and SampleWorld's sightings now read stat, step or activity key.
Revised: regenerating the save fixture also turned two "rest" kinds to "sleep" → main's fixture was already stale there (regenerated on origin/main gives the same two lines); kept.
Follow-up: Phase2GateTests.ThirtyDays_SaveAndLoadAtDay15_MatchesAStraightRun and Phase3GateTests.MixedRun_SavedAndLoadedEveryFewSteps_IsByteIdenticalToAStraightRun (Slow) fail on origin/main too: CaloriesKcal differs after a load.
Follow-up: Narration.GoesLine keeps its own per-stat phrases ("goes for food"); names.json Stat could feed it.
Revised: PlayerTextTests forbids "·" joining facts (ui-rules, one fact to a line) → the reading is one phrase, the step then the stat: "Waiting for food", "Walking east for warmth"; the stat is left off where the step already says it (eat for food, drink for water, rest for rest). Stat words read after "for": Rest "rest", Dirty "a wash".
Revised: CommentHygieneTests put Activity.cs, Memory.cs and Names.cs over the comment ratchet → the new comments shortened, Activities.Save<T>'s dropped.
Revised (review): a pack closing on prey walks to a Hunt step and read "Walking east for food", a weaker warning than before → a Hunt step, like Flee and Follow, is a way of moving and reads as itself on the walk: "Hunting east for food".
Revised (review): the sheet's icon leaned on Names.Doing and Words.ActivityIcon agreeing (a null-forgiving "!") → it asks both; the herd's sheet test compared the sheet with Names.Doing itself → it compares the sheet's line with the map hover's.
Follow-up: a pack fleeing under a kept Wait step runs by Travel and reads "Walking", not "Fleeing": the flight is in its Choice, not its steps. A step at its own tile reads as that step whatever the agent does there meanwhile (eating at a Fire step). Both need a way to know an activity is a step's own act without a second mapping.
Follow-up: the activity icons in Words.ActivityIcon are a third list keyed by save key beside the declarations and names.json Activity; only TileSheetTests ties them.
