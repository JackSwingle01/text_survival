# Cleanup: a body region by name is one test helper

## Hypothesis

`principles-code.md` ("Single source of truth") wants one place for each read, and `Sim.Tests/Kit` is
where the tests' shared helpers live. Reading a body region by name had six identical private copies
(`RegionOf` in `BodyTests`, `BleedingTests`, `InjuryTests`, `InjuryHealingTests`, `FrostbiteTests`,
`FacultiesTests`), setting a region's layers had four (`SetLayers` in `CrippledVerbsTests`,
`LameTests`, `FacultiesTests`, `CrossingPaceTests`), and about thirty more lines wrote
`x.Regions.Single(r => r.Name == ...)` inline. All become `TestKit.RegionOf` and `TestKit.SetLayers`.
Tests only, the same reads in the same order, so the Sim's assemblies and the world fingerprint
don't change: the proof's class is refactor.

## Revisions

- Three helpers that set a region's layers under another name (`FacultiesTests.Destroy`,
  `WorkSlowingTests.Wounded`, `BalanceReport.Destroyed`) keep their names, which say what the test
  means, and now call `TestKit.SetLayers`.

## Left alone

- `BodyTests.SetLayers(BodyState, Region, double)` and `Destroy(BodyState, Region)` take a region
  already read, not a name.
- Other copied test helpers (`MindOf` in five NPC test files, `Room` in four body test files,
  `TestRng` in eleven, `WithPools` in five) are their own concepts; `TestRng` and `WithPools` differ
  per file (rng stream names, world setup), so merging them would change what the tests run.

## Follow-ups

- `MindOf(Agent) => (NpcMind)a.Mind` (five copies) and `Room()` (four copies) could move to the Kit the
  same way.
