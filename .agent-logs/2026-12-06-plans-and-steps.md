# Plans and steps for NPCs (#807)

Hypothesis: the NPC bench's reversals on PR 797's branch (3116, against 2046 on main) come from one cause: an NPC
decides again after every activity, a walk is one activity per tile, and each decision re-derives its target from
where it stands. Traced: the fire site moving with a Critical NPC (seed 5), a one-tile flee toward a predator
(seed 505), water and food plans flipping between two edge tiles (909, 606). A plan of steps chosen once (target,
verb, done test, time limit), walked to with only quick checks on the way, and made again only on news, ends all
four without a patch for each. Spec: `documentation/specs/2026-12-06-plans-and-steps.md`.

Revised: the first WIP commit kept `NpcPlan.At` beside the steps and the fast path wrote `LastDecision` with no
`NeedDropped`, which broke `NoNeedIsStuck_AndEveryDroppedNeedSaysWhy`. The fast path now touches no decision, and
`At` is gone: tests read the head step's target (`TestKit.TargetOf`).

Revised: `LookedFrom` was `[JsonIgnore]`, so a reload looked about once more than an unbroken run
(`BusyCamp_SameWorld_HoweverStepped(reload: True)`, SeenMinute 432 against 428). It is saved now.

Revised: committing a plan at camp returned the walk, skipping its own `Pack` step (`NpcKitTests`). `Commit` now
returns the head step's act. The walk-home `TopUp` step missed the pile underfoot (the route leaves out where it
starts); it is included.

Revised: seed 5's loop survived the step model at first. Tracing the test for it showed why: the core rose from
Critical to Need on the walk to the woodpile, `Interrupt` read that as the goal met, and the new warmth plan sited
its fire at the woodpile. A plan whose stat eases but stays at Need now goes on at the lower priority with its steps.

Revised: far-edge explore paced in the "Nowhere" scenes (4 to 5 reversals in 600 minutes against a limit of 3).
Every reversal was the same shape: a hop ending on a dead-end edge tile, the only way on back through the tile just
left. An explore step is now done once its target is seen past (an edge no longer), the next hop keeps the last
one's heading where any edge lies ahead, and does not step back onto the tile just left (read from memory's
visit minutes) while any other way leads to an edge. "Done on new ground seen" in the spec became "done once the
target is seen past": every tile walked shows new ground.

Revised: the audit's removals are one commit with the step model, not one each: removing `Kept` or the `held`
tile without steps carrying the choice brings back the flipping, so no intermediate state plays the same. The
spec's "As built" section lists each one and what became of it. `ActsOn` stays (spec "Keep"): without it a worse
stat with no step ends the plan every decision.

Revised: the bench gained a decisions count (full decisions, distinct `LastDecision`s), to report decisions made.

Revised: the first bench after the step model lost seed 202 to thirst: the flee went on the head of the plan and
the step it fled stayed under it, so every plan walked back to the water a wolf stood beside. A flee now fails the
step it fled when that step's target is in reach too, and a water plan passes over a failed bank for the day. The
seed still dies there: wolves keep to every bank of the camp's water, and nothing moves camp away from them.

Revised: failing the fled bank only sent it to the next bank of the same shore. The cause was the planner's
`careless` at Critical, which let a tile in a predator's reach be a target. Jack's rule: no plan chooses such a
tile, at any priority; the per-tile skip is gone, and a flee whose next target is in reach just ends the plan. The
agent's own tile stays open (an unconscious caribou beside a wolf was refused rest, `CrippledVerbsTests`), and
`ACriticallyThirstyAnimal_DrinksPastTheWolf`, which pinned the old desperation, is dropped. A cornered agent
whose need is not where it stands now waits for the threat to move.

Revised: the final bench (alive 14, reversals 1092) has one new loop: seed 404 flips between a water plan and a
rest plan across two tiles in its last day, because water exactly `SearchTiles` away drops out of range one tile
on. Left open in the spec, not fixed here.

Revised (review): a gather or hunt worked out short of its forecast was marked failed and ended its plan: `Done()`
returned `FollowSteps()`, whose null with no step left read as "no act". The done and failed tests for a
worked-out step now sit in `FollowSteps`. The bench after it: alive 15, reversals 573; seed 404 lives.

Revised: the quick checks on the way were cut to danger, the time limit and a Critical stat over a plan below
Critical (Jack: one thing at a time; a Need waits for the step's end). A step's route is now stored when it sets
out and walked while open. Each saved little CPU on the NPC bench (76 to 67 to 65 min): its time is the herds',
85 to 140 animals stepped each minute, not the one NPC. The route is in the NPC's plan now so #808 inherits it.

Follow-ups: the animal port (#808), the cleanup of what the port retires (#809), architecture tests (#810).
