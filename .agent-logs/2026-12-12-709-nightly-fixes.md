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

Revised: the camper's death, behind Headless, the four reseeded salts and SaveAndLoadAtDay15, is thirst. Seed 17's
camp has no snow to melt most days of the month (0 m at every wake from day 2 on most days, also before #685), and the
script's only water was snow melted at camp; it then waited 40 minutes on a melt that could not go, a dozen times
over. Before #685 it scraped through on what it had laid by; since #685 walking sweats about 120 ml/h and chopping
290 more, and it dies on day 10. Open water lies four to six tiles from camp. The script now walks to the nearest
water it can drink from when the camp has no snow, drinks to full and comes home. Headless, SaveAndLoadAtDay15 and
salts 4, 33, 38, 43 pass. A script change, not a sim one: Jack's call whether the sim should instead let a body
shed heat without sweating (#685's own follow-up).

Revised: quick-durations flagged CoreTests.SaveRoundTrips_AndResumesRngExactly at 6.6 s alone on CI. It steps a
populated world 27 hours to have something to save; its twin SameSeedAndActions_GiveIdenticalWorld, on the same
Play, is already LongRun. Tagged LongRun the same.

Revised: on current main the cohesion gate on seed 123, AnimalTests.ThirtyPopulatedDays_StayCheap's allocation
(25,651 MB against 31,700) and the property search's seed dYrzXL7GLl74 pass; they went green between a905cabe
and 9cbeba58 without this branch.

Revised: in the nightly run on this branch the four shards finished in time, but shard 1 failed on `asleep`, "the
sleep was over before the map could be read asleep". The timeout had always stopped the run before that state, so
this failure was never seen on CI. The rested start wakes from a sleep within minutes, which the AOT page plays in
under the check's two seconds. The state now starts spent, as the `spent` state does; locally 44 minutes of an 8-hour
sleep have played at two seconds, dark.

Follow-up: RenewalTests.A_PackLongUnfed_StarvesFromItsBodies_TheLeanestFirst failed in the branch's nightly (and the
12-08 nightly on main), not in #709's list; not looked into.
Follow-up: quick-durations flagged KillChainTests.A_DeadPerson_GoesToASkeletonThenBones_AndLeavesTheWorld and
Frost_KeepsACarcass_FarLonger at 8.1-8.5 s alone on the branch run, 3.99 and 4.43 s alone on main's 12-11 run: the
runner's speed varies by about two times.
