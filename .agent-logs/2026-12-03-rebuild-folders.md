# Rebuild file structure: Sim and Sim.Tests in folders

Hypothesis:
- Changes: the 78 flat files in `rebuild/Sim/` and the flat tests in `rebuild/Sim.Tests/` move into one folder per
  system (Core, Content, Body, Land, Fire, Things, Animals, Combat, Minds, Text); the tests mirror them, plus Kit
  and Reports. Files move only: namespaces, types and content stay.
- Affects: checks that read Sim source by path (ArchitectureTests, Architecture/, SubstrateTests); docs, comments,
  CI comments and `mutation-paths.txt` that name `Sim/X.cs` or `Sim.Tests/X.cs`.
- Stays green: everything, with no test changed but the path lookups.
- Check: the architecture and source-reading tests, then the fast suite, Host.Tests and Tune.Tests.

Revised: the first attempt (an earlier session) was lost uncommitted when its container was reclaimed; redone and
pushed in steps.
Revised: source reads go through `ArchitectureTests.SimFile(name)` (any folder) and `SimFiles()` (moved from
CommentHygieneTests); a new check keeps Sim file names unique so a lookup by name stays one file.
Revised: `KillOdds` stays in Kit (ForecastTests reads it); FoodTests and PackTests went to Animals, FrozenTests to
Things, CacheTests to Land after reading their headers.
Revised: path rewrite skipped `.agent-logs/` and `dev/complete/` (records of what was true then).

Follow-up: `rebuild/Web.Spike` is still referenced by `Web/App/App.csproj`, `client.js` and `Web/README.md`; left as is.

Revised: the first PR (#504) fell 76 commits behind main with conflicts on most moved files; regenerated on current
main from its rename map by a script (git mv per map line, then a path rewrite), rather than rebased.
Revised: main had dropped `Access.cs` and `Tags.cs` for `Conditions.cs` (#467); Conditions goes to Land where they
were, ConditionsTests to Land, and OccupiedTests (#468) to Animals.
Revised: `Needs.cs` is a partial of Fauna (one of AnimalMindTests' mind files), so it goes to Animals, not Minds.
Revised: no .NET SDK reachable in the container (the install host is blocked); the build and tests are CI's.
