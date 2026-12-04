Last modified: 2026-12-04

# Small game and snares

Spec for issues #62 and #388, part of the map #49. Written 2026-12-04 from the grilling with Jack. A dated
record of what was planned; the lasting term is **Small game** in `GLOSSARY.md`. It builds on the decision
records "Behaviour comes from what an animal is built from" and "Animals are individuals", on the recipes
spec (`2026-11-24-recipes-that-make-sense.md`, which settled the snare recipes) and on the comment on #62
from PR #65: small game is ambient presence rolled like foraging, not simulated herds. Fishing, nets and
ice are split out to their own grilling.

## Problem Statement

There is no small game in the rebuild. The sites carry small-game data that nothing reads, hares exist as a
species that never spawns, and snares cannot be made. The player has no steady meat between big hunts, and
no reason to walk a daily loop. NPC people struggle to find food. The sabre-tooth lives on a "grazing"
stand-in for small game that pays more than any hunt, so it never hunts (0 kills on every seed), while wolves
and others have no fallback between kills. The forage Game clues ("Scat visible against the white") promise
game and pay nothing.

## Solution

Small game is ambient prey (hare, ptarmigan, ground squirrel) present on every land tile, thin in most places
and rich in some. Each tile holds one stock level that every taker draws down: the player, NPC people and
animals alike. It grows back over weeks, but only in the breeding season, so ground trapped out in winter
stays poor until spring.

A person takes small game two ways. **Hunt small game** is a work verb rolled like a forage search: it pays
by the hour and costs attention, best at the hours the animals move, better with something to throw. A
**snare** is set on a tile and left: one per tile, it catches while you do other things, and you learn what
it holds only by walking back. A catch is a real carcass in the snare, and a fox or a wolf that finds it first
takes it and breaks the snare. A player who makes small game their main work can live on it; the cost is
everything else they are not doing.

Animals hunt small game with the same roll, their odds read from their bodies. A hare pays everyone the same,
but a sabre-tooth needs far more of them than a fox, so small game keeps foxes fed between kills and leaves the
sabre-tooth to hunt herds.

## User Stories

1. As a player, I want small game to be present on most land, so that I can look for meat wherever I am.
2. As a player, I want some ground to be much richer in small game than other ground, so that where I hunt
   and set snares is a choice.
3. As a player, I want the forest, the open plain and the marsh to hold different small game, so that the land
   I am on shapes what I catch.
4. As a player, I want named places such as a warren or a snowfield hollow to be small-game hotspots, so that
   finding one is worth something.
5. As a player, I want a "Hunt small game" verb on land tiles, so that I can go after meat without a big hunt.
6. As a player, I want hunting small game to be rolled like a forage search with no fight screen, so that a
   3 kg hare does not cost me a combat encounter.
7. As a player, I want hunting at dawn and dusk to pay best for hares, so that I learn when they move.
8. As a player, I want ground squirrels to be most active at midday on open ground, so that a midday hunt is
   worth something there.
9. As a player, I want ptarmigan to feed by day, morning and evening most, so that each species keeps its own
   hours.
10. As a player, I want a throwable thing in my hands to raise my odds, so that preparing for the hunt pays.
11. As a player, I want hunting empty-handed to still be possible but poor, so that I am never locked out.
12. As a player, I want my hunting odds to read my senses and condition, so that a hurt or worn-out body
    hunts worse.
13. As a player, I want hunting to need light (a torch will do), so that the dark limits it as it limits other
    work.
14. As a player, I want a successful hunt to give me a real carcass of that species, so that I butcher it as I
    would any other.
15. As a player, I want to make a simple snare from a stick and plant fibre, so that trapping is open to me
    from the start.
16. As a player, I want to make a sinew snare from a stick and sinew, so that a stronger, longer-lasting
    snare is worth the sinew.
17. As a player, I want to set a snare on a tile in about ten minutes, so that setting a line is quick work.
18. As a player, I want only one of my snares per tile, so that scaling up means spreading out, not stacking.
19. As a player, I want a second snare on the same tile refused with a reason, so that I know why.
20. As a player, I want my first snare on good ground to catch something more often than not overnight, so
    that a single snare feels worth making.
21. As a player, I want snares to catch mostly at the hours their quarry moves, so that they follow the same
    rhythm as the hunt.
22. As a player, I want to check a snare in about five minutes, resetting it if it has sprung, so that walking
    my line is the cost of keeping it.
23. As a player, I want a catch to be a real carcass waiting in the snare, so that it freezes, rots and smells
    like any carcass.
24. As a player, I want foxes, ravens and wolves to find my catch by their own senses, so that leaving a line
    unchecked has a real cost.
25. As a player, I want an animal that takes my catch to break the snare, so that a thief costs me the snare
    as well as the meat.
