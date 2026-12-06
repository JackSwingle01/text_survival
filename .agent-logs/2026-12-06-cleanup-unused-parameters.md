# Cleanup: parameters a method never reads

## Hypothesis

`principles-code.md` ("Predictability": names and signatures say what a function does) is broken by a
parameter the body never reads: `Body.Process` takes an `Rng` and says so in its comment ("The rng is
not drawn here, kept for callers that pass one"), so every caller builds a generator for a pure
function. A scan of every method's parameters against its body in `Sim`, `Cli` and `Web/Host` found
the same in `CombatFlight.Flight` (`events`), `Scent.Of` (`world`) and `Work.NeedsLight(PoolDef)`
(`world`, `g`). Dropping them changes no call's result; the generators the tests built were fresh
`Rng.ForSystem` streams, never shared, so no other draw moves. Proof class: refactor.

## Revisions

- (none)

## Left alone

- Parameters a delegate or an override fixes: `Shelters.Minute` and `SmallGame.Minute` (an
  activity's `Minute` facet), `Planner.Deterred` and `InRange` (virtual).
- Unused parameters in busy or claimed files: `Remains.StageOf` (`world`, `tile`; its callers are in
  `Signs.cs`, `Memory.cs`, `Observer.cs` and `Fauna.cs`), `CombatAI.Morale` (`enc`),
  `Memory.IsNotable` (`world`), `Needs.HuntAt` (`world`), `Fauna.AfterEncounter` (`killedOne`),
  `Pools.Recovered` (`s`), `ViewBuilder.Alerts` (`sky`).

## Follow-ups

- The parameters left above, once their files are free.
