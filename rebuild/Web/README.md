# rebuild/Web: the game in the browser

The first slice of `documentation/rebuild/2026-11-20-ui-design.md` on the clean-room Sim: the map drawn from what the player
knows, the always-on layer, the tile's verbs, odds sheets, paced time, the fight, save and load, death
and the crossing. Sim runs in-browser as AOT WebAssembly in a Web Worker. The decision is in
`documentation/rebuild/2026-11-21-rebuild-roadmap.md` and the measurement in `documentation/rebuild/2026-11-21-wasm-hosting-spike.md`.

```
Host/        GameHost: NewGame, Act, View, Save, Load. Plain net10.0, no wasm. Views are DTOs (Dto.cs).
Host.Tests/  The host, headless (xUnit).
App/         The wasmbrowser app: a JSExport shim (Program.cs) and the page (wwwroot/).
tools/       publish.sh, serve.mjs (static server), shots.mjs (headless Chrome checks),
             terrain-preview.mjs (the map's ground to a PNG, no browser).
shots/       Screenshots from shots.mjs (not committed).
```

## The boundary

The page reaches the game only through `wwwroot/client.js`: `newGame(options)`, `act(action)`, `view()`,
`save()`, `load(bytes)`, each a promise. Today they post to the worker; a server would replace that one
file with `fetch` calls to the same five operations.

- **Views are plain data**, rebuilt on every call from the player's side of the world: `Verbs.At`, the
  player's memory, `Sight` for what is in view now,
  `Priorities.Of` for the vitals and alerts, the clock and sky, the fire on the tile, trip terms and odds.
  The map never reads the truth of a tile out of sight: the ground it carries is `Ground.Underfoot` in
  sight and the player's memory of it out of sight.
- **The words are Sim's.** Names come from `Names`, journal and receipt lines
  from `Narration`, odds factors and make outcomes are already in words, and an activity's end is Sim's
  `StepOutcome` with its reason. The host adds only icons in
  `Host/Words.cs`; the CLI reads the same words.
- **Actions are verb ids.** Each view lists every verb under an id; the client posts one back
  and the host runs the exact `Activity` behind it. An id from an older view is
  refused. The page never builds an activity or names a game verb.
- **Time is paced by the client.** A verb starts an activity, `view.underway`; `{"advance":N}` runs it up to N more game
  minutes and returns the view, so the clock is seen to move and a walk animates tile to tile.
  `{"stop":true}` ends it at that minute. Wait, rest, sleep, walking, making and work run in those chunks: Sim continues each across steps, and holds work between them
  with `Sim.Step`'s `more`, so a chunked search is one search with one tally. The page plays the minutes
  out at the old game's pace, `paceMs`. A verb with `durations` takes `{"verb":id,"minutes":N}`.
- **The clock runs while the player is idle**: with nothing under way, the page sends `{"wait":1}`
  every `IDLE_MS` of util.js, a Wait of one minute that leaves nothing under way, so a press, save or load never
  stops it first. Only the Save drawer holds it; so do a fight, death, an interruption until the
  player's next action, and a hidden tab. A press during a minute in flight waits for that answer only,
  then finds its verb in the new view with `sameVerb`. `?idle=off` keeps the clock still for the headless
  checks that compare minutes; `shots.mjs --idle` checks the idle clock itself.
- **Saves** are Sim's JSON as bytes: kept in IndexedDB in one slot, and downloadable and
  uploadable as a file.
- `Scenario(name)` is development only, and `Host/Scenarios.cs` lists its names, for
  screenshots and tests; the page uses it only for `?scenario=`.

## Band prototype