26. As a player, I want to find what a thief left (tracks, remains), so that I can read what happened at my
    line.
27. As a player, I want a person who takes a catch not to break the snare, so that people and animals differ
    as they would.
28. As a player, I want each snare to wear out after some catches (a simple one after a few, a sinew one after
    many), so that snares are a resource I keep making.
29. As a player, I want a snare to hold only up to its weight, so that a simple snare holds a hare and a sinew
    snare holds a fox.
30. As a player, I want an animal heavier than a snare's hold that crosses it to have a chance of breaking it,
    so that a wolf crossing my line can cost me a snare.
31. As a player, I want a fox caught in a sinew snare to die and leave a carcass, so that a fox drawn to my
    hare can end up in my line.
32. As a player, I want to know my snare's state only from my last check, so that checking is a decision and a
    theft is a discovery.
33. As a player, I want the map to show my snares as I last saw them, with when, so that I can plan the walk.
34. As a player, I want to pick a snare up and set it elsewhere, so that I can move my line as the ground
    thins.
35. As a player, I want every hare taken from a tile to leave fewer for the next, so that ground can be trapped
    out.
36. As a player, I want ground I have trapped out to recover over weeks in spring and summer, so that I can
    come back to it.
37. As a player, I want ground trapped out in winter to stay poor until spring, so that a winter line has to
    keep moving outward.
38. As a player, I want animals and NPC people taking small game to thin the same stock I draw on, so that a
    valley someone else has worked yields less to me.
39. As a player, I want to learn a tile's small-game quality once I have hunted or snared it, so that I can
    read good ground the way I read forage ground.
40. As a player, I want that quality kept in my memory and shown on the tile and the map with when I saw it,
    so that I can plan from it while knowing it may be stale.
41. As a player, I want a full-time trapper and hunter to be able to live on small game, so that it is a real
    way to survive.
42. As a player, I want living on small game to cost me the time I would spend on fuel, water and camp, so
    that it is a trade-off, not a solution.
43. As a player, I want frozen small game finds to be whichever species the ground holds, so that what I
    find matches where I am.
44. As an NPC person, I want my food plans to weigh hunting small game, so that I stop starving between big
    finds.
45. As an NPC person, I want to hunt small game with the same verb and odds as the player, so that I am held
    to the same world.
46. As an NPC person, I want my plans to read the same small-game forecast the player's view reads, so that I
    choose where to hunt as a person would.
47. As a fox, I want to hunt small game between finds, so that I have a real fallback food.
48. As a wolf, I want to hunt small game between kills, so that a lean stretch does not starve me.
49. As a sabre-tooth, I want small game to pay me little against what my body needs, so that I hunt herds
    instead.
50. As an animal, I want my small-game odds to come from my body (speed, senses, size against the quarry), so
    that no species is special-cased.
51. As an animal, I want a small-game kill to leave a real carcass that I eat and leave remains of, so that
    my hunting leaves signs others can read.
52. As an animal, I want to find a snared carcass by its scent, as any other carcass, so that a trap line
    feeds me if I get there first.
53. As a developer, I want hunt, set and check to be declared once as activities and run the same for
    everyone, so that the rules live in one place.
54. As a developer, I want one forecast of what small game pays at a tile, read by the player's view, NPC
    plans and animal plans, so that no mind restates the rule.
55. As a developer, I want small-game density, species mixes, activity hours and snare holds in content data,
    so that they can be tuned without code.
56. As a developer, I want a small-game report that prints catch rates, kcal a day and kills over seeds, so
    that I can tune against the targets by eye.
57. As a designer, I want the forage Game clues deleted, so that nothing promises game it cannot pay.
58. As a designer, I want the old trap events dropped in favour of real agents at the snare, so that trap
    stories come from the world.

## Implementation Decisions

### Small game and its stock

- **Small game is ambient**, as the glossary defines it: hare, ptarmigan and ground squirrel. None of them spawns as
  an agent; each becomes a carcass only when taken. Ptarmigan and ground squirrel get species rows (about
  0.5 kg and 0.7 kg) using the `Quadruped` body plan, as Raven already does, so they butcher through the
  existing carcass system. Hare's existing row is used.
- **Fox and raven stay agents and are not small game.** Fox is removed from every site's small-game list.
  The Fox Earth site keeps its meaning by being where foxes den.
- **No per-species seasonal effects.** Every species is present all year at its fixed weight and fat share.
  No hibernation and no fat-by-date curve.
- **Density** comes from a small-game baseline on each land terrain in the terrain table (forest and marsh
  highest, rock and ice lowest), in the way forage density does. A site's small-game entry overrides its
  tile's density and species mix, as in the old game. The sites' peak hours and peak factors are dropped.
