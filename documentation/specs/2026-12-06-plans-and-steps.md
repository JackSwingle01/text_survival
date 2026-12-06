Last modified: 2026-12-06

# Plans and steps

Spec for one plan model shared by NPCs and animals, written 2026-12-06 from a design conversation with
Jack about the pacing PR 797's NPC bench showed (reversals 2046 on main, 3116 on the PR). A dated record of
what was planned; the lasting terms are **Goal**, **Plan**, **Step**, **Target**, **Done test**,
**Time limit**, **Detour**, **Interrupt** and **Failed source** in `GLOSSARY.md`. Illustrated, with
today's NPC mind beside it, at https://claude.ai/artifact/BMwykjhYHZELB7wtrWWFjT.

## Problem

An NPC decides again after every activity, and a walk is one activity per tile. Each decision works out
its target again from the tile it stands on, so one step can flip the answer and send it back:

- `FireSite` is "here" when warmth is Critical, so the site moves with the NPC (seed 5: an hour and a half
  of pacing beside a lit fire, core 94.0 → 92.9 °F).
- `Flee` steps to the best neighbouring tile, even one nearer the predator (seed 505: about 600 steps between
  two tiles beside a predator that stayed for five days; dead of thirst on day 23.7, against day 59 on main).
- Water and food plans flip between two tiles for hours (seeds 909 and 606), most likely `Explore` going to
  the nearest edge tile other than here, which two edge tiles can do to each other.
- A source is kept only while it still checks out from here (`Kept`, `KeepSourceFactor`), and the plan's
  `At` is overwritten by each step's fresh choice.

One-tile walks are 59 to 72% of all decisions (seeds 5, 606, 909), and each runs the full priority ladder,
the fire forecast and a route search. The mind has grown patches against the flipping (see the audit
below). Animals already commit to a stored route and plan again only on named interrupts
(`Fauna.Needs`), but they use a separate plan type from NPCs.

## The design

Two levels, for every agent. A **plan** serves its **goal**, one stat at a priority; a **step** is one verb
at one target. Both have a done test and a time limit, and both end one of three ways: done, out of time,
or interrupted.

| Part | Plan | Step |
|---|---|---|
| Is about | Its goal: one stat at a priority, the top-ranked one with a step | One verb at one target |
| Holds | Its steps, head first | Target (a tile, or an agent followed), verb, what doing it needs (pool or resource, focus, kilos) |
| Done test | The goal met: the stat below that priority | A test of the state, not of what changed: arrived, carrying ≥ X, source spent, out of every predator's reach, new ground seen |
| Time limit | 2× its forecast, at least 60 min | 2× its forecast walk and work |
| Fails | Its time limit | Refused, nothing there, no way there, its time limit |
| Then | Plan again | Mark the failed source; plan again |
| Out of steps, goal not met | Makes the next trip's steps, same plan | — |

```mermaid
flowchart TD
    Make["Make the plan: steps from the mind's planner"] --> Walk
    Walk["Walk to the head step's target<br/>(quick checks each tile)"] -->|arrived| Do["Do the step's verb, as chosen"]
    Walk -->|predator in reach| Flee["Detour: flee to the nearest tile<br/>out of every predator's reach"]
    Flee --> Walk
    Do -->|done test passes| Tick["Tick off; next step"]
    Tick --> Walk
    Do -->|not yet| Do
    Do -->|no room| Room["Detour: make room"] --> Do
    Do -->|refused, nothing there, out of time| Fail["Mark the failed source"]
    Walk -->|no way there, a worse stat, Critical core, time limit| Make
    Fail --> Make
    Tick -->|out of steps, goal not met| Make
```

### Rules

- **Plan again only on news**: a failure, a refusal, a time limit, an interrupt, the goal met. Never because
  a step changed where the agent stands. This is what ends the loops.
- **Walking is not deciding.** On each tile only the quick checks run: a predator in reach, a body stat
  worse than the goal, a Critical core, the time limit. The full ladder runs when a plan is made.
- **On arrival the step's verb is done as chosen.** The exact activity (how much to pick up, how long to
  gather) is worked out from the world on arrival; the source is not chosen again.
- **A failed step ends the plan.** A fire cannot be lit with wood that was not there, so the rest of the
  checklist is not kept. What was gathered stays in the pack, and the next plan counts it.
- **A failed source** is marked with the minute, and the planner passes it over until the next day. Without
  the mark, the plan made next picks the same source and fails the same way.
- **Detours** go on the head of the steps and then hand back to the plan: a flee, and making room in the
  pack. Every other interrupt ends the plan. Short need detours (drink or eat from the pack, then resume)
  are left for later.
- **Leaving camp is part of the plan.** Packing the trip kit and taking water are the first steps of any
  plan that leaves camp, made with it; topping up from a pile on the way home is a pick-up step on the
  route. None of the three rewrites a chosen step any more.
- **The fire site is the warmth plan's Fire step.** The rule that chooses it (camp, or here when the body
  cannot make it back warm) runs only when the plan is made. The Fire step's verb is the fire's whole
  work: light, tend, rest beside it, until the goal is met.
