Last modified: 2026-12-06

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

Bring each file's comment share (comment lines over non-blank lines) to 10% or under (any file may
have 3 comment lines whatever its share), then take it
off `OverCommentLimit` in `rebuild/Sim.Tests/Architecture/CommentHygieneTests.cs`. Comments say
why only (`principles-code.md`, "Self-documenting"; `documentation/clean-room-architecture.md`,
"Comments say why only"). Delete history, restated code and narration. Where a comment explains
what the code does, rename or extract until the code says it. Keep every comment that gives a
reason the code can't, and shorten it. Change no behaviour: the fast suite
(`dotnet test rebuild/Sim.Tests --filter "Category!=Slow"`) stays green with no test changed except
the list entries. `CommentHygieneTests` passes.

When empty: delete `OverCommentLimit` and its branch in `SimComments_StayUnderTheRatchet`, so every
Sim file is held to the 10% limit.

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

## middle-dot-facts

- **batch:** 3

```bash
awk '/MiddleDotLines = new\(\)/{f=1;next} f&&/^ *};/{exit} f' rebuild/Sim.Tests/Architecture/PlayerTextTests.cs |
  { grep -P '\] = [1-9]' || true; } | { grep -oP '\["\K[^"]+' || true; }
```

Each item is a file on `MiddleDotLines` in `rebuild/Sim.Tests/Architecture/PlayerTextTests.cs`, with
player-facing lines that join facts with `·` (find them with `grep -n '·' <file>`, skipping
comments). Give each fact its own line, row or element, as "one fact to a line" says
(`documentation/ui-rules.md`); where `·` only separates a label from a value, use the row's own
layout. Keep every fact the line gave. Then lower the file's count on `MiddleDotLines` to what is
left, or remove it at 0. `PlayerText_JoinsNoFactsWithMiddleDots` passes, the web page's node suites
(`node --test rebuild/Web/tools/*.test.mjs`) stay green, and the fast suite
(`dotnet test rebuild/Sim.Tests -c Release --filter "Category!=Slow&Category!=LongRun"`) stays green.

When empty: delete `MiddleDotLines`, so `PlayerText_JoinsNoFactsWithMiddleDots` fails on any `·` in
player-facing text.

## enum-catch-all

- **batch:** 5

```bash
awk '/EnumCatchAll = new\(\)/{f=1;next} f&&/^ *};/{exit} f' rebuild/Sim.Tests/Architecture/EnumCatchAllTests.cs |
  { grep -oP '\["\K[^"]+' || true; }
```

