# #541: slush wets a snow cache; the rack forecast counts a wet hide's drying

Hypothesis:
- Changes: Stations.RackFinishMinute (steps the hide's Wet by Wetness.ItemNext per forecast minute, no work while TooWetToWork); CacheTests, ForecastTests.
- Affects: the rack's TakeBack Progress.FinishMinute for a wet hide; dry pieces unchanged.
- Stays green: ForecastTests, RackTests, WetTests, CacheTests.
- First red: ARacksForecastFinish_CountsTheHoursAWetHideTakesToDry fails with the forecast earlier than the run (2882 against 5823 at wet 0.6).

Revised: the snow-cache thaw test passed with no code change (Exposure.InCache already soaks on-ground caches from slush) → kept it as a regression test only.
Follow-up: Stations.DryingFactor and Wetness.DryingPerHour stay separate, out of scope per the ticket.
