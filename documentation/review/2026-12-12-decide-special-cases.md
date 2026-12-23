Last modified: 2026-12-13

# The decide loop's special cases

A research pass over how an agent the Sim chooses for picks what to do, against the system Jack designed:
stats ranked by priority, the top goal gets a plan, the plan's steps are walked and done, interrupts end
it, and flee is the one thing allowed to break in. Nothing here is applied: the target diagram, the
renames, the glossary edits and the homes in the catalogue are proposals for Jack to accept or turn down.
Line numbers are main at `3e02e8e`. The duty, which Jack has decided to rename the job, is on the branch
`claude/happy-ritchie-16tbcj`, not on main; its lines are that branch's.

## How the decide runs today

`Minds.Decide` in `rebuild/Sim/Minds/Minds.cs:13` tries four stages in order and takes the first answer:

1. **Flee**, `Deciding.Flee`: a threat in reach, or a held kill to keep off, pushes a `Flee` step on the
   head of the steps.
2. **KeepWith**, `Deciding.KeepWith` over `Keeping.Follow` and `PlanRunner.Follow`: company setting out, or
   company to rejoin, ends the plan and pushes a `Follow` step.
3. **OnTheWay**, `Deciding.WalkOn` over `PlanRunner.OnTheWay`: the plan in force walks on toward its head
   step. This is the plan loop, not a separate system: walking is not deciding.
4. **Pursue**, `Deciding.Pursue` over `Deciding.Decide`: about ten hard-coded branches, then the plan in
   force is worked at its step, then the ladder makes a new plan, then idling.

The plan in force is therefore carried by two stages: OnTheWay walks it, and Pursue's `FollowSteps` does
its step on arrival. Every branch Pursue tries before `FollowSteps` runs between steps even while a plan
is in force, so each of them acts as an unnamed interrupt. That is the main way the system leaks.

## Detours, goals and interrupts

The glossary defines a detour as "a step pushed on the head of a plan by something that comes up on the
way, after which the plan carries on: a flee, making room in the pack". The code has no detour mechanism.
Flee is a pushed `StepVerb.Flee` step, `PlanRunner.Flee` at `PlanRunner.cs:181`, kept by `ClearPlan` and
`Adopt`. Making room is an inline return, `Deciding.MakeRoom` at `Gathering.cs:255`, that stands in for the
step's work for one activity: no step is pushed. A `Follow` step is pushed at the head like a detour but
clears the plan first with `CompanySetOut`, so by the glossary it is not one.

### A proposed rule

Three kinds of thing may change what an agent does, and every special case is one of them:

- **A goal** is anything that needs a plan: a target chosen from memory, a route, more than one step, a
  time limit. Only the ladder chooses goals. If it competes with the body's stats for the agent's day, it
  is a goal on the ladder, ranked by a priority read from the agent's state.
- **An interrupt** is news that ends the plan in force, after which the ladder chooses again: a worse
  priority it can act on, the time limit, the goal met, a step failed, news the mind reads on its look.
  An interrupt chooses nothing itself.
- **A detour** breaks into a plan without ending it. It qualifies only when all of these hold: a fact on
  the way triggers it, not a priority; it is short and local, done here or a few tiles off; it needs no
  planning, so its target falls out of the fact that triggered it; it serves the plan in force or keeps the
  agent alive to carry it on; and once its done test passes the plan resumes with the same steps.

Anything that fails one of these tests is not a detour. Something that needs its target chosen from memory
is a goal; something after which the plan is not resumed is an interrupt followed by the ladder.

### One detour mechanism

In the runner, beside `Commit` and `FollowSteps`:

- `IStepper.Detours`, a list like `IStepper.Interrupts`: each entry has a name, a trigger read off the
  state, a step builder and whether it is read on the walk, at the step, or both.
- `PlanRunner.Detour` reads the list in order before the head step is walked or worked. The first that
  fires pushes its step on the head, tagged as a detour so `ClearPlan`, `Adopt` and `Commit` keep it, which
  today only `StepVerb.Flee` gets.
- A detour step's done test is the detour's own; when it passes it is ticked off and the head is the plan's
  step again. A detour that cannot be done is dropped, as `GiveUpFlight` drops a flee today, and the plan
  goes on or fails on its own rules.
