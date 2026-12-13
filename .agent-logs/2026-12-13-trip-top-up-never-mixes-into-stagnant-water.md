Last modified: 2026-12-13

# A trip's top-up never pours fresh water into Stagnant water (#1085)

## Hypothesis

`Deciding.WaterForTrip` (Water.cs), the Pack step's water, takes fresh water off the camp pile up to `TripWaterL`, counting
Stagnant water in the pack as trip water. Carried water is one amount (`Items.WaterIn`: "carried water is one amount"),
so there is no other container to use: the take mixes the fresh water in and `ItemEffects.Mix` makes it Stagnant.
The ticket allows "empty or skip"; its acceptance (leaves carrying fresh water that is not Stagnant) rules skip out,
so the Stagnant water must be emptied first. No verb empties a skin: put down at camp lands on the camp pile (#1059).
Plan: a `PourOut` activity, offered to the player too ("Pour out water"), that destroys the water as Drink and Wash do;
and one rule in the mind, read wherever it takes fresh water into its pack (`Take`, `TakeWater`): a pack holding
Stagnant water pours it out first. Seam: `NpcKitTests`' set-out world (`Sim.Advance`, which runs `Minds.Decide`).

Revised: scouted the Sim's code inline; a sub-agent scouted every touch point of a new activity. Design review left
to the code review: one activity, one rule in the mind.

Revised: "empty or skip": chose empty, whenever fresh water is there to take. The Stagnant water is kept (#1081) as a
reserve for a Critical thirst; fresh water replacing it is a better reserve, so pouring loses nothing.

Revised: the rule sits in `Take` (every pick-up of water off a pile, so the trip's top-up and `InHand`'s draught alike)
and `TakeWater` (melt water off the fire), not in `WaterForTrip`, as the ticket asks: no special case for one path.
`PourOutFor` lives in Cooking.cs: Water.cs and Gathering.cs are at the comment cap.

Revised: the player's "Pour out water" pours all the pack's water, with no amounts: a skin is emptied whole, and
the NPC only ever pours all of it.

## Measure

Red: the pack left camp with water at Stagnant 0.5 (0.5 L Stagnant mixed with 0.5 L off the pile). Green after.

CLI, seed 3 with 0.8 L in the player's waterskin: `verbs pack` lists "Pour out water"; doing it narrates "You pour
out 0.8 L of water." and leaves the skin empty.

NPC bench, seeds 1,3,5,7,11,17,42,777,2024 for 30 days, main (719e5cda) and the branch: every line identical. No bench
NPC takes fresh water with Stagnant water carried in that time.

Follow-up: `StockCamp` still counts no water room while the pack's water is Stagnant (#1081), so a summer camp gets
no water from that NPC; with `PourOut` it could pour and fill at a fresh pool instead. A gather leaf fills the skin,
not `Take`, so it needs its own pour step. Not this ticket's path.
