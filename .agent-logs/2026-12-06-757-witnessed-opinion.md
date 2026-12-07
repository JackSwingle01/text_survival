# #757: What an agent witnesses changes its opinion: one table of writers

Hypothesis:
- Changes: `Minds/Opinion.cs` (one formula, causes kept per pair, a witness hook), a new `Minds/OpinionWriters.cs` (the table: rows and the event switch), `Core/Sim.cs` (`Awake`/`Witnesses`: the one "on the tile and awake" test, `Looks` built on it), `Minds/Memory.cs` (`Memories.Witness` reads it; `Journal.File` hands each event to the writers), `Core/Mind.cs` (`OpinionCauses`), `Core/WorldEvent.cs` (`EncounterEnded.Allies`, since the event names no side), `Combat/CombatAftermath.cs`.
- Affects: time together and attack keep their numbers, now read from the table; the player's Witnessed event (same test, one function); every NPC and animal on a camp tile now changes its opinion of feeders, givers and takers; saves gain `OpinionCauses` and `EncounterEnded.Allies`.
- Stays green: OpinionTests, NpcOpinionTests, PackTests, SettlingTests, CampTests, NarrationTests, combat tests, SaveFixtureTests after regeneration, the fast suite.
- First red: `OpinionWriterTests.FeedingTheCampFire_RaisesTheCampsOpinionOfTheFeeder` fails on the camp person's opinion of the feeder unchanged (nothing reads FuelAdded).

Revised (review): one TakeFrom can emit several PickedUp, and a step puts several resources on a pile in one minute → a pair's row writes at most once a minute (a repeat of its latest cause in the same minute is skipped), which also keeps the causes distinct.
Revised (review): FuelAdded and PutOnPile are emitted with 0 kg → only events that moved something write.
Revised (review): a ValueTuple cause would not serialize (no IncludeFields) → a named record struct `OpinionCauseSeen`.
Revised (review): causes as a second dictionary risk drifting from the levels → kept apart anyway (a newborn's inherited levels must not carry causes it never saw, and every animal pair's level stays one number in the save), with both removed through one helper in Opinion.cs.
Revised (review): Attacked wrote once per unit pair, so a herd with several units in a fight took -0.5 several times → the agents are made distinct before writing; this changes a herd's grudge after a multi-unit fight (flagged in the PR).
Revised (review): opinion writes hidden in Journal.File → Journal.File stays the one place each event is read once (it already taps and records hurts); its comment says so and names the writers.
Revised (review): witnesses are checked when the minute's events are filed, so an ally that fled and drifted off the tile before filing does not count as having fought together → kept: it was not on the tile when the fight ended; documented on the row.
Revised: OpinionTests.AnAttack_LeavesBothSidesNegative read Opinion.AttackedDelta, which moved into the table → it reads OpinionWriters.Attacked.Drop.
Revised: OpinionTests.ASecondAttack_DeepensTheGrudge attacked three times in one minute, which the once-a-minute rule now writes once → its attacks are a minute apart; the behaviour it checks (deepening to no lower than -1) is unchanged.
Revised: the comment ratchet leaves Memory.cs no room for a comment on Journal.File → the OpinionWriters class comment says Journal.File reads each event to it instead.
Revised: OneTypePerFile allows one type with a body a file → OpinionRow (its formula) has its own file; the rows' prose shrank to fit the comment ratchet, the table being the code.
Revised: OpinionCauseSeen.Minute is a stored minute → listed in LazyCatchUpTests.NotCatchUps (when something happened).
Revised: a kindness at or above its ceiling moves nothing but is still kept as a cause (the sample's companion, at 0.8, keeps "fed the fire") → kept: the cause tells what happened, not how far it moved.
Revised: time together is a row but kept among no pair's causes (Kept false) → a look every ten minutes would push every witnessed cause out of the four.
Revised (review): the once-a-minute rule checked only the latest cause, so a gift, a theft and a gift in one minute wrote the gift twice → any cause already kept for that minute writes nothing.
Revised (review): the fight row's test had no "away" case → added; `Read`/`Holds` renamed `RowOf`/`Moves` (Holds already names an activity's hold); CombatAI's comment on a possible opinion weighting deleted; the aftermath's team lookup made once.
Revised (review): OpinionRow's Floor, Cap and Kept are each set by one row (time together, attack) → kept: they carry today's two rules into the one formula without changing a number.
Follow-up: no screen or CLI command shows an opinion or its causes yet (#759), so the acceptance was checked by the tests and the save fixture (the companion keeps "fed the fire" and "gave to the pile" from the player's real Sim.Step), not by an agent-driven run.
