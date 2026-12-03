# Forage finds once, and people in sight seen now

Hypothesis:
- Changes: the forage drawer drops its two text lists of the haul (the "X found ·" line and the grey
  "Done: … in your pack" note); the find cards carry it, each with its count or measure (FindDto.Quantity
  replaces Amount). The map's sightings and the predator chip read `Memories.Seen`: those in view as
  they are this minute, the rest as the last look left them.
- Affects: the forage drawer, the map's labels and the "nearby" chip. No Sim behaviour: Seen remembers
  nothing, and Glance only moved its Sighting construction into a helper.
- Stays green: Host.Tests, MemoryTests, the node suites.
- Check: a host test that fails on main (minute 1 against 10) and passes here; phone screenshots.

Cause of the flicker: the player's look (Memories.Witness) notes people and animals only every
GlanceMinutes (15) or on reaching a new tile, while the map draws the ground in sight live. The page
drew a sighting "now" only when its minute was this minute, so someone standing in view read as
"1m ago" … "14m ago", then "here now" at the next look.
Considered: looking every minute in the Sim. Rejected for this fix: the 15-minute look also paces the
predator-in-sight interrupt and SawItComing's ambush check, so it would change fights and long actions.
Checked: Someone_in_sight_is_seen_now_in_every_view fails on main (Expected 10, Actual 1), passes here.
