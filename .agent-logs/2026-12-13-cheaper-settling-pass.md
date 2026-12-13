Last modified: 2026-12-13

# A cheaper settling pass (#1001)

## Hypothesis

The settle (10 days, 20 people, every agent every minute) costs 82 to 90 s a seed on this runner at
6df4f48 (seeds 1 to 3, Release, `--settle`, run side by side on 4 cores). Profiled natively on seed 1
(dotnet-trace, sampled thread time and gc-verbose allocation ticks):

- CPU on the sim thread: deciding 49% (Trip.Routes 22%, WarmthNow 11%), the look (SawLand 16%,
  SawAgents 13%); `SpeciesTable.FreshSpeed` spends 7% in `Monitor.Enter` on an uncontended lock;
  `List.AddWithResize`/`Array.Copy` show 17%, which is where allocation-triggered GC lands.
- Allocation (14 GB in 40 s): SawAgents 28% (Noticing.Agents → Scent.OfHerd → Scent.OfFoodIn →
  Items.Totals' LINQ; Memory.Sighted's LINQ), SawLand 20% (Signs.TilesWith builds a world-wide HashSet
  each look 8%; Signs.At/Memories.Look 10%), Memory.Carcasses allocating `?? []` a place (3.6%).

Expected behaviour: unchanged, byte for byte. Every lever below computes the same values in the
same order; the check is the settle fingerprint (seeds 1 to 3, `--settle`, stdout plus save) and
`fingerprint.sh --against origin/main`.

Levers, all exact: lock-free fresh speeds; OfFoodIn without Totals (max is order-free); Sighted and
Noticed without LINQ; Carcasses without the empty list; SawLand walks the view's tiles and asks each
whether a sign may lie there (one rule, Signs.MayLieOn) instead of the whole world's sign tiles and
every remembered place; Signs.At adds without arrays; open water's surface kept per substrate; a
route search reuses the bare tiles' halves of the last search at the same minute, speed and sky.

Not merged (behaviour changes, for Jack): caching WarmthNow for an hour; bounding carrion searches.

## Log

- Revised: the scout and the design review sub-agents were not spawned; the profile above is the
  scout (it is measured, not read), and the code review at the end is the adversarial pass. Reason:
  an unattended run with a performance ticket whose levers the spec already names.
- Revised: the profile showed the native settle CPU-bound in real work, not in allocation: a run with a
  512 MB gen0 budget was only 2% faster. The exact levers save 6 to 12% natively, not the large share
  the allocation figures suggested; they save 10% in Chrome, where the GC is not concurrent.
- Revised: a route search's halves are reused at the same minute, speed, sky and ground surfaces
  (HalvesKey). A probe counted 39% of searches reusing them; the rest are a different walker's speed.
- Revised: memoising Pools.ExpectedForage within a minute (keyed by pool and ask, checked against
  density and grazing) was tried and dropped: no measurable gain (62.4 s against 61.1 s, seed 1).
- Revised: Signs.MayLieOn leaves fire pits out of its rule: a look already gathers the pits in view
  from World.Fires, and asking every tile in view of every fire would cost more than it saves. The
  test checks it against TilesWith with the pits added back.
- Revised: HalvesKey.Minute joins LazyCatchUpTests.NotCatchUps: it is the minute a price is for,
  not a clock state is stepped from.

## Results

Native, Release, `--settle`, each seed alone on this 4-core runner (main 6df4f48 / this branch):
seed 1 68.9 / 60.8 s, seed 2 48.4 / 45.4 s, seed 3 56.6 / 52.6 s. Stdout and save hash the same on
seeds 1 to 3 (43aa1614, c887793a, 2ee18c1c); `fingerprint.sh --against origin/main` same on 1 to 4.

Chrome, AOT page, headless, `?seed=1&settle=1`, first day shown to the game: main 564 s, this
branch 509 s. The 20 s bar is far off: the pass stays off by default.

Behaviour-changing levers, not built (upper bounds from the sim thread's profile, seed 1):
`Deciding.WarmthNow` is 11 to 12% of the settle (its FirePlan forecasts every fuel pool each
decide); kept for an hour it would save most of that. Carrion searches (`Deciding.Carrion`) are
about 3%. Neither reaches the 20 s bar: the page is 25x over it.

- Follow-up: the page's settle is 25x the 20 s bar; what is left is real work in deciding (route
  searches 24%, the fire plan's forecasts 12%) and looking (13%), which only changes of behaviour
  or of how often agents decide would cut. A decision for Jack on the spec's "on by default" line.

## Review

- Revised (review): HalvesKey took `world.SurfaceCache?.ByClass` before the first price, so it could be
  null, and a search after `Ground.SetClassState` in the same minute would build the same null key and
  reuse stale halves. The key now takes `Ground.SurfacesNow(world)`, which Underfoot reads through too.
- Revised (review): GroupsAt restated HerdOf's kin rule; both now ask `IsKinHere`.
- Revised (review): the hypothesis's 82 to 90 s baseline was three seeds side by side on 4 cores; the
  Results compare each seed alone, main against the branch, on the same runner. The issue's 64 to 87 s
  at ee656d9 was another machine.
- Kept: the reused SurvivalDelta in ProcessTemperature resets the three fields
  ProcessTemperatureMinute writes, which are the only fields it writes. InReach's scratch saves the
  list's regrowth, not its copy. Signs.At keeps a `Pool => null` arm beside the pool branch, so the
  switch stays exhaustive over the kinds.
- After the fixes: settle hashes the same on seeds 1 to 3, `fingerprint.sh --against origin/main`
  same on 1 to 4, fast suite passes.
