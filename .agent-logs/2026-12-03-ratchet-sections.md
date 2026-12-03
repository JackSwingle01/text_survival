# ratchets.md sections for three WhereThingsGo lists (#528)

Hypothesis: NotInActionGenYet, WeatherConditionNumbers and BurnTimeOutsideFire each need a section whose remaining command reads the list's keys from WhereThingsGoTests.cs; EnumsSavedAsNumbers and SpeciesNamedInCode are left out as the issue says.

Decision: batch sizes 2, 1 and 3 (an Act each, a whole file's numbers, three members of one file); WeatherConditionNumbers items are file names, so the job says to lower the count when only some move.

Checks: `ratchets.py run --dry-run` prints an issue for each new section; `ratchets.py list` counts 5, 2 and 3. Docs only, no code tests run.

Follow-up: file EnumsSavedAsNumbers as one ticket for a string-enum save converter (the issue asks for it; I was told not to touch issues).
