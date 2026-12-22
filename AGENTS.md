# Agent instructions

## Primary References

Read these when the task touches what they cover:

- `principles.md` — design principles: experience goals, emergence, legibility, pacing. Read before
  designing a feature or writing player-facing text.
- `principles-code.md` — judgement calls the architecture doc doesn't settle, comments, and naming.
  Read before writing code, adding anything new, or reviewing.
- `documentation/ui-rules.md` — rules for every screen and line of the page. Read before changing
  the UI.
- `documentation/old/2025-12-12-overview.md` — the old game's systems and where they live. Read before working
  outside `rebuild/`.

## Build and Test

```bash
dotnet build
dotnet test
```

For the clean-room rebuild, in `rebuild/`:

- Run tests in Release, with `-c Release`: Debug is over twice as slow, and CI measures Release.
- Each red-green cycle, and each commit along the way: only the test classes in hand,
  `dotnet test rebuild/Sim.Tests -c Release --filter "FullyQualifiedName~<ClassName>"`. Before a push,
  handback or PR: the fast suite, `--filter "Category!=Slow"`, which takes about 95 s on 4 cores as of 2026-12-13;
  add `&Category!=LongRun` for the quick tests alone.
- Never run the whole Slow suite. Run a Slow test by name only when it checks what you changed. PR CI
  runs only the fast suite and the web page's node suites, `node --test rebuild/Web/tools/*.test.mjs`;
  the Slow tests, the random property search and the web page in Chrome with `shots.mjs` run nightly
  from `.github/workflows/nightly.yml`, and `gh workflow run nightly.yml --ref <branch>` runs them on a branch.
  Stryker runs at most daily, from `.github/workflows/mutation.yml`.
- `./run lint` runs every formatter and lint CI runs; `./run lint --fix` formats first. The pre-commit
  hook runs it on the staged files, formatting them and failing the commit on what no formatter fixes.
  Claude Code sessions turn the hook on at start; anywhere else run `git config core.hooksPath .githooks`
  once per clone. Never commit with `--no-verify` to get past it. JS, JSON and CSS go through Biome,
  pinned in `package.json`: run `npm ci` once per container, or the hook skips that step. Which files
  Biome reads, and which of its rules are off, is in `biome.json`.
- Ratchets, checks with an exception list that only shrinks, are burned down by one daily run that
  files a batch at a time for the issue agent. When you add one, add its section to `documentation/ratchets.md`.
- SonarAnalyzer runs in `rebuild/Sim`'s build at suggestion level: it fails nothing and costs a normal
  build nothing. `dotnet build rebuild/Sim -c Release --no-incremental -p:ErrorLog=sonar.sarif` writes
  what it found to
  `rebuild/Sim/sonar.sarif`, for a second opinion on where code is hard to follow. Which rules are on
  is in `rebuild/Sim/Sonar.globalconfig`.
- `NpcBenchReport` and `FoodBenchReport` report who kills and eats what over seeds, and never gate; they
  run only with `NPC_BENCH=1` and `FOOD_BENCH=1`.
- `DesignGoalTests` hold what play should be like whether or not it is yet, such as that rushing the pass fails. A failure is a
  balance to-do and never gates; they run only with `DESIGN_GOALS=1`, and nightly.
- Main's numbers are measured nightly and kept on the `baselines` branch: the NPC bench, the food chain bench, the design goals and the cohesion gate's lines. `git fetch origin
  baselines`, then `git show FETCH_HEAD:npc-bench.txt`, `FETCH_HEAD:food-bench.txt`, `FETCH_HEAD:design-goals.txt` or `FETCH_HEAD:cohesion-gate.txt`. Compare with those, not a "before" run.
- Agents choosing which checks to run or add use the `mp:verification` skill.
- A quick test takes under 5 s on CI's runner: a PR's CI warns about one that doesn't, and the nightly
  run fails it, in the `quick-durations` check. Make it quicker, or, if it
  has to step a world for hours or days to see what it checks, tag it
  `[Trait("Category", TestCategories.LongRun)]`: it still runs on every PR, in its own check. A test that
  steps `World.New(seed)` pays for every animal on the map each minute.
- CI has three test checks, each under two minutes: `rebuild quick`, `rebuild long-run` and `old game`.
  When one nears two minutes, make its tests cheaper; do not add a check. Beside them, `web build`
  publishes the page's interpreter build when a change reaches it; it builds and tests nothing else.
- The web page deploys from GitHub: `.github/workflows/deploy-web.yml` publishes it and Render serves the
  `web-dist` branch, as "Deployed" in `rebuild/Web/README.md` describes.
