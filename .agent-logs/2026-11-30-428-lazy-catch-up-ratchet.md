# A ratchet lists the lazy catch-ups (#428)

Hypothesis: every lazy catch-up today keeps a stored `long` clock named ...Minute or ...Hour that the read
advances or derives from: `GroundState.LastUpdatedMinute` (the ground), `Track.Minute`, `EdgeTrodden.Minute`,
`TileTrodden.Minute` and `World.TracksSweptHour` (prints), `Carcass.LastUpdatedMinute` (rot),
`FireState.LastUpdatedMinute` (fires), `ShelterState.MeltedToHour` (snow-shelter melt). A reflection scan over
the Sim assembly's stored fields (auto-property and record backing fields included) finds every such clock;
each must sit on `CatchUps` (the ratchet: necessary, or going with its ticket) or on `NotCatchUps` (a time
something happened, or a fixed timer). A new clock on neither list fails, naming the decision record. A
name-based source scan for "CatchUp" was the alternative; rejected because a catch-up need not be called one,
while it always needs a stored clock.

Revised: no scout or design-review sub-agents → the change is one test file and a tracker section; I surveyed
the stored clocks by grep and by the scan's own first run instead.
Revised: the scan found 29 stored clocks beyond the eight catch-ups → each classified on `NotCatchUps` with a
reason. Judgement calls: `ForageState.LastForagedMinute` and `Grazing.Minute` (regrowth is a fixed line from
the last search, not stepped through the sky or a body), `DecayTimeline.firstHour` (where a derived sky table
starts), `NpcMind.TargetFatMinute` (see Follow-up).
Revised: the ratchet section's remaining command prints every going entry, but each already has its own
ticket (#430, #437, #438), so a batch issue would duplicate them → the job says the batch issue is blocked by
each item's ticket and builds only an item whose ticket closed with the entry still listed. Batch 3, so one
issue covers all three. The going tickets' PRs must take their own entries off (`LazyCatchUpTests` fails when a
listed clock is gone).
Revised: the check's message repeated the fix on every unknown clock → one line per clock, then the fix once.

Follow-up: `NpcMind.TargetFatMinute` is catch-up shaped (an average of the NPC's fat, advanced from its stored
minute in `Npc.AdaptTargetFat`) but advanced on the NPC's own turn, its only reader; the issue's list of today's
catch-ups leaves it out, so it went on `NotCatchUps`. If Jack counts it as a catch-up, it moves to `CatchUps`
with a ticket.
Follow-up: the scan sees only clocks named ...Minute or ...Hour (long, long?, or arrays and collections of them); a catch-up that stores its clock
under another name or type slips past. Stated in the test's summary comment.

Review (sub-agent, against origin/main):
Revised: the scan saw only long and long? fields → also arrays and collections of them; it found
`StockState.LastTakenMinute` (`long[]`, a regrowth timer), now on `NotCatchUps`.
Revised: `OnlyTheGroundAndPrints_AreNecessary` read the prose before a colon → it checks the necessary keys.
Revised: the ratchet job left the builder to choose what to do once the tickets close → it says: close with no
PR when nothing is left; move to stepping any item whose ticket closed without the work.
Kept: `NpcMind.TargetFatMinute` on `NotCatchUps`. The reviewer reads it as a catch-up by the record's wording;
the issue's list of today's catch-ups leaves it out, and filing a ticket for it is Jack's call. Asked in the PR.
Kept: the reviewer suggested printing only items whose ticket closed; rejected, because an empty remaining
command files the retire issue at once, which would delete `GoingBy` while three going entries remain.