- `Minds.Decide` then has two stages: work the steps in force, detours first; else let the ladder choose.

Flee is the first entry, read before everything. Making room is the second, read at a source step.
Stanching a Critical bleed from the pack is a candidate third, discussed under D3 below.

## Animals are in scope

Jack: animals use the same goals, plans, steps, interrupts and detours as people, and later jobs too, such
as a dog given a job by a person. Nothing in the target is for people only; where an entry fires only for
animals today, its home is the same as it would be for a person. The first step is its own PR: animals
decide on plans, stops and interrupts rather than a one-minute clock, covering C19, C20, C21 and C22. An
animal's job waits on the job as a ladder goal, C11, and on a way to set one that is not a person's
proposal.

## Target diagram

The plan loop as Jack designed it, with flee a detour rather than an exception, company and the job as
goals on the ladder:

```mermaid
flowchart TD
    Look["Look about"] --> Detour{"A detour fires?"}
    Detour -->|flee: a threat in reach| Flee["Push a flee step:<br/>the nearest tile out of every threat's reach"]
    Detour -->|make room: the pack is full at a source| Room["Push a make-room step:<br/>put down what the plan does not want"]
    Flee --> Work
    Room --> Work
    Detour -->|none| InForce{"A plan in force?"}
    InForce -->|yes| Interrupt{"An interrupt?"}
    Interrupt -->|no| Work["Walk to the head step's target,<br/>or do its verb there"]
    Interrupt -->|"a worse priority, the time limit,<br/>the goal met, news on the look"| Ladder
    InForce -->|no| Ladder["The ladder: rank the goals,<br/>take the top one with a step"]
    Ladder --> Make["Make the plan:<br/>its steps from that goal's planner"]
    Make --> Work
    Work -->|done test passes| Tick["Tick off the step"]
    Tick -->|a detour step| Work
    Tick -->|plan steps left| Work
    Tick -->|out of steps, goal not met| Make
    Tick -->|goal met| Ladder
    Work -->|refused, nothing there, no way, out of time| Fail["Mark the failed source"]
    Fail --> Ladder
```

The ladder it chooses from:

```mermaid
flowchart LR
    Rank["Rank every goal by its priority:<br/>Critical, then Need, then Want"] --> Ties["Ties in the ladder's order"]
    Ties --> Health["Health"] --> Warmth["Warmth"] --> Water["Water"] --> Rest["Rest"] --> Food["Food"]
    Food --> Company["Company:<br/>its priority read from cohesion<br/>and how far its company is"]
    Company --> Job["The job:<br/>never above Need"]
    Job --> Dirty["Dirty:<br/>never above Want"]
```

The module map's agent node, `NPC priority ladder and herd minds` in `documentation/clean-room-architecture.md`,
would read `Minds.Decide for every agent the Sim chooses for`, with `the ladder chooses the goal, detours
break in` beneath it. The stale caption over the plan diagram, "NPCs use it today and animals are to
follow", is wrong since #880: every agent the Sim chooses for runs it.

Where the target puts company and the job is a proposal, not something the code shows. Today company
outranks every Need without a plan in force, below Critical; the job outranks every Want and holds for any
Need. Ranking company after food at the same priority is the simplest reading of "a goal like any other";
Jack may want it above food, or its Need reserved for company leaving.

### Where today's code differs from the target

Each line names the code and the catalogue entry that covers it.

- **Company is a stage, not a goal.** `Deciding/Keeping.cs:10`, `PlanRunner.cs:231`, stage `KeepWith` in
  `Minds.cs:20`. Catalogue C1.
- **The job is a branch before the ladder.** `Deciding/Serving.cs:17` on the branch, called from
  `Deciding.cs` after `March`. Catalogue C11.
- **Flee has a second entry and a second trigger.** `Deciding.cs:190` flees after a new Need plan starts
  with a `Wait`; `Scavenging.cs:24` flees from a held kill. Catalogue C14, C17.
- **There is no detour mechanism.** `PlanRunner.cs:29` and `:36` keep only `StepVerb.Flee`; making room is
  an inline return, `Gathering.cs:255`. Catalogue C29, C30.
- **The plan in force is carried by two stages.** `Steps.cs:65` walks it, `Deciding.cs:172` works it at
  the step, and nine branches run between them. Catalogue C2, C12.