- **Species mix by terrain:** hare in forest, brush and edges; ptarmigan on open ground, snowfield, marsh and
  high ground; ground squirrel on open plain and hills, never forest or marsh. It is content data, and a site
  may override it.
- **Activity hours per species**, from each species' row (its existing activity field, extended where it
  cannot say "midday"): hare at dawn and dusk; ptarmigan by
  day, most in the morning and evening; ground squirrel by day, peaking at midday. A roll reads the mix
  weighted by each species' activity at that minute, and the species taken is drawn from that weighted mix.
- **One stock level per tile**, 0 to 1, shared by every taker and every species. Every animal taken, by
  whatever means, lowers it. It is saved sparse, like forage's grazed levels: only tiles below full are stored.
- **Regrowth only in the breeding season**, about April to August, linear toward full at the forage rate (about
  four weeks from empty to full); outside that season it does not regrow. This is a rule on the tile, not a
  species.
- **Tuning target:** one tile of good ground gives roughly a week of full-time trapping before it is poor.
- Diffusion of the level from neighbouring tiles is deferred (see Out of Scope). The level is a per-tile
  state that only the small-game system reads and writes, so diffusion can later replace linear regrowth
  without changing its readers.

### Hunt small game

- A new work activity, **Hunt small game**, declared once with every facet and run by the step the same for
  the player, NPC people and animals. It is offered on land tiles with light. A torch is enough. The dark is
  refused, as other work is.
- It is rolled like a forage search: a chance each minute from the tile's density, its level, the
  activity-weighted mix at that minute and the hunter's factor. A success makes a carcass of the drawn
  species on the tile (whole, unharvested), lowers the level and ends the activity.
- **A person's factor** reads their faculties (senses, moving) and the best throwable thing they carry. Its
  accuracy goes through the existing thrown-weapon hit rule and its size term, so small quarry is hard to hit,
  and no new weapon numbers are needed. Empty-handed is the floor.
- **An animal's factor** comes from its body through general rules (speed, senses, its size against the
  quarry), never from its species name. What a kill is worth to it follows from its needs, which scale with
  its body, so the same hare is a large share of a fox's day and a small share of a sabre-tooth's.
- **Tuning targets:** an hour at dawn or dusk on good ground with something to throw takes a hare about half
  the time; at midday or empty-handed, about one in six.
- An animal's kill is a real carcass that it then eats through its ordinary feeding, leaving remains and
  signs.

### The forecast and the planners

- The small-game system publishes **one forecast**: the expected kcal of hunting small game at a tile for an
  agent over a span of minutes, and the expected catch of a snare there over a span. It is rough and
  probabilistic like the others, and it agrees on average with what the activity pays.
- The shared planner offers small game as a food source to NPC people and to animals through that
  forecast. NPC food plans weigh it beside forage, carcasses and stores.
- **The meat-eater grazing stand-in is removed.** No species lives on an abstract small-game rate any more.
  The sabre-tooth's graze rate goes, and the rule that a meat-eater with no grazing list lives on small game
  goes with it. Animals that graze real plant lists (fox, raven) keep that.

### Snares

- **Recipes**, as settled in the recipes spec: the simple snare is 1 stick and 30 g of plant fibre, needing a
  cutting tool, in 10 min. The sinew snare is 1 stick and 1 sinew, needing a cutting tool, in 15 min. The
  old reinforced snare is gone. They are items (gear) until set.
- **Set snare** places it on the tile as a location feature owned by the setter, in about 10 min, with light.
  **One per tile**: a second of the setter's own is refused, and the refusal names what is there.
- **Check snare** takes about 5 min on its tile. It takes any catch out (the carcass is moved to the tile for
  butchering) and resets a sprung snare. **Take up snare** returns it to the pack so a line can be moved.
- **Ambient catches:** a set snare rolls each minute against the tile's stock, the activity-weighted mix and
  its own hold weight. A species heavier than its hold is not caught. A catch lowers the level and leaves a
  whole carcass held in the snare, which freezes, rots and gives off scent as any carcass. A snare holding a
  catch catches nothing more.
- **Tuning targets:** one fresh snare on good ground catches more often than not in its first night or two,
  and about one night in four on middling ground. With one per tile, scale comes from spreading out.
- **Hold and wear** are content data per snare: the simple snare holds up to about 4 kg and lasts about 3
  catches; the sinew snare holds up to about 10 kg and lasts about 10. Each catch uses one.
- **Agents at a snare:** an animal agent on a snared tile can be caught, by a chance read from its size and
  the snare. One within the hold is caught and dies, leaving its carcass in the snare (a fox in a sinew
  snare). One over the hold that crosses has a chance to spring and break it. That is not certain. It goes
  free.
