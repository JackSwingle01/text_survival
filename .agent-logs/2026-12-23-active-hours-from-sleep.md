# #103: a crepuscular animal is about for its waking hours

Hypothesis:
- Changes: `Sun.IsNearHorizon`, `Fauna.ActivityPct`, for the five Crepuscular species
- Affects: when they rest, their boldness, their watchfulness, and small-game encounters with the hare
- Stays green: the herd, combat and small-game tests
- First red: `SunTests.ACrepuscularAnimal_IsAboutForItsWakingHours_InEverySeason_AndAsTheSunRisesAndSets`

Revised (test `SunTests.TheSun_IsNearTheHorizon_AboutHalfOfEveryDay_AndAsItRisesAndSets`): it pinned the one shared width → each species' own waking hours, in three seasons
Revised (test `SunTests.ALowSun_LastsAllWintersDay_AndAllSummersNight`): it read the shared width → a wolf's hours
Revised (test `NpcSmallGameTests`' world): it waited for the shared width → for the hare's hours
Follow-up: hyenas and the diurnal animals still follow dark and light, whatever they sleep (#103)
Follow-up: a Megaloceros sleeps out its 4 hours around noon in summer, where a ruminant would rest in bouts (#103)