- Run long simulations, sweeps and probes in Release with `-c Release`, and split independent seeds
  across parallel processes.
- Changing what a save holds: follow `documentation/save-format.md`. The format is derived from the
  saved types, so there is no version number to raise and no changelog to append to; regenerate the
  fixture and commit it with the change.
- Skip the old suite, `text_survival.Tests`, and the full solution build unless files outside
  `rebuild/` changed.
- Wait for long runs with `run_in_background` and its completion notice, not `until ...; do sleep`
  polling. A poll that greps for its own pattern, like `pgrep -f "X"` from a shell whose command line
  contains "X", never ends, and leftover pollers outlive the agent that started them.
- For long-running agent work, such as overnight, schedule an hourly check for stalled agents and leftover processes.
- When something needs the user to review, verify or validate it, such as a page, a UI change or a run they
  should watch, don't stop at instructions: build it, start it for them, publishing and serving the
  web app in the background, and hand over a working link plus short numbered steps to test.

## Verify steps

How to run the changed thing for `mp:verification`'s agent-driven run. Use the one the change reaches;
a test run is not this check.

- **A change that should alter no behaviour, such as a refactor, a rename or dead code: the world
  fingerprint.** `rebuild/Tools/Fingerprint/fingerprint.sh --against origin/main` plays four seeds for two
  days on both builds and fails on any difference in the CLI's output or the final save.
- **A Sim balance or behaviour change: the reports.** Each is a `ReportFact` that runs only when its
  variable is set, and prints with `--logger "console;verbosity=detailed"`:
  `BALANCE_REPORT=1 dotnet test rebuild/Sim.Tests -c Release --filter "FullyQualifiedName=BalanceReport.Print" --logger "console;verbosity=detailed"`
  prints reference bodies, deprivation timelines and death by starvation. The others are named in their
  test classes: `NPC_BENCH` runs `NpcBenchReport`, compare with `npc-bench.txt` on `baselines`;
  `FOOD_BENCH` runs `FoodBenchReport`; `HAUL_REPORT`, `GRAZE_MOVES`, `SMALL_GAME_REPORT`, `RAW_MEALS` and `JOB_TIME`
  run the reports their names say; `ANIMAL_DECIDES` runs `AnimalDecidesReport`, how often animals decide
  and regroup and how close herds keep. Show before on main and after. Where no report shows the change, use the CLI.
- **Animal behaviour you want to watch: the sim replay.** `SIM_REPLAY` runs `SimReplayRecorder`, which records the valley's
  animals on one build; record main and the change, and play both side by side in `rebuild/Tools/SimReplay`,
  as its README says. Publish it as an artifact to hand it over.
- **The rebuild, as text:** `dotnet run --project rebuild/Cli -c Release -- --seed N "verbs" "do Forage for fuel" "wait 60" "status"`.
  The CLI is a text front end over `GameHost`, so it offers what the page offers: `verbs` numbers them,
  `do <N|label> [K] [minutes]` runs one. Each argument is one command, and stdin lines stand in when there are none;
  a seed plus the command list replays a run. `help` lists the commands; `--dev` adds `report`, `truth`
  and the events the player would not hear of.
- **The rebuild, in the browser:** `rebuild/Web/README.md`, "Checking it". Once per container, a private
  SDK with the `wasm-tools` workload, with `DOTNET_ROOT=~/.dotnet-wasm`. Then, from `rebuild/Web`,
  `tools/publish.sh <out> -p:Aot=false`, the quick interpreter build, and
  `node tools/shots.mjs <out>/wwwroot --shot <state> --chrome /opt/pw-browsers/chromium-1243/chrome-linux64/chrome --out <dir>`
  for screenshots, with `--run` for the scripted run and `--phone` for phone layouts, or
  `node tools/serve.mjs <out>/wwwroot 8183` to hand the user a link. `?scenario=` starts in a prepared state.
  On a GitHub runner Chrome is `/usr/bin/google-chrome`, and the issue build installs the SDK before it starts.
- **A CI script or workflow:** run the script on the input CI gives it, with a stub for what it calls,
  such as a fake `dotnet` on `PATH` that writes the `.trx` the script reads. A workflow that runs only from
  `main` is driven after the merge, as "Tickets, branches and PRs" says.
- **Evidence in a PR:** paste text output in a code block. Screenshots: push them to the `pr-evidence`
  branch under `<your branch>/` and link them as
  `https://github.com/JackSwingle01/text_survival/blob/pr-evidence/<your branch>/<name>.png?raw=true`.
  `rebuild/Web/shots/` is not committed.

## Domain Language and Decisions

