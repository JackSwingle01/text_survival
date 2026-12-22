# Butchering minutes computed once per species, #1127

Hypothesis: `Carcasses.ButcherMinutesOf` builds an average `BodyState` on every hunt forecast for a number that depends only on species and mode; a lazily filled `ConcurrentDictionary` keyed on (species, mode), the pattern `SpeciesTable.FreshSpeeds` already uses, removes it with no behaviour change.
Revised: no scout, design-review or code-review sub-agents. The change is seven lines in one method, with the same cache pattern as `SpeciesTable`, and the fingerprint proves it unchanged. Sub-agents would cost more than they could find here.
Revised: no new test. A cache changes no result, so the world fingerprint is its check, as the ticket says. The existing Butcher, SmallGame and Carcass tests pass: 154 of them.
Revised: the cache lives in `Carcasses` beside the method, not in `SpeciesTable`. Only the forecast reads it, and the yield rule it caches is private to `Carcasses`.
Revised: the measured gain is small. With wall-clock samples from `dotnet-trace` on a 4-core container, `QuadrupedRegions` under `ForecastFrom` was 4.2% of the settle thread on main, not 19%, and is 0.0% after. Wall time went from 42.8 s to 42.0 s. The 19% may have been CPU samples rather than wall-clock time. The criterion asks for the call to be gone from the profile, and it is.
Follow-up: the settling pass is still about 42 s; whatever dominates `GameHost.Settle` needs its own profile and ticket.