- **Branches choose before the ladder.** `Deciding.cs:149` to `:171`. Catalogue C4 to C12.
- **Plans with no goal.** Walks of their own from `ComingFor.cs:78` and `Scavenging.cs:10`, and idling,
  `Deciding.cs:211`. Catalogue C16.
- **The walk reads its own exceptions.** `Steps.cs:67` skips the walk on the march and when a pack would
  come for someone. Catalogue C2, C10, C12.
- **Stops outside the decide.** `Core/Sim.cs:592` and `:593` stop a person's activity for a predator in
  sight or company setting out; `Minds.cs:25` cuts an animal's activities to one minute instead.
  Catalogue C19, C20, C21.
- **Clock gates choose when news is read.** `Keeping.cs:23`, `Scavenging.cs:15`, `ComingFor.cs:16`,
  `Steps.cs:190`. Catalogue C22.

## Renames

Names that make the loop hard to read. Proposals only; none applied.

| Today | Where | Proposed | Why |
|---|---|---|---|
| `Minds.Stage { Flee, KeepWith, OnTheWay, Pursue }` | `Minds.cs:28` | `{ Detour, InForce, Ladder }` once C1 lands; until then `{ Flee, Company, InForce, Ladder }` | Names what each stage does. `OnTheWay` reads as a place, `Pursue` as one goal's planner. |
| `Deciding.WalkOn`, `Deciding.OnTheWay`, `PlanRunner.OnTheWay` | `Deciding.cs:141`, `Steps.cs:65`, `PlanRunner.cs:103` | `GoOn` | It goes on with the plan in force. Three names for one thing today. |
| `Deciding.Pursue()` and `Deciding.Pursue(stat, priority)` | `Deciding.cs:143`, `Steps.cs:252` | `Ladder()` and `PlanFor(stat, priority)` | One name for the stage and for each goal's planner. |
| `Deciding.Decide` | `Deciding.cs:146` | `Choose` | Shares its name with `Minds.Decide`, which calls it through a different name. |
| `FollowSteps` | `PlanRunner.cs:122`, `Steps.cs:73` | `WorkSteps` | "Follow" also names keeping with company and `StepVerb.Follow`. |
| `KeepWith`, `Keeping.Follow`, `PlanRunner.Follow`, `StopFollowing` | `Deciding.cs:134`, `Keeping.cs:10`, `PlanRunner.cs:231`, `:222` | `KeepWithCompany`, one name through all four | Follow, keep with and company name one thing. |
| `KinLeaving`, `CompanySetOut`, `CompanySettingOut`, `Company.SettingOut`, `Npc.StopsForCompany` | `Steps.cs:170`, `PlanRunner.cs:60`, `Core/Sim.cs:197`, `Company.cs:19`, `Npc.cs:44` | "company leaving", one name | Five names for one fact; it becomes Company rising to Need under C1. |
| `KinNear`, `KinLookEveryMinutes` | `March.cs:37`, `Keeping.cs:5` | `CompanyNear`, gone under C22 | The glossary's word is company; kin is the animal case of it. |
| `Keep()`, `KeepCamp`, `KeepOff`, `KeptCamp`, `Keeping.cs`, `PlanStep.Keep` | `Gathering.cs:315`, `:321`, `Scavenging.cs:24`, `Warmth.cs:65` | `NothingWanted()`, `KeepCampGoing`, `ShunHeldKill`, `LeadersCamp`, `Company.cs` partial, `PlanStep.Keeps` | Six meanings of keep in one class. |
| `Idling()` beside `Idle()` | `Deciding.cs:211`, `Gathering.cs:337` | `NoPlan()` and `LieUpOrWait()` | Two near-identical names, one calls the other. |
| `WalkOfItsOwn`, "a walk of its own" | `ComingFor.cs:78`, `PlanRunner.cs:60` | `WalkWithNoGoal`, then gone under C16 | Says what is wrong with it: steps with no goal. |
| `ActsOn` | `Steps.cs:211` | `HasAStepFor` | What it tests. |
| `Duty`, `Serve`, `Serving`, `Mind.Serving`, `OnDuty`, `DutyHeld`, `DutyClosed` | `Serving.cs` on the branch | `Job`, `WorkTheJob`, `Mind.OnTheJob`, `OnTheJob`, `JobHeld`, `JobClosed` | Decided by Jack. The glossary lists "job" under _Avoid_ for Project, Transformation and Activity; those lines change with it. |
| `Stat` for ladder entries | `Priorities.cs:4` | Keep `Stat` for the body's; the ladder ranks goals | Company and the job are not kept up by a body. |
| `FlightView` | `Flight.cs:15` | `ThreatsToRunFrom` | Says what it holds. |
| `StopReason.Interrupted` | `Core/Sim.cs:195` | `StopReason.Stopped` | An activity stopped is not a plan interrupted; the glossary's interrupt is the plan's. |

