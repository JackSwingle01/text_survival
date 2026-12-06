# Ratchet weather-condition-numbers: Weather.cs (#741)

Hypothesis: `NoWeatherConditionNumbersInCode` counts 14 hits in `Weather.cs`: visibility (5 arms), sunlight cut
(5 arms), snowfall and rainfall (one ternary each), and the unsettled period's precipitation and cloud ranges (two
ternaries). Each number moves to its condition's row in `weather.json` and is read by condition, with the values
unchanged: the same doubles in the same arithmetic order, so the weather is bit-for-bit the same. `Travel.InjuryOdds`
reads the table with `TryGetValue` and falls back to heavy precipitation's delta for a condition with no row, so once
every condition has a row, `footingDelta` must be optional and the fallback keyed on it instead.

Revised: scout and design review done inline, not by sub-agents: the change is mechanical, its blast radius is
`Weather.cs`, `weather.json`, the loader and the one other reader (`Travel.cs`), and the check that settles it is
an equality of outputs, not a judgement.

Revised: `weather.json`'s conditions table is now complete (every condition a row); fields left out take neutral
values (visibility 1, sunlight cut 0, no snowfall or rainfall, no footing delta). Neutral defaults in the record
instead of ten fully written rows, to keep the file's "only what the condition does" reading.

Revised: the unsettled period's ranges went into each condition's row (`unsettledPrecipPct`, `unsettledCloudPct`,
written explicitly for all six conditions it draws, no defaults), with `Weather.UnsettledConditions` naming those
six so the loader refuses a row missing them, like `CodeGear`. A separate `unsettled` table was the alternative;
it would have added a field to `ContentTables` for one front.

Revised: two follow-on ratchets moved: `EnumCatchAll` loses `Weather.cs:Sunlight` and `Weather.cs:VisibilityFactor`
(their switches are gone), and `Weather.cs`'s comment share rose above its 11% ceiling because the code shrank;
two comment lines that restated the code went (the `WeatherRow` summary, and a two-line comment joined into one).

Revised: `clean-room-architecture.md`'s Weather type row dropped its "Today also: per-condition numbers in
`Weather.cs`'s switches" note, now untrue.

Evidence:
- world fingerprint against origin/main: same on seeds 1-4.
- a throwaway probe hashing `WeatherTimeline.At` every 37 minutes over the pre-roll and a year, 20 seeds (condition,
  temperature, precipitation, cloud, visibility, sunlight, snowfall, rainfall; 11,038 samples in unsettled
  fronts): identical hash on main and this branch. Not committed.
- the ratchet's remaining command prints nothing; fast suite green (2985 passed).