- `GLOSSARY.md` defines the project's terms. Use them. It
  holds concepts, not content rows; the rule for what gets an entry is at its top.
- `documentation/decisions/` holds decision records, named `YYYY-MM-DD-short-name.md`, a paragraph each,
  for hard-to-reverse, surprising choices. Read them before reopening a design question.
- Docs live in `documentation/`: the evergreen rules at its top level, `decisions/`, `specs/`,
  `rebuild/` for the rebuild's design, roadmap, research and reports, `old/` for the old game and
  `review/` for ideas and open notes Jack has yet to go through. Every doc but the evergreen ones is named
  `yyyy-mm-dd-name`, the day it was written, and every Markdown doc opens with `Last modified:
  yyyy-mm-dd`, from git: `./run lint --fix` sets it. A commit that only moves docs, or rewrites links after a move, says `Doc-dates: skip` in its
  message. There is no `dev/` folder and no deferred list: open work is an issue.
- Before adding any feature to the rebuild, read "Where things go" in
  `documentation/clean-room-architecture.md`: the home, rule and touch points for each kind.

## Tickets, branches and PRs

- Tickets are GitHub issues. A plan too big for one session is a wayfinder map: a parent issue with
  child issues, blocking expressed with GitHub's native "blocked by".
- Each ticket gets its own branch off `main`, named `<issue#>-short-name`, worked in its own git
  worktree. Agents touch only their own worktree.
- One PR per ticket, into `main`. Merge when CI and the Claude review are green.
- Build to a ticket's intent, not to the smallest diff that meets its criteria. Where the intent reaches
  further than the ticket anticipated, such as a parallel copy to merge, a name to fix or a kind check to remove,
  do it in the same PR and list it under a "Beyond the ticket" heading in the PR body, so Jack can keep or
  reject it. Too big and matching the intent beats too small with follow-ups: a PR is easy to turn down.
  What the ticket names is never left as a follow-up.
- Every PR's body uses the `mp:pr` skill's format, the queue's PRs and hand-made ones alike.
- A change that is proven only on `main`, like a workflow that runs from the default branch, says so in its
  PR, and its author schedules the watch when the PR opens: read the first run after the merge, its
  transcript included, and report it. `issue-build.yml`'s header names the script that tries its
  Claude step before a merge.
- Porting the old game: follow `documentation/porting.md`.
- Each ticket's agent keeps a work log, in the `mp:work-log` skill's format, in `.agent-logs/`,
  one file per task named `YYYY-MM-DD-short-name.md`, committed with its PR. See
  `.agent-logs/README.md`. Never add `.agent-logs/` to `.gitignore` or `.git/info/exclude`,
  whatever the `mp:work-log` skill says: this repo commits the logs on purpose. The root `.ignore`
  keeps them out of repo-wide searches; to search them, name the folder as the path.

### The issue agent

Two workflows. `.github/workflows/issue-triage.yml` triages every open issue written by someone
with write access, oldest first, within the hour: when it is opened, when any issue closes, when a
label comes off, hourly, or on a manual run. Sonnet reads it; a ready one gets the
`ready-for-agent` label. `.github/workflows/issue-build.yml` builds the oldest `ready-for-agent`
issues, two at a time, each through `mp:implement` on Opus, which chooses and logs seams and asks nobody,
ending as a PR into `main`, and starts the next run while any remain. How each works is in its header. To
get the outcome you want from an issue you write:

- **Ready to build** means it says what to build, has acceptance criteria an agent can check, and
  leaves no decision to Jack. Anything short of that is parked: a "Triage Notes" comment with the
  questions, and the `needs-user` label. Answer on the issue and remove the label to requeue it.
- **Design work**, such as grilling, maps or a report that must come back before any change, says so in the
  issue, e.g. `**Type:** grilling`, so triage parks it at once. Label `needs-user` at creation to
  keep any issue out of the queue.
- **Blocking** goes in GitHub's native "blocked by" links: the queue skips the issue for free until
  its blockers close, then triages it again. Blocking written only in the text costs a triage, which
  then adds the links and the `blocked` label.
- **Every PR that does a ticket's work says `Closes #N`.** That is how the queue knows the work is
  taken, and how merging it unblocks what waits on it. Without it the agent builds the ticket again.
- **Working a ticket by hand:** push its `<issue#>-short-name` branch early; the queue leaves an
  issue with that branch alone.
- The agents read only what people with write access wrote: the issue, their comments, and the
  issues it mentions. Put decisions there, not in a PR thread.
- **The build queue is the `ready-for-agent` label.** Add it by hand to build an issue without
  triage; remove it to take an issue out of the build queue and send it back to triage.
