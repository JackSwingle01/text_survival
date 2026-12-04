Last modified: 2026-11-30

# Item effects: spoiling, frozen and wet

Spec for issue #413. Written 2026-11-30 from the grilling with Jack. This is a dated record of what was planned.
The lasting terms are in `GLOSSARY.md` (effect, stack, piece, resource). The lasting decisions are in these records:
"Effects apply to bodies and things, through one exposure calculation" (amended for per-piece state),
"Item effects tick every minute, until that is a slowdown problem", and the new
"No lazy catch-up unless it is necessary". It builds on `documentation/rebuild/2026-11-20-emergent-world-design.md` §3.3 and §3.4, which
designed the one effects kernel and the one exposure calculation; this spec builds the thing half of both.

It reverses one line of `2026-11-27-treatment-and-medicine.md`: "Carried meat does not decay further". It
also takes "Carried food spoiling" off that spec's out-of-scope list. PR #422 (#350, nausea from bad meat)
merges as it is. Its per-piece decay list is a stopgap that the Spoiling ticket replaces.

## Problem Statement

Things in the rebuild don't change while they sit.

- **Meat stops rotting when it is cut.** A carcass rots by the weather. Once its meat is in a pack, on a
  pile, in a cache or on a rack, the meat keeps the decay it had when cut, forever. A week-old cut eats
  like the day it was cut. So there's no reason to cook, dry, cache or eat in any order.
- **Caches protect from teeth, not from time.** #126 wanted meat in a stone pit to stay frozen longer
  than meat in a bag hung in the sun. Its build stopped there, because nothing can be frozen.
  `Exposure.InCache` works out what a cache's contents feel, and nothing reads it.
- **Nothing gets wet but a body.** Tinder left in the rain lights as well as dry tinder. A hide left out
  in a storm cures as well as one kept under a roof. Firewood stacked in the open burns like seasoned wood.
- **Two rules for one kind of state.** A carcass rots on a lazy clock, caught up from the seed's weather.
  Bodies step every minute. The documents say spoiling, frozen and wet are effects on things, but the
  code has effects only on bodies. `Exposure.At` throws "Exposure under Packed cover comes with effects on
  things", waiting for this.
- **The player can't see or choose freshness.** Eating takes the lightest piece, fresh or rotten, and the
  pack can't say which cut is which.

## Solution

Things carry effects, the same kind of state as bodies, and step every minute under what the world does
to them where they are.

- **Spoiling.** Food spoils at a rate set by its kind and by the air it sits in. A carcass and the meat
  cut from it follow one rule. Cut meat starts where its carcass was and keeps going: in a pack, on a
  pile, in a cache, on a drying rack. Dried food, nuts, honey and roots never spoil. Rotten food stays
  edible, at a rising chance of nausea, and smells stronger to every nose.
- **Frozen.** Meat, fish and carcasses freeze in the cold and thaw in the warm. Heavy things take longer.
  While frozen, meat doesn't spoil. Frozen meat is slower to eat, butcher and cook, never refused. A
  stone pit or a snow cache keeps meat frozen; a bag hung in the sun lets it thaw.
- **Wet.** Fuel and hides get wet from rain and wet snow, from wet ground, and under snow in a thaw.
  Wet tinder won't light, wet fuel burns weaker, and a wet hide can't be worked until it dries.
  Everything dries, slowly even in the cold, faster in warm air, wind and beside a fire.
- **Where a thing is decides what it feels.** In the open, on a rack, in a cache, in a pack or under snow.
  A pack keeps things dry but not warm. Snow holds things near freezing, and steadier the deeper it is.
- **The player reads and chooses.** Every effect on a thing reads as a name and a percent ("40% spoiled",
  "60% frozen", "20% wet"), as body effects do. The player chooses which piece to eat or move.
- **Everything steps every minute.** The lazy carcass clock goes. So do the lazy fire and snow-shelter
  catch-ups, by their own tickets. Lazy catch-up is kept only where stepping is measured too slow.

