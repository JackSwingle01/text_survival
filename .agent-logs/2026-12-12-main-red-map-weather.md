Last modified: 2026-12-12

# Main red: a loaded game's map has no weather (#984)

## Hypothesis

`old game` failed on main at 468adec in
`SerializationTests.SerializeDeserialize_DeserializedGame_CanContinuePlaying`: an NRE in
`Herd.GetFleeTarget`, which reads `Map.Weather.CurrentSeason`. `GameMap.Weather` is `[JsonIgnore]`
and only `GridWorldGenerator` sets it, so every deserialized `GameContext` (the test's, and
`SaveManager.Load`'s) has a map with null weather. The test fails only when a pack predator happens
to flee in its 10 minutes, so it is random: six local runs on main all passed. 468adec (#966)
changed no old-game code; it did not cause this, it drew the bad roll.

Fix: `GameContext.Map`'s setter hands the map the context's weather. Weather is a constructor
parameter, so it is in place before the deserializer sets `Map`.

## Revised

- Revised: skipped the scout and adversarial-review sub-agents and the bisect between green and
  red runs: the stack trace names the null, the merge touched no old-game file, and the fix is
  one setter. Reason: proportion; an unattended main-red fix.
- Revised: did not take `Map.Weather?.CurrentSeason ?? Winter` in `GetFleeTarget`, the fallback
  other `GameMap` methods use. It would hide the missing weather and answer the wrong season after
  every load; wiring the weather restores what the map expects.

## Follow-ups

- `GameMap`'s own `Weather?.CurrentSeason ?? Winter` fallbacks guarded the same null; with the
  weather wired they are dead in loaded games. Left as they are: maps built in tests without a
  context still rely on them.
