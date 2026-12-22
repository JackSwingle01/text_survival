Last modified: 2026-12-22

# The decide loop's goals

Spec written 2026-12-13 from Jack's decisions on #975, the decide-loop map: the comments "Camp moves: Jack's decisions"
and "Jack's decisions (2026-12-13, later)", and the goal-model decisions handed to this spec the same day. It is the
target for the stages after phase 6 and the explore job. A dated record of what is planned; the lasting terms are in
`GLOSSARY.md`, and the choice that shapes the rest is the decision record "A job is a goal", amended on 2026-12-22 by
"A job comes before a person's own chores", which this spec now follows. The loop it builds on, the
detours, the plan in force and the ladder, is the review 2026-12-12 decide-special-cases, as built in phases 1 to 6.

## Status

Each stage is its own child issue of #975, built on its own branch off `975-goals` and merged back into it.
The stage that builds a section marks its row built with its merge commit, and in the same merge brings the ladder
section of `documentation/clean-room-architecture.md` and the GLOSSARY entries it touches up to what it built. Until
then those two describe the code as it is, and this spec is the only place the planned rule is written.

| Section | Issue | Status |
|---|---|---|
| [Every plan has at least one step](#every-plan-has-at-least-one-step) | #1035 | built in #1087 |
| [A job is a goal](#a-job-is-a-goal), with [the Want pick](#the-want-pick) and [two-line camp stores](#two-line-camp-stores) | #1036 | the Want pick: built in 693f81f6; two-line camp stores for water and food: built in 8121f85c; the rest built in #1096: goals as records, asked goals at Want with amounts through `AskableJobs`, stores as goals of their own read from the pile alone, the fuel store, the materials store when asked, the dusk report's progress |
| [The idle tier](#the-idle-tier) | #1037 | built in #1114: the night fire is kept by the night's sleep, through the rest planner; the wait is no plan |
| [Camp moves](#camp-moves), with [the radius removed](#the-radius-is-removed) | #1038 | the radius removed: built in bb749034; camp moves planned, blocked by #1037 |

The band's day count, #1039, is a fix of its own outside this spec and blocked by nothing.

## The decide loop as it will be

Solid: built on `975-decide-loop` today. Dashed: planned here.

```mermaid
flowchart TD
    Look["Look about"] --> Detour{"A detour fires?"}
    Detour -->|"flee, make room,<br/>stanch, in hand"| Push["Push its step on the head"]
    Push --> Work
    Detour -->|none| InForce{"A plan in force?"}
    InForce -->|"yes, and no interrupt"| Work
    InForce -->|"an interrupt: a worse priority,<br/>a job over an own Want,<br/>the time limit, the goal met,<br/>news on the look"| Critical
    InForce -->|no| Critical

    subgraph Ladder["The ladder ranks goals: records of what, for whom, how much and how"]
        Critical{"Critical:<br/>a goal with a step?"}
        Need{"Need:<br/>a goal with a step?"}
        Want{"Want:<br/>goals with a step?"}
        Idle{"Idle"}
        Critical -->|none| Need
        Need -->|none| Want
        Want -->|none| Idle
    end

    Asked["Asked: would you...?, the band's leader,<br/>come with me: a goal record"] -.->|"enters at Want,<br/>replacing one asked before"| Want
    Critical -->|"the first in the ladder's order"| Make
    Need -->|"the first in the ladder's order"| Make
    Want -.->|"the job asked; else the Want pick:<br/>random, weighted by goal"| Make
    Idle -->|night| Sleep["Sleep"]
    Idle -->|"day: an unweighted pick among wash,<br/>fix the kit, nap, talk, take off the fire,<br/>explore, a snack"| Make
    Idle -->|"day, none of those"| Wait["Wait, on no plan"]
    Sleep --> Make

    Make["Make the plan: at least one step;<br/>work where it stands is one step at Here"] --> Work["Walk to the head step,<br/>or do its verb there"]
    Work -->|done test passes| Tick{"Tick off the step"}
    Tick -->|"a detour step, or steps left"| Work
    Tick -->|"out of steps, goal not met"| Make
    Tick -->|"goal met: its satisfied line"| Critical
    Work -->|"refused, nothing there,<br/>no way, out of time"| Fail["Mark the failed source"]
    Fail --> Critical

    classDef planned stroke-dasharray: 5 5
    class Asked planned
```

The goals the ladder will rank, in its order for the ties at Critical and Need. At Want the order no longer decides: the
Want pick does.

```mermaid
flowchart LR
    Health["Health"] --> Warmth["Warmth"] --> Water["Water"] --> Rest["Rest"] --> Food["Food"] --> Company["Company"]
    Company --> Dirty["Dirty:<br/>never above Want"]
    Dirty --> Store["A store:<br/>water, food, fuel or materials,<br/>for a camp, up to a line"]
    Store --> Make["Make:<br/>a recipe made"] --> Explore["Explore:<br/>N new tiles"]
    Explore --> Upkeep["Upkeep:<br/>a dull blade sharpened"] --> Camp["Camp:<br/>a leader's move,<br/>never above Want"]

    classDef planned stroke-dasharray: 5 5
    class Store,Make,Explore,Upkeep,Camp planned
```

## Every plan has at least one step

**Rule.** A plan is made with its steps, and every plan has at least one. Work done where the agent stands, such as
sleeping, warming at the fire, drinking from the pile, a hunt from camp or a wash, is a one-step plan whose step is at
`Here`. No plan is stepless, so every plan in force is worked by `PlanRunner.WorkSteps` and reads the detours and
interrupts at its step, as a walked plan does.

**Why.** A plan worked in hand never read its at-the-step detours, so `JobInHand`'s dusk close never ran: 51 of 96 job
reports in 4-day explore runs said "still at it when night fell".

**Touch points.**
- `Deciding.Commit` in `Deciding/Steps.cs`: its early return for an answer with no steps goes. Every planner's answer
  either carries its steps or becomes one step at `Here`.
- The planners that answer with a bare activity today: `InHand` in `Deciding/Steps.cs`, rest's `SleepHere` and
  `RestHere`, warmth's `LightOrTend`, `MeltHere`, `EatToHand`, `WashHere`, the kit's sharpening, and `NothingWanted`
  with `LieUpOrWait` in `Deciding/Gathering.cs`.
- `StepVerb` in `Minds/Plan.cs`: a verb for each kind of work done in place that has none yet, or one verb that carries
  its activity. The builder chooses and logs it.
- `PlanRunner.Adopt` and `PlanRunner.Commit`: a plan with no steps is never adopted.

**Acceptance.**
- An architecture test in `Sim.Tests/Architecture/` holds that every plan the runner adopts has at least one step, run
  over people and animals.
- A sleep, a warm-up at the fire and a hunt from camp each run as a one-step plan whose detours and interrupts are read
  at its step: a test for each through `Minds.Decide`.
- The explore job's dusk close runs from a plan worked in hand: the band run's "still at it when night fell" count,
  measured before and after on the same seeds, falls from 51 of 96.
- The NPC bench, `FOOD_BENCH` and `ANIMAL_DECIDES`, before and after, show no die-off beyond the seed spread.

## A job is a goal

**Rule.** A goal is a small record, not an enum: **what** it is for, **for whom**, **how much** and, optionally,
**how**.
- **What:** a stat, a store, a recipe, ground to explore or a person.
- **For whom:** whose camp or store the work goes to, the drop-off. The person's own, unless another asked it.
- **How much:** its satisfied line, where the goal is met.
- **How:** a method limit, such as hunting only.

A body's stat is a goal with only its what. Asking someone to do work gives them a goal: it sits on their ladder at
Want, comes before the person's own Wants in [the Want pick](#the-want-pick), ends a plan for one of them, and is met at
its satisfied line like any goal. Nothing ends it at dusk; an unfinished goal carries on the next day. A person holds one asked goal at a time, and
asking again replaces it. Its takings go to the asker's camp, and the person's own camp stays where it was.

| Asked | The goal | Met when | With no amount asked |
|---|---|---|---|
| Fetch water | the water store at the asker's camp | it holds the amount | the store full |
| Forage food | the food store at the asker's camp | it holds the amount | the store full |
| Forage fuel | the fuel store at the asker's camp: warmth's fuel | it holds the amount | fuel for 3 nights |
| Forage material | a materials store at the asker's camp | it holds N kg | see Open |
| Hunt | the food store, how: hunting only | the kills asked are home | one kill |
| Explore | explore | N new tiles seen, or no frontier within a day's reach | 30 tiles |
| Build or process | make: the recipe | the recipe made | made once |
| Come along | company with the asker | never: it lasts until the asker lets them go | until let go |

**What goes.** `Goal.Job`, `JobKind` and the `Job` record; most of `Deciding/TheJob.cs`: `JobPriority`, the job's
clause in `Outranked` and in `Priorities.Displaces`, `JobInHand` and the dusk close, `NoteTheJob`; and `Band.Dawn`
handing out jobs afresh each dawn. What `TheJob.cs` holds that a goal still needs moves to that goal's planner: the
explore leg to explore's, fetching water to the water store's, trapping, building and processing to make's, the
drop-off as the goal's for whom.

**The dusk report** becomes a progress report on each asked goal: "2 of 5 kg of fibre", "18 of 30 new tiles", with what
explore found as it reads today.

**Touch points.**
- `Minds/Goals.cs`, `Minds/GoalPriorities.cs`, `Minds/Plan.cs`: `Goal` becomes the record, its kinds an enum within it.
  `Plan.Goal` holds the record, so the save changes: follow `documentation/save-format.md` and regenerate the fixture.
- `Minds/Job.cs`, `Minds/Deciding/TheJob.cs`, `Mind.Job` and `Mind.OnTheJob`: the asked goal on the mind instead.
- `Minds/Proposals.cs`: "would you...?" makes the goal record; its refusals, opinion, its own Critical and knowing
  how, are unchanged. `Minds/Travelling.cs`: come along is company with the asker.
- `Minds/Band.cs`, `Minds/BandDay.cs`, `Sim/Text/BandWords.cs`: the leader asks at dawn; the dusk report reads progress.
- `JobHeld` and `JobClosed` in `Core/Sim.cs`, and `Sim/Text/Narration.cs`: what the player hears of an asked goal.
- `Web/Host/BandHost.cs`, `Web/Host/Dto.cs`, the band and tile menus in `rebuild/Web`, and the CLI: asking takes an
  amount where the goal has one, the default filled in, by `documentation/ui-rules.md`.
- `Priorities.Ladder`: the goal kinds in the order above.

**Acceptance.**
- `Goal.Job`, `JobKind` and the `Job` record are gone, and no rule reads a job.
- For each row of the table, a test through `Minds.Decide` asks the goal, sees it planned through the Want pick, and sees
  it met at its satisfied line, with the takings at the asker's camp.
- An asked goal unmet at dusk is still held the next morning, and the dusk report gives its progress.
- Asking again replaces the asked goal.
- An asked goal never outranks a Need of the person's own, and yields to one at the step: a test.
- An asked goal ends a plan for the person's own Want, and never one for a Need: a test each.
- The NPC bench against `baselines`, and the band run's per-day takings before and after on the same seeds.

## The Want pick

**Rule.** With no plan in force and nothing at Critical or Need with a step, the ladder takes the asked goal, when it has
a step. With none, it picks among the person's own Wants that have a
step at random, weighted by a fixed weight per goal kind: 1 is normal, 2 twice as likely, 0.5 half as likely. Food and
water weigh above 1; every other kind weighs 1. A plan in force holds: no Want of the person's own displaces a Want
plan, and only a worse priority or an asked goal interrupts it. An asked goal whose only step is the walk back to its
drop-off, where it may only wait, interrupts nothing unless it has just been asked. The draw is from the agent's own stream, `world.Rng` with the
agent's id, so a seed replays the same.

**Touch points.**
- `Deciding.Choose` in `Deciding/Deciding.cs`: Critical and Need in the ladder's order as today; at Want, draw, plan the
  drawn goal, and if its planner has no step draw again from the rest. Each planner runs at most once a decide.
- The weights: one table beside `Priorities.Ladder`, read by goal kind and never by species.
- The Kit goal's "first at every Want" goes: it is Upkeep at weight 0.5.

**Acceptance.**
- Over many draws on a fixed state, each Want is picked in proportion to its weight, and an asked goal with a step every
  time: tests.
- A Want plan in force is not displaced by another Want of the person's own, and is by a Need and by an asked goal: tests.
- The same seed decides the same: the CLI replay of a seed twice.
- The NPC bench: washes and Dirty against `baselines`, where today food's Want crowds out Dirty.

## Two-line camp stores

**Rule.** A camp store is a Want once it falls below half of its top-up line, and once a plan is seeing to it, it is
held to full: the top-up line. The stores are water, food and fuel, and materials when asked. Each counts what is on the
camp's pile, not the pack, so a stocking trip's Want holds until its haul is unloaded, as food's does today.

**Touch points.**
- `Deciding.OrStockWanted`, `StockShort`, `CampShort` and `StockWanted` in `Deciding/Ranking.cs`: the camp's water and
  food stocks leave the water and food stats and become store goals; a stat's goal is the body's alone.
- `Npc.WaterStockL` and `Npc.FoodStockKcal`: the top-up lines. Fuel's is warmth's spare hours, `Priorities.SpareFireHours`,
  read as a store.
- The seeing-to hysteresis that `Priorities` already takes for the stats, for the stores.

**Acceptance.**
- A store at 60% of its line is not wanted; at 40% it is a Want; a plan seeing to it holds until the pile is at the
  line: a test for each store.
- Water reads the pile alone, as food does: a water haul's Want lasts until it is unloaded.
- The NPC bench's washes and fat against `baselines`.

## The idle tier

**Rule.** A fourth tier below Want, read only when no Want has a step.
- **At night** it sleeps, and nothing else: night is out of the agent's active hours, `Fauna.ActiveNow`.
- **By day** it picks at random, unweighted, among those of these that apply:
  - wash, if Dirty is over 5%;
  - fix the kit: `PackKit` with no trip, putting down what is not in the kit and picking up what is; unloading the pack
    onto the camp's pile is part of this step;
  - nap, if over 5% tired;
  - talk, if company is over 5% short and someone is here to talk to;
  - take finished things off the fire or a processor: cooked food, dried meat, melted water. A snow melt is finished
    once water is no longer wanted;
  - explore an unexplored tile: one leg to the nearest frontier, `Frontier.Next`;
  - eat a snack, if food is on this tile, at any hunger: one meal of 500 kcal. This is what puts on fat.
- **Else** it waits.

Each pick is a one-step plan at Here, or at the frontier tile, with no priority, so any goal rising to Want interrupts
it as a worse priority. A body gets only those its verbs offer it: a caribou has no kit, no fire and no one to talk to.

**Names.** The goal now called Kit, sharpening a dull blade, is renamed **Upkeep**. **Kit** then means only the
carried load: what `PackKit` packs for a trip.

**What goes.** `NothingWanted`, `KeepCampGoing`, `LieUpOrWait`, `EatenHere`, `WashBeforeIdling`, `StopMelting` and the
idle `Unload`s in `Deciding/Gathering.cs`. Lighting and tending the night's fire is warmth's own goal, not idling.

**Touch points.** `Deciding/Gathering.cs`, `Deciding/Kit.cs` for `PackKit` with no trip and the Upkeep rename,
`Deciding/Rest.cs` for the nap and sleep, `Minds/Talking.cs`, `Minds/Frontier.cs`, `Deciding/Cooking.cs` for what is
finished, `Minds.Stage` if the idle tier is reported as its own stage, and the dev views that name the stage.

**Acceptance.**
- At night with nothing wanted, an agent sleeps: a test for a person and an animal.
- By day, each idle item is picked when it alone applies, and each applies only past its line: a test for each.
- Over many draws with several applying, each is picked about equally: a test.
- With none applying, it waits.
- The NPC bench: fat at the end, washes and Dirty against `baselines`; `FOOD_BENCH`, `GRAZE_MOVES` and
  `ANIMAL_DECIDES` before and after, for the animals' snacks and naps.

## The radius is removed

**Rule.** A planner, a route and a way home read all the agent remembers. Hands no longer plan only within 10 tiles of
where they stand or of their camp.

**Touch points.** `AgentView.InRange` and `SearchTiles` in `Deciding/View.cs`, `WorldView.InRange` in `Minds/Planner.cs`,
its readers in `Planner.cs`, `PlanRunner.cs` and `TheJob.cs`'s `WayHomeStandingAt`.

**Acceptance.**
- An explorer plans its way home from a tile more than 10 tiles from camp: a test.
- `ThirtyPopulatedDays_StayCheap` and the NPC bench's decides, before and after: route searches over all of memory cost
  what they cost, and the stage reports it.

The radius goes with camp moves because it is what kept a person near camp: without it, [camp moves](#camp-moves) are
what bring the camp to where the work is.

## Camp moves

**Rule.** A **Camp** goal, ranked by the ladder like any other and never above Want, held only by a leader: someone
with no leader, `LeadersCamp` finding none. Followers take their leader's camp as today.
- **When:** a trip-length trigger. The Camp goal is a Want once the round trip of the plan to keep a core store topped
  up, food, water or fuel, runs past a set length. Plans already forecast their minutes, so the trigger reads that
  forecast and measures nothing new. Materials and every other gathering never trigger it. The line is tunable, about
  4 hours, and is measured at 3, 4 and 6.
- **Where:** run once, when the trigger fires. Each remembered candidate site is scored by its upkeep: for each core
  store, the day's demand divided by one trip's carry, times the round trip to the best remembered source plus the
  gathering time. Memory only. It moves to the best, if that beats the camp it has.
- **The move:** pack what it can carry from the pile by the kit step, walk, make camp. The rest of the pile stays, and
  is remembered like any pile.
- **A dusk camp** makes *a* camp, a fire and a bed for the night, without moving *the* camp. Only the Camp goal moves a
  person's camp; the march and a follower's leader still set theirs.

**Touch points.**
- `Deciding/Warmth.cs`: making camp here for tonight sets no `Mind.Camp`; `LeadersCamp` names who is a leader.
- A new planner for the Camp goal, beside the others in `Minds/Deciding/`, with the upkeep score.
- The store planners from [two-line camp stores](#two-line-camp-stores): their plan's forecast minutes feed the trigger.
- `Priorities.Ladder` and the weights table: Camp, never above Want, weight 1.

**Acceptance.**
- A leader whose food, water or fuel round trip runs past the line gets a Camp Want, picks the site with the best
  upkeep from memory, packs, walks and makes camp there; its followers follow: a test.
- A materials trip past the line, and a follower's trip, never raise it: tests.
- Caught out at dusk, a person makes a fire and a bed and keeps its camp: a test.
- The NPC bench at lines of 3, 4 and 6 hours: the number of camp moves, the farthest camp from the start camp, and alive
  at day 60, against `baselines`.

## Readings this spec makes

Where Jack's decisions leave a detail, the spec reads it as follows. Each is the builder's to keep unless Jack says
otherwise on #975.
- The march of the settling pass stays a goal of its own with its own priority rule; it is not an asked goal.
- Trap is a food store goal, how: snares.
- Food and water weigh 2 in the Want pick.
- One asked goal at a time, as one job is today.
- The camp's own water and food stocks are store goals, and the fuel store is the fire's spare hours beyond tonight;
  warmth keeps the core and tonight's fire.
- Water's store reads the pile alone, as food's does.
- Come along is never met: it pulls from when the asker moves off until the follower is beside them, and lasts until they
  are let go.
- An animal's snack is the person's 500 kcal scaled by its weight.

## Open

- The default amount when a materials store is asked with none.

## Parked

- Talking shares memories and opinions: #1033.
- Stomach fill.
