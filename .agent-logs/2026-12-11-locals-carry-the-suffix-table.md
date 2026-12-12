# Cleanup: numeric locals use the naming table's suffixes, not Penalty, Bonus, Ratio or Effect

Hypothesis: `principles-code.md`'s naming table gives abstract values one of Delta, Factor, Pct or Level,
and numbers their units. Eight Sim locals break it: `Faculties.Build`'s `fatPenalty`, `structuralRatio`
and `weightEffect`, `LoadPct`'s `loadPenalty`, `Dexterity`'s `darknessPenalty` and `wetnessPenalty`,
`Map`'s `hazardBonus` (minutes) and `Weather.SeasonalRanges`' `SnowRatio` (a chance). Renaming a local or
a tuple element changes no IL a run can see, so the world fingerprint proves it.

Revision, on Jack's review: the table was read as a closed set, and four renames bent values into the
nearest row. `fatDelta` was subtracted, so it hid its sign; `loadLevel` read as the load beside
`effectiveLoad`; `darkFumbleLevel` and `wetSlipLevel` were coined to dodge `DarknessLevel`;
`SnowChancePct` put a probability in Pct when the code already says `XChance`, and the value is the
chance a storm is a blizzard. Those go back, `structuralRatio` too, and `SnowRatio` becomes
`BlizzardChance`. The naming section gains a Chance row and three rules: the stem names the quantity,
a subtracted term flips to Delta or names its direction, and a value no row fits is named for what it is.

Follow-up: `Combat.HealthPenalty`, `CombatAI.AllyBonus`, `Temperament.HungerBonus`/`DefendBonus` and
`Carcass.ScentBonus` are to be judged against the revised rule before any rename; several may stand.
