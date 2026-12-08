# Profile where CPU time goes, and take the clearest savings; reckon the NPC's fire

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

Revised: Jack asked for the fire forecast under 1 % of CPU, with an NPC's judgement of its wood allowed to be off by a
tenth (a fuzz test holding it there): the NPCs are not meant to time a pile to the minute. Logged 713 `WarmthNow`
decisions: a plain FuelHours sum ran 5 % high but gave the same priority band in 702 → a reckoned forecast, not a cap:
`FireAsk.Reckoned` steps the fire's start, then reckons the rest. `EnoughHours` and `WarmthSettledPastHours` are gone.

Revised: a static fuel sum missed both ways on the fuzz cases (×0.8 on short fires: the burn rate's size bands; ×14 on
cold pits of oak or bone the sim never catches) → step until what will catch has caught, then burn the rest at the
table rates with the pit kept full (`ReckonedHours`): within 0.95-1.0 of the stepped hours on 2755 cases of 15 min up.

Revised: the random search (`SIM_PROPERTY_SEARCH=random`, 30× iterations) found misses in turn → each fixed at its cause:
the flame a momentary 2 kg of tinder on embers reads (450 °F, then 383 °F) is not the flame the fire holds, so the
held flame decides; a pit full of bark keeps oak off until it burns down, so `ReckonedCatch` chains what the flame
catches, read as `CatchTemperatureF` reads it (the hottest caught fuel at all the caught mass); what is alight counts
only its burning kg unless the flame holds its kind (a kilo of bone cannot lift itself).

Revised: near a fuel's catching edge a twentieth more of the pile decides whether bone ever catches, and the stepped
hours jump two or three times: no judgement holds a tenth there → the fuzz test passes over cases whose stepped hours
move more than 15 % when the pile is scaled by 0.95 or 1.05 (24 of 1500 in a sweep).

Revised: settling on "every fuel left is alight" cost 3 % of `Sim.Advance` (a pile's branches wait off the fire) →
settled once every fuel left is alight or within the flame for 5 minutes running, or nothing has grown for 15:
`Fire.Forecast` 0.6 % of `Sim.Advance` under `perf`, and the random search passes 8 runs of 9000 cases.

Follow-up: `TissueReads.IsWhole` 5.5 % self and `Alive.Limit` 2.5 % (`Sim.IsAlive`, 7 % inclusive)
remain; caching them needs a tissue to tell its body, as the 2026-11-24 log found.

Follow-up: `Trip.Routes` is about 19 % inclusive (animals' `Fauna.Needs` 11 %, Sura's `GatherSite`
8 %), measured before #853's route-map arrays landed; re-measure on main before acting.

## IsWhole (2026-12-08)

- Profile of the branch, seed 17, a week: `Alive.Limit` 7.7% of CPU, 6.6% of it through `Sim.IsAlive`; `TissueReads.IsWhole` 4.7% self, walking every tissue of every region of ~100 bodies, several times a minute each.
- Exact change: a region with no injuries is skipped. A tissue's damage is only ever set by `Region.Recount`, the sum of the region's injuries, so no injuries means every tissue whole. `Body.IsWhole` (a LINQ copy of the same rule) now calls it. `WholeBodyTests` holds it to the full walk through random hits, heals and clotting, and fails with the skip inverted.
- After: `IsWhole` 1.75%, `Alive.Limit` 4.3%. Save hash after the week unchanged (`DD1AE06E1D779896`).
- Tried and dropped: reading the injury list directly instead of through `IReadOnlyList`: no measurable gain.
- Follow-up: what is left is call volume (sensing animals ask each nearby agent `IsAlive`, recomputing vitality each time). Cutting it means storing death the moment it happens (animals have no `DiedMinute`), a behaviour question.

## IsAlive reads the named death (2026-12-08)

- Jack: NPCs and animals should be consistent unless there is a good reason otherwise. Animals kept no record of their death; `IsAlive` recomputed vitality from tissue and blood on every call (O(n²) from sensing).
- Vitality reads only tissue condition and `BloodPct`. Lowered only by `Body.Wound` (behind `Body.Damage`, which already named the death at the crossing), `Body.SetCondition` (tests and the tuner) and frostbite, which reaches limb skin and muscle only and so cannot kill (vital functions are organs). Nothing heals a dead body: a person's tick throws, a dead animal becomes a carcass on its next tick.
- Change: `Body.IsAlive` is `DeathCause == null`. `Body.NameDeathIfDead` is the one place a death is named, called by `Damage` and `SetCondition`. `Fauna.Tick` marks an animal's death (`DiedMinute`) as people's are, and its unreachable "its wounds" fallback is gone.
- Revision: ~35 tests killed bodies with `BloodPct = 0`, a state no game path writes. They now bleed through `Damage` (`TestKit.BleedTo`), passing the cause they then name. Two assertions read the test-only unnamed death and now read `Body.UnnamedInjuries`.
- `BodyRecordTests.IsAlive_ReadsWhatVitalityReads` holds the record to the recomputed vitality through random hits, bleeds, heals, clotting and `SetCondition`; it fails when `SetCondition` stops naming.
- Result: week save unchanged (`DD1AE06E1D779896`); `Alive.Limit` + `IsAlive` 7.7 % → under 1 %; the week 25.6 s → 23.4 s.
