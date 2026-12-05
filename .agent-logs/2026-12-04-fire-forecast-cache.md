# Fire forecast cache

Hypothesis: `Npc.Decide` builds a new `Mind` each decision, so its per-decision fire forecasts die with
it. A cache of `Fire.Forecast` answers on `NpcMind`, keyed on every value the forecast reads of a
`FireAsk`, survives between decisions with no change in behaviour, and takes most of the 24.5 s that
priorities cost in a 2-day, 20-person run.

Revised: the key holds every resource in the fuel inventory, not only the fuels. Fuels alone hit 67%
against 61%, but then the key rests on a reading of the code (the forecast filters with `IsFuel`) that a
later change to `Fire.Forecast` could break without a test noticing.

Revised: a burning or ember pit never hits (869 asks, 0 hits): its fuel or ember hours move each minute.
Left exact, as decided.

Revised: on the march (households of 4) the saving is small and inside the noise: none in two paired runs,
about 6% in two more, with 43% of its asks hitting. `Priorities()` skips the camp fire forecast while
`OnTheMarch`, so the every-decision ask the cache was built for is not made there.

Follow-up: priorities still cost about 11 s of the 2-day run after the cache (7104 calls). The misses
left are asks whose pack, remembered pile or hours wanted changed; what else priorities spend is unmeasured.