- **Light issues**, with the `light` label, are built on Sonnet with a short loop instead of `mp:implement` on
  Opus: small, well-scoped or mechanical changes. Triage adds it when it marks such an issue ready;
  add it by hand to send an issue there, remove it to send one to the full build. A light build that
  finds the issue too big, fails or times out hands it to the full build once.
- **A red main is a ticket.** CI opens one `main-red` issue while a check fails on `main`
  in `.github/scripts/main_red.sh`, and the build queue builds nothing else until it closes. Triage
  marks it ready at once, with no triage call, and the build always comes back with a PR: a ready one
  when the fix only restores what the check expects, a draft when it is your call, such as a behaviour change,
  a choice between two PRs' intents or a test's setup, naming the merge that turned main red and the
  fix it did not take. A failing nightly run's `nightly` issue is still triaged: ready only when the
  failed jobs' log shows a small, obvious fix, otherwise `needs-user`; it holds nothing back.
- To pause the agent, disable either workflow in the Actions tab: triage stops labelling, or the
  build stops building and the labelled issues wait.

### Merge conflicts

`.github/workflows/resolve-conflicts.yml` merges `main` into every open, non-draft PR that conflicts
with it, on each push to `main` and hourly: Sonnet reads both sides' PRs and issues, resolves, builds,
tests and pushes one merge commit, then comments its confidence from 0 to 100 and what to check first.
A PR it can't resolve gets a comment and `needs-user`; remove the label to try again. Mark a PR draft
to keep it off your branch.

### The blocker agent

The blocker agent, `.github/workflows/blocker-agent.yml`, looks hourly for work that stopped moving and
keeps the list on one open issue, "Blockers", labelled `blocker-report`, mentioning Jack when an item
first shows and again past 48 hours. It fixes what is undoable: it unparks a `needs-user` ticket whose note waited only on issues
or PRs that have since closed, closes a done ratchet issue or finished map, pushes a fix to a PR red
only from merging main, and dispatches a missing nightly. A `main-red` issue heads the list from its
first scan, with its PR once there is one; after two hours with no PR and no agent on it, it starts
the build, or triage, for it. The rest it reports. Close the items, not
that issue. It skips drafts, `needs-user` PRs, branches with a run going, and hand-set `agent-working`.

### Agent labels

Every issue and PR an agent workflow opens carries `agent:<name>`, naming the agent that opened it:
`agent:build` and `agent:build-light`, the issue build's two lanes, `agent:cleanup`,
`agent:blocker`, `agent:loose-ends`, `agent:nightly`, `agent:playtest`, `agent:ratchet`, `agent:ci`,
which opens the `main-red` issue, and `agent:deploy`, which opens the `deploy-red` issue. They only say who opened it: no workflow reads them, and the labels workflows do read,
such as `cleanup`, `ratchet`, `main-red` and `needs-user`, stay as they are. Triage and the conflict resolver
open nothing, so they have none. A new workflow that opens issues or PRs adds its own.

### The playtest agent

`.github/workflows/playtest.yml` runs only when dispatched: `gh workflow run playtest.yml`. Sonnet plays the CLI blind, up to five plays with a seed and a goal each: it starts in
an empty directory, and its only tool into the game is `play "<command>"`, which refuses `--dev`, save,
load, report, look and quit and keeps the transcript, the commands and the player's notes. Opus then reads
every play, checks deaths and contradictions against the sim under `--dev`, and files one issue,
`Playtest: N plays, <date>`, labelled `playtest`, `needs-user` and `agent:playtest`: bugs, text that
contradicts the sim, legibility, expectation gaps, quality of life, the measurable proxies and a fun
verdict, each item tagged `checked`, `observed` or `taste`. Turn its items into tickets by hand.

### The cleanup agent

`.github/workflows/cleanup.yml` keeps the codebase in line with the docs and principles. With no
`cleanup` PR open, Opus looks over the whole codebase, picks the single highest-impact problem and opens one PR that
fixes that one concept, labelled `cleanup`. It starts the next as soon as that PR merges: a push to main
dispatches a run, and an hourly run is the fallback. It never returns to a PR it opened. It never changes behaviour, and
`.github/scripts/cleanup_proof.py` proves it, run by the agent and again by the workflow: identical
assemblies and web syntax for comment changes, the same world fingerprint for refactors, and for the
page its node suites and no new complaint from shots.mjs. Each run opens one thing at most: when the
top problem's fix would change behaviour, the run files it as one `arch-review` issue for the queue
instead, and files no other while that issue is open. Every cleanup PR waits for Jack to merge it;
nothing merges one on its own. To turn a fix down for good, close its PR unmerged, or its issue as not
planned.
