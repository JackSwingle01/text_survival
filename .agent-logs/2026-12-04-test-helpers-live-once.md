# Cleanup: a helper the tests share lives once

Hypothesis: eight test helpers were copied, body for body, into 3 to 6 test classes each (principles-code.md,
"Single source of truth"; the step #650 took for `RegionOf`). Each copy moves to one home, and the classes import
it with `using static`, so no call site changes and no assertion changes.

- Into `Kit/TestKit.cs`: `Camp(out camp)` (a bare seed-17 world and its camp, 5 copies), `TestRng()` (the
  `"test"` stream, 6), `MindOf` (an NPC's mind, 5), `PlayerAt` (3), `Room()` and `Asleep()` (the 70 F
  surroundings, 4 and 3).
- `Me` and `B` (the player's and the other side's combat units, 4 copies each) stay in `CombatTests`, made
  internal, which `CombatGoldenTests` already imports statically. `CombatReachTests`' `B` read `First`, the same
  unit as `ElementAt(0)`.

Left alone: helpers whose bodies differ (a `TestRng` with its own stream name, `InjuryHealingTests`' `Asleep` on a
bedding, `StationFeedingTests`' and `StationTests`' own `Camp`), and the `Camp(w)` shorthands for `Map.Of(w).Camp`,
which is already written inline 287 times. A class's own member wins over the import, so those keep their meaning.

`TestKit`'s header ("gives an agent the gear and fuel the fire tests need") no longer said what the class holds;
deleted.

Only test code changes, so the Sim and the page are untouched: the proof's class is refactor.
