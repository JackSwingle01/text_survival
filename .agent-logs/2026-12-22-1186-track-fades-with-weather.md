# #1186: A track fades with the weather, not only when it is walked again

Hypothesis:
- Changes: `Tracks` (one private fade, a track as the weather has left it now, read by `Read`, `Stamp` and `Sweep`; `TrackSign.Depth` is the depth now), `Noticing` (a print's reach reads the depth now alone, which already holds the wear)
- The formula: weather takes depth. Wear since the stamp is in units of depth, so depth now = depth at the stamp - wear, and freshness = depth now / depth at the stamp: both read only the stamped traffic, so nothing is circular. Traffic now is the traffic whose depth is the depth now, by the inverse of the crowd term in `Depth`. Life left is always the depth now, so a track stamped now with the faded traffic is as deep and lasts as long.
- Affects: the traffic, axis traffic and depth prints read; what an older track adds to a new passage. Stays: when a track nobody walks again is gone, its freshness, how far off it is noticed, a lone walker's prints, activity stamps.
- Stays green: `TracksTests`, `TroddenTilesTests`, `SignNoticingTests`; `TracksGoldenTests.OnePersonsPrints_*`. Goes red: `TracksGoldenTests.ScriptedPassages_ReadAsOld`'s rows read long after the stamp, and the sample save
- First red: `TracksTests.AHerdsPassage_DaysLater_IsAsDeepAndLastsAsLongAsTheTrafficItReads` fails on depth 1.986 where a track of the faded traffic has 1.494
Revised: nobody to agree seams with → `Tracks.RecordMove` in, `Tracks.Read` out, the seam every track test uses; it misses the hourly sweep's timing, which `DeadTracks_*` covers
Revised: one fresh agent does the scout and the adversarial design review together → the blast radius is one file and four readers of `TrackSign`, already listed here
Revised: the first red failed on traffic, 9 where five were stamped, not on depth → the test asserts traffic first; same symptom, and depth was red behind it (1.986 where 1.494)
Revised (review): `crowd` and its inverse do not cancel to the last bit, so prints made in one minute would read 1.999... → a track nothing has worn is returned as stamped
Revised (review): a print's depth held in a person's memory now means the depth when seen, a saved value with a new meaning → set `Save.MeaningChange`, as `save-format.md` says; no read uses that remembered depth
Revised (review): below one walker's worth, a fresh stamp is never shallower than one walker, so the faded track is shallower than a stamp of its traffic → kept: a new print is a whole print; the match holds while the faded traffic is one or more, and where neither the 3.0 cap nor the 0.5 floor binds
Revised: changed pre-existing test `TracksGoldenTests.ScriptedPassages_ReadAsOld` → `ScriptedPassages_ReadAsTheWeatherLeftThem`, six of its seven rows re-pinned as the ticket asks; the new values come from a separate Python model of the rule, which also gives the old values from the old rule
Revised: the sample save's track totals moved and one remembered print turned from mixed to heading → regenerated; no structural change
Revised: two seeds played two days on main and on the branch → every track shared has the same age, main holds two more, and the traffic read falls about 44%; Follow-ups none, the drop is what the ticket's match forces and goes in the PR for Jack
Revised (review): the 3.0 cap binds for ordinary herds, from the first mammoth, the second bison and about 20 caribou, not at the edge → kept: there the depth read is still the life left, now tested, but a fresh stamp of the faded traffic is deeper. An exact match would drop the herd's count to about one at the first minute of wear, or let big herds' prints outlast the cap; the PR puts it to Jack
Revised (review): rows read soon after the last stamp went red too, against the hypothesis → a re-stamp now carries less of the older prints
Revised (review): the crowd curve's numbers stood in both the curve and its inverse → one named constant; the functions are `DepthFactorOf` and `TrafficAt`
