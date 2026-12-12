Last modified: 2026-12-12

# #983: Main game: the tile inspector menu from Tribe, with who is here and their panels

Hypothesis:
- Changes: a shared host TileMenu (TileMenuDto, TileActorDto) built by BandHost.Inspect and GameHost's look (ViewDto.Look replaces ViewDto.Sheet); a shared tile-menu.js renderer used by band.js and main.js's place drawer; the actor-row CSS moves from band.css to style.css
- Affects: the main game's place drawer, the CLI's printed sheet, Tribe's inspect menu (mind lines unified)
- Stays green: BandHostTests, TileSheetTests, CliTests, the web node suites
- First red: a new GameHost look test fails on no actors in the looked tile's menu
Revised: in sight the menu drops the sheet's Animals group, which held a person's opinion and the sighting's activity words → TileActorDto carries Opinion, and Doing reads the sighting's words (Memories.SightingOf, now public for one agent); TileSheetTests' in-sight Animals and opinion tests, CliTests' look test and BandHostTests' Member assert moved to the menu's actor rows
Revised: one mind for the list (TileMenu.Mind): Tribe's non-members now read wants and camp like members, members the plan's time allowed like all; a member's duty line is BandHost's own
Revised: the opinion's causes in side-panel rows read as shouty upper-case labels → util.js exports opinionHtml, the sheet's own lines, and the menu shows it under the person's row, no panel heading to repeat it
