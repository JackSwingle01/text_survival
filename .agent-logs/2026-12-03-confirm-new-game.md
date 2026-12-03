# Confirm before starting a new game

Hypothesis:
- Changes: main.js (New game asks first while a run is going), util.js (veilKey for the question), style.css (the question over the save sheet; New game not full width)
- Affects: the save sheet's New game only; the start screen and the end of the run start at once, as before
- Stays green: the web page's node suites; shots.mjs save and the new confirm-new state on phones
- First red: page.test.mjs, the question closes on Escape alone

Revised: the question's plate drew under the save sheet on a phone (the restyle's drawer is z-index 6, the veil 5) → the question's veil alone sits above it
Follow-up: a receipt or the end of the run raised while a sheet is open draws under that sheet too (veil 5, drawer 6); not changed here
