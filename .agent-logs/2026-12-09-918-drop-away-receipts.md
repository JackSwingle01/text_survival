# #918: Drop the away and since-last-here receipts

Hypothesis:
- Changes: `Web/Host/GameHost.cs` (`Took`, `ReceiptOf`), `Web/Host.Tests/GameHostTests.cs`, `Web/tools/shots.mjs` (the `receipt` state walks away and back), `Web/App/wwwroot/main.js` (the "What you can see for yourself" line).
- Affects: the host turns every player `Noticed` into a `ReceiptDto` titled "Morning", "While you were away" or "Since you were last here"; after this only a waking `Noticed` becomes one.
- Stays green: `MemoryTests`, `StationTests`, `StationFeedingTests`, `NarrationTests` (Sim's `Memory.Visit` and `Noticed` are unchanged), `GameHostTests`, the web node suites.
- First red: a new `GameHostTests` test, walking off camp and back after the fire dies, fails on a non-null `Receipt` titled "While you were away".

Revised: scouted inline rather than with a sub-agent: the receipt's readers are one host method, one page function, one CLI line and one shots state, all found by one grep → no sub-agent.
Revised: the Morning receipt reads both `Receipt.Happened` and `Receipt.Changes` (`MemoryTests.Waking_TellsWhatWasNotHeard_NotTheFireHeardDying` asserts a pile change in it), and `TileMemory.Pile` feeds NPC memory (`KnowsPile`, `FoodTiles`) → `Changes`, the per-tile pile tracking and `Memory.Visit` all stay; the cut is in the host alone.
Revised: the Sim cannot tell waking from coming back (sleep is the host's job; `Noticed` is raised by `Memories.Witness` on any return) → the Sim still raises `Noticed` on a return, and the host drops it. Moving "woke" into the Sim would need new saved state on the agent for a front-end choice; not worth it here.
Revised: `The_fire_heard_going_out_in_the_night_is_told_once` can pass with no receipts at all (its `Assert.All` over an empty list), so it does not show waking still tells → added `Waking_to_a_pile_changed_in_the_night_shows_the_morning_receipt`, which needs exactly one Morning receipt naming a stone put on the pile in the night.
Revised: a receipt is in one chunk's view only, and `Run` returns the last view → a `Run` overload that collects every view's receipt, used by both new tests.
Revised: the shots `receipt` state walked away and back to show a receipt; that flow now shows none, and no scenario wakes to a change reliably (`spent` and `nightfire` with sleep debt both woke to nothing: the companion keeps the fire) → removed the state and its README listing rather than add a scenario only for it.
Follow-up: no screenshot state shows the Morning receipt plate; one needs a scenario that wakes to a change (a pile changed in the night) so `shots.mjs --shot` can catch it.
Revised: `main.js`'s "What you can see for yourself" line stays: a Morning receipt away from camp is not `Full` and still shows it → main.js untouched.
Revised (review): `ReceiptDto.Title` is now always "Morning" → kept: the host supplies the plate's words, as it does every other line; the page and the CLI print it unchanged.
Revised (review): the receipt-collecting `Run` copied the existing `Run` → folded into it as an optional `receipts` list; the waking condition is named `GameHost.Woke`.
