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
Revised: the fight panel's "far · 34 m" had no row for the distance → the zone stays in the Range heading, the distance is a note under it, "34 m to the target."
Revised: the observer's key hint was one line of six → six stacked lines in the same corner box
Revised: the hover card's "Wolf · 1h ago" → the sighting's row, then a clock row "Seen 1h ago"
Revised (review): `<small>` lines were built by the same map four times in main.js → one `smalls` helper
Revised (review): the map's stacked canvas labels used hand-tuned offsets twice → one `labels` helper that stacks by the label's 20 px box
Revised (review): on a phone, "Dusk 13 min light" cut off "light" → in dim light the readout is the light word and the time left, as main showed it, without "light"
Follow-up: the `receipt` state in shots.mjs ends on the fire screen, not a receipt, so the receipt's new "What you can see for yourself" line is unseen in a screenshot
