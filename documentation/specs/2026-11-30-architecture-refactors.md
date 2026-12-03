Last modified: 2026-11-30

# Architecture refactors from the audit

Spec for issue #61, part of the map #49. Written 2026-11-30 from the grilling with Jack. This is a dated
record of what was planned. The lasting terms are in `GLOSSARY.md` (condition, occupied, light). The
lasting decisions are in the decision records: "Conditions are derived, never stored" (amended here),
"No special cases", "NPC AI uses only the simulation's public interface", "No lazy catch-up unless it is
necessary".

It starts from `documentation/rebuild/2026-11-21-architecture-audit.md`, re-checked against main at
`880179e`. Since the audit, main has fixed: Shelter builds through Make; Npc reads the shared forecasts
for core temperature, fire and walks; frostbite is an injury with no treatment floor; the diary and
provenance comments are gone; fires step every minute; NpcMind's copy of the sightings is gone; Ground no
longer writes the save while planning. None of that is repeated here.

## Problem Statement

The rebuild's code still contradicts decisions Jack has already made, and a reader can't tell which is
the plan of record.

- **Nothing is ever in the way.** A carcass with wolves feeding on it, a pool under the snow, a cache
  the player can't open: the code that would refuse these exists, but every gate is switched off in play.
  Only tests switch them on. So the player and the NPCs walk up to a pack's kill and butcher it, and the
  predators-and-items work has nothing to stand on.