## Glossary edits

Proposals only, per the glossary's own entry rule: each concept here exists today and carries a rule of
its own.

- **Priority**: "within a priority the stats rank health, then warmth, then water, then rest, then food" is
  a copy of `Priorities.Ladder` and has gone stale: Dirty ranks last. Proposed: "Priority decides first;
  within a priority, stats rank in the ladder's order, `Priorities.Ladder`."
- **Stat**: "An NPC also ranks two" is stale since one mind decides for every agent. Proposed: "A mind
  also ranks two".
- **Detour**: making room is not a pushed step today. Proposed: "A step pushed on the head of a plan by a
  fact on the way, after which the plan carries on. Today only a flee is one." The rule under "A proposed
  rule" above replaces this once the mechanism is built.
- **Interrupt**: its list is a copy of the runner's and has gone stale: no "Critical core" interrupt exists,
  and one it travels with setting out stops an activity rather than ending a plan. Proposed: "News that ends
  a plan before its done test: the runner's own, in `PlanRunner.Interrupt`, and the mind's, in
  `IStepper.Interrupts`. The agent plans again."
- **Stop**, new: "An activity ended before its minutes by a rule read each minute, in `Sim.Step` and the
  scheduler; the mind then decides again. Not an interrupt, which ends a plan." _Avoid_: interrupt for this.
- **Plan**: add "The plan in force is the one not yet ended; walking it is not deciding."
- **Walk of its own**: no entry; one is not proposed, since C16 would remove the concept. If it stays,
  "Steps followed with no plan, until done or a plan replaces them."
- **Ladder**: no entry; the word is used in Goal and in code. Proposed: "The order the mind's goals rank in
  within a priority, `Priorities.Ladder`." _Avoid_: hierarchy.
- **Job**: no entry until the branch lands; then one, with the _Avoid_ lines above changed.
- **Company**: defined inside Opinion and Cohesion; no separate entry is needed until it is a goal.

## Catalogue

Each entry: where, what it does, why it seems to exist, who it fires for, and its proposed home. "Changes
behaviour" names how to check it: test classes in `rebuild/Sim.Tests`, and reports from AGENTS.md "Verify
steps". The tests named are the ones that pin each rule today.

### The four stages

**C1. KeepWith stage.** `Minds.cs:20`, `Deciding.cs:134`, `Keeping.cs:10`, `PlanRunner.cs:231`. Below
Critical and with no Need plan held, an agent that keeps with company follows one setting out from its tile,
or alone goes to the nearest it sees. It clears the plan with `CompanySetOut` and pushes a `Follow` step. Its
`held` rule has its own exceptions: an agreement holds through a Need until a plan is made, hunger alone
sends it to company first, a meal or a hunt is never broken. Why: #835 brought people's travelling together
onto the herds' `Cohere`; #851 made both one `PlanRunner.Follow`; #880 put it in the one stage order.
Fires for: herd animals with cohesion and people travelling together. Home: **a goal on the ladder**,
Company, its priority read from the species' cohesion and the distance to company; leaving company becomes
the worse-priority interrupt. Not a detour: it needs a target that moves and it ends the plan. Changes
behaviour: yes, by design. Check `TravellingTests`, `PackTests`, `IndividualsTests`, `AnimalPlanTests`;
`GRAZE_MOVES`, `FOOD_BENCH`, the cohesion gate's lines from `baselines`, `NPC_BENCH`.

