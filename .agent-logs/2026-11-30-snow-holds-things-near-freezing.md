# #433: Snow holds things near freezing

Hypothesis:
- Changes: `rebuild/Sim/Exposure.cs` (a pure `UnderSnowF(airF, snowDepthM)` blend; `InCache` reads it for a
  buried cache still under its snow), a content row `underSnow` (`steadyF` 28, `fullDepthM` 1) in
  `Content/terrain.json` with its range check, `SpoilingTests` (cache vs pile through a thaw), a CsCheck property
  test beside `Verification/ItemEffectsPropertyTests.cs`.
- Affects: only the snow cache (`CacheKind.BuriedInSnow`, the one row with `BuryDepthM`): its contents' Spoiling
  is stepped by `ItemEffects.Minute` with `Exposure.InCache(...).ItemAirF`, which today is the tile's air with the
  cache's cover (cover never changes the air of a standing thing, so today snow-cached meat spoils as a pile does).
  Nothing else is buried in snow on a tile today: piles never are (scout). An uncovered snow cache (snow thinner
  than its 0.3 m bury depth, `Caches.Uncovered`) "lies open, as a pile does", so it keeps the air.
- Snow depth is the tile's (`Ground.Underfoot(...).SnowDepthM`), memoised per 15-minute ground step, cheap to read
  each minute; read only when the cache holds something that changes (ItemEffects reads air lazily).
- `Cover.UnderSnow` / `CoverKind.UnderSnow` names this for `Exposure.At`, which throws for it
  (`ExposureTests.CoverForThings_IsNamed_ButNotBuiltYet`). `Exposure.At` builds a body's exposure; a thing under
  snow needs only an item air, so the blend lives beside `InCache`, and the unused enum member goes.
- Stays green: `CacheTests.ACachesCover_AddsToTheTiles` (Rock Cleft, not buried), the stone-pit spoiling test,
  save fixtures (no saved shape changes).
- First red: the property test on `UnderSnowF`, then the thaw test.

Revised: no separate scout-of-the-design or adversarial design review agent, and codebase-design, verification and
tdd were followed from their known shape rather than loaded: the change is one pure function, one content row and one
branch in `InCache`; the scout named every reader, and the code review at the end challenges it instead.
Revised: the content row sits in `terrain.json` beside `waterIce` (a record `UnderSnowAir` in Map.cs beside
`WaterIce`), not on the cache rows: the spec says it applies to anything buried in snow, not to one cache kind.
Revised: "moves less with the air as depth grows" is not monotone above freezing: the 32 F cap flattens a swing of
two warm airs at shallow depth (both 32) that a deeper blend lets through (31.6 against 32). The property is stated
for frozen air, plus "snow never widens a swing" for any air.
Revised: the seam `Cover.UnderSnow` (`CoverKind.UnderSnow`, thrown by `Exposure.At`) is removed rather than built:
`At` builds a body's whole exposure, and a buried thing needs only its air. `ExposureTests` keeps the Worn half.
Revised: the cap at exactly 32 F lands on the spoiling bands' edge (`Carcass.DecayFactor`: below 32 is 0.5x, 32 to
50 is 1x). Under the snow cache's own 0.3-0.4 m in a 33-49 F thaw the blend is above 32, capped to 32, and the meat
spoils at the pile's rate. The acceptance test uses two thaws where the criterion holds as specified (about 1 m of
snow at 46 F: 0.150 against 0.275 after 6 h; about 35 cm at 54 F: 0.275 against 0.500). Kept the spec's cap as
written; whether melting snow's 32 F should count as freezing for spoiling is the bands' question, not this one's.
Follow-up: `Carcass.DecayFactor` treats 32 F as the warm band, so a shallow snow cache in a mild thaw (33-49 F) is
no better than a pile. Either the band edge becomes `<= 32` or the snow's cap sits just under freezing (Jack's call,
item effects spec / spoiling bands).

Review (mp:code-review, both axes):
Revised: one freezing constant: `Ground.FreezingPointF` made public and read by `UnderSnowF` and the content check,
in place of a second `FreezingF` and an inline 32.
Revised: the blend reads `ItemAirF` and zeroes `AirHeatF`, so the 32 F cap holds should a fire ever warm a cache's air
(none does today: `InCache` passes no pit).
Revised: "the snow over a cache still under it" moved into `Caches.SnowOverM`, beside `Uncovered`, so `InCache` no
longer re-reads the bury depth and the tile's snow itself. Kept `IsBuried` inside it: `Uncovered` is false for a
cache with no bury depth, so it alone would blend the Rock Cleft's air (the reviewer's "redundant" was wrong).
Revised: `held` is `heldPct` (principles-code naming table); the thaw test's comment says 35 cm, as measured.
Kept: the snow content row in terrain.json (precedent `waterIce`, `footing`; marked D (judged) for tuning).
Kept: removing `CoverKind.UnderSnow` rather than routing it through `Exposure.At`. The spec's "one exposure
calculation" is met by the blend living in Exposure.cs and reading the cache's standing exposure; `At` builds a body's
sun, shelter step and ground wetting, none of which a buried thing reads. Flagged in the PR for Jack.
Kept: the band-edge result (shallow snow cache in a 33-49 F thaw spoils at the pile's rate). The acceptance
criterion holds as written for a warm thaw and for deep snow; the cap and the bands are both the spec's numbers.
Flagged in the PR as the one decision for Jack (the Follow-up above).
Revised: the review's comments pushed Caches.cs and Exposure.cs over the comment ratchet; dropped SnowOverM's doc (its name says it) and the two lines that restated the code in InCache.