## User Stories

### Spoiling

1. As a player, I want meat I carry to keep spoiling, so that a kill is food for days, not forever.
2. As a player, I want cut meat to start as spoiled as its carcass was when I cut it, so that late
   butchering has the cost it should.
3. As a player, I want meat to spoil faster in warm air and slower in the cold, so that winter is when meat
   keeps.
4. As a player, I want cooked meat and fish to spoil slower than raw, so that cooking buys time as well as
   safety.
5. As a player, I want dried meat, fish and berries, nuts, honey and roots never to spoil, so that
   preserving food is worth the work.
6. As a player, I want berries to spoil slowly, so that a big pick has to be eaten or dried.
7. As a player, I want raw fat to spoil like raw meat, so that rendering it into tallow has a deadline.
8. As a player, I want cooking, rendering and drying to keep what spoiling a piece already had, so that
   heat is not a cure for rot.
9. As a player, I want meat on a drying rack to keep spoiling until it is dried, so that drying is a race
   against rot.
10. As a player, I want a dried result to stop spoiling at the level it reached, so that what I dried in
    time stays good.
11. As a player, I want fully spoiled food to stay in my pack with its weight and food value, so that eating
    rotten meat in a famine is my choice.
12. As a player, I want the nausea chance to read each piece's spoiling, so that one rotten cut is the risk
    and not the whole pack.
13. As a player, I want spoiling meat to smell stronger, so that a rotting store draws animals from further.
14. As a player, I want a carcass to smell of blood first and of rot later, so that predators come to a fresh
    kill and scavengers to an old one.
15. As a player, I want a carcass to rot by the same rule as the meat cut from it, so that the two never
    disagree.
16. As a player, I want animals to eat spoiled meat without getting sick, so that scavengers behave as
    scavengers do.
17. As an NPC, I want to eat my most spoiled piece that is still safe first, and my least spoiled when none
    is, so that I waste nothing and don't make myself sick.
18. As a player, I want the pack to show "40% spoiled" for a cut, and a range ("5–60% spoiled") for cuts at
    different levels, so that I can see what I am carrying.
19. As a player, I want nothing shown on fresh food, so that the pack line stays short.
20. As a player, I want a carcass to show how spoiled it is the same way, so that I can judge whether it is
    worth butchering.

### Where a thing is

21. As a player, I want meat in my pack to feel the air around me, a fire's warmth included, but not my
    body heat, so that carrying meat neither cooks nor keeps it.
22. As a player, I want things under snow to stay at or below freezing, so that a snow cache keeps meat
    through a thaw.
23. As a player, I want deep snow to hold things steadier and nearer freezing than shallow snow, so that
    burying deep protects from both a thaw and a deep cold.
24. As a player, I want things in a cache to feel the cache's cover added to the tile's, so that the kind
    of cache I build changes how my food keeps.
25. As a player, I want things on a rack or a pile to feel their tile's weather, so that what I leave out
    is exposed.
26. As a player, I want a thing to be stepped once a minute wherever it is, even in a minute it changes
    hands, so that handing things over never ages or freezes them twice.

### Frozen

27. As a player, I want meat, fish and carcasses to freeze below freezing and thaw above it, so that the
    cold keeps food.
28. As a player, I want a small cut to freeze in about an hour at 0 °F and a big carcass to take days, so
    that size matters as it does in life.
29. As a player, I want freezing and thawing to go faster the further the air is from freezing, so that a
    hard frost freezes quickly and a mild one slowly.
30. As a player, I want frozen meat not to spoil, and a thawing piece to spoil only as it thaws, so that a
    brief warm spell doesn't rot my frozen store.
