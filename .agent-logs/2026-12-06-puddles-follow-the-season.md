# Puddles follow the season (#781)

Hypothesis: the two puddle details (`frozen_puddle`, `forest_puddle` in `discoveries.json`) carry one name, one
verb ("Break the ice") and three found lines, all of ice, whatever the date. Pools are generated per tile from the
seed and cached (`Pools.At`), never per minute, so the look must be chosen when it is read, not when the pool is
made. The reads a player sees are: the found line (`Pools.FoundLine`), the discovery event's name (`PoolDiscovered`,
narrated for others), the feature heading (`Verbs` feature name), the verb label (`Verbs.PoolVerbs`) and the
"picked clean" refusal and stop (`Work`). The map's art (#769) draws a puddle white when its cell's ice is not
'none', which on lake tiles comes from `Map.IsFrozen` (the season window in `terrain.json` waterIce, a spring
open all year).

Design: a find may carry a `frozen` look (name, found lines, verb) in `discoveries.json`; its own fields are its
open water's. `StockPool.Frozen` carries it; `Pools.Look(world, id)` picks it while `Map.IsIce` holds;
`Pools.NameOf` gives any pool's name as it reads now. Every player-facing read above goes through them.

Revised: scout and design review done inline, not by sub-agents: the blast radius is one content row pair and
five read sites, all found by grep, and the check is one test plus a CLI run.

Revised: the frozen test. On a tile that holds water (lake, river bank, a site's water) it is `Map.IsFrozen`,
the very test behind the art's `FrozenWater`. On dry land (Forest, Plain, Marsh puddles) there is no lake ice to
read, and the ground's own pond ice (`Surface.Ice`, the art's rut puddles) is absent in midwinter whenever no
pond stands, which would read a January puddle as open water. So land uses `Map.IsIceSeason`, the season window
`IsFrozen` itself applies: one rule, not a second. `Map.IsIce` names that.

Revised: `frozen_puddle` renamed `puddle` (its open look is the default now); nothing saves detail ids (pools
are by index), and the one test naming it in a content-error case follows. Open looks: "Puddle" and "Forest
Puddle", verb "Draw water" (an existing shared verb). Frozen looks: "Frozen Puddle" and "Frozen Forest Puddle",
the old ice lines, "Break the ice".

Revised: content check: only a stock of water items, with neither outcomes nor loot, may have a frozen look, and
a frozen look has a name, a verb and found lines.

Revised: the comment ratchet: dropped the doc comments on `StockLook` and `Map.IsIce` to keep `Map.cs` and
`Pools.cs` under their ceilings; the names carry them.

Revised (review): both reviewers found the dry-land rule was not the art's. On Forest, Plain and Marsh the map draws
standing water white by the ground's own pond ice (`Surface.Iced`, cellState's `pond`), so a calendar-only rule
reads a warm late-October rain pond as ice while the map draws it blue. `Map.IsIce` is gone; `Pools.WaterIsIce` is
cellState's rule: on a tile that holds water, the lake's ice or its standing water's; on dry land, the standing
water's ice where any stands, and the lake's season only where none does (no pond means nothing drawn and nothing
to read, and a January puddle must not read open). A second test pins the late-October case.

Revised (review, not taken): the reviewers' data clump (`StockPool` keeping Name, Verb, Found loose beside a
`StockLook`) would move every stock's construction and every reader of the three fields; the five player-facing
reads go through `Pools.Look`/`NameOf`, and the dev report keeps the raw name.

Evidence:
- `PoolsTests.APuddle_ReadsAsTheGroundsStandingWater_NotTheCalendar`: two days' rain at 12 °C from about
  October 24th leave an open pond on the plain in the ice season; the puddle there reads "Draw water".
- `PoolsTests.APuddle_ReadsAsOpenWaterInSummer_AndAsIceInWinter` (both puddles): July reads "Draw water" with no
  ice in name or line; January reads "Frozen ...", "Break the ice", an ice line.
- CLI, seed 1, walk north, forage 60: "You find a puddle of rainwater under the trees.", heading
  "[Forest Puddle] - Draw water". The same save moved to day 199 (January): "[Frozen Forest Puddle (buried)]",
  "Break the ice".
- Fast suite after the review fixes: 3015 passed, 2 skipped. Host.Tests fast: 139 passed. The CLI run above repeated on the
  final rule reads the same.

Follow-up: the page was not screenshotted: no scenario starts beside a puddle, and the page shows the same
GameHost labels the CLI printed.
