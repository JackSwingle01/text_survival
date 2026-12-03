# #527: Prints weather by the tile's exposure, as snow already does

Hypothesis:
- Changes: Tracks (WeatheringAt per tile, Freshness/Stamp/Sweep/Read take the tile), World (per-tile SkyTimeline caches)
- Affects: print and trail freshness on tiles with overhead cover, wind factor or a site temperature delta; open-sky tiles keep today's numbers
- Stays green: TracksTests, TracksGoldenTests, WeatherTests, the fast suite
- First red: a twin-print test (cave vs open, a day of rain) fails because both read the same weathering

Revised: wind scaled by the tile's WindFactor moved the open-tile golden blizzard and seed17 timings (plain wind factor 1.2, clamped) → wind scales by (1 - OverheadCover) like rain, so open ground (cover 0, delta 0) keeps every golden number

Revised: Tracks reading a tile's cover and delta failed OnlyExposure_CombinesSkyTileShelterAndFire → the tile's reach of the sky (Exposure.SkyReach, ReachingTile) lives in Exposure and Tracks only sums its clock
