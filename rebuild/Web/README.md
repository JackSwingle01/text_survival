# rebuild/Web: the game in the browser

The first slice of `documentation/rebuild/2026-11-20-ui-design.md` on the clean-room Sim: the map drawn from what the player
knows, the always-on layer, the tile's verbs, odds sheets, paced time, the fight, save and load, death
and the crossing. Sim runs in-browser as AOT WebAssembly in a Web Worker (the decision in
`documentation/rebuild/2026-11-21-rebuild-roadmap.md`, measured in `documentation/rebuild/2026-11-21-wasm-hosting-spike.md`).

```
Host/        GameHost: NewGame, Act, View, Save, Load. Plain net10.0, no wasm. Views are DTOs (Dto.cs).
Host.Tests/  The host, headless (xUnit).
App/         The wasmbrowser app: a JSExport shim (Program.cs) and the page (wwwroot/).
tools/       publish.sh, serve.mjs (static server), shots.mjs (headless Chrome checks),
             terrain-preview.mjs (the map's ground to a PNG, no browser).
shots/       Screenshots from shots.mjs (not committed).
```

## The boundary

The page reaches the game only through `wwwroot/client.js`: `newGame(seed)`, `act(action)`, `view()`,
`save()`, `load(bytes)`, each a promise. Today they post to the worker; a server would replace that one
file with `fetch` calls to the same five operations.

- **Views are plain data**, rebuilt on every call from the player's side of the world: `Verbs.At`, the
  player's memory (explored tiles, remembered places, sightings), `Sight` for what is in view now,
  `Priorities.Of` for the vitals and alerts, the clock and sky, the fire on the tile, trip terms and odds.
  The map never reads the truth of a tile out of sight: the ground it carries is `Ground.Underfoot` in
  sight and the player's memory of it (`Memory.Explored`) out of sight.
- **The words are Sim's.** Names come from `Names` (`Sim/Content/names.json`), journal and receipt lines
  from `Narration`, odds factors and make outcomes are already in words, and a job's end is Sim's
  `StepOutcome` (finished, refused, interrupted) with its reason. The host adds only icons
  (`Host/Words.cs`); the CLI reads the same words.
- **Actions are verb ids.** Each view lists every verb under an id; the client posts one back
  (`{"verb":"12.3"}`) and the host runs the exact `Activity` behind it. An id from an older view is
  refused. The page never builds an activity or names a game verb.
- **Time is paced by the client.** A verb starts a job; `{"advance":N}` runs it up to N more game
  minutes and returns the view, so the clock is seen to move and a walk animates tile to tile.
  `{"stop":true}` ends it at that minute. Wait, rest, sleep, walking, making and work (foraging,
  butchering, cooking) run in those chunks: Sim continues each across steps, and holds work between them
  (`Sim.Step` with `more`), so a chunked search is one search with one luck. The page plays the minutes
  out at the old game's pace (`paceMs`). A verb with `durations` takes `{"verb":id,"minutes":N}`.
- **The clock runs while the player is idle**: with nothing under way, the page sends `{"wait":1}`
  every `IDLE_MS` of util.js, a Wait of one minute that leaves nothing under way, so a press, save or load never
  stops it first. Only the Save drawer holds it; so do a fight, death, an interruption until the
  player's next action, and a hidden tab. A press during a minute in flight waits for that answer only,
  then finds its verb in the new view with `sameVerb`. `?idle=off` keeps the clock still for the headless
  checks that compare minutes; `shots.mjs --idle` checks the idle clock itself.
- **Saves** are Sim's versioned JSON as bytes: kept in IndexedDB (one slot), and downloadable and
  uploadable as a file.
- `Scenario(name)` is development only (`Host/Scenarios.cs`: `supplied`, `fight`, `dead`, `won`, `winter`), for
  screenshots and tests; the page uses it only for `?scenario=`.

## Observer mode

