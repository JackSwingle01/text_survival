# #678: Fire news isn't repeated after sleeping

Hypothesis: asleep, `Sim.EndMinute` skips `Memories.Witness`, so the tile's `VisitedMinute` stands still and the
first awake minute counts as coming back: the Sim adds a `Noticed` whose receipt replays the camp's journal over
the night (`FireBurnedToEmbers`, `FireDied`) and a Fire change ("The fire was roaring. Now it is cold.").
`Narration.ForPlayer` already told those two events live, asleep or not, because they were on the player's tile
(`Narration.cs:60`). `GameHost.Took` turns the `Noticed` into the "Morning" receipt (`GameHost.cs:212-213`), and
the CLI prints the same receipt, so the player hears the fire die three times. Not everything on the tile is told
live while asleep: another person's fuel, a take from the pile, an animal's kill (`Watched` needs the player awake)
reach the player only through the morning receipt, and must keep doing so. Coming back after walking away tells
nothing live from camp, so the receipt there is untouched by a fix that only drops what was told live.
Existing tests asserting today's behaviour: `MemoryTests.Waking_GivesTheMorningReceipt` (the Sim's receipt holds
the `FireDied` and the change) and `GameHostTests.What_changed_in_the_night_reads_as_morning_on_waking`.

Design: the fix goes in the telling, not in memory. The Sim's receipt stays the fact of what changed since the
player last took the tile in; `GameHost`, which already tells events live and builds the receipt's lines, keeps
the events it told while the player slept, and the morning receipt leaves out those events and a Fire change whose
phase now is the one a told fire event left it in (`FireDied` -> Cold, `FireBurnedToEmbers` -> Embers). A receipt
left with no lines is not shown. Alternative rejected: taking the tile in every minute while asleep (memory keeps
up) would also drop what was not told live (an NPC's fuel, a take from the pile, a kill), and lose the glance on
waking that `Witness` keys off `back`.

Revised: the issue frames the rule as "sleeping on a tile is being there", which reads like a memory rule; decided
on the telling instead (no person to ask), for the reason above. The Sim's `Noticed` on waking stays, so
`Waking_GivesTheMorningReceipt` stands unchanged.

Revised (design review): the host-only design was dropped. The reviewer showed the host misses a player who
falls asleep inside a Wait or Rest job (the Sim lives it as sleep, the host's job is still Wait), keeps state a
save does not, and puts a perception rule where `clean-room-architecture.md` says the host only adds icons. New
design, in the Sim: `Memories.Audible(e)` (named `Heard` until the review) names what anyone on the tile hears of, awake or asleep, and
`Narration.ForPlayer` tells by it (one predicate for the live line and the memory). Asleep, `Sim.EndMinute` calls
`Memories.Hear`, which, for each heard event on the player's tile, sets the tile memory's `Fire` (and `Shelter`)
to what is there now and `HeardMinute` to the event's minute. `Receipt` leaves out heard events up to
`HeardMinute`. What was not heard (another's fuel, a take from the pile, a fire relit) is still the morning's news.
`HeardMinute` is a new saved field: fixture regenerated, `SampleWorld` sets it, listed in `NotCatchUps`.

Revised: `MemoryTests.Waking_GivesTheMorningReceipt` asserted the old behaviour (the receipt holds `FireDied`
and the fire change): replaced by `Waking_TellsWhatWasNotHeard_NotTheFireHeardDying`, plus
`ComingBack_TellsTheFireThatDiedWhileAway` for the second criterion. `GameHostTests.What_changed_in_the_night_
reads_as_morning_on_waking` asserted exactly one receipt; the fire was its only news, so it would now have none.
Replaced by `The_fire_heard_going_out_in_the_night_is_told_once` (the acceptance test, at the lines the player
reads), which keeps its title check over whatever receipts come.

Revised: the issue's test says "sleep at a fire until it goes out"; the supplied scenario's player woke rested
with the fire at embers, so the host test sets sleep debt to 48 h for a night long enough.

Checked: CLI, seed 3, `stops off`, `wait 720`, light a fire, `sleep 600`, `wait 10`, on main and on the branch.
Main's morning receipt repeats "The fire burns down to embers." and "The fire goes out."; the branch's does not,
and keeps Olar relighting the fire, the pile's change and "The fire was cold. Now it is dying."

Follow-up: a fire phase change with no event (Dying to Igniting, say) while asleep is still told on waking as a
change line. It was never told live, so it is not a repeat; left as is.

Review (`mp:code-review`): taken, `Heard` renamed `Audible` (it says whether an event can be heard there, not
whether it was, and sat beside the verb `Hear`). Not taken: a shared helper for the fire and shelter read in `Hear`
(two short lines, and `Glance` reads a glimpse, not memory); the player-only `Hear` in `EndMinute` (it sits beside
the player-only `Witness`, and nothing reads an NPC's receipts); the issue numbers in `SaveTests`' comment (the
file's own habit for `SampleWorld`).

Follow-up (unchecked, from the review): a death on the player's tile while they sleep is told live, and the morning
would still add a carcass line if it leaves one. `Hear` brings only the fire and shelter up to date; carcasses and the
pile are not. Not the fire news the issue is about, and the carcass line says more than the death did; left out.
