# #1158: Walking puts the picked tile away, so the camera stays on the player

Hypothesis:
- Changes: main.js `run`, steady.mjs `measure`, a `shots.mjs --steady` scene
- Affects: a walk by key, Enter or Go clears the pick and closes the tile sheet; steady judges walk steps, which it exempted
- Stays green: node suites, `shots.mjs --run`, the other steady scenes
- First red: steady.test.mjs "a walk that leaves a tile picked is red" fails on no problem reported
Revised: Go and Enter leave the pick too, and Go only put its card away → cleared it in `run` for every walk, not by key only
Revised: comparing the glide after landing with the walk's net motion reddened a camera that re-centres and then follows → compare it with the camera's heading at landing, with its own red test
Follow-up: `shots.mjs --steady` fails on main with "never pressed: verb:talk, verb:work"; a scene step for each would close it
