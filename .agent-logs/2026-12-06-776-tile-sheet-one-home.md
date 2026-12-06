# #776: The tile sheet: one home for each action

Hypothesis:
- Changes: `rebuild/Web/App/wwwroot/main.js` (renderHere, fireBlock/firePit, renderCamp's fire row, dockVerbs, CAMP_KINDS), `style.css` (dead fire block rules), `rebuild/Web/tools/shots.mjs` (camp and wild sheet states; the steady run's "take firewood" step).
- Affects: the Here drawer (X, the dock's place button, a click on the player's tile, a dock button for a feature with a menu); the camp drawer (loses the pile); the dock (a pile shows as its own "Items" button that opens the Here drawer).
- Stays green: `node --test rebuild/Web/tools/*.test.mjs`; `shots.mjs --steady` scenes; the Host and Sim suites (no C# change).
- First red: no unit seam for renderHere (it writes the DOM); the check is the shots frames `here` (camp) and a new `here-wild`.

Revised: scouted inline rather than by a sub-agent: the whole change is one function in one file and its callers, read in full → kept the scout's findings in this hypothesis.
Revised: people and animals are already location features (kind agent, herd...), so the sheet's information comes from `v.locationFeatures`, not from the host's TileSheet → no host or DTO change.
Revised: buried, frozen-in and occupied features had their refused verbs shown as disabled buttons (#467, #468, #469 shots) → a feature with nothing doable shows its refusal as a muted line under its name, not a button, so the why stays and no button is dead.
Revised: the pile's take verbs had two homes (the camp drawer and the Here drawer's Pile expander) → the pile leaves CAMP_KINDS; its home is the Here drawer's Items section, and the dock's button for it reads "Items" and opens the Here drawer.
Revised (review): the steady 'supplied' scene improved the shelter right after taking firewood, from the camp drawer → take firewood from Here's Items, close, then open Camp to improve.
Revised (review): a feature's single action and its menu stay in both the dock and the Here drawer; the duplicates the ticket names (fire, shelter, sleep, pile) go → kept, since the ticket's point 2 asks for the tile's doable buttons in the sheet, and the dock's button for a menu already opens the Here drawer.
Revised (review): with only all-refused features getting a reason, a refused verb beside doable ones would vanish without a word → every refused verb is a muted line with its reason, except under a blocking condition chip, which already says why.
Revised (review): S.openFeature was never cleared on a move, so a menu could open on the next tile's feature of the same index → cleared in apply when the place changes.
Revised (review): the camp drawer's fire row read "Start fire" over embers that only need feeding → one fireLine for both drawers says "Fire" and the phase for embers.
Revised (review): ui-rules' icon example named the pile in the camp drawer → the shelter, which is now in both.
Revised: under a blocking chip a buried bone hid "Dig it out: nothing to dig with", which the chip does not say → refusals are grouped by reason instead, one line a reason, named by its verb where only that verb has it.
Follow-up: `shots.mjs --steady` fails its load step on main as on this branch at 390x664 (layout shift 0.177) and 402x714 (0.164); every step of the start and supplied scenes passes.
