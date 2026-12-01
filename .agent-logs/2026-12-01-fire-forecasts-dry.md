# #496: Fire forecasts dry wet fuel as the burn does

Hypothesis:
- Changes: `rebuild/Sim/Fire.cs`. `Tick` runs `Dry; Catch; Consume` while burning, but the forecast loops in
  `SureToTakeFuelNeedingHeat` and `MinutesItWillBurn` step their `BurnCopy` with `Catch; Consume` only, so wet fuel
  stays wet in every forecast. One shared burning-minute step, called by `Tick` and both loops.
- Affects: `MinutesItWillBurn` and what reads it (`HoursItWillBurn`, `FlameHours`, `MinutesOfLightLeft`), and
  `PayLighter`'s "sure to take a log". Dry fuel forecasts are unchanged (`Dry` returns at once with no wetness).
- Stays green: the Fire test classes, `CommentHygieneTests` (Fire.cs sits at 85 of 857 comment lines, just under 10%).
- Check: a test puts wet oak on a lit fire and asserts `MinutesItWillBurn` equals the minute `FireBurnedToEmbers` fires.

Checked: the new test `FireTests.WetFuel_DriesInTheForecast_AsInTheBurn` failed first (forecast 426, burn 421:
the wet log caught slower in the copy, so it burned longer there).
Revised: `SureToTakeFuelNeedingHeat` reads the pit between catching and burning (a log caught this minute could burn
under the dust line before a check after the whole minute). The shared step `BurningMinute` takes an optional
`stopOnceCaught` read and stops the minute there, so that check stays where it was without a second copy of the minute.
The parts of `Tick` the loops leave out are kept out on purpose and stay outside the step: a torch's minute, the
turn to embers and the embers' own minutes (`MinutesItWillBurn` counts flame minutes; `Ahead` already runs `Tick`).
Revised: the new doc comment took Fire.cs to 10.01%; shortened `SureToTakeFuelNeedingHeat`'s two-line comment to one.
Checked: Fire test classes and `CommentHygieneTests` pass (218); `dotnet format whitespace . --folder` leaves no diff.
Checked: fast suite 2695 passed, 2 skipped.
