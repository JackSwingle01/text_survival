# #1155: A settling pass is 3 days unless asked otherwise

Hypothesis:
- Changes: `SettlingPass.Days`, the page's `WORLD_GEN.days`, the settling pass's decision record
- Affects: the default length of a settling pass on the CLI, the new-game screen and the replay recorder
- Stays green: `SettlingTests`, `SettlingHostTests`, the web node suites
- First red: the `WORLD_GEN` node test and `SettlingTests.TheGamesPass_SettlesTheSameWorld_FromTheSameSeed` fail on the 10-day default
Revised: the Slow settling test pinned the first morning after the game's own pass to day 11 → it now pins day 4; no test needed 10 days for itself
Revised: the `WORLD_GEN` node test pinned 10 days → it now pins 3
Revised: the replay recorder's header copied the default length → it names it as the game's own, and its parenthetical count in `.github/parentheticals-allowed.txt` drops by one
Follow-up: the new-game screen was not screenshotted; `shots.mjs --shot start-advanced` on a wasm publish would show the field, though that scene types its own days
