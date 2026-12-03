# #511: Fight grid uses the map's measured cover

Hypothesis:
- Changes: rebuild/Web/App/wwwroot combat.js, util.js (gridFit), main.js (pass mapCoverPx)
- Affects: fight grid size and position while the drawer or status strip is open
- Stays green: node --test rebuild/Web/tools/*.test.mjs
- First red: gridFit test fails on missing export
