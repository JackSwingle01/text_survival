# Cleanup: an accident to a person is one rule, Body.Injure

Hypothesis: `Traversal.Injure` (`Land/Travel.cs`) and `Make.Injure` (`Things/Make.cs`) are one rule written
twice: snapshot the effects and bleeding, damage the body, report `Injured`, `BleedingStarted` and each new
`EffectStarted`, then mark the death by the accident's cause and report `Died`. Travel also adds the accident's
effect before the report, and places `Injured` on the crossing's tile. One `Body.Injure` next to `Body.Damage`,
taking the tile, the `DamageInfo` and an optional effect, keeps every event and its order, so the world
fingerprint is unchanged. The death's cause is `hit.By ?? UnnamedInjuries`, `Body.Damage`'s own rule; both
callers name theirs (a fall, a slip at work).

`BodySurvival.Tick` reports the same starts but interleaves endings first and frostbite, so it stays as it is.

Survey also found, not taken:
- `LocationFeature`'s index turned into a typed id by hand (`new FireId(t.Index)`, `new PoolId(t.Tile, t.Index)`,
  `new CacheId`, `new AgentId`): about 28 copies over 8 files.
- "Get or create the tile's TileState" written inline in Tracks, Ground, Carcass and Items beside `Pools.TileOf`.
- `Web/Host/Scenarios.cs`: one 333-line `Apply` repeating the one-minute look step 15 times.
- `SpeciesNamedInCode` (`WhereThingsGoTests`) has debt (Combat.cs 2, Population.cs 26) and no
  `documentation/ratchets.md` section; burning it down overlaps #386's grilling (`IsMegafauna`), so not decision-free.
- `CombatUnit.BoldnessModifier` and `SignalModifier` are additive (Delta), but encounters are saved.