`observe.html?seed=N&npcs=K` is a development page (GLOSSARY: Observer mode): the same world with the
player taken out, the whole map as it truly is, run at a rate in game minutes per real second. Drag to
pan, wheel to zoom (from the whole valley to a few cells; below 24 px a cell the ground is a flat map,
above it terrain.js's painted chunks), Space plays, `.` steps one second's worth. The Spawn buttons arm
a kind (one row per kind in `Host/Observer.cs`'s `Spawnables`: an NPC today), then a click places it
(Shift-click for several). Clicking a tile lists what is there in `Verbs.NameOf`'s words, and who,
with their priorities or herd state; the log is world events in Sim's narration with their tile.

It talks to `Host/Observer.cs` through `client.js`'s `observe` calls, never to `GameHost`. Its map is the
player's `MapDto`, built by `Host/MapView.cs` from the other side: `MapView.Remembered` is a person's
memory, `MapView.Truth` every tile known and in sight, every print and worn route. The page hands it to
the same renderer (terrain.js, ground-state.js), so whatever the map gains, ravines and routes included,
the observer draws too. The page fetches `observe.map()` when the view's minute has passed
the map it holds, at most every 2 s; actors, places (fires, shelters, carcasses, piles) and the log
come with every view. The rate it achieves is shown beside the clock; Sim's own speed
is the ceiling (about 26-40 game minutes a second in the AOT build with a populated valley).

```bash
node --test tools/observe.test.mjs                               # camera, pacing, flat colours
node tools/shots.mjs /tmp/text-survival-web/wwwroot --observe    # play, zoom, spawn, inspect, a ravine; times the calls
```

## The playtest log

`?log` in the URL (`?log=1`) records the session; without it nothing is recorded and the page is
unchanged. `wwwroot/playtest.js` wraps the client, so every call the page makes (`newGame`, `act`,
`view`, `save`, `load`, `scenario`) is logged with its wall-clock time (`t`, ms since 1970) and what came
back in words: the game minute, the place, the job and how it ended, and the journal lines it brought.
Drawers opened are logged too, and a save every six game hours (about 450 KB each), so a log can be read
even after Sim has changed and it no longer replays. The session names the commit the page was built
from (`build.txt`, written by `publish.sh`).

A chip at the top of the map (the bottom, on a phone) counts the entries. **Mark** (or `N`) adds a mark
and shows its wall-clock time for a few seconds ("Marked 22:31:05"); the mark keeps that time as shown.
**Log file** downloads the whole log as JSON.

**Lining up a voice memo.** Start recording, tap Mark, and read the time out ("marked 22:31:05"); mark
again now and then. Then

```bash
node tools/playtest-align.mjs playtest-….json transcript.txt -o timeline.md
```

reads the transcript (`MM:SS  Speaker  text` lines, the time since the recording began), finds each line
that says a mark's time (`22:31:05`, `10:31` and `22.31` all match), and places every line by the mark
nearest it in the recording. It writes each line at its wall-clock time and game moment, with what the
game did since the line before (jobs ended, journal lines, drawers opened, refusals) and the save to load
to see it. Marks further apart in the log than in the recording are reported (a paused recording). If the
transcriber spelled the time out in words, it lists the lines that mention a mark: give one by hand with
`--anchor 00:05=22:31:05` (the transcript time, then the mark as shown).

The log stays in memory, and the chip's Log file downloads it whole. `?log=<url>` (`http(s)://…` or a path
such as `/playtest`) also posts it there, as the play log below does.

Sim is deterministic from the seed, so the calls are the game: `replay(record, client)` runs a log's
calls again on a **fresh** client (verb ids count views from the host's first, so a client that has
already started a game refuses them) and throws where the game has changed under the log.
`node tools/shots.mjs <wwwroot> --run --replay` plays the scripted run with the log on, replays it on a
fresh client and fails unless the saves match byte for byte. `node --test tools/playtest.test.mjs
tools/playtest-align.test.mjs` checks the log against a stand-in game, and the timeline.

## The play log

Without `?log` the same log runs for every player whenever the build names a collector, and only posts:
no chip, no saves. `publish.sh` writes `PLAYLOG_URL` into `wwwroot/playlog.txt`, empty when it is unset, so
only the Render build posts. A player turns it off under Save, and the start screen says so in one line.
Besides the game calls it records each press by the control, the map or the box it fell in, the page
hidden and shown, and how long the page took to take input.

How it is sent, and why, is at the top of `wwwroot/playtest.js`: numbered chunks, a command at once, the
rest within ten seconds, a beacon when the page is hidden, a heartbeat while it is visible, and every
unconfirmed chunk kept in `localStorage` until a post confirms it. A quit has no event: it is a session
whose last chunk is old and that never died or won.

**The collector** is `Collector/`, a Node service: `collector.mjs` reads and checks a post, `store.mjs`
writes a row per session and per chunk to Postgres, `server.mjs` runs it, reading its settings from
the environment as its header says. It runs on Render as the free web service `text-survival-collector`, with the
Postgres `text-survival-playlogs`; the static site's `PLAYLOG_URL` points at its `/chunks`.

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
`wwwroot/terrain.js` bakes it a cell at a time in a pool of workers (`wwwroot/terrain-worker.js`),
nearest the camera first, and rebakes a cell only when the terrain within three cells or the ground
state within two changes (`REACH` in `terrain-core.js`), so a step rebakes only the cells it reveals
and their neighbours. A cell baked on its own is the same pixels as the whole map baked at once
(`tools/terrain.test.mjs`). Cells are 48 CSS px everywhere (one art pixel each: crisp at a device pixel ratio of 1 or 2).
Rivers are one channel through their cells, lakes have round shores, and mountains are lit ridged
height with a snowline. Caves are dark passages cut through the rock along their cells, out of the
mouth onto the ground beside it. Ravines and cliffs come from `MapDto.Edges` (those beside a known
tile): the boundary steps are chained and rounded into a cleft whose far wall catches the light, or
a one-sided face that drops toward the lower right (the Sim gives a cliff no high side), with a lip
and a shadow. A chain is rounded as a whole, so the page works out its pieces once per map
(`edgePieces`) and hands each cell's bake the pieces in its reach (`piecesNear`). Worn trails come from
`MapDto.Trails` (between known tiles: in sight as they are, out of sight as the player's memory last saw
them): a line from tile centre to tile centre by tier, a packed trench in snow and trodden earth out of
it; where most sides of the tiles around are worn (herds' grazing ground) the ground is trampled
instead, so it never draws the grid. Each cell's bake gets the trails in its reach (`trailsNear`). Prints
(`MapDto.Tracks`, within 3 tiles in sight) are pressed into the ground along the heading the Sim reads,
one line per animal up to three, never on water, rock or under a tree (`printPixels`); `map.js` lays
them over the baked cells. Ice, where snow and mud lie, and where every tree stands come from world
noise; snow and mud are painted 96 px textures shown through those masks. A pixel takes the ground
state of the cell whose terrain it shows, so state follows the same organic borders as the ground.
A pixel reads only its cell's 5 x 5 neighbourhood, and unknown cells read as the cell's own terrain,
so the ground never shows what the player has not seen. The renderer ports
`dev/prototypes/art/seasons/world.py` on `worktree-short-loop-plan`; `tools/terrain.test.mjs` holds
its ice to that reference pixel for pixel.

Tiles supply only texture, painted by `scripts/build-terrain-layers.py` into `assets/icons/terrain/`.
Each cell's snow, mud and ice come from `MapDto.Surface` (`wwwroot/ground-state.js`, which holds
every threshold in `GROUND`); the date sets only the palette and the mountain snowline (`SEASONS`).
The view carries the ground of every known tile, live in sight and as last seen out of sight, so the
page keeps no ground of its own and a save loads with its snow. Every layer and palette is painted
(`PAINTED` in `terrain-core.js`); asking for art that is not throws.

```bash
node --test tools/page.test.mjs                                                  # the page's key rules
node --test tools/terrain.test.mjs                                               # ground follows the Sim, art matches PAINTED
node tools/terrain-preview.mjs tools/fixtures/seed17.json /tmp/ground.png      # winter
node tools/terrain-preview.mjs tools/fixtures/seed17.json /tmp/thaw.png --state '{"dust":0,"patches":1,"snow":0.5,"laden":false,"mud":0,"water":0.4,"ice":"thin"}'
```

## Building

The app needs the **`wasm-tools` workload**. If the system SDK is root-owned (as on this machine),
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

`?seed=N` picks the world; `?settle=1` runs the settling pass before a new game (off by default: it takes minutes, and shows its day and a bar on the loading plate); `?scenario=fight` (or `supplied`, `dead`, `won`, `winter`, `trails`, `bleeding`, `frostbite`) starts in a prepared state.

The host and its tests need no workload: `dotnet test rebuild/Web/Host.Tests`.

**Building against a clean Sim.** While someone else has the working tree's Sim mid-change, build
against an extract of HEAD instead (keeps their `bin/obj` untouched):

```bash
mkdir -p /private/tmp/head && git archive HEAD Directory.Build.props global.json rebuild/Sim | tar -x -C /private/tmp/head
dotnet test rebuild/Web/Host.Tests -p:SimProject=/private/tmp/head/rebuild/Sim/Sim.csproj
tools/publish.sh /tmp/text-survival-web -p:SimProject=/private/tmp/head/rebuild/Sim/Sim.csproj
```

(Use the `/private/tmp` spelling on macOS: MSBuild loses the reference across the `/tmp` symlink.)

**CI.** Every PR's `rebuild quick` check runs `Host.Tests` (in `rebuild/tests.slnf`, no workload
needed) and the page's node suites (`node --test tools/*.test.mjs`). It publishes nothing: an AOT
publish takes minutes. The nightly run's `web` job (`.github/workflows/nightly.yml`) does: it builds
with `tools/render-build.sh`, as Render does, then runs `tools/shots.mjs --run --replay` and
`--all --phone` in Chrome. On main a failure joins the night's one issue with the command that
replays it, and the screenshots are the run's `web-shots` artifact.

