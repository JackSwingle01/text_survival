# Delete the site events, first-visit events and empty discovery draws (#998)

Hypothesis: nothing in the Sim reads `SiteEvent` or `LocationDef.FirstVisitEvent`: `Pools.SitePools` skips
features it has no case for, and no code names `FirstVisitEvent`. Deleting them, and the seven site events and
twelve `firstVisitEvent` lines in `locations.json`, changes nothing. The `waitsFor` draws are different: each
still rolls `rng.NextDouble()` on the tile's pools Rng (`Pools.Roll`), and more when it hits, so deleting
`frozen_traveler` (Plain, Hills), `deep_hole` (Water) and `fish_run` (Water) shifts the rolls of the draws after
them on those tiles (BoneScatter, WaterSource, HiddenSpring). The fingerprint will show it only if a run opens
such a tile's pools.

- Scout done inline: seven references in `rebuild/`, all listed in the issue, plus the `forage-before-152`
  fixture (`HaulReport.BeforeTables` parses it with the live types, so its `event` features and
  `firstVisitEvent` lines must go too, or it fails to load) and `SmallGameDenTests`' check that the
  `deadfall_den` site event is gone (now impossible to express; the assertion goes with the type).
- Revised: no sub-agent scout, design review or `/code-review` pass beyond a self-review: the change is a
  deletion of unread data and two type members, verified by the build, the content tests and the fingerprint.
- Revised: the `waitsFor` mechanism stays: `event: beehive` (#996, open PR #1009) and
  `small game: marsh waterfowl` still use it.
- Beyond the ticket: `locations.json`'s header said "water, shelter, cache and event are carried for systems
  that do not exist yet"; water, shelters and caches are all placed now (`Pools`, `Shelters`, `Caches`), so the
  sentence is dropped rather than just losing "event".
- Added `ContentTests.NoDiscoveryDraw_WaitsForACutEvent`, the spec's content test for the three draws this
  ticket deletes.
- Fingerprint, `--against origin/main`: same on seeds 1 to 4 and the world. The roll shift above is real but no
  fingerprint seed opens an affected tile's pools in two days; the spec deletes the draws on purpose.
- Revised: the fast suite failed `CommentHygieneTests`: deleting `SiteEvent`'s two lines raised `SiteFeature.cs`
  to 25% comments against its 24% ceiling. Dropped `SiteCache`'s comment, which restated its type and where
  it is placed, and lowered the ceiling to 23%, where the file now is.
