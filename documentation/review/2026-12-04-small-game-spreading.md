Last modified: 2026-12-04

# Small game spreading from neighbouring tiles

An idea from the small game grilling (#62), deferred by Jack. The spec
(`documentation/specs/2026-12-04-small-game-and-snares.md`) keeps each tile's small-game level and lets it
regrow linearly in the breeding season.

The idea is that a tile's level would also relax toward the average of its neighbours over time. A
trapped-out patch would then recover from its edges, and a whole valley trapped out would stay empty for a
long time, because nothing around it is left to refill it. That is closer to how animals actually
recolonise ground.

It costs something. Today only the tiles someone took from are stored and stepped. Spreading means stepping
each depleted tile together with its neighbours, and the set of tiles below full grows outward from every
line. The spec keeps the level a per-tile state that only the small-game system reads and writes, so
spreading can later replace linear regrowth without changing anything that reads it.
