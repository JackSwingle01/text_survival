# Lighter sleep alone, no blood losses from effects, and muscle that comes back

Hypothesis:
- Changes: `Company` no longer wakes a lone sleeper and says so once as the sleep ends; no effect takes blood; `Body.Eat` lays surplus down by Forbes' rule; Forbes' constant goes by the kind's weight
- Affects: every lone sleeper's night, animal starvation and gorging, the save's event names
- Stays green: a person's starvation timeline, calorie conservation
- First red: `CompanyTests.SleepAlone_IsLighter_AndSaysWhy`, `WastingTests.AWastedBody_FedPastAFullStore_RegainsItsMuscle_AndNoMore`
Revised: `NpcNeedTests.ANeedPassedOverAgain_ForTheSameReason_IsToldOnce` woke its sleeper by loneliness → the test breaks the sleep itself
Revised: `PileFeedingTests.AnAnimal_EatsToFull_AndTheRestStaysInThePile` read hunger at the end, when the wolf had been woken to eat again → it reads the least hunger reached
Revised: the page and CLI run a sleep in ten-minute steps, each its own `Sim.Step`, so the line was told every ten minutes → tried holding the sleep open between steps, as foraging is, but a view drawn mid-sleep then showed others' last seen activity → `GameHost` keeps the line until the whole sleep ends
Follow-up: only surplus food regrows muscle; nothing makes an animal or a person eat more because its muscle is short
Revised (review): a lone first chunk of a sleep was told at its end even when company came or the sleeper died → the last chunk decides
