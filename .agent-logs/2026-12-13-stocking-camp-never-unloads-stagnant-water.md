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
