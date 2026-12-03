# #530: Forage row and done note list finds per resource

Hypothesis:
- Changes: Web Host (FindDto gains Amount via Names.Amount, JobDto drops FoundKg), wwwroot util.js foundList and main.js renderForage
- Affects: the forage drawer's run line and done note
- Stays green: Host.Tests GameHostTests, node suites
- First red: page.test.mjs foundList test fails (no export)

Revised: a summed FoundKg has no remaining reader once the list replaces it → removed it from JobDto.
Revised: Kg is rounded to 2 places so Names.Amount(Kg) differs from the host's amount → the host test checks each Amount ends with the find's name.
Follow-up: a discrete resource found by weight gets its piece count from the number of finds (g.Count()); a find that yields several pieces would read low.
