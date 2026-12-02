# #464: Consolidation sweep: stop reasons, Sight, Population, fire estimate, Ground wrappers, catalog

Hypothesis:
- Changes: Sim (a new closed `StopReason` record with a `StopKind` enum; `Sight.cs` out of `Memory.cs`; a `Population` class from `Renewal.cs` and `Populate.cs`, no longer partials of `Fauna`; a `SpecialYieldsKg` field on the species row; `Fire.BurningHoursRemaining` and `Fire.FuelHours(FireState)` deleted; `Ground.Column` public and its wrappers deleted), the web host and Tune tool (callers), the catalog doc.
- Affects: every activity's stop (`Sim.Step`'s outcome and reason, `Doing.Acted` in a save); a remembered fire's hours (`TileMemory.FireHours`, NPCs' `RememberedFireMinutes`, the map's fire hours) now count the pit's fuel efficiency and that a too-cool fire won't take logs; a mammoth carcass's ivory and hide; nothing else.
- Stays green: the fast suite; the NPC bench within baselines' noise.
- First red: a memory test that a remembered stone-pit fire's hours equal `Fire.HoursItWillBurn`, failing on the woodpile reckoning (no pit efficiency).

Revised: catalog audit done by a sub-agent (doc only): 244 replaced split 112 built / 132 not built; 19 "+tag" rows and about 45 other rows naming a tag rewritten to name the fact that carries them.
Revised: `Fire.MinutesItWillBurn` costs 2.3 ms on a 16-hour stone-pit fire, and `Memories.Receipt` runs every awake player minute (about 3 s a game day) → the forecast is cached on the `FireState` (not saved) and carried down by `Fire.Tick`'s own burning minute, which is the forecast's minute, so an untouched fire never burns its copy twice; any other change to its fuel (kg, burned, pit) drops the cache.
Revised: keep `Fire.FuelHours(Resource, kg)`: it is a fuel's reckoned hours before it is on any fire (planning, the item's facts), not a fire's burn-time estimate; only `FuelHours(FireState)` folds into `HoursItWillBurn`.
Revised (review): `StopKind` is saved inside `Doing.Acted` → saved by name (`JsonStringEnumConverter`), so `EnumsSavedAsNumbers` holds and the enum is not append-only.
Revised (review): tests and Tools/Tune compare literal stop words ("arrived", "fully rested", "fight over", "done"...) → all converted to `StopReason` values, not only "died".
Revised (review): `Ground.Column` made internal, not public: Sim.Tests sees internals, the web host and CLI need none of it.
Revised (review): the population architecture test checks files, not method names: every file declaring `partial class Fauna` is one of the mind's files, and no mind file declares `Population`.
Revised (review): hot-path death checks compare the kind (`is { Kind: StopKind.Died }`), not record equality.
Revised: `Population.cs` is one file from `Renewal.cs` and `Populate.cs`; the mind keeps reading `Population.IsMegafauna` (for `IsQuarry`) and `Population.OpenLand`, and Population reads the mind's species reads (`Fauna.BehaviorOf`, `MindOf`, `Inherit`...), three of them made internal → kept `IsMegafauna` in Population: moving it into `Fauna.cs` would put species names in a file the species ratchet does not list.
Revised: the species ratchet re-keyed: `Populate.cs` 12 + `Renewal.cs` 14 → `Population.cs` 26; `CombatAftermath.cs`'s entry gone with the ivory.
Revised: the comment ratchet broke on the moves (Sight's comments left `Memory.cs` at 24%, the merge put `Population.cs` at 12%) → `Sight.cs` keyed at 24 (the share it had in `Memory.cs`'s entry) and `Population.cs` at 12 (in place of `Renewal.cs`'s 16); `Memory.cs`, `Ground.cs`, `Fire.cs` and `Species.cs` trimmed back under their ceilings.
Revised: changed pre-existing tests: `FireTests.BurningHoursRemaining_MatchesBurnRate` deleted with the method (replaced by two forecast-carry tests); Ground tests read `Ground.Column` in place of the wrappers; `ArchitectureTests`' exposure allowance for `BudgetTiles` moved from `Memory.cs` to `Sight.cs`; tests read `Population.X` for the moved members.
