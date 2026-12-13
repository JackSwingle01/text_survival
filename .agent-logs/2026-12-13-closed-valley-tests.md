# Halve the fast suite's time

Hypothesis: the fast suite (`Category!=Slow`, 205 s on 4 cores) is bound by a few classes whose tests step
a world for weeks, and those are slow because of the sim's per-minute cost; a hot-path fix in the sim would
cut every test's CPU.

- Revised: a profile of a 30-day bare-world run puts nearly all the time in animals' minds (deciding,
  noticing, routes), spread thin: no single hot spot. The cost is how many animals there are. A bare world
  starts with the player alone, but `Population.Arrive` fills the empty valley with herds and packs from
  outside within weeks: the same 40 days cost 31 s with arrivals and 3.8 s without.
- Measured with arrivals switched off everywhere by a throwaway hack: the fast suite took 101 s, and only
  the tests whose subject is arrivals failed. Nothing else in it depends on them.
- Design: a saved `World.ValleyClosed`, false by default and not written when false, checked at the top of
  `Population.Arrive`, beside `FixedWeather`, the other knob tests set on a world. Saved, so a test that
  saves and loads mid-run keeps it. `TestWorlds.Bare` closes the valley; the tests about arrivals, and
  `SmallGameReport`, whose tables count what arrives as takers, open it again.
- Revised: `RenewalTests` then held the critical path. A class's tests run one after another, and its two
  longest started at 75 s and ran past 120 s. `A_HerdAtCapacity_HasNoYoung` kept its valley open only for
  "nor does any herd arrive": that claim moves to `A_ValleyFullOfCaribou_TakesInNoCaribouHerd`, 2000
  midnights of `Population.Renew` with no stepping, and the 30-day test runs closed.
- Revised: 100 s on one run, 115 s on the next with the same CPU time. xUnit starts classes in its own
  hashed order, so when a class of days-long tests started late it was the tail. `LongRunFirst`, the
  assembly's collection orderer, starts the classes with the most `LongRun` tests first; the tag already
  marks a test that steps a world for hours or days. Two runs after it: 94.4 s and 94.6 s.
- Checks: the fast suite passes, 3210 tests, in 95 s against 205 s on main, on the same 4-core container.
  The six Slow tests that build on `Bare` were run by name. `A_PackLongUnfed_StarvesFromItsBodies_TheLeanestFirst`
  fails on main as here, with the same ids.
- Follow-up: the save format's hash changes with the new field, so saves made before it stop loading, as
  every format change does until the rebuild is finished.
