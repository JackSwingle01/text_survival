# cleanup: a pack's room is one read

Hypothesis:
- Changes: `Items` gains `PackRoomKg(agent, pack)`; `Work`, `Npc` and `Items.Receive` read it in place of writing `CapacityKg(pack) - CarriedKg(agent)` out; two test setups read it too.
- Affects: nothing; the same subtraction, in the same order, at every site.
- Stays green: the fast suite; the world fingerprint matches main.
- First red: none expected (a refactor).
Revised: a doc comment on PackRoomKg put Items.cs over CommentHygieneTests' 10% limit → dropped it; the callers' room <= 0 checks show the room can go below 0
