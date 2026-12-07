Last modified: 2026-12-07

# One mind for every agent

Spec written 2026-12-07 from a conversation with Jack after PR #836 (ticket #808) moved animals onto the
plan records and nothing else. It replaces the "Shared with animals" section of
`2026-12-06-plans-and-steps.md` and tickets #808 and #809.

## Intent

Jack's words, from the conversation:

> "we're trying to move the NPCs and the animals and all actors to use as much shared logic as possible.
> The pathfinding should be the same. The, general shape of their AI should be the same. It's just the
> kinds of plans that they would have and goals would be different for the most part."

> "they really should share everything that they can, and that really there isn't really any distinction
> between the actors besides just the things that they do."

> "they should have the same memory and they should have the same verbs. That was also something that I
> intended from the beginning"

> "why do we even have a file called herd mind anymore? I thought all of that's supposed to be gone, and
> these are supposed to use the shared logic. There's no herds even"

> "I expected the behavior to change for the better from this."

> "for the memory and other parts that differ use a shared interface that can have varied internal
> implementations to handle the simplified versions like the animals"

Read at full strength: a person and an animal are the same kind of thing. What differs is what their
bodies can do and what they want, never which code decides for them.

## End state

When this spec is built:

- **One mind.** Every agent the Sim decides for has the same mind type and goes through the same decide.
  `NpcMind` and `HerdMind` are gone. The player's mind differs only in that its choices come from input.
- **One loop:** perceive, rank goals, make a plan, run it, do the step's verb. Every agent takes the same
  path through it.
- **One memory interface.** Every agent perceives through `Memories` (a glance on arriving and on its
  clock), and what it takes in is written through one knowledge interface. Every mind and the planner
  read only that interface. Behind it are two implementations: a person's full `Memory`, and a simpler
  one that reads the slow world as it is and keeps only what moves, for an agent that knows the land.
  Which one an agent has comes from that property, set when the agent is made; no rule checks its kind.
  `Fauna.Sense`, `HerdMind.Sightings` and the animal's own sensing code are gone.
- **The same pattern wherever agents really do differ in detail:** one interface, several
  implementations, and contract tests that run against every implementation. A difference between
  agents lives in an implementation, never in a branch of a rule.
- **One set of verbs.** Every agent acts by choosing from `Verbs.At`, with its refusals and forecasts.
  What an agent is offered, and what is refused, comes from its body. `Graze`, `Feed`, `Watering` and the
  animal-only `Hunt` path are gone, folded into the shared verbs (eat, drink, hunt, butcher) with the
  body deciding what can be eaten and how.
- **One runner** in `Sim/Minds/` for every plan. It commits, walks the stored route (one rule), runs
  the quick checks, ticks off, fails, marks failed sources, keeps time limits and plans again only on
  news. The interrupt rules are the plans-and-steps spec's: only a Critical cuts into a lower plan,
  nothing cuts into a Critical plan, and a Need waits for the step's end. There is no "look again" timer,
  no `ReplanEveryDecision`, and no grazing without a plan.
