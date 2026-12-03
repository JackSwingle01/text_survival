# #471: Fight moves are offered by the verbs

Hypothesis:
- Changes: Combat.cs gains `FightMove` and `Combat.Moves(world, enc, unit)`: the one list of a unit's fight moves
  (Face each enemy, every action but Move and Turn, then Move with its reach), each with its refusal; `Combat.Targets`
  moves beside it out of CombatAI.cs; `Combat.Actions` reads Moves. Verbs.At adds `Here.Fight` (in `All`): the
  player's moves as verbs, a `Fight` activity each, refused by `Sim.Refusal`, one minute and `Seconds` 60; Move is
  refused until its cell is chosen, with one variant per cell in reach. CombatAI.ChooseAction reads Moves instead of
  probing `Refusal`. ViewBuilder.CombatOf and GameHost.CombatJob read `Here.Fight`; the CLI prints a [fight] group.
  CombatAction joins Names (names.json) for the labels.
- Affects: the page's fight dock (same moves, same order: Face each enemy, the actions, Move; same refusals except
  what Step refuses first, e.g. asleep), the page's move reach (MoveM, now the farthest allowed cell), the CLI's
  verb list in a fight (gains the moves), the combat AI's choices (unchanged: the same refusals, read from a list).
- Stays green: CombatTests, CombatStateTests, HerdTests, Phase2/3 gates, GameHostTests' fight tests, VerbsTests, the fast suite.
- First red: VerbsTests.InAFight_TheFightMovesAreVerbs fails: Verbs.At offers no Fight; and
  FightMovesArchitectureTests fails on ViewBuilder's `Enum.GetValues<CombatAction>` and CombatAI's `Refusal(`.

Revised (review): the check stepped only each verb's own activity, so Move (refused until its cell is chosen) passed trivially → the fight check steps every variant of the fight verbs too.
Revised (review): Move's refusal checks no grid edge or occupant, and Walk shifts such a cell → Move's variants are only cells on the grid, in reach, and free.
Revised (review): InAFight_EveryVerbIsRefused_AsStepWouldRefuseIt asserted every listed verb is refused in a fight → it now says every verb but the fight moves is, and runs the full check there.
Revised (review): building every refusal up front would slow the AI's hot path (headless hunts) → ChooseAction builds Moves lazily, at its first Allowed.
Revised (review): the page's refusals now come from Sim.Refusal: asleep refuses all but Wait, and lame or down refuses Move → kept (it is what Step does; the old page refused only on the click); said in the PR.
Revised (review): Verb.Seconds repeats Minutes = 1 → kept, as the spec asks for a cost in seconds: every move costs the round (Combat.RoundSeconds) today; a per-move cost is a later change.
Revised (review): suggested deleting Combat.Actions → kept as a view over Moves in Combat.cs, for the tests that read the open actions; Moves is the one list.
Revised (review): the combat mind still picks Move's cell itself (Pursue, Hold, WithinAllowance) → kept: how it chooses is #385's; the cells are within the Move offer's reach.
Revised: main.js keys its fight icons by label (FIGHT_ICON), so a check that the script names no action fails on presentation → the architecture test reads the host (Web/Host/*.cs) only; the script already lists combat.actions as given.
Revised: the CLI numbers verbs in Here.All's order (Fight last) → its [fight] group prints after [make], so `do N` names what it shows.
Revised: the fight moves' labels come from Sim → CombatAction joins Names (names.json) with the words Words.Of gave; the face verb names the species by Names ("Face sabre-tooth", where the page's unit list still says "Saber tooth").
Revised: GameHost.CombatJob also asked Combat.Refusal after Sim.Refusal, which already runs it for a Fight → only Sim.Refusal.
Revised: the NPC bench (seeds 1, 101) saw no fights → the food bench (seeds 1, 5, 30 days), which has predators' encounters, also run on main and the branch: identical, as is the NPC bench.
Revised (review): GLOSSARY's Encounter avoids "fight" for the meeting → comments and test names say encounter (InAnEncounter_...); "fight move" stays, as the Verb entry says it.
Revised (review): the fight verbs skipped the declaration's Offer facet, which every other verb goes through → they go through Activities.Of(fight).Offers (Fight declares none, so nothing changes).
Revised (review): the face verb said "sabre-tooth" (Names) and the unit list "Saber tooth" (Words.Of) → the page's units are named by Names too; Words.Cap had no caller left and went.
Revised (review): GameHost.CombatJob sets the clicked cell on the Move verb's activity (`with { To }`), against "the page acts by verb id, never by building an activity" → kept: the cell is the click's argument, as minutes and choice are for other verbs, and any cell (one the variants leave out, such as an occupied one Walk nudges from) still gets Step's own refusal or move, as before.
Revised (review): Verb carries Minutes 1 and Seconds 60 for one cost → kept (see above).
Revised (review): the four places that sort moves by Target or Move (Actions, the mind's Allowed, FightMoves, CombatOf) → kept: each reads the one list for a different reader; a per-kind type would merge the move into a verb type the spec says stays as Fight's payload.
Revised (review): every cell in reach occupied or off the grid leaves Move with no ways, so the dock shows "Choose where to move." where the old page left it open → kept: such a Move went nowhere.
Follow-up: the combat mind still picks its Move cell and its Turn target itself (Pursue, Hold, WithinAllowance, BestTarget); reading them from the offers is #385's.
Follow-up: main.js's FIGHT_ICON keys icons by the moves' labels; an icon facet on the fight moves would let the script name none.