31. As a player, I want meat in a stone pit to stay frozen longer than meat in a hung bag in the sun on the
    same day, so that the pit is worth building (#126's criterion).
32. As a player, I want frozen meat to be slower to eat and to chill me a little, so that eating frozen meat
    is possible but costs something.
33. As a player, I want a frozen carcass to be slower to butcher by how frozen it is, so that I can choose to
    wait for a thaw or work it cold.
34. As a player, I want frozen meat to take longer to cook, so that a fire has to thaw it first.
35. As a player, I want the pack and the carcass to show "% frozen", so that I know what I will have to
    thaw.

### Wet

36. As a player, I want tinder, birch bark and resin tinder left in the rain to get wet, so that I keep my
    tinder covered.
37. As a player, I want wet tinder not to light past a wetness, so that a wet day makes a fire harder.
38. As a player, I want wet sticks, branches, firewood and peat to catch slower and give less heat until
    they dry, so that a woodpile needs a roof.
39. As a player, I want a wet hide to be unworkable (no scraping, no curing) until it dries, so that hides
    are kept dry.
40. As a player, I want wetness not to change a thing's weight, so that the pack's weight stays one plain
    number.
41. As a player, I want rain and wet snow to wet whatever they fall on, through whatever roof it is under,
    so that a roofed rack or a covered cache keeps things dry.
42. As a player, I want a pile on wet ground to get wet from below, so that leaving things on the ground in
    a thaw costs something.
43. As a player, I want a hung cache and a rock cleft to keep their contents off the ground, and a pit, a
    snow cache and an ice crevasse not to, so that each cache behaves as it is built.
44. As a player, I want things buried in snow to get wet in a thaw, so that a snow cache in spring needs
    checking.
45. As a player, I want my pack to keep everything dry, even fording a river, so that carrying is the safe
    choice until packs are modelled.
46. As a player, I want things to dry in warm air, wind and beside a fire, by the same rule as my body, so
    that drying works the same everywhere.
47. As a player, I want everything to dry a little in any weather, slower the colder it is, so that nothing
    stays soaked for ever.
48. As a player, I want my own body to dry slowly in the cold with no fire, by the same floor, so that being
    soaked in winter is dangerous but not permanent.
49. As a player, I want the pack to show "% wet" on wet fuel and hides, so that I know what will not light.

### Choosing pieces

50. As a player, I want to choose which piece to eat, so that I can eat the 10% spoiled cut before the
    fresh one goes the same way.
51. As a player, I want to choose which pieces to drop, cache or put on a fire or rack, so that I cache the
    fresh meat and cook the old.
52. As a player, I want lightest-first to stay when I don't choose, so that quick actions still work.

### Stepping every minute

53. As a developer, I want carcasses to step every minute like every other thing, so that rot follows one
    rule.
54. As a developer, I want fires to step every minute instead of being caught up when read, so that no code
    has to remember to catch a fire up first.
55. As a developer, I want snow-shelter melt to step every minute, so that it follows the same rule.
56. As a developer, I want moving fires and shelter melt to stepping to change no outcome on any seed, so
    that a difference shows a bug in one of the two.
57. As a developer, I want an architecture check that names the only lazy catch-ups allowed (the ground and
    prints), so that a new one needs a measurement and a decision.
58. As a developer, I want the effects kernel to be one pure function for bodies and things, so that the same
    exposure gives the same curve for both.
59. As a developer, I want the kernel held to §3.3's bar (property tests, a reference model, mutation testing
    at 90% or better), so that effects code stops being a source of bugs.
60. As a developer, I want the time a simulated year takes, before and after, in the Spoiling PR, so that the
    per-minute decision is measured, not assumed.
61. As a developer, I want every piece's effects to stay with that piece through every move, so that the
    per-piece state cannot drift from the pieces.
62. As a developer, I want effects on things saved and loaded, so that a save keeps what is rotting and
    frozen.

## Implementation Decisions

### The kernel and the state

- **One effects kernel for bodies and things.** As §3.3 designs it: a pure function from a holder's
  effects, an exposure and a number of minutes to the next effects, with no world, no randomness and no
  side effects. The body's survival step and every thing call it. Today's body-only operations (add,
  set, decay) become the body's use of it, not a second implementation.
