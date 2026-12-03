# Ratchets

A ratchet is a check that holds everything except a list of known breaches, and the list only gets
shorter. This file is the one tracker for burning those lists down. Every day,
`.github/workflows/ratchet.yml` reads it, and for each ratchet below that has no open `ratchet`
issue it:

1. runs the ratchet's `remaining` command, which prints what's left, one item per line;
2. takes the first `batch` items and files one issue with the job below for those items. The issue
   agent builds it and opens the PR like any other ticket;
3. when `remaining` prints nothing, files one last issue instead: do the "When empty" step and
   delete the ratchet's section from this file.

So each ratchet gets at most one issue in flight, and the next batch is filed the day after its PR
merges. To try a change to this file: `python3 .github/scripts/ratchets.py run --dry-run` prints
the issues without filing them.

## Adding a ratchet

Add the check with its exception list first (a test, or a CI step), then a section here:

- `## name`: a short lower-case name, used in the issue title (`Ratchet: name`).
- `- **batch:** N`: items per issue. Size it so one PR stays easy to review.
- A `bash` code block: the `remaining` command, run from the repository root. It prints one item
  per line, in the order to take them, and exits 0 whether or not any are left. It runs under
  `bash -eo pipefail`, so guard a `grep` that may match nothing (`{ grep ... || true; }`).
- The job: what to do to each item, and the check that proves it's done. It goes into the issue
  word for word, so it must leave no decision to Jack.
- A paragraph starting `When empty:`: what to remove once nothing is left (the empty list, the
  exemption code), so the check holds everywhere.

## comments

- **batch:** 2

```bash
awk '/OverCommentLimit = new\(\)/{f=1;next} f&&/^ *};/{exit} f' rebuild/Sim.Tests/Architecture/CommentHygieneTests.cs |
  { grep -oP '\["\K[^"]+' || true; } |
  while read -r f; do find rebuild/Sim -name "$f" -not -path '*/obj/*' -not -path '*/bin/*'; done
```

Bring each file's comment share (comment lines over non-blank lines) to 10% or under, then take it
off `OverCommentLimit` in `rebuild/Sim.Tests/Architecture/CommentHygieneTests.cs`. Comments say
why only (`principles-code.md`, "Self-documenting"; `documentation/clean-room-architecture.md`,
"Comments say why only"). Delete history, restated code and narration. Where a comment explains
what the code does, rename or extract until the code says it. Keep every comment that gives a
reason the code can't, and shorten it. Change no behaviour: the fast suite
(`dotnet test rebuild/Sim.Tests --filter "Category!=Slow"`) stays green with no test changed except
the list entries. `CommentHygieneTests` passes.

When empty: delete `OverCommentLimit` and its branch in `SimComments_StayUnderTheRatchet`, so every
Sim file is held to the 10% limit.

## catch-ups

- **batch:** 3

```bash
awk '/CatchUps = new\(\)/{f=1;next} f&&/^ *};/{exit} f' rebuild/Sim.Tests/Architecture/LazyCatchUpTests.cs |
  { grep -oP '\["\K[^"]+(?="\].*GoingBy: \d+)' || true; }
```

Each item is a lazy catch-up marked going on `CatchUps` in
`rebuild/Sim.Tests/Architecture/LazyCatchUpTests.cs`, and its entry names the ticket (`GoingBy`) that
moves it to stepping every world minute ("No lazy catch-up unless it is necessary",
`documentation/decisions/2026-11-30-no-lazy-catch-up-unless-necessary.md`). That ticket holds the
work, so this issue is blocked by each item's ticket: link them with GitHub's "blocked by", and do not
build an item while its ticket is open. Each ticket's PR takes its own entry off `CatchUps`
(`LazyCatchUpTests` fails until it does). Once the tickets close, an item no longer on `CatchUps` is
done; if none is left, close this issue with no PR. An item still listed after its ticket closed (closed
without the work) is moved to stepping every world minute here, as that ticket describes, so the stored
minute is gone, and its entry comes off. `LazyCatchUpTests` passes, and the fast suite
(`dotnet test rebuild/Sim.Tests -c Release --filter "Category!=Slow"`) stays green.

