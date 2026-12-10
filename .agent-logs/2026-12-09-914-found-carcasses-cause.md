# #914: Found carcasses die of something; scavenge clues go

Hypothesis:
- Changes: `Work` (EndForage, Scavenge and WorkSession.ClueDraw go), `Clues` (ClueKind.Scavenge, its ClueDef fields, ClueWhen PredatorsNear/BearsNear go; RangesNear moves to Fauna), `foraging.json` (scavenge rows), `Content.Tables` (scavenge validation), `WorldEvent.Scavenged` and its readers (Memories, Narration, Words), `Pools.LayCarcass` (draws a cause: the cold, starvation, or a meat-eating predator ranging near, with its wounds, part eaten, its eater named), `CarcassRow`/`CarcassFind` (harvestedPct becomes what a killer ate), `Body` (a starved body, promoted from the test helper), `discoveries.json` (the found line drops "untouched"), GLOSSARY Clue entry, save fixture.
- Affects: a forage that noticed a scavenge clue no longer lays bones or a part-eaten carcass at its end; a discovery's frozen small game carcass is no longer fresh and causeless ("found dead", "No wounds"): its sheet reads a predator's wounds and "Eaten by", or "Condition: Frozen"/"Starved".
- Stays green: ForageRestoreTests (less its scavenge facts), SmallGameTests frozen-find facts, TileSheetTests, save round-trip after regenerating the fixture.
- First red: a new FoundCarcassTests fact fails on a discovery carcass laid where wolves range having no wounds and cause "found dead".

Revised (review): blows at a random target can leave the animal alive → bites aimed at the head and chest, then Body.MarkDead with the killer's cause whatever the blows did.
Revised (review): Clues.RangesNear's "under 20 kg is everywhere" has no caller once scavenge clues go (killers are predators of 45 kg and up) → Fauna.RangesNear is a live one within RangesNearTiles, Clues loses RangesNear and AnimalsNear, and ThrownSizeTests.SmallGame_IsEverywhere_ByItsMass keeps only its mass assertion.
Revised (review): foxes catch small game in the sim but are opportunists, not predators → killers stay Fauna.IsPredator meat-eaters, the issue's "a predator that ranges nearby", so the no-predator case can exist where foxes are everywhere.
Revised (review): eatenPct passed to LeaveCarcass and EatMeat would eat twice → LeaveCarcass gets 0 and only a killer eats, through Carcasses.EatMeat, which names it.
Revised (review): the cause draw on the body's rng stream would change the body → its own stream, "carcass find cause {id}".
Revised (review): the save fixture holds no Scavenged event and ForageState.ClueDraw stays (resource clues) → only WorkSession.ClueDraw goes; the format hash follows; regenerate the fixture only if SaveFixtureTests asks.
Revised: the design review asked for a cave bear to weigh less than a wolf against a ptarmigan → each predator near weighs the same as the cold and starvation; no stat in the sim says how often a bear takes a ptarmigan, so a weight would be invented.
Revised: ThrownSizeTests.SmallGame_IsEverywhere_ByItsMass checked Clues.RangesNear's small-game-everywhere rule, which goes with the scavenge clues; its other assertion only restated species.json weights → deleted.
Revised: ForageRestoreTests.FindingACarcassFind_LaysTheCarcass subtracted scavenge-laid carcasses from its count → counts exactly one, since nothing else lays one now.
Revised: once the scavenge clue and the found-dead lay were gone, nothing passed Combat.LeaveCarcass a harvestedPct or diedMinute, nor Carcasses.Create a harvestedPct → removed both and Yields' harvested cut (Beyond the ticket).
Revised: TileSheetTests.The_opinion_scenario_shows_the_companion_s_two_causes went red: the scenario's hour-long wait left the companion's return to camp to luck, and with the scavenge rows gone her forage drew other clues, gathered less and went on north → the opinion scenario does its two acts a minute apart while she is still at camp; the test is unchanged.
Revised: Body.Starve, promoted from the test helper Deprive.Starved, set fat to 5% of the lean mass, which raises a lean hare's fat → it never gives a body more fat than it had; a person's (12%) is unchanged, so DeprivationTests keep their numbers.
Revised (review): the hyena is a Scavenger by behaviour but Fauna.IsPredator and a real hunter in the sim → it counts among small game's killers where it ranges, as the wolf does.
Revised (review): FoundCarcasses read species.json killChances directly → Combat.Hunts(predator, quarry), beside Combat.Hunts(predator).
Revised (review): the found scenario's draw loop had no bound → it throws after FoundScenarioMaxDraws.
Revised (review): the parity audit's FOR-10 still recorded scavenge clues as restored → its decision notes them superseded by #914.
Follow-up: sim starvation deaths (Population.Lose, Fauna's own) lay a carcass from a well-fed body; Body.Starve could thin them as it does a found one.
Follow-up: a small-game kill in the sim (SmallGame.Roll, snares) lays a fresh, unwounded body, where a found one a predator killed now carries its wounds.
Follow-up: the NPC and food benches (NPC_BENCH, FOOD_BENCH; 20 seeds, 60 days) were not run against baselines here; scavenge clues fed only foragers, so a person's food is what would move.
