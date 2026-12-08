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
Revised: the sample save's own NPC sighting read "Sleeping", and the NPC's sighting of the player "Cooking" → fixture regenerated with the companion remembered carrying fuel home (Toward), save-format.md's sample list says so.
Revised: Slow gates Phase3Gate.MixedRun and Phase2Gate.ThirtyDays fail on origin/main too ("no tree felled", strings differ) → left alone, not this ticket's.
Revised (review): the person/animal split in SightingOf was a mind-kind check (decision 2026-12-07-one-mind-for-every-agent) → one reader for every agent through ActivityDef.SeenAs; Fauna.ActivityOf goes; an animal's kept Choice is read through Mind.LastChoice; Eat reads Grazing from forage and Eating elsewhere, Drink reads Drinking (herds drinking or at a kill no longer read "grazing"); a herd on the move now reads where it is headed too.
Revised (review): ui-rules "an icon means one thing" (hunting is not the fight's crossed swords) → Hunting takes ui/target, as the hunt verb's; Fighting keeps ui/spear.
Revised (review): putting down and burying read "packing" → a Stowing word ("stowing things"); taking up a snare reads Packing, as its page kind.
Revised (review): Fire's UnburnedKg check restated NeedsAFireGoing → it calls it.
Follow-up: Slow gates Phase3GateTests.MixedRun_SavedAndLoadedEveryFewSteps ("no tree felled") and Phase2GateTests.ThirtyDays_SaveAndLoadAtDay15 fail on origin/main ee5f82dd as well; the nightly run should own them.