- **One definition table.** Each effect is one row in the effects content. A row says which kinds of
  holder it applies to, how exposure drives it, how it fades, and its consequences for the systems that
  read it. Body-only fields stay on body rows. New rows: Spoiling, Frozen, and Wet for things (Wet stays
  one effect, and bodies keep theirs).
- **Effects interact only by reading each other on the same holder in the same step.** Spoiling's rate
  is multiplied by (1 − Frozen). Nothing else interacts. Wet and Frozen don't interact for now.
- **Where effects live.** Each piece of a discrete resource holds its own effects. A continuous stack
  holds one set; an amount added to it mixes in by weight, and a split copies. Gear holds its own
  (unused until worn gear gets wet). Moves keep the effects with what moves: the inventory primitives are
  the only writers, as PR #422's decay list already does.
- **Display.** Every effect on a thing reads as its name and a percent of severity. Nothing is shown at
  zero. Pieces at different levels show the range. This is the same rule the body panel already follows.
  "Going off" goes.

### Stepping

- **Every holder steps its things once per world minute, in one pass at the start of the minute**, never
  inside an agent's turn. Holders: packs, piles, caches, stations (what is being worked and what is
  ready), carcasses. A thing handed over in a minute is stepped exactly once.
- **Carcasses step every minute.** The lazy rot clock goes. A carcass's meat freshness is its Spoiling;
  its frozen state is its Frozen (in the Frozen ticket, replacing the frozen-after-two-hours test and the
  frozen-through shortcut). Remains staging (flesh, skeletal, bones, gone) stays on the carcass's
  effective hours, now advanced each minute.
- **Fires and snow-shelter melt step every minute**, each by its own ticket. Their catch-up functions and
  every call that catches a fire up before reading it go.
- **The ground and prints stay lazy.** They are the necessary cases the new decision record names.

### Exposure for things

- **One exposure calculation.** Things read the same calculation as bodies (§3.4), now answering for the
  covers it refuses today.
  - **Open or sheltered on a tile, or on a rack:** the tile's exposure, as standing things read it today.
  - **In a cache:** the cache's cover added to the tile's, as it is worked out today. Each cache row gains
    whether its contents sit on the ground: yes for the snow cache, ice crevasse and stone pit; no for the
    hung cache and rock cleft.
  - **Packed:** the carrier's air, a fire beside them included; no body heat; nothing falls on it and no
    ground wets it, fording included.
  - **Under snow:** a blend of the air and a steady temperature near freezing (a content value, about
    28 °F), weighted toward the steady value with depth (all of it at 1 m or more), never above 32 °F. With
    no snow, the air.
  - **Worn:** no effects on worn gear in this work.
- **Temperature for spoiling and freezing is surface air**, never wind chill. Neither is the fire's
  radiant heat on a body; what a fire warms the air by on its tile counts, as for a pack.

### Spoiling (ticket 1: builds the kernel and the stepping)

- **Rate.** Spoiling's row holds one curve over severity: fast for the first hours, then slower, as the
  carcass's decay curve is today. It also holds the temperature bands, from 0.1× below 0 °F to 2× above
  50 °F, as today. Each food row has a spoiling rate factor: raw meat, raw fish and raw fat 1; cooked meat
  and fish slower; berries slow; dried meat, fish and berries, nuts, honey and roots 0. Hides are not in
  this work. All values are starting values.
- **Cut meat starts at its carcass's Spoiling.** Cooking, rendering and drying keep the input's Spoiling.
  Things being worked at a station keep stepping, so meat on a rack spoils while it dries; the made thing
  carries the level, and a dried food's 0 factor stops it.
- **Fully spoiled food stays.** It keeps its weight and food value, it is still edible at nausea's highest
  chance, and animals eat it.
