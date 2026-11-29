# The month-long camper script burns firewood (#414)

Hypothesis: the scripted camper in `Phase2GateTests` dies of thirst on day 4 because #143 made axe
work yield firewood as pieces, and the script's `Feed`, `CampWoodKg` and wood tally know only
branches and sticks: it lights tinder, finds nothing it recognises to feed the fire, never melts
snow. One fuel list (firewood, branches, sticks) in all three fixes it.

Revised: with the fuel list alone the camper reached day 9 and hauled 27 kg. `AddFuel` threw on a
zero mass when a pick-up took nothing → `Feed` skips the add then, and now draws from the pack
first (firewood left in the pack used to sit there while the fire died).

Revised: felling now leaves a trunk on the tree pool, cut into the pack a piece at a time and
refused with "your pack is full" once it won't fit (`Pools.Chop`, `Work`'s TreePool case). The old
`HaulWood` fetched loads off the wood tile's pile, which felling no longer fills → `HaulWood` cuts
until the pack is full, the trunk is gone or the camper is spent, carries the load home, warms at
the fire and goes back, up to 8 loads; a trunk left when the light or the day runs out is cut the
next day (`FellATree` counts a lying trunk as felled).

Revised: `FellATree` read every zero-minute refusal as darkness. A tree comes down partway through a
30-minute chunk that can end for another reason (the pack filling as it cuts on), so "tree felled"
was missed and the next swing's "pack is full" ended the day's felling: the fire died on day 4
again → it returns as soon as a trunk lies there.

Result on seed 17 at `ddd554b`: the camper lives the month. 12 injuries, 8,780 kcal gathered,
69.3 L melted and drunk, 719 kg of wood hauled, save 796 KB, 62 s. The save/load, same-seed and
four reseeded runs pass; the half-run loop needed no change once the camper lives.

Revised: `ThirtyDays_Headless_CompletesAliveAndSmall` still fails its memory tripwire: 25,900 MB
against 8,600 MB. Not the script: with #404's game changes reversed (uncommitted, measured only)
the same run allocates 17,131 MB, and a camper that lives pays for 30 days of the world where the
broken one stopped at day 4. The world's per-day cost has grown since the last passing nightly
(7,181 MB on 2026-11-25); `HerdTests.ThirtyPopulatedDays_StayCheap` grew about 1.65× over the same
stretch before #404 doubled it. The budget is Jack's to set (#415); left as it is.

Follow-up: the 8,600 MB budget in `ThirtyDays_Headless_CompletesAliveAndSmall`, with #415.
Follow-up: 719 kg of wood is far more than the 150 kg the test asks for; the script banks 12 kg a
night and feeds 5-8 kg by day, so most of it burns. Fewer loads would make the run cheaper in sim
minutes walked but not in the world's per-minute cost.
