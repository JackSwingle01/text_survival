# The air over the ground holds water

Hypothesis:
- Changes: `GroundAir` (new), the ground's step moves evaporated water into its air layer, `WeatherSample.AirWaterM`, drying of bodies, items, racks and ground reads the room left
- Affects: how fast everything dries, mud and puddles through evaporation, rack times, tinder found in forests
- Stays green: water conservation in the ground, drying at a fire, saves
- First red: `GroundAirTests`
Revised: evaporation kept its old rate → set from real figures, 3.5 times higher, since the old one gave the air almost nothing to hold
Revised: racks dried by the same factor as clothes → they slow only below half of ordinary, since a recipe's hours already include nights and meat was spoiling before it dried
Revised: calm air cleared in 100 minutes → in about 33, since a pack's tinder barely dried through a calm overcast day
Follow-up: a rack says "the air is damp", but nothing on the page yet tells a player that a forest's air is
Follow-up: the canopy neither drips after rain nor softens the day and night swing under it
Revised (review): damp air slowed the share of a fire's heat that warms the air → that share dries a body unslowed, as a rack's did
Revised (review): a rack drying faster than its recipe could blame damp air → damp air is named only when the rack is slower than its recipe
Revised: re-recorded the fire row of `ExposureTests.FactorOneTile_IsBitForBitThePinnedWiring`: the fire's air heat is no longer slowed by damp
