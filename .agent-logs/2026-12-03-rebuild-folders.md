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
