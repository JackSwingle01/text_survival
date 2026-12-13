Last modified: 2026-12-13

# Stocking camp never unloads stagnant water (#1059)

## Hypothesis

`Deciding.Unload` (Water.cs), used by `StockCamp` and `KeepCampGoing`, puts every carried stock resource on the camp
pile, water included, whatever its effects; `ItemEffects.Mix` then weight-averages the pile's Stagnant. `StockShort`
also counts carried Stagnant water as camp stock, so an NPC carrying it thinks the camp less short than it is.
Plan: one view of the pack, `Stockable()`, that leaves out water while it is Stagnant (`Stagnant(pack)`, the rule
`Steps` and `DrinkHere` already use), read by `Unload`, `StockCamp`'s walk-home check and `StockShort`.
Seam: `NpcDriver.Live` on a summer camp, as the issue's live test did.

Revised: scouted inline rather than with a sub-agent, and left the design review to the code review: the change is
three readers of the pack in `Minds/Deciding`, and the issue names the path.

Revised: the red test still failed after `Unload` was fixed: `PutDownSpare` (packing the kit to set out, and the job's
return at dusk) put the 0.5 L above `KitWaterL` on the camp pile. It reads `Stockable()` too, so Stagnant water is
never spare.

Revised: the issue's choice, pour it out or keep it: kept. There is no verb to pour water out, so pouring needs a
new activity; Stagnant water is carried only after a Critical draw left some over, so it is rare and small, and it is
the reserve the next Critical thirst drinks. While it fills the skin, the water stock is met by melting at camp.

Revised: `Npc.Spares` reads `StockShort`, so an NPC asked for water no longer counts its Stagnant water as spare
above the camp's stock. Kept: handing a still pool's water to someone thirsty is the same rule. Listed as beyond the
ticket.

## Measure

Red: the camp pile's water read 0.5 Stagnant after an hour (`PutOnPile Water 0.5` at minute 181). Green after.

NPC bench, seeds 1,3,5,7,11,17,42,777,2024 for 30 days, main (637e26e1) and the branch side by side: every line
identical. No bench NPC carries Stagnant water to camp in that time, so the change is felt only where one does.

## Review

Revised: the spec review found that a skin holding Stagnant water, filled at a fresh pool to stock camp, mixes the
fill Stagnant (`ItemEffects.Mix`), so it can never be unloaded: a wasted trip, and the camp stays short. `StockCamp`
now counts no water-container room while the pack's water is Stagnant, so it melts at camp or leaves the water stock
to others. Red first: `StockingCamp_ItFillsNoSkinHoldingStagnantWater`. The job's fetch-water close reason names it:
"its skin holds still water". A summer camp gets no water from that NPC until it drinks the Stagnant water at
Critical; pouring it out would end that, and needs a verb the game lacks.

Revised: `TopUp`'s put-down for a higher rung reads `StockableKg()` too: walking home it can stand on another
band's camp pile. `MakeRoom` already keeps every water-container resource, so it is unchanged in effect.

Revised: renamed `Stockable` to `StockableKg`, by principles-code.md's units rule. Left it in Water.cs beside
`Stagnant`, which it reads; Ranking.cs is at its comment cap too.

Revised: the live test also asserts the pile's water stays 0.5 L, as the acceptance words it.

Follow-up: an NPC still tops up a skin holding Stagnant water from the camp's fresh pile for a trip (`WaterForTrip`,
`Steps`' kit water), turning the fresh water Stagnant in the pack. Not the camp's water, so outside this ticket.