- **One way of moving:** routes from `Trip.Routes`, walked by the runner. One function turns a tile into
  a direction. The one-tile pickers that search again on every step (`NearestRoute`/`TowardNearest`,
  `GrazeOn`'s first step, `FleeDirection`, `Following().Way`) are gone.
- **One flee:** the routed Flee detour, to the nearest tile out of every remembered threat's reach, for
  every agent. `GiveWay`'s one-tile step-aside is gone.
- **One following:** keeping with company is a step whose target is an agent. NPCs' `Follow` and
  animals' `Cohere` are one piece of code. Kin and people travelling together are the same company
  through `Opinion` and `Cohesion`.
- **One camp:** a den is an animal's camp. `HerdMind.Den` is gone.
- **Pursuits by goal, not by kind.** The planner for water, food, rest and warmth is written once. The
  sources each agent sees come from its body (what it can eat or drink, what it can make) and its
  memory. Hunting a person, scavenging a held kill and grazing are food sources with forecasts, not
  separate branches of an animal decide.
- **No kind checks in rules.** No rule asks `is PersonMind`, `is NpcMind` or `is HerdMind` (about a
  hundred such checks across 28 files today). A rule reads the property that makes the difference: the
  body, the diet, the company. The only places that ask whether an agent is the player are the ones
  that speak to the player (narration, the page).
- **Names say what things are.** No type, file, member or parameter calls a single animal a herd
  (`Agent herd` appears 33 times today). `Herd` keeps its glossary meaning: the animals of one species
  on one tile, derived.
- **The docs say it.** The glossary's Verb, Activity and Memory say "agent", not "person". The
  architecture doc's "Agent behaviour" row describes one mind. The decision records below are updated.

What still differs between agents: the body (diet, gut, teeth, carrying, hands, speed, senses), the
species' temperament and social structure, what each wants (its goals and their ranking come from its
body's stats), and whether a person or the Sim chooses.

## Problem

On main, the two minds share only the layer underneath them: `Planner.Choose`, `Trip.Routes`, the
priority ladder, the `WorldView` base and the kin helpers. Everything above that is two copies of the
same idea:

| | Person (`Npc.cs`) | Animal (`Fauna/`) |
|---|---|---|
| Plan record | `NpcPlan`, `Steps`, `Route`, `FailedSources` | `Plan` (stat, priority, `At`, `Route`, `PerMinute`) |
| Walking a route | `Route[IndexOf(Here)+1]` | pops `Route[0]`, plus four pickers that search again every step |
| Planning again | on news: interrupts, time limits, failed steps | a fixed interrupt list, a two-hour timer, no time limits, no failed sources |
| Flee | a routed detour to a safe tile | one tile per decision |
| Company | `Follow` | `Cohere` |
| Perception | `Memory` through `Memories.Watch` | `List<Sensed>` refreshed every 5 minutes |
| Acting | the offer menu (`Verbs.At`) | builds `Graze`, `Feed`, `Watering`, `Hunt` directly |

PR #836 met #808's criterion (an identical world fingerprint) by changing the records alone. Sharing the
runner changes behaviour by design, and the criterion forbade it. The stage that asked for "no change"
first was written into the plans-and-steps spec without Jack asking for it.

## Design

The loop, for every agent:

1. **Perceive.** `Memories.Watch` on arriving at a tile and on the glance clock, into the agent's
   `Memory`. Noticing stays the one model (decision 2026-11-29-one-noticing-model-for-every-agent).
2. **Rank.** `Priorities` over the body's stats. Holding the plan in force follows the interrupt rules
   above, with one copy.
3. **Plan.** The top goal's pursuit returns steps. Sources come from the body and the memory, and are
   weighed by `Planner.Choose` with the agent's cohesion and company.
4. **Run.** The shared runner. Detours (flee, making room) go on the head of the steps.
5. **Act.** On arrival, the step's verb is taken from `Verbs.At` as chosen. Its refusal is a failed step.

## Stages

These are the order of work, not stopping points. Each leaves the end state unreached where it says so,
and the next stage carries on from there. None has a "no behaviour change" gate except where its target
design really behaves the same (marked).

1. **Names** *(behaves the same)*: `HerdMind` → `AnimalMind` for now, `herd` → `animal` where it means one
   animal, the duplicate `MaxRouteMinutes` deleted, stale docs fixed. Leaves two mind types.
2. **The runner out of `Npc.cs`** *(behaves the same: NPCs only)*: commit, walking, quick checks, tick
   off, fail, failed sources, time limits and the core interrupts move to `Sim/Minds/`, with one
   tile-to-direction function. Leaves animals on their own loop.
3. **Animals on the runner:** steps, time limits, failed sources, the interrupt rules, and the
   world-facing interrupts (food sensed, the source gone or thinned, kin leaving, a threat on the way,
   the next step refused) as entries in one list the runner reads. The look-again timer,
   `ReplanEveryDecision` and grazing without a plan go. The one-tile pickers go, flee becomes the
   routed detour, and following becomes a step for both minds.
4. **One memory interface:** a write side is added to the knowledge interface, and animals perceive
   through `Memories` into the simpler implementation. `Fauna.Sense` and the animal's own sightings code
   go.
5. **One set of verbs:** animals act through `Verbs.At`. The animal-only activities fold into the
   shared verbs, with the body deciding. The kind checks in the verb rules go.
6. **One mind:** `NpcMind` and `AnimalMind` become one type with one decide. Pursuits are written once per
   goal, a den becomes a camp, and the remaining kind checks go.
7. **Architecture tests** (#810, widened): hold all of the above.

## Seams

- **The agent seam:** `Minds.Decide(world, agent)` → an activity, for any agent. This is where behaviour
  tests drive a person and an animal through the same situations.
- **The world seam:** stepping a `World`, for the benches and the cohesion gate.
- **Architecture tests** (`Sim.Tests/Architecture/`): one plan model, only the runner moves a plan on,
  no planner call while walking, no new plan without news, no mind-kind check in a rule, every agent
  acts through `Verbs.At`.

## Testing

- A behaviour test for each shared rule, run on a person and an animal: a Critical cuts in, nothing cuts
  into a Critical, a Need waits for the step's end, a failed source is passed over, a step past its time
  limit ends the plan, a flee walks several tiles to a tile out of reach, following walks to where the
  company went.
- Benches compared with main's numbers on the `baselines` branch, before and after each stage: the food
  chain bench, `GRAZE_MOVES`, the NPC bench, the cohesion gate, and CPU and allocation for a sim day. They
  are reported, not required to match. The bar is the experience the intent asks for: no species
  collapses or scatters, prey still form herds and packs still hold, and fewer reversals and less
  thrashing than main.
- Pre-existing tests that pin the old animal mind (its interrupts, sensing clock or activities) are
  rewritten as behaviour tests, not deleted.

## Out of scope

- Balance. Numbers that move are tuned afterwards as their own pass (principles-code, "Systems first").
- The player's input and the page, beyond the words the page shows for an animal's activity.

## Decisions this changes

- `2026-11-22-animals-read-the-slow-world-true`: its knowledge view as a parameter becomes the one
  knowledge interface, with a write side. Its line between the slow world and what moves stays, as the
  simpler implementation's rule. "Animals have no Memory" becomes "animals have the simpler
  implementation". It stays a property, not a kind, so an NPC native to the valley could have it too.
- `2026-11-21-npc-ai-uses-the-sims-public-interface`: holds for every agent, so it is renamed and widened.
- `2026-12-06-plans-commit-to-steps`: unchanged, and now true of every agent.

## Decided after review

**What an animal knows of the slow world.** One knowledge interface with implementations that differ inside
(Jack, 2026-12-07, quoted under Intent). This rejected the other two options: full memory per animal,
measured at tens of MB of save, and a single memory with a special case for animals.
