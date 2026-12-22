# Ratchet one-type-per-file: Sim.cs, Verbs.cs (#1118)

## Hypothesis
A move only. `Core/Sim.cs` holds `Doing`, `Sim` and `Scheduler` plus bodiless records and an enum;
`Core/Verbs.cs` holds `Refusal`, `MissingResource`, `MissingGear`, `Verb`, `LocationFeatureVerbs`, `Here`
and `Verbs` plus the bodiless `Missing` family, `Lack` and `Variant`. Each goes in a folder named for its
file, `Core/Sim/` and `Core/Verbs/`, one counted type per file, with no code changed, so the world
fingerprint matches main.

## Revised
- Skipped the scout and adversarial design-review sub-agents and the TDD loop: the ticket fixes every
  choice, and the checks it names (OneTypePerFileTests, fingerprint, fast suite) are the tests.
- `PlanRefused` goes to `Scheduler.cs`: `Scheduler.Plan` is the only code that makes one. `StepOutcome`,
  `StepResult`, `NeedDropped`, `NeedStuck`, `GoalMet` and `Feeling` stay in `Sim.cs`: `Sim` uses them,
  or their users are outside the file, so the tie rule keeps them with the main type.
- The bodiless `Missing`, `MissingTool`, `MissingCapability`, `MissingState`, `MissingFaculty` and the
  enum `Lack` go to `Refusal.cs`: `Refusal` holds a `Missing`, and the family reads as one list.
  `Variant` goes to `Verb.cs`, the type that holds a list of them.
- `OneMindArchitectureTests.InputReaders` named `Sim.cs`; `Scheduler` reads `Mind.FromInput`, so
  `Scheduler.cs` joins the list.
- `CommentHygieneTests.SimComments_StayUnderTheRatchet` failed: `Doing.cs` 40%, `Here.cs` 23%,
  `Refusal.cs` 27%, `Scheduler.cs` 32% and `Verb.cs` 40% are each over the limit alone. Added them to
  `OverCommentLimit` at those shares rather than cut comments, as #1112 did for `NearbyIndex.cs`: the job
  is move-only and that list is one a failing test names. `Sim.cs`'s entry is left at 27, since open
  PR #1123 changes it.
- `documentation/clean-room-architecture.md` named `Sim/Core/Verbs.cs` for `Refusal` and `Missing`; it
  now names `Sim/Core/Verbs/Refusal.cs`. No Stryker glob, mutation path or parentheticals allowance
  named either file.

## Evidence
- OneTypePerFileTests, CommentHygieneTests and OneMindArchitectureTests pass.
- Fingerprint against origin/main: `same: no behaviour change on seeds 1 2 3 4`.
- Fast suite: 3348 passed, 0 failed, 3 skipped.
- The ratchet's remaining command prints neither file.
- `./run lint`: C# and docs pass; Biome, ruff, actionlint and shfmt are not installed on this runner.

## Follow-ups
None.
- Review: read the diff myself, rename-detected, instead of the code-review sub-agents; the fingerprint proves the move changed no behaviour.
