# #676: Tell what went into the pack and what was left, never both

Hypothesis:
- Changes: `Items` (one rule: `Gather` receives and tells what went in as `Gathered`, then what did not as `Dropped`; `Without` keeps gear), `Work.End` (forage/harvest tell `Got` less `Dropped`), `Stations.Act` `TakeFinished` and `Fire.Collect` (through `Items.Gather`), `Items.TakeFrom` (a take into the pack that leaves part raises a new `LeftBehind` event), `WorldEvent`, `Narration`, `Journal.Files`, `Words` (web sound).
- Affects: forage/harvest end lines ("You gather X" counted the dropped part too), station take ("No room..." before "You gather <all>"), charcoal collect (same), pickup asked for more than fits (silent about the rest). Which items fit stays as it is. Make, shelter take-down, abandon and take-back keep their own event (Made, ShelterTakenDown, ProjectAbandoned) plus Receive's Dropped: none says "gathered", so nothing is counted twice there.
- Stays green: ItemsTests, WorkTests, ForageRestoreTests, NarrationTests, MakeTests, SaveFixtureTests, the fast suite.
- First red: a new `PackOverflowTellsTests` forage case fails on `Gathered.What` naming the dropped berries too.

Revised: scouted inline (the callers were five greps away) rather than through a sub-agent → design review ran as a sub-agent instead.
Revised (review): a room-limited pickup can stop short of the asked kilos with room to spare (Move stops before a piece past the ask) → `TakeFrom` measures the same take on a copy with no room limit and tells only the difference as `LeftBehind`, pieces counted from that copy (covers chosen pieces too).
Revised (review): Make takes from the pile through `TakeFrom` into its materials → `LeftBehind` only when the take has a finite room limit (the pack).
Revised (review): `LeftBehind` needs a Narration "is it mine" row, a `Words.Icon` row and the `Journal.Files` exclusion like `Dropped` → added all three.
Revised: a forage whose whole find goes on the ground now raises no `Gathered`, only `Dropped`, so that run's luck tier is not on a Gathered line → kept: a "you gather" line with nothing in it is the double count the ticket removes.
Revised: `NarrationTests.EveryLineOfARealDay_IsASentence` foraged with a pack at twice capacity, so every find now reads as left on the ground and no "You gather" line comes → the test sets the load down before the forage instead of after (pre-existing test changed).
Revised: the new tests were written with the fix rather than run red first → the forage and station cases assert what main gets wrong (Gathered naming the dropped part; Dropped before Gathered), and the pickup cases name the new event.
Revised: Items.cs and WorldEvent.cs went over the comment ratchet → dropped the new doc comments there; the names carry them.
Follow-up: putting into a cache or burying (`Work.PutIn`) quietly keeps in the pack what doesn't fit, the same silence on the way out.
Revised (review): `Items.Gather` shared its name with the `Gather` activity and `TellGathered` also raised `Dropped` → renamed `ReceiveAndTell` and `TellReceived`.
Revised (review): `TakeFrom` measured the unlimited take by hand beside `WouldMove` → `WouldMove` takes the chosen pieces and `TakeFrom` uses it; the cache is found once.
Revised (review): Make, abandoning a project and taking down a shelter told "No room in the pack" before what was made or taken down → each raises its own line first, then receives.
Revised (review): the main pickup test did not check the sum against the 2.4 kg asked → asserts it.
Follow-up: taking a piece back off a station (`Stations.TakeBack`) raises no line for what went into the pack, only `Dropped` for what didn't; a take-back line is a wording choice the ticket doesn't make.
