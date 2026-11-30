# #432: NPCs eat the oldest safe piece first

Hypothesis:
- Changes: `Nausea` (a `SafeBelow`-style test of a piece against nausea's threshold, effects.json
  `fromSpoilingLevel` 0.3, and the NPC eating order: most spoiled under it first, then least spoiled past
  it); `Items` (a move by weight over whole pieces in a given order, Move's rule otherwise); `Work`'s `Eat`
  (an `NpcMind` eater takes its pieces in that order; the player keeps lightest first, as the spec's ticket 4
  says).
- Affects: today every eater, NPC or player, eats lightest first (`Items.Move`), whatever the spoiling, so
  an NPC with a fresh and a 20% spoiled cut eats whichever is lighter and the other spoils on.
- Stays green: `NauseaTests`, `SpoilingTests`, `NpcTests`, `WorkTests`, the fast suite. The NPC and food
  benches may move a little: NPCs now finish older meat before it turns.
- First red: a new `NauseaTests` fact, an NPC with a fresh and a 20% spoiled cooked cut eats the 20% one;
  today it eats the lighter (fresh) one.

Revised: scouted inline rather than by a sub-agent: the change touches one eating path (`Work.Start`'s `Eat`), one move rule (`Items.Move`) and `Nausea`; the design review below read the same code with a fresh context.
Revised: seams taken unasked (an unattended run): the NPC brain through `Sim.Advance` for both acceptance criteria (the path the ticket names), and `Nausea.EatingOrder` as a pure function for the order's edges.
Revised (review): the review asked for the order to be one rule with `Items.Move`, not a copy of its loop → `Move` takes an optional order; lightest first stays the default and its path is unchanged.
Revised (review): ties on Spoiling go explicitly lightest first (`ThenBy(Kg)`), not by relying on the stable sort.
Revised (review): kept against the review: a meal that the safe pieces don't fill goes on to the least spoiled of the rest. That is the ticket's rule applied piece by piece (once the safe pieces are gone, every piece left is past the threshold), and refusing would leave a hungry NPC not eating food it holds; nausea's own chance still applies.
Revised (review): kept against the review: the NPC rule is chosen in `Work` by `agent.Mind is NpcMind`, not a new field on the `Eat` record. A field changes the save format and every `Eat` the player builds; the spec's ticket 4 ("Choose which piece") is where the record gains named pieces, and it can move this choice there.
Revised: safe means Spoiling under effects.json Nauseous's `fromSpoilingLevel` (0.3), where nausea's chance from spoiling starts.
Revised: the comment ratchet (`CommentHygieneTests`) caught Nausea.cs at 12% → the order reads from two named helpers (`IsSafe`, `Spoiling`) and one comment line.

Checks:
- `NauseaTests` (3 new), `SpoilingTests`, `WorkTests`: green. Fast suite (`Category!=Slow`): 2603 passed, 1 failed (the comment ratchet, fixed, then green).
- NPC bench, 20 seeds, 60 days, Release: against `baselines` (main at 2556bb85), seeds 17 (the cold, day 47.6) and 404 (a wolf pack, day 53.4) die that lived. The same four seeds (5, 17, 404, 777) on today's main (80d6bb69) give identical lines, so the difference is main's 77 commits since the baseline, not this change.
- Acceptance criteria 1 and 2 are checked through the NPC's own mind stepping the world (`Sim.Advance`), the real path; the CLI drives only the player, who keeps lightest first.

Follow-up: `Npc.ReadyFood` picks which food by kcal per kilo, never by spoiling, so a fresh richer food is eaten before a spoiling poorer one; out of this ticket.
Revised (code review): `EatingOrder`'s comment said why but not what → it states the order.
Revised (code review): kept: the `agent.Mind is NpcMind` check (principles-code "a kind check in a rule"): what makes an NPC eat this way is its mind's rule, not a body property, and the `Eat` record gains named pieces in the spec's ticket 4, which can carry the choice; said in the PR.
Revised (code review): kept: `Move`'s ordered path beside the lightest-first one rather than making lightest first just another order; the default path runs on every move and stays as it was. With an order, a first piece over limitKg moves nothing (the doc's "always the first if it fits"); only `Eat` passes an order, with no limit.