**C2. OnTheWay stage.** `Minds.cs:21`, `Steps.cs:65`, `PlanRunner.cs:103`. The plan in force walks on toward
its head step; it is passed over on the march, when a pack would come for someone, and when a Critical
appears over a lower plan. Why: #807's "walking is not deciding". Fires for every agent. Home: **the plan
loop**; rename it, and move its three exceptions to where they belong: the march to C10, come-for-people to
C12, and Critical-over to the one interrupt check read on the walk too. Changes behaviour: no for the
rename; the exceptions move with their entries. Check `OneMindArchitectureTests`, `NpcPlanTests`; the
world fingerprint for the rename.

**C3. Flee stage.** `Deciding.cs:127`, `Flight.cs:6`, `PlanRunner.cs:181`. The one approved exception.
Already one step type; its entries are many: a threat in the view, C14, C17, `Minds.Run` after a fight,
`Fauna.Escaped`. Home: **the first detour**. Changes behaviour: no.

### Pursue's branches, in order

**C4. Stanch from the pack at Critical health.** `Deciding.cs:149`, `Health.cs:45`. Before the interrupt
check, a Critical bleed is dressed from what is carried. Why: #347 put health on the ladder. Fires for:
anyone with a pack. Home: **a detour** fits: a fact on the spot, no planning, here, and the plan carries on.
The ladder is the wrong home only in that it would end the plan in force for one activity. Changes
behaviour: slightly, the order against the interrupt. Check `NpcHealthTests`.

**C5. A sharpen begun goes on.** `Deciding.cs:159`, `Gathering.cs:295`. Hands with a sharpen project hold
to it before any Need. Why: #285, a sharpen is one long piece of work. Fires for people. Home: **a step of a
goal**: sharpening as a Want goal for kit kept up, its project the plan in force. Not a detour, since nothing
on the way triggers it. Changes behaviour: a Need would now interrupt it. Check `BladeWearTests`,
`RepairTests`.

**C6. In hand first.** `Deciding.cs:160`, `Steps.cs:240`. For every stat at Need or above, in rank order,
whatever is met on the spot is taken first: a fire's warmth here, water here, food carried, a remedy. A
lower Need met in hand beats a higher Need that needs a trip, recorded as "met first from what is in hand".
Why: since the first NPC ladder, 557c2a32. #835's review relies on it so a meal or a drink is never broken
by company. Fires for: people, and health for anyone. Home: split. For the top goal, **a planner rule**: in
hand is that goal's nearest source, a zero-walk step. For a lower Need, **a detour**: a drink or a bite in
hand on the way is short, local, unplanned, and the plan resumes. Wrong home: the ladder, which would end
the plan for a mouthful. Changes behaviour: little. Check `NpcNeedTests`, `NpcPlanTests`, `NpcKitTests`;
`NPC_BENCH`.

**C7. Ask first.** `Deciding.cs:162`, `Asking.cs:6`. At Need for water or food with no plan, a person asks
someone beside it, and waits while the player may answer. Why: #866. Fires for people. Home: **a source in
the water and food planners**, an Ask step at the tile of one who would give, priced by what it saves. Not
a detour: it is chosen against other sources. Changes behaviour: some, since a near spring could beat
asking. Check `PersonAskTests`, `ProposalTests`.

**C8. Sharpen a dull blade.** `Deciding.cs:163`, `Gathering.cs:298`. Nothing at Need: a blade at half
condition is sharpened. Why: #285. Fires for people. Home: the same **Want goal** as C5. Changes behaviour:
its rank against other Wants. Check `BladeWearTests`.

**C9. Make camp.** `Deciding.cs:165`, `Warmth.cs:76`. Nothing at Need, no camp, or the camp out of reach
before a cold night: make one here. Why: #797, camp is made on purpose. Fires for people. Home: **a step of
the warmth plan for tonight**: the warmth Want already reads the fire short of tonight; making camp is that
plan's first step when camp is out of reach. Not a detour: it moves where the agent lives. Changes
behaviour: when it fires against other Wants. Check `CampTests`; `NPC_BENCH` for camp moves.

