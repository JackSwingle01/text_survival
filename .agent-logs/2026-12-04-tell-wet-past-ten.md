# #682 Tell You are wet only past 10%

Hypothesis: narrate Wet by level (told past 10%, over below 5%) in Body.Tick, with a non-saved BodyState.WetTold for hysteresis.
Revised: stateless crossings flickered at the 10% ground cap (seed 11 told five times in an hour) -> unsaved WetTold flag.
Note: seed 7 rains by 09:41 and seed 11 starts 13% wet (the crossing), so both still tell once, truthfully.