Each item is a `file:member` on `EnumCatchAll` in `rebuild/Sim.Tests/Architecture/EnumCatchAllTests.cs`:
a switch expression on an enum, in that member, with a catch-all arm (`_ =>` or `var x =>`, with no
`when`). The entry gives how many such switches the member has and the enums they switch on. Take the
entry off `EnumCatchAll` first: `EnumSwitches_HaveNoCatchAllArm` then fails and lists each catch-all's
line. Replace each catch-all with explicit arms that give the same result for every named value of the
enum: list the named values the catch-all can still be reached by (those with no arm of their own, and
those whose only arms have a `when` clause), grouped with `or` into one arm per result, and give that
arm the catch-all's result unchanged (a `throw` stays the same `throw`). For example `CombatAI.cs:StateAllows`
ends `_ => action == CombatAction.Wait`, and `FighterState` has `Gone` and `Down` with no arm, so the
catch-all becomes `FighterState.Gone or FighterState.Down => action == CombatAction.Wait`. Where the
result used the variable a `var x =>` arm declared, use the switch's governing expression in its place.
Where every named value already has an arm without `when` (the catch-all only throws for values outside
the enum's names, as in `Clues.cs:Holds`), delete the catch-all. Change no other arm. Behaviour is
unchanged for every named value; the only difference is that a value outside the enum's names now
throws `SwitchExpressionException`, which is accepted (`rebuild/Sim/Sim.csproj` keeps CS8524 quiet for
this reason). The build proves every named value is covered (CS8509 is an error in Sim; CS8510 flags a
value listed twice). `EnumSwitches_HaveNoCatchAllArm` passes
(`dotnet test rebuild/Sim.Tests -c Release --filter "FullyQualifiedName~EnumCatchAllTests"`), and the
fast suite (`dotnet test rebuild/Sim.Tests -c Release --filter "Category!=Slow&Category!=LongRun"`)
stays green with no test changed except the list entries.

When empty: delete `EnumCatchAll`, and make `EnumSwitches_HaveNoCatchAllArm` fail on any catch-all arm
in an enum switch expression in the Sim with no exception list.

## one-type-per-file

- **batch:** 2

```bash
awk '/MultiTypeFiles = new\(\)/{f=1;next} f&&/^ *};/{exit} f' rebuild/Sim.Tests/Architecture/OneTypePerFileTests.cs |
  { grep -oP '\["\K[^"]+' || true; } | sed 's|^|rebuild/|'
```

Each item is a file on `MultiTypeFiles` in `rebuild/Sim.Tests/Architecture/OneTypePerFileTests.cs` that
declares more than one counted type: a class, struct, interface, or record with a body. An enum or a
record with no body does not count, and the parts of a partial type count as one type. The entry names
the counted types past the file's first. Give every counted type its own file, named for it
(`Gear.cs`; a generic `ActivityDef<T>` goes in `ActivityDef{T}.cs`), placed this way:

- Make a folder named for the file (`Things/Items.cs` becomes `Things/Items/`) and move the file and the
  new files into it. If the file already sits in a folder named for its type or for the partial type it
  is a part of (`Body/Body.cs`, `Body/BodySurvival.cs`, `Combat/CombatObserver.cs`), put the new files
  beside it instead and make no folder.
- When the new folder is named for a partial type (`Animals/Fauna/`), move that type's other partial
  files into it too.
- The original file keeps the type it is named for, or its part of a partial type. If no type is named
  for it (`Make.cs`), it goes once its types have their own files.
- Each enum and bodiless record goes with the type that uses it most; where that is unclear, it stays
  with the file's main type.
- Don't nest a type to get it off the count.

Move only: keep the namespace, and change no code, name or comment beyond the `using` lines a move needs.
Point every reference to an old file at the new one: entries in other tests' lists that name the file
(`EnumCatchAll`'s `File.cs:Member` keys, `OverCommentLimit`, `WeatherConditionNumbers`,
`SpeciesNamedInCode`, `MiddleDotLines`, and any list a failing test names), `SimFile("…")` lookups, the
`mutate` globs in `rebuild/Sim.Tests/stryker-config*.json` (widen a glob so every moved type is still
mutated, e.g. `**/Effects.cs` becomes `**/Effects/*.cs`), `rebuild/Sim.Tests/mutation-paths.txt`, and
docs in `documentation/` (not `old/`, `review/` or dated docs) that name the file's path. Then take the
file off `MultiTypeFiles`. `RebuildFiles_HoldOneTypeEach` passes
(`dotnet test rebuild/Sim.Tests -c Release --filter "FullyQualifiedName~OneTypePerFileTests"`),
`rebuild/Tools/Fingerprint/fingerprint.sh --against origin/main` shows no difference, and the fast suite
(`dotnet test rebuild/Sim.Tests -c Release --filter "Category!=Slow&Category!=LongRun"`) stays green with
no test changed except list entries and file references. For a file under `rebuild/Tools/Tune`, also
`dotnet test rebuild/Tools/Tune.Tests -c Release`.

When empty: delete `MultiTypeFiles` and pass `CountRatchet` an empty list in its place, so
`RebuildFiles_HoldOneTypeEach` fails on any file in the rebuild with more than one counted type.