- **Theft:** a held carcass is found by animals through their senses like any carcass. An **animal that takes
  the catch breaks the snare**. A **person who takes it does not**. No flat theft roll.
- **What the setter knows:** a snare's state is remembered from the setter's last check (set, empty, holding
  a catch, broken, gone), with the minute. The map and tile sheet show it as remembered, never live.
- Bait is not part of this.

### What the player reads

- **Small-game quality** works as forage quality does: once a person has hunted or set a snare on a tile, they
  learn its quality word, the same tiers as forage, read from density and level. Their tile memory keeps it,
  and the tile sheet and map show it with when it was seen. Before that it is unknown.
- No authored flavour lines are added for small game.

### Content that waited on small game

- **The five Game clues are deleted** from the forage clue table, with the clue kind if nothing else uses it.
  Whether to remove the clue system as a whole is a separate design issue.
- **The `waitsFor` small-game discoveries** (forest and clearing game trails, plain, hills, rocky) become
  places that raise their tile's small-game density, found by searching. Marsh waterfowl keeps waiting, on a
  decision about birds as game.
- **The frozen small game find** draws its species from the tile's mix in place of always a hare.
- **The old trap events** (snare tampered, predator at the trap line, trap line plundered and the rest) are
  not ported. Real agents at the snare replace them.
- Food stays kcal only. No fat and protein split, and so no "rabbit starvation".

## Testing Decisions

- **A good test steps the world and asks what changed.** The seam is the step over a test world with an
  activity: a carcass appears, a level drops, a snare's state changes, a refusal comes back. Tests never reach
  into the roll's internals, and never assert a tuned number. Each expected result comes from this spec's
  rules, not from the code.
- **The activity seam** (the step with Hunt small game, Set snare, Check snare, Take up snare) checks:
  - a success leaves a whole carcass of a species from the tile's mix and lowers the tile's level, the same
    whether the hunter is the player, an NPC or an animal
  - a level lowered by one taker is lower for every other
  - the level regrows in the breeding season and not outside it
  - a second snare of the setter's own on a tile is refused, with a refusal that names it
  - a species heavier than a snare's hold is never caught in it
  - a snare at the end of its wear is used up
  - a fox agent on a sinew snare's tile can be caught and leaves a carcass
  - a heavier agent crossing can break a snare
  - an animal taking a catch breaks the snare; a person taking it does not
  - hunting is refused in the dark and allowed by torchlight
  - a snare's remembered state stays as last checked until checked again

  Prior art: `Things/MakeTests`, `Things/BladeWearTests`, `Things/CampBuildsTests`.
- **The forecast seam** checks:
  - an agreement test that the forecast matches what stepping the activity pays on average (prior art:
    `Land/ForecastTests`)
  - on one tile and stock, a fox's small-game forecast covers a far larger share of its daily need than a
    sabre-tooth's (prior art: `Animals/FoodTests`)
  - an NPC's food plan weighs small game (prior art: `Minds/PlannerTests`, `Minds/NpcNeedTests`)
- **Content checks** (prior art: `Content/ContentTests` and the loader's refusals):
  - every land terrain has a small-game density
  - every mix names only small-game species with weights above 0
  - every small-game species has an activity curve
  - every snare has a hold above 0 and a wear of 1 or more
  - no site's small-game list names an agent species
- A new activity joins the action-sequence generator so the existing properties drive it, and its save
  fields follow `documentation/save-format.md`, with the fixture regenerated.
- **The small-game report**, behind its own environment variable, prints catch rates, kcal a day by approach
  (one snare, a line, active hunting, both) and small-game kills by species, over seeds. It prints and never
  gates; the numbers in this spec are targets for tuning by eye. The NPC and food benches are compared with
  the `baselines` branch.

## Out of Scope

- **Fishing:** rod fishing, nets, ice holes and ice thickness, fish as food sources, and the ancient cache's
  rod or net. These go to their own grilling, carrying #62's fishing notes and the recipe table.
- **Marmot**, and digging a hibernating one out of its burrow. A later ticket.
- **Seasonal effects per species** (hibernation, fat by date).
- **The level spreading by averaging with neighbouring tiles.** Filed as an idea.
- **Bait**, and animals held alive in a snare.
- **NPC people setting snares**, and so NPCs taking a player's catch from a snare.
- **Birds as game** (marsh waterfowl).
- **Removing the clue system as a whole.** A separate design issue.
- **Macronutrients** (fat and protein).

## Further Notes

- Starting on 1 July, the run meets small game in summer first. The breeding-season regrowth is what turns
  it: ground taken in autumn and winter does not come back until spring.
- NPC people struggling for food is the most pressing reason for this work. Jack called it important.