## Deployed

The Render static site `text-survival-rebuild` (https://text-survival-rebuild.onrender.com) builds
`main` on every push: its build command is `bash rebuild/Web/tools/render-build.sh`, which installs the
SDK and `wasm-tools` into the checkout and publishes AOT (about 4 min); it serves `web-out/wwwroot`.

## Checking it

`tools/shots.mjs` drives the published page in headless Chrome over the DevTools protocol, writes
screenshots to `shots/`, and exits non-zero on any console error, uncaught exception or failed load.

```bash
node tools/shots.mjs /tmp/text-survival-web/wwwroot --run          # walk, forage, light a fire, make a staff, save, load
node tools/shots.mjs /tmp/text-survival-web/wwwroot --shot fire    # one state; repeat --shot for more
node tools/shots.mjs /tmp/text-survival-web/wwwroot --all --phone  # every state on every screen; fails if a layout scrolls
node tools/shots.mjs /tmp/text-survival-web/wwwroot --run --replay # the run, logged (?log), then replayed: the same world or fail
```

`--phone` shoots each state on every other screen as well (`SCREENS` in shots.mjs: phones upright and on their side, a
tablet both ways, and the desktop at 200% zoom), and fails when the page scrolls there, a verb or sheet button is out of reach, or an open drawer leaves less than a third of the
map; it also taps the clock, the map and a verb (`PHONE_LAYOUT`, `phoneTaps`). On Linux pass
`--chrome <path>` (as root, Chrome gets `--no-sandbox`).

States: `start here trip walk fire lit forage forage-open forage-done fed cold spent fed-pack fed-pack-use fed-berries make made body pack log save sleep fight
fight-round dead won winter trails used used-winter used-close used-winter-close remembered`. Look at the screenshots, not only the exit code.
