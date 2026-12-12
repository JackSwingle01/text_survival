Last modified: 2026-12-12

# #967: Prototype: Tribe, a band of four through autumn and winter

Hypothesis:
- Changes: Land/Weather (calendar: a game day stands for SlowClockFactor real days; DayOfYear maps to the real calendar),
  Body (healing, infection, reserves kcal/kg over the factor), Things (spoiling, forage regrowth), Animals/Population
  (renewal and arrivals per day), Minds/Priorities (food shortfall lines in kcal), Minds/Deciding (a Duty stage beside
  March), Core/Mind (Duty, known technologies, research progress), Core/World (a band start), Content (technologies,
  a smoking recipe and its result), Web/Host GameHost (a day turn: set duties, advance to dusk, report, night), Cli (band
  commands).
- Affects: every slow rate in the solo game (healing, infection, spoiling, regrowth, renewal, breeding and ice seasons,
  starvation); seasons and weather fronts come three times as often; NPC hunger lines keep meaning "about a day's food
  short"; nothing about a mind changes while it has no duty.
- Stays green: the fast suite except tests that pin slow rates or calendar days (WastingTests, InjuryHealingTests,
  RenewalTests, calendar tests), which change with a Revised line each.
- First red: a CalendarTests case, "a season is DaysPerSeason game days", fails on the 365-day year (autumn lasts 89 days).

