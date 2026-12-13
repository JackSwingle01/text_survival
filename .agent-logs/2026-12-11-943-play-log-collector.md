# Work log: #943 Play log collector, the logger and endpoint

## Hypothesis

#943's logger, endpoint and storage, with the analyzer left for later. Jack chose Render's free tier to
prototype: Postgres `text-survival-playlogs` was made in the session before this work, and the endpoint
is a free Render web service. The page needs a new logger, built to #943's sending rules: commands at
once, the rest in a buffer flushed every ~10 s and on hide, a heartbeat, numbered chunks, and
`localStorage` for what is unsent. The collector is a small Node service, and the tests run in the
web node suites CI already has.

Revised: the page already had a logger. `playtest.js`, behind `?log`, wraps every client call, posts
batches to `?log=<url>`, and its README said "There is no collector yet". Rather than add a second
logger beside it, this reworks its posting into #943's chunks and turns it on for every player when
the build names a collector. `?log` keeps its chip, marks and saves.

Revised: what counts as a command. The page runs the clock with an `act` every second it is idle, and
every minute of a job, so "every command sends at once" would be a post a second. A command is what
the player chose: a verb started or stopped, a game begun, loaded or a scenario, or a mark. The clock's
minutes ride in the buffer.

Revised: the collector's address comes from the build, not the page. `publish.sh` writes
`PLAYLOG_URL` into `playlog.txt`, empty when unset, so local and CI builds and the nightly Chrome runs
post nothing. The file is always written because shots.mjs fails on a 404.

Revised: posts go as `text/plain`, so neither `fetch` nor `sendBeacon` needs a CORS preflight. A
beacon with `application/json` cannot be sent cross-origin without one.

Revised: the Render MCP shows no database password, so it cannot set `DATABASE_URL` on the web
service. Jack pastes the internal URL into the service's environment once.

## Checks

- `node --test tools/*.test.mjs`: 245 pass, among them the new posting tests in
  `playtest.test.mjs` and `collector.test.mjs`.
- The collector against a local Postgres 16: a resent chunk stored once, the build filled in on a
  later post.
- The published page in headless Chrome against that collector: chunk 0 at New game with the press
  and the load time, chunk 1 at the 10 s flush, chunks 2 and 3 by beacon on hide and close. No
  console errors.
- `shots.mjs --run --replay`: the same world. `shots.mjs --steady` ran 25 minutes with no failure
  and hit the timeout before playing every screen; the nightly run plays it whole.
- Seven scripted players in headless Chrome against the local collector; the dashboard built from
  their rows in light and dark, looked at.

Revised: Jack asked for a local dashboard of the metrics mid-build, so the analyzer is in this PR too.
It reads the log's words and replays nothing: what only a replay shows, such as vitals at a quit or
distance from camp, is left out. The page logs three more things for it: how long each call took, a
drawer closing, and the fire burning and the cause of a death in each entry.

Revised: the idle clock's one-minute waits look like a job finishing. Counted as one, every quit read
"Wait" and every pause lasted under a second; the metrics leave them out.

Follow-up: the metrics that need a replay: vitals and distance from camp at a quit.
Follow-up: input-to-paint latency per command is in #943's log list and not recorded yet.
Follow-up: the free database expires 2027-01-10; upgrade it or lose the data.
- Revised (review on #959): a post now carries at most `CHUNKS_PER_POST` chunks, and the rest follow a batch at a time. A batch refused with 400 or 413 is dropped. The heartbeat waits while chunks are pending. Before this, a long outage grew one body past the collector's limits, and every retry failed for good. Leftovers go in batches too, and the store keeps only what didn't land.
- Revised (review on #959): the rate limit keys on the last `X-Forwarded-For` address, the one Render's proxy appends. A client can write any first address.
