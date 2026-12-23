# #1187: The death veil stops the keyboard as it stops the pointer

Hypothesis:
- Changes: the page's veil in `main.js`, a check in `shots.mjs --run`
- Affects: every place the veil goes up or comes down
- Stays green: the node suites, `shots.mjs --run`
- First red: the death check in `shots.mjs --run` fails on Tab reaching the dock during the hold

Revised: a failed Continue from the end plate leaves the start screen over the dead run → the page behind the start screen is inert too
Revised: the page drops a second Tab within `DOUBLE_MS` as one press doubled → the check waits that long between Tabs
Follow-up: the double-press guard also drops quick repeated Tabs from a player; whether Tab should be exempt, as walk keys are, is not this ticket's
