# #520: Felt-air shares sum to the shown total

Hypothesis:
- Changes: rebuild/Web/App/wwwroot/util.js (feelsShares), rebuild/Web/tools/page.test.mjs
- Affects: the felt-air popup rows and the side "What makes it" list
- Stays green: node suites in rebuild/Web/tools
- First red: the new sum test fails on 6 instead of 5 (Math.round(-2.5) twice)
Revised (review): the Air row is the real air the player reads, so rounding it in the remainder pass could change it → Air rounds on its own and the other shares take largest remainder to make up (rounded total minus rounded Air)
