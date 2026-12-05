# Unused private members fail the rebuild; SonarAnalyzer advisory in Sim

Hypothesis: IDE0051/IDE0052 at `warning` in `rebuild/.editorconfig` become errors through the root
`TreatWarningsAsErrors`, with few or no hits. For Sonar, one `none` line per Sonar category (categories
like "Major Code Smell" are Sonar's alone) plus four rule IDs at `suggestion` turns everything else off
without touching any other analyzer; a normal build pays a little for the four rules.

Revised: a category key with a space doesn't parse (Roslyn's config key pattern has no space), so the
category lines did nothing and the build still had ~1000 Sonar warnings. Every Sonar rule needs its own
line: `rebuild/Sim/Sonar.globalconfig` lists all 469 IDs, and `rebuild/Tools/SonarConfig/SonarConfig.cs`
(a file-based app, `dotnet run --file`) regenerates the `none` block from the restored package, keeping
whatever the file sets to anything but `none`.

Revised: a normal command-line build doesn't run analyzers whose rules are all `suggestion` or `silent`;
they run only when `ErrorLog` is set. So a normal build pays nothing (Sonar <1 ms analyzer time), and the
SARIF command needs `--no-incremental`, or an up-to-date build writes no SARIF at all.

Revised: one IDE0052 hit, `IndividualsTests.P` in Sim.Tests, a static field never read. Deleted.

Follow-up: `doc_dates.py fix` in this worktree rewrote ~90 unrelated docs' dates (the worktree's git
history looks shallower than CI's); reverted, not committed.
