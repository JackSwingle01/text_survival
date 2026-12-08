# Text Survival

A web-based survival game set in an Ice Age world where you've been separated from your tribe during the mountain crossing. Survive until midsummer when the pass clears.

## Vision

An exploration-driven survival experience in a harsh Ice Age world. Cold is the constant enemy — warmth from fire, shelter, and clothing determines how far you can push. Discover locations, hunt megafauna for better gear, and prepare for the mountain crossing when the pass clears.

**Inspirations:** The Long Dark, Don't Starve, RimWorld, A Dark Room

## Design Philosophy

**Cold shapes every decision.** Warmth management is survival. Fire is one tool among many — shelter, clothing, body fat, activity level all contribute. The question isn't "will my fire last" but "can I stay warm long enough."

**Exploration reveals the world.** The grid holds discoveries: locations, animal herds, megafauna territories, and resources. Pushing outward is both necessary (depletion) and rewarding (better hunting, rare finds).

**Gear is progression.** Better equipment enables harder challenges. A mammoth-hide coat means you can reach the glacier. Bear-fur boots mean you can survive the exposed ridgeline. Megafauna hunts are the skill checks that gate progression.

**Intersecting pressures create decisions.** Single problems have solutions. Multiple overlapping problems force tradeoffs. A wolf isn't dangerous because it's a wolf — it's dangerous because you're cold, hungry, and far from shelter.

## Build and Run

Needs the .NET SDK named in `global.json` (10.0) and Node.js 20 or later. One script does the rest:

```bash
./run                          # play in the browser: builds, serves and opens http://127.0.0.1:8183/
./run web --seed 7             # a given world (also --aot, --port N, --scenario fight, --no-build, --no-open)
./run cli --seed 3             # play in the terminal (the CLI over the same game)
./run test                     # the fast suite, as PR CI runs it
./run test SnareTests          # only the named test classes
./run build                    # build the Sim and the CLI
./run help                     # everything else
```

The first `./run web` installs a private .NET SDK with the `wasm-tools` workload into `~/.dotnet-wasm`
(once, about a minute); the web build itself takes about 15 s, or about 2 min with `--aot`. Details are
in `rebuild/Web/README.md`. The game is also deployed at https://text-survival-rebuild.onrender.com.

`./run old` runs the old game.

## Project Structure

The game is the clean-room rebuild in `rebuild/`; `./run` builds and plays it.

```
rebuild/
├── Sim/            # The simulation, headless: one folder per system (Core, Body, Land, Fire, Things, Animals, Combat, Minds, Text, Content)
├── Sim.Tests/      # Its tests, in the same folders, plus Architecture, Verification, Kit, Reports and Fixtures
├── Cli/            # The text front end over the same game
├── Web/            # The browser game: Host (the C# view over the Sim) and App (the page)
└── Tools/          # Fingerprint, SimReplay, Tune, TuneViewer and SonarConfig
```

Where each kind of thing goes, and why the rebuild is built as it is, is in
`documentation/clean-room-architecture.md`; the design principles in `principles.md` and
`principles-code.md`; the project's terms in `GLOSSARY.md`; the hard-to-reverse choices in
`documentation/decisions/`. Open work is a GitHub issue.

The old game is `text_survival.csproj` at the repository's root, with its folders beside it
(`Actions/`, `Actors/`, `Bodies/`, `Environments/` and the rest) and its tests in `text_survival.Tests/`;
`./run old` runs it. Its systems and where they live are in `documentation/old/2025-12-12-overview.md`.