**C10. The march.** `Deciding.cs:166`, `March.cs:14`, guards in `Steps.cs:67`, `Keeping.cs:17`,
`Deciding.cs:121`. In the settling pass a marcher walks the pass route by day unless a stat but food is at
Need; kin ahead pull it on past all but Critical; once on the pass nothing stops it. It clears the plan each
step with `MarchingOn`. Why: #733. Fires for settling-pass marchers only. Home: **the job**, the band's job
while the pass runs, with its own priority rule: Need by day, Critical when kin are ahead, and "hunger is
marched through" as food ranking under it. Changes behaviour: the settled valley. Check `SettlingTests`,
`SettlingReplayRecorder`.

**C11. The duty, to be the job.** On the branch: `Deciding.cs` after `March`, `Serving.cs:17`. While nothing
of its own is at Need, a person works the day's duty: walks to it, works it, brings its takings home, back by
dusk. It clears the plan every activity and walks with `WalkTo`, not steps, so it chooses again on every
tile, the flipping #807 ended. Why: #967, the band prototype. Fires for people given a duty. Home: **a goal
on the ladder** below own needs, its steps from a job planner, its "closed" the goal met. Changes behaviour:
yes. Check `BandHostTests`, and a walk test like `OneMindArchitectureTests`' for a job.

**C12. Come for people.** `Deciding.cs:171`, `ComingFor.cs:11`, guard `WouldComeForSomeone` in
`Steps.cs:67`. A hungry pack hunts a person on its tile; hungrier, it stalks one it senses on a 30 or 5
minute clock, as a walk with no plan. Weighed before the food plan in force. Why: d92ca49f, #86; on the
planner since #84. Fires for pack predators. Home: **the food planner**, people as quarry at the hunger the
rule reads, the stalk a Hunt step; a person sensed on the way is the existing "better food sensed" interrupt.
Not a detour: it chooses a target. Changes behaviour: yes. Check `PredatorEngagementTests`, `PackTests`,
`AnimalTests`; `NPC_BENCH` for who kills whom, `FOOD_BENCH`.

**C13. The plan in force, worked at its step.** `Deciding.cs:172` to `:177`. When the walk stage has passed,
the plan's steps are worked, a wait in force idles, or the plan's goal is planned again. Why: #851 and #880.
Home: **the plan loop**, one stage with C2. Changes behaviour: yes, because C4 to C12 would stop running
between steps; each must find its home first. Check `NpcPlanTests`, `AnimalPlanTests`, the fast suite;
`NPC_BENCH` reversals.

**C14. Flee again after a Need plan that starts with a wait.** `Deciding.cs:187` to `:190`, `Flight.cs:15`.
At Need an agent holds its ground against a threat it outruns; once its Need found nothing and the plan is a
wait, it flees after all. The flee stage ran before the plan existed, so a second call reads the new plan.
Why: #880's review, a hungry caribou stood beside a person. Fires for animals. Home: **the flee detour**'s
trigger, read after the plan is made, or with the hold-ground rule read off the plan's priority before
deciding. Holding ground is not a detour itself: it is the threat test. Changes behaviour: little. Check
`CombatFlightTests`, `AnimalTests`.

**C15. Disperse.** `Deciding.cs:179`, `Food.cs:262`. A big hungry pack's highest-id wolf parts from it when
hunting alone would pay more. It writes opinion, a side effect inside the decide. Why: #880 kept the old
animal rule. Fires for pack hunters. Home: **the Company goal's rule**: whether company is worth keeping is
company's own weighing. Changes behaviour: little. Check `PackTests`; `FOOD_BENCH`.

**C16. Idling.** `Deciding.cs:207`, `:211`, `Scavenging.cs:10`, `Gathering.cs:315`, `:337`. With no plan:
carrion for scavengers on a 10-minute look, a walk with no plan, eating what lies here at Want, keeping camp
going through the night, washing before sleep, else lying up. Why: grew from #266 and the animal minds
merged in #880. Fires for every agent. Home: split. Carrion is **a source in the food planner** at Want and
above. Eating what lies here, the camp's stock and the night fire are **Wants on the ladder** already. Lying
up and sleep are rest. What is left is the agent's state with no goal: idle. Walks with no plan go.
Changes behaviour: yes. Check `FoodTests`, `KillChainTests`, `NpcStockTests`, `NpcWashTests`; `FOOD_BENCH`.

