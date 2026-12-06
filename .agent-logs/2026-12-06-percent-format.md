# Percents through Names.Pct, and a lint that keeps the "P" format out

Hypothesis: the page (`InvariantGlobalization`) and the CLI (`CultureInfo.InvariantCulture`) run in the
invariant culture, whose "P" format writes "70 %". `Names.Pct` writes "70%", so every line that used `:P0`
read differently from its neighbours (`water: 75%, 75 % · 3.0 L`). PR #780's impaired chip broke a test on
it. Every `:P` in Sim, Web/Host and Cli goes through `Names.Pct`, and `PlayerTextTests` fails on a new one.

Revised: Roslyn's CA1305 would not catch it: an interpolated string with a format is not flagged, and
`Report.cs` already wraps its text in `Invariant(...)` and still wrote "70 %". The check is a source scan
beside the em-dash and middle-dot ones; it has no exception list, so it is no ratchet.

Revised: `Report.cs`'s distribution table used `P1` with a width; it writes `{x * 100,5:0.0}%` instead.

Tests' assert messages keep `:P` (no player reads them), so the scan covers production code only.
