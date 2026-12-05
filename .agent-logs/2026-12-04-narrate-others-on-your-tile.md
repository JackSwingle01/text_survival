# #677: Narrate what others do on your tile

Hypothesis: `Narration.ForPlayer` tells only the player's own acts (plus deaths, kills watched, fires on the
tile). Others' acts reach the player only through the receipt (`Memories.Receipt` → `Journal.Between(s, now)`,
both ends exclusive, s = the last minute the player stood on the tile awake, `Witness` running at the end of
each awake minute after every NPC has lived it). So the live window that tells nothing twice is exactly the
minutes `Witness` ran on the tile: the player's tile at the end of the event's minute, while not asleep.
`GameHost.Took` judges every event of a chunk against the player's tile at the chunk's end, so a chunk that
walks onto camp would tell live what the receipt also tells. Plan: a batch `Narration.ForPlayer(world,
events, watching)` that finds the player's tile at each event's minute from their `Moved` events, lets
others' everyday acts through on that tile while watching, and merges repeats (same agent, same resource,
same kind, within a few minutes) by summing them; `GameHost.Took` uses it, and the receipt's happened list
goes through the same merge.

Scout (done inline, not by a sub-agent: the blast radius is two files, `Narration.cs` and `GameHost.cs`):
order in a minute is `world.Minute++`, `Scheduler.Minute` (NPCs), the player's `Live` (their `Moved`), then
`EndMinute` → `Witness` (receipt) → `Journal.File`. Callers of the single-event `ForPlayer`: GameHost, Cli
`Dev.cs` (raw events and `rest`), many tests.

Revised: the merge also runs on the receipt, since the issue's "four lines" example is a receipt.
Revised: asleep means the job's activity holds Sleeping (the Sleep job); Witness does not run then and the
morning receipt tells it. Decided myself (unattended run).
Revised (design review, a sub-agent): replaying the player's tile from `Moved` events is not exact. The body can
fall asleep mid-step, a sleeping player is held to a fight's rounds, and `CombatFlight.Drift` moves a fled
fighter with no `Moved`. So `Memories.Witness` now adds a `Witnessed` event holding what others did on the
player's tile that minute. That is the same call that cuts the receipt, so the live lines and the receipt
fit together by construction. `Narration.Heard` tells a step's lines from it.
Revised: Witness keeps only `Narration.Onlooked` events (others' everyday acts), so `Witnessed` turns up only
when someone else acts on your tile. Kept everything would add one to nearly every minute and break the
tests that read a step's last event. Sim already calls `Names`, so calling `Narration` from Sim is no new kind
of dependency.
Revised: `Third` now gives "washes" and "pitches". Before this, another's `Washed` and tent `Built` were
only ever told in a receipt, where they read "washs" and "pitchs" (found by the review).
Revised (TDD): `PickUp` acts when it starts, so a test can't hand an NPC a `Doing` and watch it act. The
tests use seed 17's bare camp, where a companion takes the pile's sticks and tinder in its first minutes.

Checks: `NarrationTests` red without the `Witnessed` line, green with it. Fast suite green (2858, after the
comment ratchet trim in `WorldEvent.cs`). Host.Tests green. CLI on seed 1 shows "Sura puts down 3 pieces of
pine firewood." live at 10:14, and on the page in the Journal and Narrative (a local shots state, not
committed).

Follow-up: `Journal.File` folds a herd's run of `PickedUp` into one entry that keeps the first minute
(Memory.cs, the herd merge). If that run started while the player watched, the part taken while they were
away is missing from the receipt. This was already the case before the change.
Follow-up: `Died`/`FireDied`/`WoundedEscaped` in `ForPlayer` still go by the player's tile at the end of the
step, not at the event's minute. They could come through `Witnessed` as well.

Review (mp:code-review, two sub-agents):
Revised: `Onlooked` moved from `Narration` to `Memories`. The standards review was right: what a watcher sees is
Memories' rule, and `Narration` "decides nothing". Sim no longer calls `Narration`.
Revised: the `Moved` comment is back. The comment ratchet is met instead by folding Noticed's "never filed"
line into Witnessed's comment, which covers both.
Revised: others' empty searches ("X finds nothing.") are not told live, to keep the log quiet.
Declined: folding `Fold`'s three near-identical arms into a shared interface. The records share no type, and three
lines read plainly. Declined: building Dev's "unheard" set from `Heard`. Merged events are new records, so
they can't be compared by reference.
Follow-up: merging works only within one step's events (a chunk, up to 15 minutes), so repeats split across
chunks stay separate lines. The player's own repeats (fuel added twice in a chunk) merge too.
