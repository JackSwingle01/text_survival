# #818: Ratchet: middle-dot-facts — observe.html, main.js, map.js

Hypothesis:
- Changes: rebuild/Web/App/wwwroot/main.js, map.js, observe.html (and style.css only where a new element needs a rule); MiddleDotLines in rebuild/Sim.Tests/Architecture/PlayerTextTests.cs
- Affects: 22 player-facing lines that join facts with ` · `: top-bar clock and daylight tips and readout, the fire button, the where button, a station piece's progress, the make list's rows, the body drawer's alerts, the save slot, the forage odds line, the fight's units and range, the receipt and end plates, the map's hover card and canvas labels, the playtest log chip's tip, the observer's key hint
- Stays green: PlayerText_JoinsNoFactsWithMiddleDots, node --test rebuild/Web/tools/*.test.mjs, fast suite
- First red: PlayerText_JoinsNoFactsWithMiddleDots fails "Fewer middle dots than MiddleDotLines allows" once the dots are gone and the counts still stand

Revised: the change is 22 one-line markup edits in three files, each read in place → scouted and designed inline instead of through scout and design-review sub-agents
Revised: this is the last batch, and ratchets.md files the "When empty" step as its own issue → MiddleDotLines is left an empty dictionary, not deleted; the retire issue deletes it
Revised: the fire button's "Burning · 3h" repeats the Fuel row right under it → the button drops the duration; the Fuel row keeps the fact
Revised: a make row's ` · 75%` has no layout of its own → menuItem takes `lines`, each a <small> under the name, and the chance reads "75% goes to plan" (the recipe sheet's word for it)
Revised: a station piece's progress line was one <small> → progressLine returns its parts, one <small> each
