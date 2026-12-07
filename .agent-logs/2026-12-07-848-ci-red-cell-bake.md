# #848: CI is red on main: a page test over 5 s

Hypothesis:
- Cause: no merge broke behaviour. #846 (23e9ed5) touched no terrain code; "a cell baked on its own is pixel for pixel the cell of the whole map baked at once in summer (part 1 of 4)" took 5.5 s on that run against node_test_durations.py's 5 s gate. On the four green main runs before it the same test took 1.6, 1.9, 2.1 and 3.6 s: noise from running beside the .NET suites.
- Why part 1: it paid alone for the whole 19x15 map's bake that all four parts shared (`once`), about 1.9 s of its 2.4 s locally; parts 2..4 took 0.5 s. The trails test, unsplit, took 3.9 s locally and 4.1 s on CI: next in line.
- Changes: terrain.test.mjs only. Each part of the winter/summer test bakes only its own share of cells, then the whole map's sprites, as the edges test already does; the trails test is split into the same four parts.
- Stays green: every terrain.test.mjs test, same cells checked against the same oracle.
- First red: none; a timing fix. Check is the durations script on the suites' log.

Revised: the seams and design review of mp:implement skipped → a one-file test timing fix, no design to review; nobody to ask in this unattended run.
Revised: baking only a share of the map could hide one cell's bake spilling into a neighbour → it cannot: bakeCell writes only its own cell's pixels and bakeSprites overwrites without reading (terrain-core.js bakeCell/bakeSprites; the contract "Cells may be baked in any order and in separate calls"), so a cell's pixels in the full buffer do not depend on which other cells were baked. The edges test already relies on it.
Revised: not taken: raising the 5 s gate, tagging the tests slow, or moving the shared bake into a before() hook whose time no test is charged for: each hides the cost instead of removing it.
Follow-up: "snow deepening from cell to cell shows no seam at the cells' edges" is now the slowest page test (3.3 s locally, up to 3.2 s on CI); not near enough to change here.
