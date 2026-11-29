# #393: A wounded animal smells of its blood

Hypothesis:
- Changes: Sim/Scent.cs. `Scent.Of` adds bleeding (0.9), Bloody (0.8 x severity) and Dirty (0.2 x severity) for every agent, capped at 1; carried food stays people-only. `Senses.AnimalScanTiles` widens from the strongest species base (0.4) to the strongest scent an animal can give off (1), since a bleeding animal is smelled past the old radius.
- Affects: every nose that reads `Scent.Of` for another animal: `Needs.Sense`'s `Consider` (prey sensing a bleeding predator, a pack sensing a bleeding rival, a hunter sensing wounded quarry). `Fauna.cs:732` reads people only. A person's scent is unchanged (same terms, same cap).
- Today: an animal's scent is its species base whatever its body; `AnimalScanTiles` is max(sight, 6 x 0.4 x smell x 2): a wolf 12 tiles; at scent 1 it is 30. Carcass sensing already scans at scent 1.
- Stays green: ScentTests, DirtyTests, the fast suite; ThirtyPopulatedDays_StayCheap (allocation gate) is the cost risk of the wider scan.
- First red: a test that an animal with Bleeding gives off base + 0.9 (capped at 1), and a through-the-world test: a starving pack downwind of a bleeding caribou beyond sight and beyond the old scan radius comes for it, and not for the same caribou unhurt.

Revised: scouted and designed inline rather than by sub-agents: the change is one function and one radius, every caller found by one grep (Scent.Of, AnimalScanTiles) → no scout or design-review agents; the code review is the independent read.
Revised: the first through-the-world layout (pack at x 34, west wind) failed for the unhurt caribou: a starving pack near the strip's east end roams west anyway → the pack stands at x 6 with an east wind, where the existing person test shows an unhurt pack does not head east.
Revised: CommentHygieneTests put Scent.cs at 12% → the FarthestAnimalReachTiles comment goes and Of's is one line.
Revised: HerdTests.ThirtyPopulatedDays_StayCheap fails on main already (11,148 MB against its 8,200 MB cap, seed 17, Release, this runner); this branch 11,275 MB (+1%) in the same 33 s, the same 39,265 moves and 12 kills → not this change's to fix; the cap is Jack's to raise, so it is reported in the PR.
Follow-up: ThirtyPopulatedDays_StayCheap is red on main (11,148 MB over the 8,200 MB cap); the nightly should already have filed it.
Revised: the `baselines` NPC bench is from b16f9d93, before #343 changed the sim → the six seeds that differed (1, 7, 505, 606, 707, 808) were rerun on this branch's base (6cc89018); every difference is this change's (an animal-world divergence): no seed newly dies, and 505, killed by a wolf pack at day 55.8 on main, lives to day 60.
Revised: food bench, 8 seeds x 30 days, main vs branch: hyena -> caribou 0.27 -> 0.30 a day, hyena -> megaloceros 0.06 -> 0.07, wolf -> caribou 0.06 -> 0.07, wolf -> bison 0.10 -> 0.09, wolf encounters 0.11 -> 0.09; the rest unchanged → a small shift, no balance call needed.
Revised (review): Needs.Sense forgot herd sightings only where the quarry would be sensed at its species' base, so a bleeding herd sensed between its base reach and a full scent's added a duplicate sighting every sense (3 after three senses) → a sighting is also forgotten where a herd is sensed anew on its tile and species; ABleedingCaribou_SensedAgain_IsOneSighting, red first.
Revised (review): the literal 1 in FarthestAnimalReachTiles repeated Of's cap → Scent.FullLevel names it for both.
Revised (review): "grime" is close to GLOSSARY's avoided "grimy" → the comment and the test name say Dirty and dirt.
Revised (review): the through-the-world test checks one Fauna.Decide rather than stepping the world → kept: it is the seam the existing scent tests use ("through the world (seam 1)"), and stepping a strip for the pack to reach the caribou adds the hunt and chase, which this ticket does not touch.
Revised: after the review fixes the fast suite passes (2,308) and the allocation gate reads 11,284 MB in 33 s (main 11,148 MB, already over its 8,200 MB cap).
