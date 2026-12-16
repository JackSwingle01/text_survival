# #1132: Sleep is a dock button, next to Wait

Hypothesis:
- Changes: rebuild/Web/App/wwwroot/main.js (BODY_KINDS), rebuild/Web/tools/shots.mjs (nightfire run scene), documentation/rebuild/2026-11-20-ui-design.md
- Affects: the dock skips sleep and wash; the Body drawer lists both at its top; the nightfire scene opens Sleep from Body
- Stays green: node --test rebuild/Web/tools/*.test.mjs, shots.mjs --run
- First red: shots.mjs --run's nightfire step "open Sleep" still passes, since it opens Body first; there is no node seam over dockVerbs, so the check is a shot of the new game's dock and a press of its Sleep button

Revised: no node test imports main.js, and the change is one set entry → scouted inline with grep instead of a sub-agent, and checked in Chrome through shots.mjs, the seam the issue names
Revised: the issue leaves the Body drawer's Sleep row optional → dropped it, one place is enough and doing things belongs in the dock
Revised: the Sim lists wait before sleep in Activities, so the tile verbs already put Sleep right after Wait → no reordering in the page
Revised: the dock hides every verb's key letter in CSS and names it in the button's tip, as for Wait and Forage → Sleep's Z shows the same way, in its tip; the keys scene hovers it to show it, since on a phone a tip taps the button
Revised: shots.mjs's start scene had no step opening Sleep from the dock → added one that presses it and waits for the picker's run button, the issue's acceptance check
Follow-up: `shots.mjs --steady --scene start` fails on main too, on console errors "ArgumentOutOfRange ... GaveMe" from the companion's Give step; the nightly issue #1082 may already hold it
