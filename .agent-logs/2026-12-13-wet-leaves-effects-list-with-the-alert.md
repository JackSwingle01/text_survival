# Wet leaves the effects list when the alert tells it over (#1092)

Hypothesis: filter Wet below `Body.WetOver` in `ViewBuilder.EffectsOf`; make `WetOver` public so it has one home.
Test: Host.Tests `Wet_below_the_level_told_over_is_left_out_of_the_effects_list` (4.9% out, 5% in).
Revised: the constant lives on `Body` (partial class), not `BodySurvival`. A comment I added tipped the BodySurvival.cs comment ratchet, so I removed it.