- **Nausea** reads each eaten piece's Spoiling where it reads decay today. Its numbers don't change.
  Animals never get Nauseous.
- **Scent.** A thing's scent is multiplied by (1 + k × Spoiling), with k a content value (starting at 3:
  fully rotten gives off four times as much and, by the square-root rule in "Scent from body mass", is
  smelled twice as far). A carcass's fresh-blood scent curve takes the same factor.
- **NPC eating.** An NPC eats the most spoiled piece still under nausea's threshold first; when every
  piece is past it, the least spoiled.
- **PR #422's decay list is replaced** by each piece's Spoiling, and its "going off" wording by the
  percent. No save migration: none until the rebuild is finished.

### Frozen (ticket 2, blocked by 1)

- **What freezes:** meat, fish and carcasses. Water is left to #193.
- **How fast.** Frozen rises below 32 °F and falls above it. Time to freeze or thaw through is a content
  value at a reference temperature, growing with the cube root of the thing's weight (the scaling remains
  use) and shrinking with how far the air is from 32 °F.
- **What it changes.** Spoiling's rate × (1 − Frozen). Eating is slower per kilo and chills the body a
  little, by Frozen. Butchering is slower by Frozen (replacing today's flat 1.5×). A cooking recipe's
  work is slower by Frozen. Nothing is refused.

### Wet (ticket 3, blocked by 1)

- **What gets wet:** tinder, birch bark, resin tinder, sticks, the branches, the firewoods and peat, and
  the hides (raw, scraped, cured, strips).
- **What it does.** Tinder doesn't light past a wetness (a content value). Fuel catches slower and gives
  less heat by its wetness. A wet hide refuses scraping and curing until it dries below a value. Weight
  doesn't change.
- **How things get wet.** Rain and wet snow falling on it through its roof, by the rule racks already use;
  wet ground for things on the ground; things under snow when the air is above freezing.
- **How things dry.** One drying rule for bodies and things: the faster of fire and warm air, sped by wind,
  as the body dries today. It gains a floor that applies in any weather, slower the colder it is, never
  zero. The floor changes bodies too.

### Choose which piece (ticket 4, blocked by 1)

- Eating and every move a person makes with pieces (drop, pick up, cache, take from a cache, put on a
  station) can name the pieces moved. With none named, lightest-first stays. NPCs keep their own rule
  (Spoiling).

### Fires step every minute (ticket 5) and snow-shelter melt steps every minute (ticket 6)

- Both are independent of the others. Each replaces a catch-up with stepping and removes the catch-up's
  call sites, the observer's catch-everything-up included. Neither changes an outcome.
- Ticket 5 or 6, whichever lands first, adds the architecture ratchet that lists the allowed catch-ups
  (the ground, prints), with its section in the ratchet tracker. The other removes its own entry.

### Ticket order

1. Spoiling. 2. Frozen, 3. Wet and 4. Choose which piece, each blocked by 1. 5. Fires and 6. Snow-shelter
melt, independent. Two follow-on tickets come out of this grilling: wet clothing per garment (blocked by 3)
and a raised platform cache (with the caches work).

## Testing Decisions

- **A good test here checks what a person or the world can see**: what a pack, a carcass or a cache holds
  after time passes, what a verb does or refuses, what a nose notices, what a save keeps. It never checks
  how the state is stored. The expected result comes from this spec, the §3.3 laws or today's curves,
  never from the code being written.
- **Three seams, all existing.** The world (`Sim.Step` and `Sim.Advance`, read back through what the
  player sees and through a save); the effects kernel (widened from bodies to any holder); exposure (the
  new covers). The inventory primitives are tested where the per-piece bookkeeping lives.
- **The checks, by the failure each goes red on:**

| Failure | Check | Expected result from |
|---|---|---|
| A piece's effects separate from it on some move | Property over generated move sequences: weight and effects stay together, nothing gained or lost (inventory, every cycle) | Conservation |
| The kernel breaks a law | §3.3's properties for things: bounds, time-splitting, direction, fixed point, merge, body and thing agree; plus Frozen holds Spoiling and drying never stops (kernel, every cycle; many-case versions nightly) | §3.3 and this spec |
| The kernel tests pin too little | Stryker on the kernel at 90% or better, its new sources and content added to the mutation inputs | Surviving mutants |
| Carcass rot changes in moving to stepping | Reference model: under steady air, stepped Spoiling matches today's decay curve of effective hours, within a tolerance | Today's curve |
| A thing is stepped twice or not at all as it changes hands | Acceptance: handed over mid-minute, stepped once (world) | §3.3 |
| Snow exposure is wrong | Properties: never above 32 °F under snow; steadier with depth; the air with no snow (exposure) | This spec |
| Effects lost on save | Save round trip, and the regenerated fixture holds spoiled, frozen and wet pieces | The state before the save |
| Stepping everything is too slow | A simulated year timed against main on one machine, reported in the Spoiling PR | The per-minute record's fallback |
| Fires or melt behave differently once stepped | Existing goldens unchanged; NPC and food benches identical to `baselines`; any difference investigated as a bug in one side | Today's behaviour |
| A new lazy catch-up is added | Architecture ratchet listing only the ground and prints | The new decision record |
| A new content row is wrong | The content loader's strict checks | The loader's rules |
| An acceptance criterion fails | One acceptance test per user-story group: meat spoils in a pack and holds in a snow cache; pit against hung bag; wet tinder refuses; nausea reads each piece; NPCs eat oldest-safe first; a rotting carcass is smelled further; piece choice moves the named piece | This spec |
| The item line reads wrong | Wording tests on the names; an agent-driven run: the CLI on a seed after a butcher and a wait, and a web screenshot scenario showing "% spoiled", "% frozen" and "% wet" | This spec |

- **Prior art:** the effects property tests and the verification generators; the body survival property
  tests and their wetness reference model; the nausea, built cache, fire starting, carcass, exposure, save
  and names tests; the golden tests.
- **No production guard.** There is no deploy; the nightly property search and the benches against
  `baselines` watch main after each merge.

## Out of Scope

- **Balance.** Every number here (rates, curves, bands, thresholds, the scent factor, the steady snow
  temperature, freezing times, the drying floor) is a starting value. No bench comparison gates a ticket,
  except the identical-outcome check on the fire and melt tickets.
- **Wet worn clothing per garment**, and drying clothes laid out by a fire: a follow-on ticket after Wet.
- **A modelled pack** (its capacity and how dry it keeps things): with the water storage work, #193.
- **Water freezing**: #193.
- **Hides spoiling**, and what a spoiled hide does.
- **A wet hide freezing stiff**, and any other Wet and Frozen interaction.
- **A raised platform cache**: a follow-on ticket with the caches work.
- **Nausea for animals.**
- **NPCs choosing pieces to cache or cook**, beyond eating.

## Further Notes

- **Decisions this spec rests on, made in its grilling:** effects, not plain fields; per piece for discrete
  resources; every minute everywhere, with carcasses no longer lazy; meat spoiling after it is cut; one
  spoiling curve with a factor per food; the pack and snow exposures; Frozen holding Spoiling; name and
  percent for every effect; the player choosing pieces; scent rising with rot; the drying floor; the cache
  ground flag; slower-not-refused frozen verbs; no nausea for animals.
- **Written already, on this spec's branch:** the glossary's Stack, Resource and Piece; the record "No
  lazy catch-up unless it is necessary" and its pointer in the clean-room architecture; the amendment to
  "Effects apply to bodies and things" for per-piece state.
- **Notes left elsewhere:** #193 (water freezing; modelling the pack), #320 (racks reading cover, now
  owned by #413).
- `documentation/rebuild/2026-11-20-emergent-world-design.md` §3.3 still says "state is per stack in one place". The amended decision
  record governs.
