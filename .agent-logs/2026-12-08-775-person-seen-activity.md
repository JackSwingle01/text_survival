# #775: See what a person is doing, on hover and in the tile sheet

Hypothesis:
- Changes: Activity (ActivityDef gains a `Seen` facet: the word a watcher reads a person's activity by), SeenActivity (person words), Memories.SightingOf (a person's sighting carries its activity, and where a walk is headed), Sighting (Toward), Web/Host MapView, TileSheet and Words (the line "Traveling to camp"), Cli ViewText, Scenarios and shots.mjs (a working companion, hovered).
- Affects: a person's sighting reads Activity null today, so the hover and the sheet show only name and when; herds' words and icons stay as they are (Fauna.ActivityOf untouched). The save gains a field and enum values (Save.Format changes; fixture regenerated if SampleWorld shows it).
- Stays green: SeenActivityTests, MemoryTests, TileSheetTests, GameHostTests, SaveTests, ActivityDeclarationTests, the fast suite.
- First red: a new SeenActivityTests case, a companion gathering in view, fails on the player's sighting of it reading Activity null.

Revised (review): Map.DirectionTo throws beyond one step → the heading words read by Tracks' larger-axis rule, moved to Map.
Revised (review): Steps[0].At can be the tile underfoot or a Flee step → Toward is Company.Destination.
Revised (review): an NPC's Doing is null on the minute an activity ends (tile arrival, one-minute acts) → a person with no activity and a destination reads Traveling toward it; with neither, nothing.
Revised (review): carrying fuel by the pack alone would show leftover branches → a walk with no source step left in the plan (Gather, PickUp, TopUp, Butcher, Hunt) and fuel that needs a fire going (branches, firewood) in the pack.
Revised (review): a default "Working" word would hide an undeclared activity → every ActivityDef declares Seen, held by WhereThingsGoTests.EveryActivity_HasEveryFacet.
Revised (review): CLI and hover print the host's activity string → one phrase (Names) serves MapView, TileSheet and the CLI; main.js unchanged.
Revised: seams decided without a person (unattended): Memories.Seen for a seen person's Activity and Toward (Sim); the host's map sightings and tile sheet lines (GameHost); the facet law in WhereThingsGoTests.