**C17. Keep off a held kill.** `Deciding.cs:131`, `Scavenging.cs:24`. A scavenger not starving at a kill a
predator holds waits if it flies, else runs. Why: #880, from the scavenger mind. Fires for scavengers. Home:
**the flee detour's threat test**: the holder is a threat to a scavenger not yet starving. Changes
behaviour: little. Check `FoodTests`, `KillChainTests`.

**C18. Settle.** `Deciding.cs:117`. Before deciding, the camp moves with the march or to the camp of the
person it thinks best of; on the branch, never while on a duty. It chooses no activity. Home: stays, or moves
to `Opinion` and the march. Low priority.

### Outside the decide

**C19. An animal decides every minute.** `Minds.cs:25`. Any activity an animal chooses but a walk lasts one
minute, because the scheduler does not stop an animal for a predator in sight. Why: #880; stopping animals
broke `ForecastTests.Routes_ForAnAnimal`. Fires for animals. Home: **deleted**, once C20's stop reads the
same rule for every agent; then an animal commits to its activity as a person does. Changes behaviour and
cost: yes. Check `AnimalBudgetTests`, `AnimalTests.ThirtyPopulatedDays_StayCheap`, `ForecastTests`;
`FOOD_BENCH`, the cohesion gate.

**C20. A predator in sight stops an activity.** `Core/Sim.cs:122`, `:592`. A person's activity stops when a
predator comes into sight or nearer; the mind then decides. Why: 88643fa1, MVP 2. Fires for people,
the player too. Home: **a stop rule that hands back to the detour check**: the stop is how a long activity
gives control back; whether to run is flee's own test. Changes behaviour: none for people. Check
`PredatorEngagementTests`.

**C21. Company setting out stops an activity.** `Core/Sim.cs:593`, `Npc.cs:44`. One it travels with leaving
its tile stops a person's activity, asleep or not, unless it is walking or on a Need plan. Why: #835. Fires
for people travelling together. Home: with C1, **company rising to Need** read each minute: a worse priority
it can act on. Changes behaviour: little. Check `TravellingTests`.

**C22. Clock gates.** `Keeping.cs:23` kin look every 10 minutes; `Scavenging.cs:15` carrion every 10;
`ComingFor.cs:16` stalk every 30 or 5; `Steps.cs:190` the mind's news read only after a glance,
`Memories.GlanceMinutes`; `Core/Sim.cs:570` opinion and agreements every 10. Each decides when news is
read by the minute's number, not by what the agent noticed. Why: cost, from the animal minds, #81, #86,
#851. Fires for animals mostly. Home: **news arrives on the look**: what the agent notices on its look feeds
the interrupts, with no clock in the decide. Another agent is replacing the animal clock gates; this list is
for the overlap, not a second ticket. Check `GRAZE_MOVES`, `FOOD_BENCH`, `AnimalBudgetTests`.

**C23. A predator waits instead of stepping onto people.** `Steps.cs:77`, `:84`. Crossing onto a tile with
people a predator would not come at, it waits a minute instead. Why: 67fe38d7, fire deterrence. Fires for
predators. Home: **the route rule**: the view avoids the tile, as `PlanRunner.Along` already reads. Changes
behaviour: little. Check `FireDeterrenceTests`.

**C24. Asleep where it dropped, and a refused choice.** `Core/Sim.cs` `Scheduler.Plan`. A body asleep sleeps
a minute without its mind; a refused activity waits a minute. Body rules, not choices. Home: stays.

**C25. Packmates drawn into a hunt.** `Animals/Fauna/Fauna.cs:554`. The hunters are the lead and those of its
side with food due and no fear, whatever their own plan. Fires for pack hunters. Home: **the Company goal**
or the food plan's Hunt step for each packmate. Flagged, not ranked high.

### Already in the system

**C26. The mind's own interrupts.** `Steps.cs:175`: the way to camp cold, company leaving, better food
sensed, a packmate set out, a threat on the way. These are interrupts as designed. Company leaving moves to
C1; the rest stay.

**C27. `only` after company leaves.** `Deciding.cs:156`, `:214`. After the company-leaving interrupt, the
planner weighs only where company went. Home: the Company goal under C1.

**C28. Wait in force.** `Deciding.cs:175`, `Food.cs:111`. A Need with nowhere to look waits on a `Wait` step
and idles meanwhile. A step of the goal's plan; stays.

### Detours that are not built

