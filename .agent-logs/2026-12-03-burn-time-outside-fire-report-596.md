# 596: burn-time-outside-fire, Report.cs

- Report.cs divided kg by a fuel's burn rate in three places. `Fire.FuelHours` divides by 1.1 more (the reckoned size factor), which would move every report number, so Fire.cs gets `TableHours` (kg over the table rate) and `FuelHours` is built on it. Report numbers stay identical.
- The three members were also flagged by name (`*FireHours*`), so renamed: WorkHourTableHours, TableHoursPerDensity, TreeTableHours.
- Emptied `BurnTimeOutsideFire`. Fast suite green (2733 passed).