- **Tags are a second vocabulary nobody reads.** Twenty tags are worked out for every location feature,
  and three are read. The decision that conditions replace tags was made on 2026-11-21 and isn't in the
  code. Fire clears a pack off a kill by fiat (carry a torch and it isn't occupied), a special case the
  "no special cases" decision forbids, when fire deterrence already exists as a general mechanic.
- **Night is a cliff at the same hour all year.** Work is allowed from 05:00 to 21:00 in midwinter and
  midsummer alike, though the season already knows sunrise is 08:00 in winter. Dusk is a switch, not a
  dimming, and a blizzard at noon is as bright to work in as a clear day.
- **NPCs don't run the player's code.** They choose by hand-built activities rather than from the verbs
  the player is offered, and they read their own copy of the priority ladder. The debug panel shows an
  NPC's priorities from the player's ladder, so it can disagree with what the NPC does.
- **Fight moves are offered outside the verbs.** The page and the animals' combat mind each list the
  moves themselves.
- **An activity is written out in 12 to 15 places**, its stop reasons are strings, and Sim switches on the
  activity in four places. Adding one is error-prone.
- **Module boundaries still track old files.** Population (births, world placement) sits inside the
  animal mind's partials; Sight sits inside Memory; three fire burn-time estimators remain, one with no
  callers; ten one-line wrappers widen Ground's interface.
- **The content catalog reads as a plan.** Its 19 "replaced by tag" entries point at an affordance table
  that will never be built, and Jack never reviewed its entries.

## Solution

The world gets in the way, light follows the sun, and everyone acts through the same verbs.

- **Conditions.** What a verb sees about a location feature is read at the moment it's tried, from the
  thing's effects, its place and the minds near it, never stored. Four blocking conditions exist, on for
  everyone, all the time:
  - **Buried**: under snow deeper than where it sits (pools and shelters, the things with a height).
    Cleared by digging, or by the snow melting.
  - **Frozen in**: a carcass or meat frozen to the ground. It arrives with the Frozen effect (#434).
    Cleared by breaking it free, or by a thaw.
  - **Occupied**: predators attending it: not afraid, not fleeing, not in a fight. Your kin never occupy
    it, and nothing occupies your own fire, pile, shelter or cache (a kill you made can still be taken).
    Cleared by an encounter with the occupants, by waiting until they leave, or by fire raising their
    fear until they stop attending.
  - **Shut**: a cache whose listed abilities don't include yours. Cleared by opening it.
  Modifying conditions (wet tinder lights worse, frozen meat butchers slower) arrive with the item
  effects tickets (#413). Tags, the torch's special case, and reaching into the next tile go.
- **Light.** Light is a level from full dark to full day. It follows the sun's height for the season and
  the cloud cover, and rises and falls smoothly through about an hour of dusk and dawn; a flame raises it
  where it burns. Dim light makes work slower and riskier. Only dark, with no flame, refuses it. Winter
  work light runs roughly 07:00 to 17:00, summer roughly 03:00 to 21:00.
- **One set of verbs.** Fight moves are offered by the verbs like any other activity, and the page and
  the animals' combat mind choose from them. NPCs choose from the verbs too, one plan at a time.
- **Priorities read the body.** How urgent food, water, warmth and rest are is a reading of the body
  alone. What the pack holds decides how a need is met, not how urgent it is. Players and NPCs share one
  ladder.
- **One declaration per activity**, stop reasons as a closed set, and modules that match concepts.

## User Stories

### Conditions

1. As a player, I want a carcass with wolves feeding on it to be refused to me, so that a pack's kill is
   theirs until I deal with them.
2. As a player, I want the refusal to name who holds it, so that I know what is in my way. Its words say
   occupied, never guarded, as the glossary asks.
3. As a player, I want to clear an occupied carcass by confronting the pack, so that taking a kill is a
   fight, with its own risk.
4. As a player, I want to clear it by waiting until the pack has eaten and gone, so that patience is a
   way through.
5. As a player, I want a torch or a fire to drive the pack off by frightening it, so that fire works as
   it does everywhere else, not by a special rule.
6. As a player, I want a pack that is frightened, fleeing or fighting not to hold its kill, so that the
   moment to take it is when they are busy or scared.
7. As a player, I want my own fire, pile, shelter or cache never to count as occupied against me, so that
   a wolf can't lock me out of my camp by standing in it.
8. As a player, I want a kill I made to be takeable by a pack, so that a pack can still steal my kill.
9. As a player, I want a pool under deep snow to be refused until I dig, so that winter hides water and
   forage.
10. As a player, I want the snow melting to clear a buried pool without me doing anything, so that the
    world changing clears the condition, not a special action.
11. As a player, I want digging to need a digging tool or the ability to dig, and the refusal to say what
    is missing, so that I know what to fetch.
12. As a player, I want a cache I can't open to be refused as shut, so that caches keep out who they are
    built against.
13. As a player, I want frozen-in meat to be refused until I break it free or it thaws, once things can
    freeze, so that a winter carcass costs work.
14. As a player, I want each feature's conditions listed on its menu, so that I can see what is in my way
    before I try.
15. As a player, I want features on other tiles not to be offered, so that I act on what is where I stand.
16. As an NPC, I want the same refusals as the player, so that I can't butcher a pack's kill the player
    couldn't.
17. As an NPC, I want the refusal to carry what's missing, so that my planner can fetch a tool or wait.
18. As a predator, I want to keep holding my kill while I attend it, so that defending a kill and
    occupying it are the same rule.
19. As a developer, I want conditions computed in one module, so that buried, occupied and shut mean the
    same to every verb.
20. As a developer, I want nothing to store a condition, so that a condition can never disagree with the
    world it's read from.
21. As a developer, I want effects never to read conditions, so that the layers run one way: effects,
    then conditions, then verbs.
22. As a developer, I want a test for each blocking condition that the world change clears it, so that no
    condition ever becomes a dead end.
23. As a developer, I want the tag vocabulary gone and kept out, so that nobody builds on it again.

### Light

24. As a player, I want the working day to shorten in winter and lengthen in summer, so that the season
    is a pressure on what I can get done.
25. As a player, I want dusk to dim gradually, so that I can choose to push on in poor light at a cost.
26. As a player, I want work in dim light to take longer and go wrong more often, so that light is a
    trade-off, not a switch.
27. As a player, I want work refused only in the dark with no flame, so that I am never stopped while I
    can still see.
28. As a player, I want a fire or a carried torch to light my work, so that a flame extends the day.
29. As a player, I want heavy cloud or a snowstorm to darken the day, so that weather is felt in what I
    can do.
30. As a player, I want the page's daylight to follow the same light, so that what I see matches what I
    can do.
31. As an NPC, I want my plans to read the same light, so that I come home before dark when the player
    would have to.
32. As an animal, I want my active hours to read the same light, so that a winter wolf's dusk is at real
    dusk.
33. As a developer, I want one light level read by everything, so that night has one definition.

### Verbs and NPCs

34. As a player, I want fight moves offered with the same refusals, odds and costs as every other verb,
    so that a fight reads like the rest of the game.
35. As an animal in a fight, I want to choose from the same offered moves, so that I can't make a move
    the rules refuse.
36. As a developer, I want the page and the combat mind to list moves from one place, so that a new move
    appears everywhere at once.
37. As an NPC, I want to choose among the verbs the player is offered, plus trip goals, so that I do what
    the game lets anyone do.
38. As a developer, I want each NPC plan moved to the verbs in its own change, checked against the NPC
    bench, so that a regression can be pinned to one plan.
39. As a developer, I want a test that the NPC builds no activity itself, once every plan is moved, so that
    the rule holds after.

### Priorities

40. As a player, I want hunger to read as a need whether or not I carry food, so that the bar says what my
    body says.
41. As a player, I want thirst to read from my body alone, so that the water bar doesn't change because I
    picked up a waterskin.
42. As an NPC, I want my priorities to come from the same ladder as the player's, so that we are urgent
    about the same things.
43. As an NPC, I want my planner to choose the cheapest way to meet a need, eating from my pack first, so
    that carrying food still matters.
44. As an NPC, I want my trip to decide what water to take, so that I don't set out dry now that thirst
    no longer counts what I carry.
45. As a developer, I want the debug panel to show the priorities an NPC actually decides on, so that I can
    trust it.

### Consolidation

46. As a developer, I want stop reasons to be a closed set, so that the compiler catches a misspelt one.
47. As a developer, I want each activity declared once, with every facet in one place, so that adding an
    activity touches one place.
48. As a developer, I want Sim to dispatch through the declarations, with no switch on the activity, so
    that nothing is forgotten when an activity is added.
49. As a developer, I want population (births, renewal, world placement) outside the animal mind, so that
    the mind's files hold only how an animal decides.
50. As a developer, I want mammoth ivory on the species row, so that a species' yield is content.
51. As a developer, I want Sight in its own module, so that what an agent sees is apart from what it
    remembers.
52. As a developer, I want one fire burn-time estimate, so that a remembered fire and a forecast fire burn
    the same.
53. As a developer, I want Ground's one-line wrappers gone, so that its interface is what it does.
54. As a reader, I want the content catalog marked as not authoritative, with each entry checked against
    what is built, so that nobody builds from an unreviewed list.

## Implementation Decisions

### Conditions

- A new **Conditions** module computes the blocking conditions of a location feature for an agent. It is
  the only place a blocking condition is decided. Refusals and the verbs call it; neither reads snow
  depth, occupants, the Frozen effect or a cache's listed abilities themselves.
- Its interface returns each condition with whether it blocks, its reason in words, and, where fetching
  something would clear it, what is missing (the existing refusal `Missing` data). The verbs already show
  conditions on each feature's menu; they read this module instead of the access gate.
- The **Tag** enum and its computation go. The rules inside them move to where their facts live:
  - occupancy (who attends a feature, the afraid level, kin, and the fire, pile, shelter or cache an
    agent made, never its kill) moves to the animal mind, which already reads attending for defending a kill and for joining a hunt;
  - buried-ness reads Ground's snow against a feature's placement height;
  - gear capabilities stay with the gear, out of the tags file.
- The **access gate switch** goes: no wired flag, no per-world gate field, no gate overloads. Every
  blocking condition is on in play and in tests.
- **The torch special case goes.** Fire clears occupants only through predator fear (fire deterrence
  in boldness). A predator above the afraid level stops attending, so it stops occupying.
- **Occupied has no verb of its own.** It clears through an encounter with the occupant (the verb that
  opens one is the existing hunt), by waiting, or by fire. The encounter is the confrontation, so the
  occupant doesn't bar a fight's moves against itself, as today.
- **Reaching into the next tile goes**, and with it Across water. Every feature is acted on from its own
  tile.
- **Frozen in** is built when the Frozen effect exists, blocked by #434. Until then, three conditions.
- **Buried** applies only to what has a placement height (pools, shelters). Snow burying piles,
  carcasses and bodies is a separate future issue.
- **Shut** is the existing cache check, which is always on today; it becomes a condition like the rest.
- The decision record "Conditions are derived, never stored" is amended: Occupied clears through the
  encounter, not Contest; and it states the layering. **Effects** are stored state on bodies and things,
  stepped every minute. **Conditions** are read from effects, place and nearby minds, never stored.
  **Verbs and refusals** read conditions and never re-derive them. The clean-room architecture's
  "Where things go" gains a row for a condition.

### Light

- A new interface on Weather returns the **light** at a tile and minute, from 0 (full dark) to 1 (full
  day). It reads:
  - the sun's height for the season, with a smooth ramp over about an hour either side of sunrise and
    sunset;
  - cloud cover from the weather, darkening it;
  - flames: a fire on the tile or a torch carried there raises it.
- Work reads light as a **modifying condition**: below full light, work is slower and a craft's chance of
  going wrong rises, smoothly. Below a dark threshold with no flame, work is refused. Numbers are set in
  the build and checked with the balance report.
- The fixed work hours and the yes-or-no night and daytime checks go. Work, NPC plans, animal active
  hours and the page's daylight read the light level.
- Animals' dawn and dusk windows (the twilight hours) stay separate: how wide each species' active window
  is belongs to #103, which reads this light.
- Moonlight and the glow off snow cover are out of scope; noticing in dim light (#384) reads this same
  level rather than defining its own.

### Fight moves as verbs

- During an encounter, the verbs offer each fight move the agent could make now: a move with its
  target or cell, its refusal, and its cost in seconds. The fight move type stays as the fight
  activity's payload; it is not merged into a single verb type.
- The page lists fight moves from the verbs, and the animals' combat mind chooses among them. How it
  chooses, and formations, stay with #385.

### NPCs choose from the verbs

- The NPC mind chooses among the verbs' offers plus a small set of trip goals, and scores them. It
  builds no activity itself.
- The work is split by plan: fire, water, food, shelter, making, trips. Each plan moves in its own
  change, compared with the NPC bench on `baselines`.
- An architecture test that the NPC builds no activity lands with the last plan, with no exception list.
  This is not a ratchet: each plan is a judgement, not a mechanical batch.

### Priorities read the body only

- The food priority's "food to hand" input goes: Hungry above the fat floor is a Need whether or not food
  is carried. Water's to-hand terms go too: the water priority reads hydration, the day's loss and
  whether it is being seen to.
- Players and NPCs get their priorities from one ladder. The NPC mind adds only what is its own (seeing
  to a plan, the camp warmth forecast) on top.
- Supplies matter only to the planner, which picks the cheapest source (the pack first), and to the trip
  budget, which decides what to take. If the trip budget doesn't already take water for a walk, adding it
  is part of this change.
- The debug panel shows the priorities the NPC decides on.

### Consolidation

- **Stop reasons** become a closed type. Death, done and the finishing set are values, not strings.
- **One declaration per activity.** Each activity is declared once, in its owning system, with every
  facet: its refusal, begin, minute, end, how it holds, whether it finishes, its save registration, its
  verb offer and its page kind. Sim dispatches through the declarations and holds no switch on the
  activity. This is the target `clean-room-architecture.md` already names.
- **Population** (renewal, world placement) becomes its own module, outside the animal mind's files.
  Hunting stays in the mind. Mammoth ivory moves to the species row. The rest of the species numbers in
  code stay with #386, #389 and #379.
- **Sight** becomes its own module, out of Memory. Memory and the memories stay together. The journal is
  left for #284 to remove.
- **Fire**: the burn-time estimate with no callers is deleted, and the fuel-hours estimate folds into the
  will-burn estimate, so a remembered fire's hours count pit efficiency.
- **Ground**: the one-line column wrappers go; callers read the column.
- **Content catalog**: kept. Each entry is audited against what is built today (replaced, not yet built,
  left, cut), the 19 "by tag" entries are rewritten to name what carries them, and the file is marked as
  not authoritative.

### Save format

Tags were never saved. Removing the gate field, renaming activity registrations and adding a closed stop
reason may change what a save holds. Follow `documentation/save-format.md`: regenerate the fixture and
commit it with the change. "No save migrations until the rebuild is finished" applies.

## Testing Decisions

A good test here goes through the highest seam a player or NPC crosses: what `Verbs.At` offers and
refuses, and what `Sim.Step` does with it. The expected result comes from this spec and the decision
records, not from the code being written. The architecture tests read the compiled code with ArchUnitNET,
as the body tiers and capacity reads do.

| Risk (what goes wrong, for whom) | Check | Run at |
|---|---|---|
| A blocking condition is a dead end: nothing in the world clears it | One acceptance test per condition through `Verbs.At` and `Sim.Step`: refused, then the world change (dig, melt, occupants afraid or gone, an encounter, open, thaw) clears it | Cycle |
| A torch no longer clears wolves off a kill once its special case goes | Acceptance: a carried torch raises the pack's fear past the afraid level, and the carcass is no longer occupied | Cycle |
| The player or an NPC is locked out of what they made | Acceptance: own fire, pile, shelter, cache never occupied against their maker; a kill is | Cycle |
| A condition is stored, or effects read conditions, or a verb re-derives one | **Architecture tests** (ArchUnitNET): only Conditions computes a blocking condition; effects never depend on Conditions; no saved type has a field named for a condition or a tag; the retired words (tag, guarded, contest as a verb) stay out of the code | Commit |
| Switching gates on starves or stalls NPCs and predators | NPC bench and food bench against `baselines` | PR |
| Light jumps, leaves its range, or ignores season, cloud or flame | Property tests on the light level: always in [0, 1]; changes by a bounded amount per minute (no cliff); never darker with a flame; never brighter under heavier cloud; rises through dawn and falls through dusk. Worked examples from this spec: winter roughly 07:00 to 17:00, summer roughly 03:00 to 21:00 | Cycle |
| Dim light doesn't cost, or dark doesn't refuse | Acceptance through `Sim.Step`: the same work takes longer at dusk than at noon; refused in the dark with no flame, allowed with a torch | Cycle |
| Something still reads a yes-or-no night | Architecture test: the night and daytime checks are gone, and light has one source | Commit |
| An offered fight move is refused when stepped, or the reverse | Extend the existing check that every verb is refused at the start exactly when the step refuses it to cover fight moves | Cycle |
| The page or combat mind offers a move the verbs don't | Architecture test: neither lists fight moves itself | Commit |
| An NPC plan regresses when moved to the verbs | NPC bench against `baselines` for each plan's change | PR |
| The NPC builds an activity again | **Architecture test** with no exception list, landing with the last plan | Commit |
| NPCs set out without water once thirst ignores the pack | Acceptance: an NPC starting a trip away from water carries water; NPC bench | Cycle, PR |
| Priorities differ between player and NPC, or the panel lies | `Priorities.Of` unit tests from the spec's rules (hungry is a Need with or without food); the panel reads the NPC's own | Cycle |
| A refactor (stop reasons, declarations, population, sight, fire, ground) changes behaviour | The existing fast suite and the benches unchanged; types: the stop reason is a closed type the compiler checks exhaustively | PR |
| An activity is declared twice or Sim keeps a switch on it | **Architecture tests**: every activity declared exactly once; Sim has no per-activity dispatch | Commit |
| Population creeps back into the mind | Architecture test: the animal mind's files don't include population | Commit |
| A save no longer loads | The save fixture regenerated per `documentation/save-format.md` | PR |
| The page's daylight or a condition shows wrong | `shots.mjs` screenshots at dusk, at night with a fire, and of an occupied carcass's menu, in the verify step | PR (by hand), nightly |

Prior art: `BodyTierTests`, `CapacityReadTests`, `AnimalMindTests`, `LazyCatchUpTests` and
`RetiredWordsTests` for architecture tests; `VerbsTests` for offer-equals-refusal; the property tests and
generators under `Verification` for the light level; the predators-and-items tests for caches and
occupants.

Conditions and the light level are both small, pure-ish modules with branches; add each to the mutation
run alongside Effects.

## Out of Scope

- The effects kernel, carcass decay and every lazy catch-up: #413's spec and tickets #427 to #440, and
  "No lazy catch-up unless it is necessary".
- Modifying conditions from effects (wet, spoiled, frozen meat slower): #413's tickets.
- How the combat mind chooses, formations by species, and the contest forecast: #385 and #379.
- Species numbers in code (renewal's list, megafauna, roles and flags): #386, #389, #379.
- Each species' active-window width: #103, narrowed to that.
- Noticing in dim light: #384.
- Moonlight and snow glow on the light level.
- Snow burying piles, carcasses and bodies.
- The journal: #284.
- NPC claims on what another person holds (asking an ally): the map's "NPCs in the world".
- The loose ends parked in #320 and #403 (the sensed kinds enum, the stopped transformation's fire, the
  burn measurement).

## Further Notes

**Proposed order (not agreed; Jack parked it).**

1. At once, in parallel: stop reasons as a closed type; the small cleanups (fire, ground); population out
   of the mind; sight out of memory; light; the content catalog audit.
2. Conditions: tags out, Buried, Occupied and Shut on, the torch's special case and next-tile reach out,
   the decision record amended, the architecture tests. Frozen in later, blocked by #434. Early, because
   the NPC plan changes should be built against the real refusals.
3. Priorities read the body only (with the trip budget taking water).
4. One declaration per activity, blocked by the stop reasons.
5. Fight moves offered by the verbs, blocked by 4.
6. NPC plans one at a time, the architecture test last, blocked by 2, 3 and 4.

The risk in this order is that 4 is large and holds up 5 and 6. The alternative is to build 5 and 6 on
today's verbs and accept rework when the declarations land.

**Follow-ups to file with the tickets:** narrow #103 to window widths (its Q1 is settled: one light rule
for people and animals); snow burying things left on the ground; moonlight and snow glow.