**C29. Make room.** `Gathering.cs:245` to `:259`, `Kit.cs:87`. A full pack at a source puts down what the
plan does not want, inline as the step's work. Home: **a detour**, the second entry; the glossary already
calls it one. Changes behaviour: none if the put-down is the same. Check `NpcKitTests`, `NpcStockTests`.

**C30. The follow step.** `PlanRunner.cs:250`, `:268`. Pushed at the head like a detour but ends the plan.
Home: **not a detour**: it needs a moving target and the plan does not resume. It becomes a step of the
Company goal's plan under C1.

## Ranking

Ordered by how much each muddies the system against what it costs to fold in. Cost and muddiness are low,
medium or high.

| Rank | Entry | Muddies | Cost | Home | Changes behaviour |
|---|---|---|---|---|---|
| 1 | C13 plan worked in Pursue, and C2 its walk | High | Low, once its blockers land | The plan loop | Only through C4 to C12 |
| 2 | C11 the duty | High | Low | Ladder goal below own needs | Yes |
| 3 | C14 second flee | Medium | Low | Flee detour's trigger | Little |
| 4 | C17 keep off a held kill | Medium | Low | Flee detour's threat test | Little |
| 5 | C4 stanch at Critical | Medium | Low | Detour | Slightly |
| 6 | C29 make room | Low | Low | Detour | None |
| 7 | C1 KeepWith, with C21, C27, C30 | High | High | Company goal | Yes |
| 8 | C12 come for people | High | Medium | Food planner, existing interrupt | Yes |
| 9 | C6 in hand first | High | Medium | Planner rule and detour | Little |
| 10 | C16 idling and walks with no goal | High | High | Food planner, Wants, rest | Yes |
| 11 | C19 animals decide every minute, with C20 | Medium | High | One stop rule | Yes, and cost |
| 12 | C22 clock gates | Medium | Medium, shared with the other agent | News on the look | Yes |
| 13 | C10 the march | Medium | Medium | The job | Settling only |
| 14 | C7 ask first | Medium | Medium | Water and food planners | Some |
| 15 | C9 make camp | Low | Medium | Warmth plan's first step | Some |
| 16 | C5 and C8 sharpening | Low | Medium | A Want goal for kit | Some |
| 17 | C15 disperse | Low | Low | Company goal | Little |
| 18 | C23 a predator held off | Low | Low | Route rule | Little |
| 19 | C25 packmates drawn into a hunt | Low | Medium | Company or food | Some |
| 20 | C18 settle, C24 body rules | Low | None | Stay | No |

C13 heads the table because it is why the rest matter: each branch above it in `Deciding.Decide` runs
between steps of a plan in force, so each is an interrupt nobody named. Folding C13 into the plan loop is
the last step, not the first: it needs every branch above it given a home, or a branch that should break
into a plan stops doing so. A sensible order is C11 and the detours first, C4, C14, C17 and C29, cheap and
close to unchanged behaviour; then the goals, C1, C12 and C16, each judged on the benches as the one-mind
decision allows; then C13 and C2 as one stage.

## Jack's calls on company

Keep it light. The main purpose is that people and animals seek out their own kind at regular
intervals, as a goal on the ladder rather than a stage ahead of it.

- **A stat.** Company is a level that drains while apart, at a rate set by cohesion, and fills fast: about
  an hour on a tile with company fills it from empty. A caribou alone reaches Need in minutes, a person
  after a day or two; a body with no cohesion never does.
- **A Want well below full.** Topping it up never crowds out the other needs: the Want starts around half
  and is never held to full.
- **Talk.** A new verb between two people on a tile fills both in about 15 minutes. Whether it also moves
  opinion is open.
- **What it costs.** Low company makes sleep lighter: rest restores less per hour and the sleeper wakes more
  often. It reaches the player through Rest, and a line says why: slept badly, alone. Nothing else; being
  alone already costs what the other systems make it cost, such as no one awake to see a predator coming
  and predators picking off a lone body.
- **What it replaces.** The KeepWith stage, disperse, the company-setting-out stop, `only` after company
  leaves, the follow pseudo-detour and the kin clock: C1, C15, C21, C27, C30 and part of C22. Travelling
  together is an agreed companion leaving draining the level to Need on the spot.
