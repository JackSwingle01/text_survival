# Sim replay

Plays two recordings of the populated valley side by side, in step: every animal a dot coloured by what it is
doing (grazing, a step taken while grazing, to food, water, resting, fleeing, hunting, feeding...), forage
grazed down as a brown wash, kills as a ring. Species buttons filter both maps; pointing at a tile lists who
is on it in each recording, with hunger and the forage left. Below the maps, tiles moved per animal-day so far
for each species, and what the shown animals are doing now.

It was made to watch #404's idle weighing against the same valley without it (#415). It compares any two
builds: record once on each, the same seed and days.

## Record

`SimReplayRecorder` (`rebuild/Sim.Tests`) records whatever code it runs on. Each recording is 4 MB for 15 days.

```bash
SIM_REPLAY=1 SIM_REPLAY_OUT=/tmp/replay/a.json SIM_REPLAY_LABEL="main" \
  dotnet test rebuild/Sim.Tests -c Release --filter SimReplayRecorder
# then, on the other branch or with the rule switched off locally:
SIM_REPLAY=1 SIM_REPLAY_OUT=/tmp/replay/b.json SIM_REPLAY_LABEL="without idle weighing" \
  dotnet test rebuild/Sim.Tests -c Release --filter SimReplayRecorder
```

`SIM_REPLAY_SEED` (17), `SIM_REPLAY_DAYS` (15) and `SIM_REPLAY_FRAME` (10 minutes) change what is recorded.
Two runs in two worktrees can record at once.

## Watch

Serve the page beside the two recordings, named `a.json` and `b.json` (or pass `?a=...&b=...`):

```bash
cp rebuild/Tools/SimReplay/index.html /tmp/replay/
node rebuild/Web/tools/serve.mjs /tmp/replay 8190    # http://127.0.0.1:8190/
```

Or open `index.html` from disk and pick the two files with the inputs at the top.

To hand it to someone without a server, publish the page with the two recordings beside it as an artifact.

## People: the settling replay

`SettlingReplayRecorder` records a band of people along with the animals, and `settling.html` plays any number of its
recordings stacked. Use it to watch the settling pass (`rebuild/Sim/Minds/Settling.cs`) or to tune the ordinary NPC mind.

```bash
SETTLING_REPLAY=1 SETTLING_SEED=11 SETTLING_OUT=/tmp/replay/a.json SETTLING_LABEL="seed 11" \
  dotnet test rebuild/Sim.Tests -c Release --filter SettlingReplayRecorder
cp rebuild/Tools/SimReplay/settling.html /tmp/replay/index.html
node rebuild/Web/tools/serve.mjs /tmp/replay 8190    # http://127.0.0.1:8190/?runs=a.json,b.json
```

- `SETTLING_PASS_DAYS` (10): the pass's length; when it ends the player's game begins and the run goes on to
  `SETTLING_DAYS` (30). With 0 there is no pass: the people live at the camp on the ordinary mind.
- `SETTLING_PEOPLE` (20), `SETTLING_FRAME` (10 minutes).
- Beside the recording it writes `a.txt`: its first line is the sim's time alone (`sim time 129.0 s over 10.0 days`),
  then who crossed, died or lives on, the clusters they live in, each person's fate, and the signs they left
  (fire pits, piles, shelters, bodies, tracks). `a.progress` is rewritten every half day of a run.
- A 30-day run of 20 people takes several minutes; run seeds in parallel processes.

## What the colours mean

From `SimReplayRecorder.Doing`, read off the animal's `HerdMind`: fleeing when it has a `FleeFrom`; otherwise
its last `Choice`. A `Travel` with a planned route is coloured by the plan's stat (food, water, rest); a `Travel`
in a grazing bout is a grazing step, the leader's idle-weighing step or kin following it. A frame is every 10
minutes, so it can hide several steps; the moves table counts the sim's `Moved` events, every step.
