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
