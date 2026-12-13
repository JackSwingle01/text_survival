Last modified: 2026-12-13

# Trails speed travel in every season (#1045)

## Hypothesis

A trodden edge prices its crossing in `Trip.TroddenTotal`, which both `Trip.Terms` and the `Pricer` behind route search,
`StepMinutes` and each minute of a crossing read: so one change there reaches the player, NPC plans and animals alike.
Today it only swaps each tile's ground for the edge's packed snow; on bare ground it changes nothing, and the 5-minute
floor hides any saving on quick tiles. Plan: a per-tier `(Share, ShortestMinutes)` in `Tracks.Eases`; the share
scales the terrain hazard multiplier in the segment minutes and the mud and water terms of `GroundTraversalFactor`;
the floor comes from the tier. Seam: `Trip.Terms` on a test world with `World.Trails` set by hand.

Revised: scouted inline rather than with a sub-agent; the change is four functions in `rebuild/Sim/Land` and every
caller goes through `Trip.TroddenTotal`. The design review was left to the code review at the end, for the same reason.

Revised: the spec's literal rule cannot meet its own acceptance. A forest tile's segment is ceil(1 × 1.1) = 2
minutes; easing 75% of the hazard leaves ceil(1.025) = 2, so a forest crossing stays 4 on every tier and the floors
4/4/3 give Trail 4 = Path 4, not Trail < Path. As the issue says of the floor, a saving under the rounding is
invisible. So an edge of Trace tier or above prices each half unrounded (`Traversal.ExactSegmentMinutes`) and rounds
once at the join. A trodden edge under Trace keeps today's pricing exactly. This also gives a Trace a little saving
from the rounding itself; on rock, about 0.7 of a 1-minute saving.

Revised: `TravelTests.ADayOfTravel_IsDeterministic` walks a fixed 120 legs near camp and asserts the route lasts a
day; trails around camp made it finish in 1434 minutes. Raised to 130 legs; the test is about determinism, not length.

Revised: `TroddenEdgesTests.OnBareGround_TheSameTroddenEdge_SavesLittle` asserted the old behaviour, 0 to 1 minute
saved on bare ground. Now it asserts a saving of at least 1 minute that is still smaller than in deep snow.

Revised: no report counted trail tiers or NPC walking minutes, so added `TrailsReport`, run with `TRAILS_REPORT=1`.
Ran 12 of the bench's 20 seeds × 60 days on main and the branch side by side, which took about 25 minutes; 20 seeds
would not fit the run's 30-minute limit.

## Measure

Seeds alive at the day on both builds:

- Trail-tier edges, day 30, 8 seeds: main 525, branch 611.
- Trail-tier edges, day 60, 7 seeds: main 268, branch 382.
- NPC walking, days 1 to 30, 8 seeds: main 230 min/day on average, branch 191.
- NPC deaths in 60 days: 4 of 12 on each build, on different seeds, because the change makes each run take a different path.

Follow-up: the remaining 8 bench seeds were not run: `TRAILS_REPORT=1 TRAILS_REPORT_SEEDS=404,505,606,707,808,909,1111,1212`.

## Review

Revised: the share is named `EaseLevel` everywhere, since principles-code.md names a 0-1 value `...Level`. The
report's comment now says its default seeds are the nightly NPC bench's twenty.

Revised: kept as they are. The two branches of `TroddenTotal` stay separate: a trodden edge under Trace keeps today's
per-tile rounding. The literal tier numbers stay together in one switch, where they are read as a table.

Follow-up: the CLI's travel line prints only the total (`rebuild/Cli/ViewText.cs`), before and after this change, so
the Trail saving shows in its breakdown only on the page. The issue assumed the CLI has a breakdown too.
Follow-up: `Map.TravelHazardLevel` includes river and lake ice, so a trail eases a frozen crossing's slowdown too.
The slip risk is unchanged. The spec did not say either way.
