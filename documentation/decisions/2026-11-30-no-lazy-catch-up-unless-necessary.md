Last modified: 2026-11-30

# No lazy catch-up unless it is necessary

Anything whose state changes with time steps every world minute, the same as bodies and item effects. A lazy catch-up (state worked out from a stored last-updated minute when someone reads it) is allowed only where stepping every minute has been measured to be too slow for what it covers, such as the ground of every tile on the map or every footprint. At the rebuild's scale a catch-up saves almost nothing, and costs a second rule for the same state, exactness that depends on what is derivable from the seed, and reads that have to remember to catch up first. Carcasses are the first to change: their rot, until now caught up from the seed's weather, becomes a Spoiling effect stepped every minute (#413).

**Considered Options:** keep each catch-up where it already works exactly (rejected: the same state, such as spoiling on a carcass and on its cut meat, would follow two rules); step everything every minute with no exceptions (rejected: the whole map's ground and every print are too many things for that).

**Consequences:** a new time-driven state steps every minute by default, and a catch-up needs a measurement showing why. "Item effects tick every minute" already holds for things; this extends it to everything else. Existing catch-ups move to stepping when their code is next reworked, or by their own tickets.
