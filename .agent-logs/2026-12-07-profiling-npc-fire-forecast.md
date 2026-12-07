# Profile where CPU time goes, and take the clearest savings

**Hypothesis.** The CLI's `wait 1440` on seed 17 (14 s) is mostly the simulation stepping minutes;
a sampled trace will show a few systems worth making cheaper without changing any result.

- `dotnet-trace` (EventPipe, speedscope output) on the CLI: inclusive times are sound, self times
  are not. About a third of samples land in `Thread.PollGC` or a `Memmove`: the sampler stops a
  thread at a safe point, so the leaf blamed is where the thread could stop, not where it spent time.
- `perf` (Ubuntu `linux-tools-generic`) gives true self time once the JIT writes a perf map
  (`DOTNET_PerfMapEnabled=1`) and stops double-mapping code (`DOTNET_EnableWriteXorExecute=0`;
  without it every JIT frame is `memfd:doublemapper`).
- Taken, all bit-identical in result:
  1. `Npc.WarmthNow` forecast the camp fire until it went out (about 29 h of simulated burn a
     forecast, 1.3 million burn minutes a week) to compare the hours with tonight and tonight +
     `SpareFireHours`. `FireAsk.EnoughHours` stops the forecast's burn past
     `Priorities.WarmthSettledPastHours` (never before `HoursWanted`): 0.92 million burn minutes.
  2. A burn minute is cheaper: `NextFuel` walks a fuel order read once from content instead of
     sorting the totals; `WouldMoveKg` counts with Move's own rule (`FirstThatFit`) instead of copying
     the fuel's pieces into a new inventory.
  3. `Pools.ExpectedForageByMinute` steps a kg array per resource; the dictionary is filled only for
     the readers that walk it by minute. It was 6 % self time under `perf`, from Sura's gather-site
     choice.
- Checks: seed 17's save after 7 days (`World.Start`, `Sim.Advance` a day at a time) hashes the same
  before and after; the world fingerprint against `origin/main` is the same on seeds 1-4.
- A/B, 7 days of seed 17, best of three alternating runs: 29.0 s → 25.5 s; days 3-7 13.4 s →
  11.0 s; 15.1 GB → 11.7 GB allocated.

Revised: the CLI's `wait 10080` stopped at the first news (950 min), so "a week" was under a day →
a console harness over `World.Start` and `Sim.Advance`, one day at a time.

Revised: a bare `World.New` valley lost the waiting player to thirst on day 3 and has no NPC, so its
1 ms a minute was animals only → `World.Start`, with Sura, who lives the week: about 2.4 ms a minute
on days 3-7, half of it hers.

Revised: dotnet-trace's 8 % in `Items.Move > Memmove` under the fire forecast's `PutOn` was not real:
the piles hold 58 pieces at most → measured with `perf` instead.

Revised: `WarmthFireHoursEnough` tripped `OnlyFire_EstimatesBurnTime` (a member named `…FireHours…`
outside Fire) → renamed `WarmthSettledPastHours`: it is the warmth priority's threshold, not a
count of fire hours. Doc comments trimmed under the comment ratchet; the minute's margin is named
`ForecastMinuteSlackHours`.

Follow-up: the fire forecast is still about 20 % of a minute with Sura alive: it simulates up to 20 h
of burn a decision, each minute through sorted dictionaries (`SortedSet` enumeration 4 % self,
`pow` 2.6 %). A forecast reusable across minutes, or array-backed fuel in `FireState`, would be the
next step; both are design changes, not exact rewrites.

Follow-up: `TissueReads.IsWhole` 5.5 % self and `Alive.Limit` 2.5 % (`Sim.IsAlive`, 7 % inclusive)
remain; caching them needs a tissue to tell its body, as the 2026-11-24 log found.

Follow-up: `Trip.Routes` is about 19 % inclusive (animals' `Fauna.Needs` 11 %, Sura's `GatherSite`
8 %), measured before #853's route-map arrays landed; re-measure on main before acting.
