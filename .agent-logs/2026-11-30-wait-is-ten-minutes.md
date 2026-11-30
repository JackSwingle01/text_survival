# #446: Wait is ten minutes and the only waiting verb

Hypothesis:
- Changes: `rebuild/Sim/Verbs.cs` (WaitMinutes 60 → 10, the Rest tile verb and RestMinutes go), `VerbsTests`,
  `PredatorEngagementTests` (a test that the offered Wait stops for a predator), the GameHost tests that wait for a
  15-minute cook, `rebuild/Web/tools/shots.mjs` where a run assumes an hour's wait.
- Affects: the player's tile verbs (CLI `verbs`, web page buttons). Nothing else reads Verbs.At's Tile list or the
  minutes: NPCs and animals build `Rest`/`Wait` themselves (Npc.cs, Fauna.cs); the CLI's `wait N`/`rest N` build
  the activities directly. Rest and Wait hold the same (activity 1.0, resting); Rest lies on the ground
  (`SurfaceContact.RestingOnGround`), Wait stands.
- Interruption: any non-sleep activity stops on `PredatorInSight` (Sim.EndMinute); the player glances on arrival
  or when `world.Minute % 15 == 0`. Covered only for Rest (`PredatorEngagementTests:194`).
- Stays green: fauna, NPC, golden, save fixtures (no verb lists in them). VerbsTests' every-verb check.
- First red: `VerbsTests.AtCamp_TheTileVerbs_AreWaitSleep_...` expecting [Wait, Sleep] and Wait's minutes 10.

Revised: no separate adversarial design review agent: the change is a constant and one list entry, and the
scout's report already named every reader; the code review at the end challenges it instead.
Revised: the glance is every 15 world minutes (Memories.GlanceMinutes), so a single 10-minute wait has no glance
about one time in three. Kept as is: the spec says interruptions as today, and a chain of waits still notices
within 15 minutes. The new test `APredatorComingIntoSight_StopsTheOfferedWait` checks exactly that.
Revised: dropping the page's "rest" kind (ViewBuilder.KindOf, main.js icon) broke
`WhereThingsGoTests.EveryActivity_HasEveryFacet`: every person activity keeps a UI kind, and NPCs still Rest. Kept them.
Revised: removing the Rest line pushed Verbs.cs over its comment ratchet (11%); deleted the SleepDurations
comment, which restated the code, rather than add to the ratchet.
Revised: GameHost tests that cooked meat or melted snow in one 60-minute wait now wait until done (`WaitUntil`).
The daylight test steps the sim 30 minutes between views instead of chunked page waits, so it still covers two
days and nights at main's cost (11 s on main, 10 s here).
Revised: shots.mjs's receipt shot waits twelve times (two hours, as before) so the fire still goes out while
away; the run's timing line advances a wait's own minutes and reads "a wait".

Evidence: fast suite green but for the two above (fixed, re-run); Host.Tests 57/57; node tests 66/66;
`start` and `receipt` screenshots show Wait 10 min and Sleep, no Rest; scripted run: "worker round trip: view 38 ms, a wait 228 ms".

Review: Standards none hard; Spec none missing. Fixed: shots.mjs's receipt comment no longer names a length a
wait's minutes would change. Kept: the daylight test's direct Sim.Step (its check is the page clock against
Work, not the verb path, and it keeps main's cost); the page's "rest" kind (WhereThingsGoTests needs it).
Follow-up: a lone 10-minute wait spans no 15-minute glance about one time in three (Memories.GlanceMinutes);
if waits should always look, the glance would have to come at a wait's start. Not asked for here.
