Last modified: 2026-12-06

# NPC plans and steps

Spec for the NPC mind's plan, written 2026-12-06 from a design conversation with Jack about the pacing PR
797's NPC bench showed (reversals 2046 on main, 3116 on the PR). A dated record of what was planned; the
lasting terms are **Goal**, **Plan**, **Step**, **Target**, **Done test**, **Time limit**, **Detour**, **Interrupt**
and **Failed source** in `GLOSSARY.md`. Illustrated, with today's mind beside it, at
https://claude.ai/artifact/BMwykjhYHZELB7wtrWWFjT.

## Problem

An NPC decides again after every activity, and a walk is one activity per tile. Each decision re-derives
its target from the tile it stands on (`FireSite` is "here" at Critical; `Flee` takes the best neighbour;
`Explore` the nearest edge other than here; a source is kept only while it still checks out from here), so
one step can flip the answer and send it back. Traced on PR 797's branch, four loops make most of the
reversals: the fire site moving with the NPC (seed 5), fleeing toward a predator when hemmed in (seed 505,
dead of thirst), and water and food plans flipping between two tiles (seeds 909, 606), likely exploring
between two edge tiles. One-tile walks are 59 to 72% of all decisions.

## The design

Two levels. A **plan** is about its **goal**, one stat at a priority; a **step** is about one place and one verb. Both
have a done test and a time limit, and both end one of three ways: done, out of time, or interrupted.

| Part | Plan | Step |
|---|---|---|
| Goal | One stat at a priority | (the plan's) |
| What it does | Holds the checklist | One verb at one target |
| Holds | Its steps, head first | Target (tile or agent), verb, what doing it needs |
| Done test | The goal met: the stat below that priority | A state test: arrived, carrying ≥ X, source spent, out of reach, new ground seen |
| Time limit | 2× its forecast, at least 60 min | 2× its forecast walk and work |
| Fails | Its time limit | Refused, nothing there, no way there, its time limit |
| Then | Plan again | Failed source marked, plan again |

```mermaid
flowchart TD
    Make["Make the plan: steps from the planner"] --> Walk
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
    Tick -->|out of steps, plan not done| Make
```

- **Plan again only on news**: a failure, a refusal, a time limit, an interrupt, the plan done. Never
  because a step changed where it stands. This is what ends the loops.
- **Walking is not deciding.** On each tile only the quick checks run: a predator in reach, a body stat
  worse than the plan's goal, a Critical core, the time limit, standing at camp or a pile (where the
  trip kit and topping up are decided).
- **A failed step ends the plan.** A fire cannot be lit with wood that was not there, so the rest of the
  checklist is not kept. A failed source is marked so the next plan passes it over for a while.
- **The fire site is the warmth plan's last step.** The rule that chooses it (camp, or here when the body
  cannot make it back warm) runs only when the plan is made.
- **Flee** is a detour to the nearest tile out of every remembered predator's reach, by routes that never
  come nearer one. With no such tile it takes no step and sees to itself where it stands.
- **Explore** walks to a far edge of explored ground, scored by the unseen ground visible from it against
  the walk, a few hops at most, each done on arrival or on new ground seen. A tile stood on is not an edge.
- **Looking about** moves out of deciding: an NPC glances on arriving at a tile and every 15 minutes, in
  the minute loop (`Memories.Watch`), and its mind reads memory only.
- **The steps are saved** with the mind.

## Out of scope

- Re-planning for something better found on the way. What it sees still goes into memory for next time.
- A multi-tile walk as one activity: the quick checks make each tile cheap; the activity model is shared
  with the player.
- Short need detours (drink or eat from the pack) that resume the plan: for now a worse stat ends it.

## Open

- The time limit factor: 2× (here) or today's 1.5×.
- How long a failed source is passed over: until the next day, or until it is seen changed.
- Exploring's score and hop count.
