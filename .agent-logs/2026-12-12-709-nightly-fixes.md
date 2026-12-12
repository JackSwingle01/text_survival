# Nightly failures of #709

Hypothesis: #974 broke the two save gates (Phase2 SaveAndLoadAtDay15, Phase3 MixedRun).

Revised: both fail the same on b4b502ba and its parent; the nightly has had them red since 12-03 (MixedRun) and
12-05 (SaveAndLoadAtDay15). Bisected on main's first parents: MixedRun from 1ca8f511 (#526, Occupied on),
SaveAndLoadAtDay15 from 1b90e61f (#685, real burn rate).

Revised: SaveAndLoadAtDay15 is no save bug. Seed 17's camper dies on day 10 (thirst), Run stops at the death, but the
test's first 15 days did not, and PlayDay hand-fed the corpse (CaloriesKcal 2000, later FatKg). Day by day in
lockstep, a run saved and loaded at day 15 matches a straight one exactly. Fix: the half run stops at a death as
Run does, and says the camper died rather than comparing two corpses.

Revised: on current main MixedRun fails "nothing butchered" (no longer "no tree felled"). Since #526 a wolf on a
tile occupies it and refuses butchering and felling; the run's own wolves (the fights' and the pack hunt's) stand
idle on the kill. Each step now sends idle wolves on the player's tile away (Agents.Remove), read from world state
so a load resumes it. With them gone the run fells, butchers, and the save/load comparison passes: no save bug.

Revised: the web job's shots-all-phone never finished since it first ran (12-04 on): every night it timed out at
25 minutes, stopped at a different state each time (231 to 344 shots of about 816), so it is slow, not stuck.
About 100 states on eight screens at about 5 s a shot is over an hour. Split four ways (`--shard k/4`) into a
`states` matrix job on the web job's build, as steady is; phone taps checked by the first shard only. The report
counted a matrix job's folders (states-2, steady-390x664) as not its own and would name the job again as failing
outside its tests: it now reads job-* folders as the job's.
