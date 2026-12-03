# #595: Ratchet weather-condition-numbers, Travel.cs

Hypothesis:
- Changes: Travel.InjuryOdds (its weather term), a new content file weather.json and its loading in Content.Tables, the ratchet's list in WhereThingsGoTests
- Affects: nothing observable; Blizzard and Stormy still worsen footing by 0.25, LightSnow by 0.15, every other condition still falls through to the heavy-precipitation rule (0.15 above 0.3) or none
- Stays green: the fast suite; NoWeatherConditionNumbersInCode with Travel.cs off its list; the world fingerprint matches main
- First red: NoWeatherConditionNumbersInCode with Travel.cs taken off the list (before the move)

Revised: no scout or design-review sub-agents → the change is one ternary moved to a table; the scout's questions (who reads InjuryOdds, how content files load) were answered by two greps, and the fingerprint is the behaviour check
Revised: a new weather.json, not a field in terrain.json's footing → the ticket names "the Weather type's content", and Weather.cs's 14 per-condition numbers (the ratchet's last item) need the same home
Revised: the table is sparse (only conditions with a number), not complete → a condition without a row keeps falling through to the precipitation rule, as the ternary did; the next batch can make it complete when every condition gains a visibility row
Revised: named footingDelta (Delta: identity 0, added to 1 to scale the ground's hazard), per principles-code.md's naming table
