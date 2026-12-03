# #524: observer shot of an NPC's priorities panel

Hypothesis:
- Changes: rebuild/Web/tools/shots.mjs (the --observe run)
- Affects: the observer shots' file numbering (04 becomes priorities, ravine becomes 05)
- Stays green: node --test rebuild/Web/tools/*.test.mjs
- First red: the new step fails on an NPC whose panel rows read "undecided"

Revised: the issue says "scripted run" but observer shots live under --observe, not --run → added the step there
Revised: the NPC just spawned has not decided yet → the step inspects another NPC, reading rows from the panel's DOM
Follow-up: the 6 s at 60 min/s check ("time barely moved") fails on an interpreter (-p:Aot=false) publish at 5-8 min/s; checked here with the threshold lowered in a temp copy, an AOT publish would run it unchanged