- **Flee** is a detour to the nearest tile out of every remembered predator's reach, by routes that never
  come nearer one. With no such tile it takes no step and sees to itself where it stands.
- **Explore** walks to a far edge of explored ground, scored by the unseen ground visible from it against
  the walk there and back before dark, at most three hops, each done on arrival or on new ground seen. A
  tile stood on is not an edge.
- **Looking about is not deciding.** An agent glances on arriving at a tile and every 15 minutes, in the
  minute loop (`Memories.Watch`); a mind reads memory only.
- **Plans and steps are saved** with the mind (`documentation/save-format.md`).
- Left out: planning again for something better found on the way. What the agent sees still goes into
  memory and counts next time. Animals keep their own opportunistic interrupts (below).

## Shared with animals

One plan record and one way of carrying it out live in `Sim/Minds/`. Each mind supplies its own parts.

| Shared | Per mind |
|---|---|
| Plan and Step records, saved | Its goals and their ranking (already `Priorities`) |
| Walking to the target, the stored route, the quick checks | Its planner: goal → steps (`Fauna.PlanFor`; the NPC's fire, food and water pursuits) |
| Ticking off, failing, planning again, failed sources | Its verbs |
| Detours, time limits | Its interrupt list |

Today's animal plan (`Plan` in `Minds/Planner.cs`: stat, priority, `At`, `Route`, `PerMinute`) is a
one-step plan: target `At`, a verb from the stat (graze, feed, drink, rest), the route stored, the done
test implicit. Its interrupts (`Needs.Interrupt`: the source gone or thinned, a threat on the way, the next
step refused, food sensed, better food sensed, a packmate set out, kin leaving, time to look again) become
its interrupt list. Following kin (`Following`, `Cohere`) is a step whose target is an agent. `NpcPlan`
goes away.

Animals move over after NPCs, first with no change in what they do, proven by the world fingerprint; their
cleanup comes after that, measured on the food chain bench and the grazing moves report.

## Audit: special cases the design retires

Each special case that guards a choice is listed with the commit that added it, sorted into remove, fold in
or keep, and removed in its own commit. A removal that brings back the failure its commit described means
the plan logic is wrong, not the removal: fix the plan, do not restore the patch. The bench (reversals,
stuck, dropped, deaths) is read after each group. The list below is the first pass; the build completes it
from `git log -L` over every guard in `Npc.cs` and `Needs.cs`.

### Remove: patches against choosing again on every tile

| Special case | Where | Replaced by |
|---|---|---|
| `KeepSourceFactor` and the `held` tile | `Npc.Quickest` | The source is a step, chosen once |
| `Kept(stat)` | `WaterSource`, `GatherSite`, `ForWash` | Same |
| `NpcPlan.At`, overwritten each step | `Decide` | Targets live on steps |
| "Both trips end at camp ... no turning back and forth" | `ForWater` | The choice stays; its anti-flip reasoning goes |
| `ActsOn` in `Interrupt` (8bc4acb) | `Npc.Interrupt` | A worse stat with no step makes no plan, so it interrupts nothing |
| "A fire burns here in the dark" | `FireSite` (PR 797) | The site is the Fire step; the choosing rule is reviewed without it |
| Flee to the best neighbouring tile | `Npc.Flee` | The flee detour |
| Explore the nearest edge other than here | `Npc.Explore` | Far-edge explore |
| `Memories.Observe` | `Memory.cs` | Looking about in the minute loop; tests move to it |
| `BudgetFactor`, `MinBudgetMinutes` | `Npc` | Time limits, plan and step |

### Fold in: rewrites in `Chose` that stood in for a trip's start

| Special case | Becomes |
|---|---|
| `PackKit` (ebb6b0f) | The first steps of a plan leaving camp |
| `WaterForTrip` | The same |
| `TopUp` (c9f5660) | A pick-up step at a pile on the route home |
| `NeedDropped` on every decision | One event when a plan is chosen over a higher stat |

### Keep: the goal's own rules, which become done tests or interrupts

- `seeingTo` in `Priorities` (water back to 90%, core back to 97.8 °F), the food and water rules in
  `BodyWants`, warmth's `needHeld` (PR 797): when a goal is met.
- "The way to camp", the march's rules, a sharpen begun: interrupts and safety.
- `Planner.StayFactor`: the real cost of moving.

### Animals, for their own cleanup

- `PlanAgainEveryMinutes` ("time to look again" every two hours): a timer standing in for a time limit.
- `GrazeOn` ("a step where it pays, no plan kept"): grazing walks with no plan, the NPC's old problem in
  animal form.
- `World.ReplanEveryDecision`: kept only if `PlanBenchReport` is still wanted.

## Measures

Before and after, on the 20 NPC bench seeds for 60 days: alive, days lived, reversals, stuck, dropped,
nights without a flame, camp moves, kcal a day; and CPU time for the run and decisions made. PR 797's
branch is the baseline (reversals 3116; 23 min wall, 72 min CPU on 4 cores). The animal port is measured by
the world fingerprint (no difference) and then the food chain bench and grazing moves report.

## Open

- Exploring's score in detail: unseen tiles visible from the edge tile against the walk there and back.
- A multi-tile walk as one activity, if the quick checks per tile still cost too much once measured.