`band.html?seed=N` plays a Band, as GLOSSARY has it: four people, each set a job at dawn, the day lived to dusk, and the dusk
report. Forage, snare and hunt jobs name no ground; each person picks theirs. Once they are sent out, the day plays on
Observer mode's map of what the band has seen, fogged where none of them can see now, at a rate the page sets, each person
named with their job and what they are doing, and a log of what happens beside them. At dusk the report comes and the night
plays on, quicker, to first light, when the next dawn's jobs are set. Clicking a tile opens each person or animal there in
the player's side panels, with their job, needs and plan. It talks to `BandHost` through
`client.js`'s `band` calls, as the CLI's `--band` does.

## Observer mode

`observe.html?seed=N&npcs=K` is a development page, defined in GLOSSARY as Observer mode: the same world with the
player taken out, the whole map as it truly is, run at a rate in game minutes per real second. Drag to
pan, wheel to zoom from the whole valley to a few cells, Space plays, `.` steps one second's worth. The Spawn buttons arm
a kind, one row per kind in `Host/Observer.cs`'s `Spawnables`, then a click places it, and Shift-click places several. Clicking a tile lists what is there in `Verbs.NameOf`'s words, and who,
with their priorities or herd state; the log is world events in Sim's narration with their tile.

It talks to `Host/Observer.cs` through `client.js`'s `observe` calls, never to `GameHost`. Its map is the
player's `MapDto`, built by `Host/MapView.cs` from the other side: `MapView.Remembered` is a person's
memory, `MapView.Truth` every tile known and in sight, every print and worn route. The page hands it to
the same renderer so whatever the map gains,
the observer draws too. The page fetches `observe.map()` when the view's minute has passed
the map it holds, at most every 2 s; actors, places and the log
come with every view. The rate it achieves is shown beside the clock; Sim's own speed
is the ceiling.

```bash
node --test tools/observe.test.mjs                               # camera, pacing, flat colours
node tools/shots.mjs /tmp/text-survival-web/wwwroot --observe    # play, zoom, spawn, inspect, a ravine; times the calls
```

## The playtest log

`?log` in the URL records the session; without it nothing is recorded and the page is
unchanged. `wwwroot/playtest.js` wraps the client, so every call the page makes is logged with its wall-clock time, `t`, in ms since 1970, and what came
back in words: the game minute, the place, the activity and how it ended, and the journal lines it brought.
Drawers opened are logged too, and a save every six game hours, so a log can be read
even after Sim has changed and it no longer replays. The session names the commit the page was built
from, in `build.txt`, which `publish.sh` writes.

A chip on the map counts the entries. **Mark**, or `N`, adds a mark
and shows its wall-clock time for a few seconds, and the mark keeps that time as shown.
**Log file** downloads the whole log as JSON.

**Lining up a voice memo.** Start recording, tap Mark, and read the time out; mark
again now and then. Then

```bash
node tools/playtest-align.mjs playtest-….json transcript.txt -o timeline.md
```

reads the transcript, one `MM:SS  Speaker  text` line each with the time since the recording began, finds each line
that says a mark's time, and places every line by the mark
nearest it in the recording. It writes each line at its wall-clock time and game moment, with what the
game did since the line before and the save to load
to see it. Marks further apart in the log than in the recording are reported, as a paused recording would cause. If the
transcriber spelled the time out in words, it lists the lines that mention a mark: give one by hand with
`--anchor 00:05=22:31:05`, the transcript time and then the mark as shown.

The log stays in memory, and the chip's Log file downloads it whole. `?log=<url>`, an `http(s)://` address or a path
such as `/playtest`, also posts it there, as the play log below does.

Sim is deterministic from the seed, so the calls are the game: `replay(record, client)` runs a log's
calls again on a **fresh** client, because verb ids count views from the host's first and a client that has
already started a game refuses them, and throws where the game has changed under the log.
`node tools/shots.mjs <wwwroot> --run --replay` plays the scripted run with the log on, replays it on a
fresh client and fails unless the saves match byte for byte. `node --test tools/playtest.test.mjs
tools/playtest-align.test.mjs` checks the log against a stand-in game, and the timeline.

## The play log