Revised (review): the player's person on a mind lives each minute twice (Scheduler and Advance), is offered no Rest and leaves fights open → the band is four Npc.Spawn with no AgentId.Player, as the settling pass makes its marchers; the leader is the player, not an agent.
Revised (review): lean_to requires NoShelter and the camp has the overhang → the band's camp starts with no shelter, and a Build duty works at its own tile.
Revised (review): spoiling on the slow clock rots raw meat by supper and dried meat on the rack → spoiling stays on the fast clock (the doc listed it as slow); the doc and the decision record say so.
Revised (review): an ended duty would start again each decide → Duty keeps a Closed reason; held-by is an event when Serve yields after serving, not stored.
Revised (review): Make and Study refuse in the dark or with no fire, which would set a duty aside at first light → refusals for light, a fire out or a full station wait; any other refusal sets the duty aside with its reason.
Revised (review): a picked-over or unreachable forage tile gives no reason → done tests: forecast yield below a floor closes "picked over", no route closes "no way there"; pack nearly full goes back to camp and puts down.
Revised (review): station recipes have no requirements → smoking is StationDriver.Smoke, its rate nothing without a burning fire on the tile; the mind picks rack and snare verbs by what is offered, never by recipe id.
Revised (review): the slow-clock factor would make Body read Land → SlowClock in Core, read by Weather, Body, Pools and Population; reserves on it reach animals too, one body model for all; the benches are compared with baselines.
Revised (review): jumping Minute to autumn skips the weather grace and cache → set PlayerBeganMinute and clear WeatherCache, as the settling pass does.
Revised: InjuryHealingTests pinned table days per game day → its three timing tests read game days times 365/120 (the spec's 30-day seasons); a heal of a few game days lands within a night of its table days, since healing comes mostly at night.
Revised: InfectionTests pinned festering in calendar hours → its two timing tests read game hours times 365/120 (infection on the slow clock, fever on the fast).
Revised: RenewalTests reached a calendar day by day × 1440 → they reach it by Weather.MinuteOn, the first game day standing for that calendar day.
Revised: station recipes take no technology and a Smoke driver would be a new driver for one recipe → smoke_meat is a Fire-station Heat recipe naming the technology "smoking" (technologies.json), refused to anyone who does not know it (MissingTechnology); study is an activity at a rack by a burning fire, its minutes kept on the mind between sittings.
Revised: the Process duty knew only rack recipes → it takes every station way for a carried input, best-keeping result first, then quickest, passing over a way refused (unknown, full, no fire) for the next.
Revised: the band's members had no foraging grounds to be sent to (a glance records no forage density) → the leader is shown, of each kind of ground any member has seen, the tile nearest camp.
Revised: four spawned people can share a name, which the CLI addresses them by → Band.Start spawns again until each name is its own.
Revised: the band is played over its own host (BandHost, JSON like Observer) and CLI mode (--band), not GameHost, since GameHost's views are all the player's.
Revised: IndividualsTests and TravelTests stepped game days until the calendar read an exact day, which a game day now steps past (a hang, and a throw) → they reach a day by Weather.MinuteOn, and "the day before" by the game day before it.
Revised: WeatherTests' calendar test pinned seasons at day × 1440 → it reads them at Weather.MinuteOn; its yearly loops run a 120-day year, but the old statistics keep their 365-day sample.
Revised: Year_MatchesOldStatistics drifted with 30-day seasons (spring 0.6 °C colder, summer's blizzard share at its floor), as multi-day fronts spill over shorter seasons → tolerances widened to 0.8 °C and 0.015; the old game's figures stay the oracle.
Revised: the weather's 30-day pre-roll reaches back to April on the slow clock, so the ground started frozen and snow lay on 4185 of 4379 tiles on 1 July → the ground's history starts 10 game days back, a calendar month; the weather's pre-roll is kept, since every seeded sky follows from it.
Revised: PoolsTests, SmallGameTests, NpcWashTests and FootingTests reached a calendar date or four weeks by day × 1440 → by Weather.MinuteOn and Pools.ForageRespawnHours; TestKit.JanuaryMinute and the Winter scenario likewise, since day 198 now falls in late February.
Revised: WastingTests, SurvivalTests and FrostbiteTests pinned game days to calendar spans → they read game days times SlowClock.Factor, a night's slack on healing.
Revised: SurfaceTests' ground hash and seed 2048's erosion golden moved with the calendar → re-captured.
Revised: ForecastTests' grazing check missed by 0.001 kcal, the minute's regrowth now three times as quick → one decimal.
Revised: a starving wolf's room is a third of the kcal it was, so a sixth of a caribou fills it and Disperse never splits a pack over one → PackTests' six-wolf case now keeps together; the rule is unchanged.
Follow-up: on the slow clock wolf packs no longer disperse over caribou (Disperse counts room in kcal); decide whether room should be counted in calendar days, and watch packs in the NPC bench.
Revised: in a 60-day CLI run the band's camp drifted 24 tiles: each person kept the camp of a member they thought well of, and the first made a new camp when theirs was out of reach before a cold night → a duty sets the person's camp to the band's, and no camp is kept or made while a duty is set.
Revised: at dusk "no way back to camp" closed the duty and freed the person to wander → at dusk the duty only walks home, leaving a blocked way to the rest of the mind.
Revised: a person already at Need when the duty was set never served, so the report said "not done" with no reason → a new duty counts as served, so its first hold is told.
Revised: the dusk report said "not done" with no word of what each person carried home, so a day of foraging and a day of idling read alike → each line names the food kcal and fuel kg that person put on the camp pile, or "brought nothing home" for a gathering duty.
Follow-up: a forage-for-food duty breaks even. Foraging is tuned to feed the forager for the day (HaulReportTests.HaulFood_ADay...), so foragers eat in the field and bring home only fuel. Seeds 3 and 17 starve by game day 45–48 with 800 kg of fuel stacked. The band needs a big-game or fishing duty, or forage that pays past one mouth, before winter can be survived on dawn goals. This is a design call for Jack.
Revised (review): animal mending, harvest regrowth and tree regrowth ran on the fast clock, so "changing the season changes every slow rate" was false → Fauna.Mend, and Pools' tree and stock regrowth through RegrowMinutes, take SlowClock.Factor. AnimalTests' mend tests, CombatTests' escaped severity and PoolsTests' stock and stand regrowth now expect the old calendar rates times Factor. AnimalWounds_MendAtTheOldRate starts its blood at 0.6, so 500 minutes of faster mending stays under full.
Revised (review): Ground.HistoryMinutes was a literal 10 days → a calendar month on the slow clock, rounded up, so it follows DaysPerSeason.
Revised (review): Priorities' food lines were 2310 and 770 written out → 0.3 and 0.1 of Body.PhysicalKcalPerKgFat, the one place the physical figure lives.
Revised (review): a duty neither closed nor held read "not done" with no reason → "still at it when night fell".
Revised (review): smoke_meat put a second "Put on raw meat" line on the fire menu, refused to everyone who hadn't studied, and broke two GameHostTests → a way of an unknown technology is no line on the menu, and ways that share an input are labelled by their names ("Cook meat", "Smoke meat"). TechnologyTests' refusal test became SmokingMeat_IsNoChoiceForOneWhoDoesNotKnowSmoking_AndANamedChoiceOnceKnown.
Revised (review): dead and doubled code → BandDay.Dusk removed; Technologies.NameOf for the lowercased name; Weather.InYear for the year wrap; Serving.Process reads its inputs once; BandHost drops its second GLOSSARY definition.
Revised (review): kept Band.Members' human-kind check. A band's world removes the player, and people never arrive, so every human is a member. Kept the weather pre-roll at 30 game days: it warms the weather statistics, and moving it moved every golden. Kept the calendar's season cut-offs, which make seasons 29 to 31 game days.
Follow-up: AnimalTests.ThirtyPopulatedDays_StayCheap, a Slow test, is over its cap on main already: 37,750 MB against 31,700. On this branch it is 40,532 MB, with 120 animals against 89, since births and arrivals run on the slow clock. Raising the cap is Jack's call.
Follow-up: Mind.Serving is not saved, so a band loaded mid-day tells DutyHeld differently. Duty.Closed saves player-facing text; it could save the cause instead.
Follow-up: spoiling stays on the fast clock, against the design doc's list of slow rates (decision record 2026-12-12-two-clocks). Jack should confirm.
Revised: in the 60-day play on seed 17, all four "did not come back" on winter day 1 with no word of why, and the dead were reported again every day after → the report tells only those alive at dawn, and a death names its cause and whether it came at camp ("died away from camp: a wolf pack").
Follow-up: on the slow clock the NPC bench keeps 13 of 20 alive, as on main, but small-game catches fall (seed 2024: 60 to 30; seed 303: 47 to 10) and seed 5 starves on day 8.5 instead of 21.8. Find why snares and hunts catch less on the slow clock before tuning food.
Follow-up: a band sent out one to a ground is wolf food. On seed 17 a pack killed all four, one by one, on winter day 1. Duties have no "go together" and no "back by midday", which a leader would want before winter.
Revised: on seed 3, Ilva and Dorn died between one dusk report and the next dawn, and no report told it → the report ends with the night's deaths ("In the night, Ilva died away from camp: starvation"), since Day lives the night before it returns.
Follow-up: the Slow save gates fail on main as well as here: Phase2GateTests.ThirtyDays_SaveAndLoadAtDay15 diverges after the load (main: CaloriesKcal; here: FatKg), and Phase3GateTests' mixed run covers too little (main: no tree felled; here: nothing butchered).
Revised: the dusk report said "back at camp at dusk" and "out of camp at nightfall" of one person, who came home and went out again to eat → "out again after dusk".
Revised: Jack asked to play before merging, with screenshots in the PR → band.html, a page beside observe.html on BandHost: a duty per person at dawn, the map as the band knows it (MapView.Band, each tile as its latest seer remembers it) with where each worked, and the dusk report one fact to a line.
Revised: Jack: a forage, trap or hunt duty should not name a tile, since the mind can pick one → Duty.At is null for those unless set, and the person picks, on first serving, the known ground within two hours' walk whose forecast for a two-hour stint gives most per minute there and back (Expected for forage, SmallGame.HuntForecastAt for snares and hunting). The page offers no ground; the CLI's @X,Y stays optional.
Revised: the user asked to watch the band work on the real valley map → Band.Day split into Dawn and Dusk with the world run between; BandHost gains Dawn, Watch and TruthMap; Observer's actors and places moved to LiveView so both pages draw the same map; band.html plays the day at a rate on observe-map.js, with a log of what happens near the band
Revised: the flat band-knowledge map and MapView.Band, and MemberDto's went fields, served only the flat map → removed; the live map shows the valley as it truly is, not as the band knows it
Revised: the user asked for a water duty → DutyKind.Water stocks the camp to twice each mouth's water stock through StockCamp, carried in skins or melted at camp; CampStores puts water beside food and fuel in the pile, the report and what each person brought
Follow-up: a skin fills only at a found "Draw water" source, never at a river or lake a person can drink from; a new band often knows none, so a water duty on day one closes with "knew no spring or pool to fill a skin at". Whether open water should fill a skin is a sim decision for Jack
Revised: the leader could see no one's state but the duty line → clicking a tile opens the player's side panels (vitals, alerts, body, pack) for each member there, with their duty, wants, plan and steps; anyone else and animals in the band's sight get the same panel, an animal with no pack.
Revised: the watched map showed the whole valley true → it is the band's: unknown tiles dark, known out of sight dimmed, and only actors and marks in some member's sight (MapView.Band restored).
Revised: a Build duty closed at once on missing materials ("you need 6 pine branches") → it gathers the recipe's materials on the way to the site by daylight, carries a full pack to the site not camp, and at the site fetches what the recipe still finds short. Tools, a half-built project on the tile and a lit fire still close it with the recipe's reason.
Revised: "Make camp" was offered as a build → left out: it moves the camp, which is not a duty.
Revised: ABuildDuty_WithoutTheMaterials_ClosesWithWhatIsMissing changed → the behaviour changed: missing materials are now fetched. Split into one for what no gathering gives (the mound pit's digging) and a LongRun one that gathers branches and builds a lean-to.
Follow-up: two builders sent to the same tile collide on the one-project-a-tile rule; the dawn could warn, or the second could help the first.
Revised: the night after the dusk report was lived in one blocking call, freezing the page about ten seconds → Band.Dusk makes the report only; Band.FirstLight and Band.Night close the night; BandHost.Watch runs the night on like the day, and the page plays it at 3 h/s with a To dawn button. Band.Day still lives both whole.
Revised: every animal's label read "deciding" → an animal holds no activity between its minutes, since one not travelling is given a minute at a time to keep watch; the label falls back to the mind's last choice.
Revised: the watched-day host test expected Watch to refuse after dusk → the night is now watched after it; the test watches through to first light, then expects the refusal.
Revised: the fog lagged the people by up to 2 s → it came only with the full band map, refetched every 2 s; each watched moment now carries the band's sight (ObserverViewDto.Visible) and an explored count, the map draws the fog from the live sight, and the full map is refetched when the explored count grows (at most every 0.75 s) or every 15 s otherwise.
