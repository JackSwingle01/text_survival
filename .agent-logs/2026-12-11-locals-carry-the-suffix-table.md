# Cleanup: numeric locals use the naming table's suffixes, not Penalty, Bonus, Ratio or Effect

Hypothesis: `principles-code.md`'s naming table gives abstract values one of Delta, Factor, Pct or Level,
and numbers their units. Eight Sim locals break it: `Faculties.Build`'s `fatPenalty`, `structuralRatio`
and `weightEffect`, `LoadPct`'s `loadPenalty`, `Dexterity`'s `darknessPenalty` and `wetnessPenalty`,
`Map`'s `hazardBonus` (minutes) and `Weather.SeasonalRanges`' `SnowRatio` (a chance). Renaming a local or
a tuple element changes no IL a run can see, so the world fingerprint proves it.

Follow-up: `Combat.HealthPenalty`, `CombatAI.AllyBonus` and `Temperament.HungerBonus`/`DefendBonus` break
the same table; Combat.cs was busy this run, and the Temperament fields are species.json keys, so a
rename there changes content.
Follow-up: `Carcass.ScentBonus` is a saved field; its rename changes the save format.
