# #1002: Settling as an Advanced world-generation option, with a generation screen

Hypothesis:
- Changes: `SettlingPass` (Begin takes days and band size; a `Stop` that ends the pass at the current minute), `GameHost` (`NewSettledGame(seed, days, people)`, `StopSettling`), the JSExport shim, `worker.js`/`client.js` (settle options, an AbortSignal checked between slices), `playtest.js` and `playtest-align.mjs` (the settle's options in the log), `main.js` (an Advanced disclosure on the start screen, the generation screen on the loading plate with counts, an estimate and Stop), `util.js` (the generation options, progress lines and the time-left estimate), the CLI's `--settle [days [band]]`, `shots.mjs` (a `settle` state that opens Advanced, settles, stops and enters), README.
- Affects: `?settle=1` goes (replaced by the Advanced section); the loading plate's settle line; `SettlingPass.Begin(seed)` callers; the CLI's bare `--settle` keeps its defaults; the playtest log's newSettledGame entry's arg becomes `{ seed, days, people }`.
- Stays green: SettlingTests, SettlingHostTests, page.test.mjs, playtest.test.mjs, the fast suite.
- First red: SettlingTests `Stop_EndsThePassAtTheCurrentMinute` fails to compile on the missing `Stop`.
Revised (review): Stop left the weather cached for the planned arrival, so the player's grace period would land days late → Stop clears `WeatherCache` with `PlayerBeganMinute`.
Revised (review): a Stop before the first minute made a pass of 0 minutes, a NaN done share and "0 days ago" → the done share is 1 once done, and the arrival line counts the days actually run, at least one.
Revised (review): a Stop can land just after the slice that finished the pass → the host's StopSettling answers with no pass under way once the game has begun.
Revised (review): shots' states all load `?seed=`, which skips the start screen → a state may ask for the start screen (`start: true`) and for desktop only (`desktop: true`); its New game keeps its random seed, and the steps wait on the plate, not on a day count.
Revised (review): the page took presses and keys meant for the old run while a new world generates → run, keys and New game refuse while the page is loading.
Revised (review): marchers inside the pass when Stop lands become ordinary NPCs there, which the pass's entry reserve avoided for a full pass → kept, as the spec says ("whoever has not crossed becomes an ordinary NPC"); named in the PR for Jack.
Revised (review): the playtest log dropped the new options → the web entry's arg is `{ seed, days, people }`, and the CLI's session line holds the days and band size.
Revised (review): an estimate from the whole wall time counts building the world and the first slices → the clock starts once the pass has begun, and no estimate shows until an hour of the pass has run; a game day in the browser's interpreter build takes over a minute, so waiting for a whole day would leave the screen with no estimate for most of a short settle.
Revised: `S.loading` is true from page load until a game exists, so guarding New game on it blocked the start screen's own New game → a separate `S.starting`, set only while newGame runs, drops a second New game; run and keys still refuse while `S.loading`.
Revised: shots' synthetic `.click()` lands at 0,0, so the page's double-press gate dropped the second step's click → the settle states click at each button's middle (`clickOn`).
Revised: the CLI's `SettleOptions` beside CommandLine broke the one-type-per-file ratchet, and two doc lines put Settling.cs over the comment ratchet → its own file, and the Stop and Begin comments cut to one line.
Revised: page.test.mjs's `settles`/`?settle=1` test goes with `?settle=1`; its place is taken by tests of WORLD_GEN, genNumber, settlingProgress's counts and settleTimeLeft.
Revised: playtest.test.mjs's settle test logged the seed alone → it logs `{ seed, days, people }`, and a new test replays a stopped pass to the same minute (`settleAgain` stops the replay where the log's first view began).
Revised: Advanced sits on the start screen only, not on the "Start a new game?" plate over a run going on → a mid-run New game uses the choices last made; reloading the page reaches the start screen.
Follow-up: `shots.mjs --steady` on the interpreter build ran past 28 minutes here and was cut off with no complaint so far; the nightly AOT run covers it.
