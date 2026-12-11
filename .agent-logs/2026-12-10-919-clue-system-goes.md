# #919: The clue system goes: resource clues too

Hypothesis:
- Changes: `Land/Clues.cs` deleted (its other types, LuckTier, Tutorial, QualityRow, SearchBand and ForagingTables, move to their own homes); `foraging.json` loses `clues` and the `FirstClue` tutorial; `Content.Tables` loses the clue rows and checks; `Work` loses `WorkSession.Clues`, the clue payoff in the forage minute and forecast, the redraws and the FirstClue tutorial; `ForageState.ClueDraw` goes (a save change, fixture regenerated); `ViewBuilder`/`Dto` lose `ClueDto`; `main.js`/`style.css` lose the "You notice" section; `shots.mjs`/`steady.mjs` lose the clue pick; CLI loses its clue lines; GLOSSARY loses Clue.
- Affects: forage yields (no resource clue boosts under a focus, no negative clue cut), the forage screen (no "You notice" list, clicking a clue no longer picks a focus), the first-clue tutorial, saves (format changes). Keep Walking stays: it still searches the tile for discoveries (`Pools.Search`), only its clue redraw goes.
- Stays green: fast suite (`Category!=Slow`), web node suites, ForageRestoreTests' quality, luck and search-band tests, SaveFixtureTests after regenerating.
- First red: none written first; this is a removal. The build breaks on every `Clues` reader once `Clues.cs` goes, and that list is the checklist. The removed behaviour's tests (clue draw, clue payoff, FirstClue tutorial) go with it.
Revised (review): NPCs also forage through `Work.Begin` and plan with the forecast (`Gathering.cs`), so their yields and choices shift too → added to Affects; NPC and food benches compared against `baselines`.
Revised (review): stale readers outside the plan (ArchitectureTests' `Clues.cs` allowance, parentheticals-allowed.txt row, ratchets.md's `Clues.cs:Holds` example, the Keep Walking tooltip and doc, PoolsTests' comment) → each fixed in the change.
Revised: Keep Walking still searches the tile for discoveries (`Pools.Search`) → kept; its text now says it searches the ground, not that it finds new clues.
Revised: `TheForageWords_NeverSayPickedOver_ThePlaceGoesBarren` read the "going barren" clue → it now checks the quality words hold "barren" and the failure line says nothing of picking.
Revised: `TheFirstClueTutorial_ShowsOnce_AndRemembersAcrossASave` tested a tutorial that goes → now `ATutorial_ShowsOnce_AndRemembersAcrossASave`, on DayOneFuel.
Revised: `Clues_AreTheSameOnEveryLook_UntilASearchOrAWalkMovesThemOn` → kept its Keep Walking half as `KeepWalking_EndsOnItsOwn_AfterItsFiveMinutes`; the clue draw, clue payoff, negative clue and water/forest clue tests are deleted with what they tested.
Revised: GameHostTests' forage-ground test asserted clues → renamed, clue asserts dropped; the quality word stays asserted by the next test.
Revised: the NPC bench's default run is 30 days on random seeds, not the baseline's 20 seeds and 60 days → compared main and the branch on the same 10 fixed seeds over 30 days instead; same deaths, same causes.
Revised: StoneToolsTests' table sweep read clue resources as a source → that line goes with the clue table.
Revised (review): the parity audit's FOR-2, FOR-5 and FOR-16 still said clues were restored; main.js's forage comment named "what you notice"; ForagingTables' doc line said only the forage screen reads it → superseded notes added after #914's precedent, both comments corrected.
Revised (review): standards review suggested LuckTier belongs in Pools.cs → kept beside the table that keys its lines by it.
