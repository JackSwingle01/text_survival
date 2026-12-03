# Cleanup: the Sim holds only what the game runs

Hypothesis: four Sim members have no caller in the game, so each fails the deletion test
(principles-code.md, "Deep modules"; codebase-design's deletion test): deleting it removes no
complexity from any caller.

- `Combat.WouldStand`: its doc says it is "for an NPC deciding whether to stand or run", but no NPC has
  called it since the NPC mind was rewritten on the tier ladder (557c2a32). Its one test,
  `AnNpc_PressesAWolf_StandsUpToABear_AndRunsFromACaveBear_ByItsResolve`, claims an NPC behaviour the
  game does not have; it goes with it. `Courage`, `PerceivedThreat` and `NextState` stay: the fight
  reads them.
- `Body.ClothingHeatStoredF` and `Ground.Impassable` (the C# name only; the content row stays): no
  caller anywhere, tests included.
- `Combat.DistanceFromEdge`: only `CombatTests` reads it, to check where a fight's units stand; it moves
  into `CombatTests` as a private helper, so its two assertions stay as they are.

Not taken: the ~15 other Sim members only tests call (`HuntSource`, `PileOrCacheSource`, `OpenAirF`,
`ComfortTemperatureF`, ...). Each is a thin read over a rule the game does run, or, for
`ComfortTemperatureF`, the calibration oracle that holds a clo to its definition: test seams, not dead rules.

No behaviour changes, so the proof's class is refactor (world fingerprint).