Without `?log` the same log runs for every player whenever the build names a collector, and only posts:
no chip, no saves. `publish.sh` writes `PLAYLOG_URL` into `wwwroot/playlog.txt`, empty when it is unset, so
only the deploy posts. A player turns it off under Save, and the start screen says so in one line.
Besides the game calls it records each press by the control, the map or the box it fell in, the page
hidden and shown, and how long the page took to take input.

How it is sent, and why, is at the top of `wwwroot/playtest.js`: numbered chunks, a command at once, the
rest within `FLUSH_MS`, a beacon when the page is hidden, a heartbeat while it is visible, and every
unconfirmed chunk kept in `localStorage` until a post confirms it. A quit has no event: it is a session
whose last chunk is old and that never died or won.

**The collector** is `Collector/`, a Node service: `collector.mjs` reads and checks a post, `store.mjs`
writes a row per session and per chunk to Postgres, `server.mjs` runs it, reading its settings from
the environment as its header says. It runs on Render as the free web service `text-survival-collector`, with the
Postgres `text-survival-playlogs`; `deploy-web.yml` gives the publish its `/chunks` as `PLAYLOG_URL`.

```bash
node --test tools/collector.test.mjs tools/playtest.test.mjs   # the collector over HTTP, the log's posting
cd Collector && npm ci && DATABASE_URL=postgres://… ALLOWED_ORIGINS=http://127.0.0.1:8183 npm start
```

