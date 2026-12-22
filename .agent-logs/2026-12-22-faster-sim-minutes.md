Last modified: 2026-12-22

# Faster settling pass and benches

Hypothesis:
- Changes: route search, the planner, memory's looks, the mind's priorities, pools' forecasts, the pack's weight, the CLI's JIT settings, how reports share seeds among cores.
- Affects: how long a world minute takes to step, never what happens in it.
- Stays green: the fast suite, and the same world hash as main on settling and bench runs.
- First red: none; it is a change of speed, so the check is the hash and the clock.

Revised: exact changes looked short of twice as fast, so a mind kept its forecast of tonight's gathering for up to an hour, saved → taken out: it changed who crossed the pass on one seed and its gain was within the noise of the timings. Instead the forecast is skipped when the core already sets the priority, which changes nothing.
Revised: 44 tests failed only when run in parallel, since worlds share a GeneratedMap and two threads filled its foot regions at once → the regions are worked out whole, then set, and a step is one number.
Revised: making an animal's body rng only when it is rolled left unused streams out of the save → put back as it was, so the world fingerprint matches main's.
Revised: the NPC bench gained less than one world does, as PLINQ deals seeds out in blocks and cores whose seeds die early stand idle → reports take their next seed as they finish one, `Seeds.InParallel`.
Revised: turning profile-guided JIT off in the test projects made a bench slower in one timing, 50 s against 45 s → only the CLI, whose runs are short, sets it; CI sets its own.
Revised (review): `MayGive` listed a tree's yields again, so a new one could be skipped with no error → `Felling.SmallYields` names them once, and the felling, its forecast and `MayGive` read it
