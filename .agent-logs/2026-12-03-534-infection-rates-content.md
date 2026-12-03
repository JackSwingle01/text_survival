# #534: Infection rates in a content table, and a two-day festering test through Body.Update

Hypothesis:
- Changes: Infection.cs (rates read from Content.Tables.Infection), Injuries.cs (InfectionRates record), Content.Tables.cs (load and check), injuries.json (infection section), InfectionTests
- Affects: every Infection.Step read of a rate; Infection.FesterAboveLevel and FeverAboveLevel turn from consts into properties
- Stays green: InfectionTests, the content tests, the fast suite
- First red: the new Body.Update festering test fails only if healing closes the cut before it festers; otherwise it passes with the base rate unchanged

Revised: none yet; the new test passed with the base rate unchanged (0.01 per open hour) → no rate changed.