When empty: delete `GoingBy` and `Necessary` from `LazyCatchUpTests.CatchUp`, and have
`OnlyTheGroundAndPrints_AreNecessary` check every entry on `CatchUps` against its list of keys, so a new
entry needs the measurement and decision the decision record asks for.

## not-in-actiongen

- **batch:** 2

```bash
awk '/NotInActionGenYet = new\(\)/{f=1;next} f&&/^ *};/{exit} f' rebuild/Sim.Tests/Architecture/WhereThingsGoTests.cs |
  { grep -oP '\["\K[^"]+' || true; }
```

Each item is an Activity named on `NotInActionGenYet` in
`rebuild/Sim.Tests/Architecture/WhereThingsGoTests.cs`, with no Act that makes it. Add the Act for it
and resolve it in `ActionGen.Resolve` (`rebuild/Sim.Tests/Verification/ActionGen.cs`), and in
`Splittable` there if its minutes split, so the action-sequence law drives it. Then take its entry
off `NotInActionGenYet`. `EveryActivity_HasEveryFacet` passes, and the action-sequence law's tests
(`dotnet test rebuild/Sim.Tests -c Release --filter "FullyQualifiedName~ActionSequence"`) stay green.

When empty: delete `NotInActionGenYet` and the `SetRatchet` call that reads it in
`EveryActivity_HasEveryFacet`, and assert there that no Activity is missing from `ActionGen` with no
exception list.

## weather-condition-numbers

- **batch:** 1

```bash
awk '/WeatherConditionNumbers = new\(\)/{f=1;next} f&&/^ *};/{exit} f' rebuild/Sim.Tests/Architecture/WhereThingsGoTests.cs |
  { grep -oP '\["\K[^"]+' || true; }
```

Each item is a file on `WeatherConditionNumbers` in
`rebuild/Sim.Tests/Architecture/WhereThingsGoTests.cs`, with numbers chosen by weather condition in
code (a switch arm, a ternary or a table entry on `WeatherCondition`). Move each such number into
content data (`Content.cs` or `Content.Tables.cs`, the Weather type's content) and read it by
condition, as "Where things go" says (`documentation/clean-room-architecture.md`). Change no
behaviour: the values are the same. Then take the file off `WeatherConditionNumbers`, or lower its
count to what is left. `NoWeatherConditionNumbersInCode` passes, and the fast suite
(`dotnet test rebuild/Sim.Tests -c Release --filter "Category!=Slow&Category!=LongRun"`) stays green.

When empty: delete `WeatherConditionNumbers`, so `NoWeatherConditionNumbersInCode` holds every Sim
file to no per-condition numbers in code.

## burn-time-outside-fire

- **batch:** 3

```bash
awk '/BurnTimeOutsideFire = new\(\)/{f=1;next} f&&/^ *};/{exit} f' rebuild/Sim.Tests/Architecture/WhereThingsGoTests.cs |
  { grep -oP '\["\K[^"]+' || true; }
```

Each item is a `file:member` on `BurnTimeOutsideFire` in
`rebuild/Sim.Tests/Architecture/WhereThingsGoTests.cs`, a member outside `Fire.cs` that works out
hours of fire itself. Make it ask Fire for the hours (`Fire.FuelHours`, `Fire.HoursItWillBurn`)
instead of reading a fuel's burn rate, as "Where things go" says (Forecast,
`documentation/clean-room-architecture.md`). Change no behaviour: the report's numbers stay the
same. Then take its entry off `BurnTimeOutsideFire`. `OnlyFire_EstimatesBurnTime` passes, and the
fast suite (`dotnet test rebuild/Sim.Tests -c Release --filter "Category!=Slow&Category!=LongRun"`)
stays green.

When empty: delete `BurnTimeOutsideFire`, so `OnlyFire_EstimatesBurnTime` holds every file outside
`Fire.cs`, `Content.cs` and `Content.Tables.cs` to no hours of fire worked out.