To read what was collected, a session's chunks in order are its log: `select entries from chunks where
session = $1 order by seq`. A gap in `seq` is a chunk that never arrived.

**The dashboard** shows #943's eight metrics, computed by `tools/playlog-metrics.mjs` from the log's words
alone, replaying nothing, and drawn by `tools/playlog-dashboard.mjs` on your own machine:

```bash
cd Collector && npm ci && cd ..                                         # once: the Postgres client
node tools/playlog-dashboard.mjs --db 'postgres://…'                    # http://127.0.0.1:8190/, fresh on each reload
node tools/playlog-dashboard.mjs --db 'postgres://…' --dump dump.json   # keep a copy, then
node tools/playlog-dashboard.mjs --file dump.json --out dashboard.html  # a page to open or share
```

The URL is the database's External Database URL from its page on Render. Render answers it only from
addresses on the database's access control list, which starts empty: add your own address there first.

## The map's ground

`wwwroot/terrain-core.js` draws the ground per pixel from known terrain and world pixel coordinates;
`wwwroot/terrain.js` bakes it a cell at a time in a pool of workers in `wwwroot/terrain-worker.js`,
nearest the camera first, and rebakes a cell only when the terrain within three cells or the ground
state within two changes, as `REACH` in `terrain-core.js` sets, so a step rebakes only the cells it reveals
and their neighbours. A cell baked on its own is the same pixels as the whole map baked at once, which `tools/terrain.test.mjs` checks. Cells are 48 CSS px everywhere, one art pixel each, so they stay crisp at a device pixel ratio of 1 or 2.
Rivers are one channel through their cells, lakes have round shores, and mountains are lit ridged
height with a snowline. Caves are dark passages cut through the rock along their cells, out of the
mouth onto the ground beside it. Ravines and cliffs come from `MapDto.Edges`, those beside a known
tile: the boundary steps are chained and rounded into a cleft whose far wall catches the light, or
a one-sided face that drops toward the lower right with a lip
and a shadow, because the Sim gives a cliff no high side. A chain is rounded as a whole, so the page works out its pieces once per map
with `edgePieces` and hands each cell's bake the pieces in its reach with `piecesNear`. Worn trails come from
`MapDto.Trails`, between known tiles, as they are in sight and as the player's memory last saw
them out of sight: a line from tile centre to tile centre by tier, a packed trench in snow and trodden earth out of
it; where most sides of the tiles around are worn the ground is trampled
instead, so it never draws the grid. Each cell's bake gets the trails in its reach with `trailsNear`. Prints
from `MapDto.Tracks` are pressed into the ground along the heading the Sim reads,
never on water, rock or under a tree, as `printPixels` decides; `map.js` lays
them over the baked cells. Ice, where snow and mud lie, and where every tree stands come from world
noise; snow and mud are painted 96 px textures shown through those masks. A pixel takes the ground
state of the cell whose terrain it shows, so state follows the same organic borders as the ground.
A pixel reads only its cell's neighbourhood, and unknown cells read as the cell's own terrain,
so the ground never shows what the player has not seen. The renderer ports
`dev/prototypes/art/seasons/world.py` on the `worktree-short-loop-plan` branch; `tools/terrain.test.mjs` holds
its ice to that reference pixel for pixel.

Tiles supply only texture, painted by `scripts/build-terrain-layers.py` into `assets/icons/terrain/`.
Each cell's snow, mud and ice come from `MapDto.Surface` from `wwwroot/ground-state.js`, which holds
every threshold; the date sets only the palette and the mountain snowline.
The view carries the ground of every known tile, live in sight and as last seen out of sight, so the
page keeps no ground of its own and a save loads with its snow. Every layer and palette is painted, as `PAINTED` in `terrain-core.js` lists, and asking for art that is not throws.

```bash
node --test tools/keys.test.mjs tools/page.test.mjs                               # the page's key rules
node --test tools/terrain.test.mjs                                               # ground follows the Sim, art matches PAINTED
node tools/terrain-preview.mjs tools/fixtures/seed17.json /tmp/ground.png      # winter
node tools/terrain-preview.mjs tools/fixtures/seed17.json /tmp/thaw.png --state '{"dust":0,"patches":1,"snow":0.5,"laden":false,"mud":0,"water":0.4,"ice":"thin"}'
```

## Building

The app needs the **`wasm-tools` workload**. If the system SDK is root-owned,
install a private SDK and the workload once:

```bash
curl -sSL -o /tmp/dotnet-install.sh https://dot.net/v1/dotnet-install.sh
bash /tmp/dotnet-install.sh --version 10.0.400 --install-dir ~/.dotnet-wasm
export DOTNET_ROOT=~/.dotnet-wasm
$DOTNET_ROOT/dotnet workload install wasm-tools
```

Then, from `rebuild/Web`:

```bash
tools/publish.sh /tmp/text-survival-web                    # AOT (about 2 min), the shipping build
tools/publish.sh /tmp/text-survival-web -p:Aot=false       # interpreter (about 15 s), for iterating
node tools/serve.mjs /tmp/text-survival-web/wwwroot 8183   # then open http://127.0.0.1:8183/
```

`?seed=N` picks the world, and with it `?camp=N`, the people at your camp, and `?season=winter` start it with the new-game screen's choices; `?scenario=fight` starts in a prepared state, and `Host/Scenarios.cs` lists the names. The settling pass is a choice on the start screen, which a URL without `?seed` opens: open Advanced, tick "Settle the valley first" and set its days and band size. Advanced also holds the people at your camp and the starting season. It is off by default because it takes minutes; the generation screen counts its days, and Stop enters the game where it has got to.

The host and its tests need no workload: `dotnet test rebuild/Web/Host.Tests`.

**The icon font.** The page's icons come from `App/wwwroot/fonts/material-symbols.woff2`, Google's Material Symbols
Outlined cut to the glyphs the page names, not Google's full font. After the page names a new
glyph, `node tools/icon-font.mjs` cuts a new subset and points `style.css` and both pages at it; `page.test.mjs` fails
until it is run, and `shots.mjs` fails on any icon that shows its name.

**Building against a clean Sim.** While someone else has the working tree's Sim mid-change, build
against an extract of HEAD instead, which keeps their `bin/obj` untouched:

```bash
mkdir -p /private/tmp/head && git archive HEAD Directory.Build.props global.json rebuild/Sim | tar -x -C /private/tmp/head
dotnet test rebuild/Web/Host.Tests -p:SimProject=/private/tmp/head/rebuild/Sim/Sim.csproj
tools/publish.sh /tmp/text-survival-web -p:SimProject=/private/tmp/head/rebuild/Sim/Sim.csproj
```

Use the `/private/tmp` spelling on macOS, because MSBuild loses the reference across the `/tmp` symlink.

**CI.** Every PR's `rebuild quick` check runs `Host.Tests`, which needs no workload, and the page's node suites, `node --test tools/*.test.mjs`. Its `web build` check runs
`tools/web-build.sh -p:Aot=false`, the interpreter build, when the change reaches anything
`.github/scripts/web_inputs.sh` lists as the page's inputs, so a page that no longer builds is caught
before the merge. The nightly run's `web` job in `.github/workflows/nightly.yml` publishes AOT with
`tools/web-build.sh`, as the deploy does, then runs `tools/shots.mjs --run --replay` in Chrome; its
`states` job runs `--all --phone` on that build in parts, each a `--shard`, as the whole takes over an hour. On main a failure joins the night's one issue with the command that replays it, and the
screenshots are the run's `web-shots` artifacts.

## Deployed

https://text-survival-rebuild.onrender.com is the Render static site `text-survival-rebuild`. GitHub builds
it and Render serves it: `.github/workflows/deploy-web.yml` publishes AOT with `tools/web-build.sh` on a
push to main that reaches the page's inputs, and force-pushes the page, alone under `wwwroot/`, as the one
commit of the `web-dist` branch. Render watches `web-dist`, runs no build, and serves `wwwroot`. Each
deploy is a GitHub deployment of main's commit to the `web-page` environment, marked live once Render says
so; the `RENDER_API_KEY` secret asks it. A failure keeps one `deploy-red` issue open; it does not hold the
build queue back. Run the workflow by hand, with `force`, to deploy when nothing changed.

## Checking it

`tools/shots.mjs` drives the published page in headless Chrome over the DevTools protocol, writes
screenshots to `shots/`, and exits non-zero on any console error, uncaught exception or failed load.

```bash
node tools/shots.mjs /tmp/text-survival-web/wwwroot --run          # walk, forage, light a fire, make a staff, save, load, die
node tools/shots.mjs /tmp/text-survival-web/wwwroot --shot fire    # one state; repeat --shot for more
node tools/shots.mjs /tmp/text-survival-web/wwwroot --all --phone  # every state on every screen; fails if a layout scrolls
node tools/shots.mjs /tmp/text-survival-web/wwwroot --run --replay # the run, logged (?log), then replayed: the same world or fail
node tools/shots.mjs /tmp/text-survival-web/wwwroot --band-follow --phone # the Tribe page: someone followed across tiles; fails if the column below the menu moves
node tools/shots.mjs /tmp/text-survival-web/wwwroot --band-menu --phone   # the Tribe page's menu: three minds; at dusk a pile shut, pressed open, still open after the night runs
node tools/shots.mjs /tmp/text-survival-web/wwwroot --drawer-held --phone --seed 3 # a tile's drawer open as the clock runs; fails if it moves or resizes
```

`--phone` shoots each state on every other screen as well, as `SCREENS` in shots.mjs lists, and fails when the page scrolls there, a verb or sheet button is out of reach, or an open drawer leaves less than a third of the
map; it also taps the clock, the map and a verb. On Linux pass
`--chrome <path>`; as root, Chrome gets `--no-sandbox`.

States: `start here trip walk fire lit forage forage-open forage-done fed cold spent fed-pack fed-pack-use fed-berries make made body pack log save sleep fight
fight-round dead won winter trails used used-winter used-close used-winter-close remembered`. Look at the screenshots, not only the exit code.
