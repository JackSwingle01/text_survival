# #521: shots.mjs states for the bleeding scenario

Hypothesis:
- Changes: rebuild/Web/tools/shots.mjs (three entries in STATES)
- Affects: the `--all` set of shots (adds three shots); nothing in the game
- Stays green: node --test rebuild/Web/tools/*.test.mjs
- First red: none (a tool change); the check is the three PNGs

Revised: the first shots showed the body's Injuries and the bandage's remedies below the fold → the body states scroll `.side-body` to the bottom and the pack state opens the moss bandage's row (`r:MossBandage`).

Follow-up: the issue names ", bleeding inside" but the shots show the injuries as "bleeding" and the effect chip "Bleeding"; not checked whether "inside" is a different (deep) wound case the scenario does not reach.
