# #557: Write every saved enum by name

Hypothesis:
- Changes: Save.Options (one JsonStringEnumConverter), Save.Describe (enum line says "by name"), WhereThingsGoTests (EnumsSavedAsNumbers list removed), save-format.md, sample-save.json
- Affects: every saved enum value now a string; Save.Format hash
- Stays green: SaveFixtureTests, WhereThingsGoTests, fast suite
- First red: SavedEnums_AreWrittenByName passes only once the list is gone; the fixture round-trip fails until regenerated

Revised: the exception list was a ratchet with nothing left to hold → removed the dictionary and SetRatchet call; the check now fails on any numeric enum directly
Follow-up: the regenerated fixture's Traffic numbers moved too (see PR); not verified whether main's fixture was already stale
Revised: SaveTests.TheFormat_ReachesEverySavedType expected a bare enum line → expects "by name" now that the options convert enums
