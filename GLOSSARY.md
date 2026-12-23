# Text Survival

An Ice Age survival game: a person alone in a valley, surviving until the pass clears. These are the
terms the design and the simulation share.

An entry names a concept, not a piece of content. A word gets its own entry when it carries a rule of
its own: something the simulation does differently because of what it is. A thing that differs from its
siblings only by its numbers is a member of a kind. Its
content row is its definition, and the glossary names it, if at all, inside its kind's entry. The test:
if another one could be added by editing a content file alone, it is a member.

## Needs

**Stat**:
One of the things a body must keep up or answer, in code `Stat`. Five are kept up: warmth, water, food, rest and
company; every person has all five, an animal water, food, rest and company. Two are answered, not kept up: Health,
ranked by `Priorities.HealthPriority`, and Dirty, last and never above Want. Each stat's priority is a goal on the
ladder; a store, upkeep, the march and a **job** are goals too, but no stat.

**Company**:
The stat for being with one's own kind. It drains apart from them, faster the higher the species'
cohesion, so a caribou alone needs its herd within an hour and a half and a bear never does. Beside them it fills
by the square root of what it thinks of each of its kind there, summed: in about an hour beside one it thinks of
at the seeded opinion, faster in a bigger group, or in a quarter of an hour of two people talking. Its goal is
planned as every stat's, the fill at each tile its source's rate, so a herd farther off beats a pair next door
when its fill makes up for the walk. With none of its kind made out, it goes to where it last saw one it thinks well
of, by its memory alone, and looks outward from there; remembering none, it skips, and the Need holds with no plan
until it sees one of its kind. Never Critical for any kind. Its Want starts at half and is held short of full. Too little makes sleep lighter: it repays less.
_Avoid_: loneliness, morale, social need

**Food**:
The stat for what the body has eaten: its stomach and its fat, read against the fat it is used to, `Mind.FatUsedToKg`.
Critical when starving, a Need when hungry or short of its fat, a Want until sated, and None once sated: the fat at its
target and the stomach fed. What the camp keeps for later is the food **store**'s, a goal of its own.

**Store**:
What a camp keeps on its pile for later, a goal that is no stat: water, food and fuel, kept by its people unasked, and
materials, kept only when asked. Each has two lines, as a Need has: it is wanted once below the lower,
`Priorities.StockWantedPct` of its top-up line, and a plan seeing to it holds the Want until the store is at the
top-up line. It counts only what is on the camp's pile, so a stocking trip's Want lasts until the haul is home. The fuel
store is the fire beyond tonight, of the fuel on the pile: warmth wants only tonight's fuel, and counts the pack's too.
Wanted only by day, with a camp to bring the haul home to tonight, and never above Want.
_Avoid_: hunger, calories, nutrition

**Upkeep**:
The goal of keeping one's tools fit: a blade dull past `Deciding.SharpenAtPct` is sharpened. A goal that is no stat:
it is of the tools, not the body. Never above Want: it weighs half in the **Want pick**. In code `GoalKind.Upkeep`.
_Avoid_: maintenance, kit

**Kit**:
The carried load: what `Deciding.PackKit` packs for a trip. Fixing the kit, with no trip, is an item of the **idle
tier**: at camp, putting down what is not in the kit and taking up what is.
_Avoid_: gear, loadout

**Priority**:
How urgent a goal is right now: Critical, Need or Want, or none. Priority decides first; within Critical and Need, goals
rank in the ladder's order, `Priorities.Ladder`, and an agent acts on its top-ranked goal with a step; among Wants,
the **Want pick** chooses. A plan of the **idle tier** has no priority, `Priority.None`, so any goal at a priority
displaces it.
_Avoid_: level, urgency score

**Ladder**:
The order the mind's goals rank in within Critical and Need, by their kinds, `Priorities.Ladder`; Wants go to the
**Want pick**, and below Want is the **idle tier**. It is the only chooser of goals: a detour is the only break-in that keeps the plan, and an interrupt ends it.
_Avoid_: hierarchy

**Critical**:
The priority where a stat means imminent death: drop whatever you are doing.
_Avoid_: urgent, emergency

**Need**:
The priority for what it takes to survive the day, or to bring a stat back up to its baseline.
_Avoid_: wanted, required

**Want**:
The priority for anything beyond the day's survival: a camp's stores, comfort, upkeep and every **job** asked. A stat
with nothing to top up, its body sated, is at no priority at all, so the other Wants get their turn; with no Want that
has a step, the **idle tier** chooses.
_Avoid_: optional, luxury

**Want pick**:
How a mind with nothing at Need or worse chooses among its Wants. A **job** with a step comes first. With none, one of
its own is drawn at random, as likely as its goal's fixed
weight is of theirs together, and planned; a Want its planner has no step for drops out and the draw is made again
from the rest, so each planner runs at most once. Water and food, and the camp's water, food and fuel stores, weigh 2, upkeep 0.5, and every other
goal 1. The draw is
on the agent's own stream, so a run replays; a plan drawn holds until it ends, and no other Want of its own ends it, only
something worse or a job. In code
`Deciding.WantPick` and `Priorities.WantWeight`.
_Avoid_: roulette, random Want

**Idle tier**:
What a mind does with no Want that has a step, `Deciding.Idle`. Out of its active hours it sleeps. In them it draws,
unweighted, among the items past their lines: wash, fix the **kit**, nap, talk, take finished things off the fire,
explore a leg, a snack of one meal from what lies here at any hunger; an item with no step drops out and the draw is
made again. Each is a one-step plan at no priority, done once. With none applying, it waits on no plan.
_Avoid_: idling, chores, fallback

**Source**:
A place where a stat can be met right now, with what it offers there: grazing, open water, snow, a
den, a carcass, a pile, a cache.
_Avoid_: offer, patch, spot

**No-source response**:
What a goal's planner does when it knows no source, declared by that planner and never by the ladder: explore, as
food, water and fuel do; search from where it last saw them, as company does for one it remembers; or skip, as
company does remembering none. A skipped Need is held with no plan and counts as nothing the agent can act on: no
gate that waits for nothing at Need waits on it.
_Avoid_: fallback, default

**Route**:
The way an agent will walk to a source: the tiles in order, with the minutes and calories it costs.
_Avoid_: path, trip

**Goal**:
What the ladder ranks and a plan is for: a small record of what it is for, whose camp gets its takings, how much
satisfies it and, optionally, how. Its what is a stat, a **store**, a recipe, new ground, a person, upkeep, the kit or the march;
its how is said only of hunting. A stat's goal is its what alone. In code `Goal`, its what a `GoalKind`. A plan's goal is the
top-ranked one with a step, at Want the one the Want pick drew, or the idle tier's pick at no priority; met when it falls
below that priority, which is the plan's done test.
_Avoid_: aim, purpose, need

**Plan**:
What an agent has decided to do about its goal: a checklist of at least one step, a done test and a
time limit. Made when the agent sets out, and made again only
on news: a step failing, an interrupt, the time limit. Out of steps but not done, it makes the next
trip's steps under the same plan. Work done where the agent stands, a sleep, a warm-up at the fire, a hunt from camp,
is a plan of one step at its own tile, whose verb does whatever the goal's planner does there; so every plan reads
its detours and interrupts at a step. The plan in force is the one not yet ended; walking it is not deciding.
_Avoid_: goal, errand, task

**Job**:
A **goal** another asked of a person: a band's leader at dawn, or one who asked "would you...?" or "come with me":
a store of water, food, fuel or materials stocked at the asker's camp, food by hunting or snares only, a recipe made, the
racks fed, **explore**, or **come along**. The asker chooses how much: litres, kcal, kilograms, kills or new tiles,
the default a store full for the camp's people, fuel for three nights, one kill or thirty tiles, listed in
`AskableJobs`. It sits on the ladder at Want, comes before the person's own Wants in the **Want pick**, ends a plan for one
of them, and is met at its amount, when it is let go. A job
already held whose next step is only the walk back to its camp ends none, as it may only wait there. Any
Need of the person's own outranks it. Nothing ends it at dusk: unmet, it carries on the
next day, and the dusk report says how far it has come. A person holds one at a time; asking another replaces it,
asking the same again carries it on. Its takings go to the asker's camp; the person's own camp stays where it was. In
code, `Mind.AskedGoal`.
_Avoid_: duty, order, assignment

**Explore**:
A job with no destination: the explorer goes for ground it has never seen, one leg at a time. Each leg is a walk to
the nearest **frontier** tile from which it can still walk back to camp before dusk, and before its stomach, its water and
what it carries of each run down to hunger or thirst, and from which it would find its
way home; on arrival it picks the next. When no frontier tile leaves that time, the leg is home. It is met once it has
seen the new tiles asked, or at camp with no frontier within a day's walk, or within what a full stomach and a packed kit last. The dusk report says what each member found on ground new to them: kinds of
ground new to the band's list, water, herds, and the sign of what hunts. In band play a leader sets it at dawn; in the
game a person is asked it through "would you...?".
_Avoid_: scout, survey, wander

**Frontier**:
The edge of what an agent has seen, by its own memory and never the world: a tile whose ground it knows, that it has
not stood on, beside a tile it has never seen. In code, `Frontier`.
_Avoid_: fog line, unexplored edge

**Step**:
One item on a plan: a target, the verb to do there, a done test and a time limit. Walked to and done
as chosen; it is never chosen again on the way. A step that fails ends the plan, and the plan is made again.
_Avoid_: action, task, waypoint

**Target**:
Where a step is done: a tile, or an agent followed to wherever it is.
_Avoid_: destination

**Done test**:
What must be true for a step or a plan to be ticked off, read from the state, not from what changed
since it began: arrived, carrying at least an amount, the source spent, out of every predator's reach,
the goal met.
_Avoid_: condition

**Time limit**:
How long a step or a plan may run before it counts as failed: about twice its forecast.
_Avoid_: budget, timeout

**Detour**:
A step pushed on the head of a plan by a fact on the way, after which the plan carries on with the same
steps: a flee, making room in the pack at a source, stanching a Critical bleed, and, at a step, a Need beside the
plan's met from what is in hand, each listed in `IStepper.Detours`.
_Avoid_: sub-plan

**Interrupt**:
News that ends a plan before its done test: the runner's own, in `PlanRunner.Interrupt`, and the mind's,
in `IStepper.Interrupts`. The agent plans again.
_Avoid_: abort, cancel

**Stop**:
An activity ended before its minutes by a rule read each minute, in `Sim.Step` and the scheduler; the
mind then decides again. Not an interrupt, which ends a plan. In code, `StopKind.Stopped`.
_Avoid_: interrupt

**Failed source**:
A source a step failed at, marked with the minute; the planner passes it over for a while, so the plan
made next does not choose it again.
_Avoid_: blacklist, exhausted

## Things in the world

**Exposure**:
What the world is doing to a body, an item or a location feature in one place right now: air
temperature and a fire's heat, wind at it, precipitation, ground wetting, sun, and how covered it is.
_Avoid_: environment, weather effects

**Felt air**:
The one temperature that says how cold a person is where they are, read from their exposure and what
they are doing: the air, then a share for each thing that moves it. The shares add up to it exactly. Shown to the player as
"feels like".
_Avoid_: wind chill for the whole of it, apparent temperature

**Effect**:
A state that builds up and fades under exposure and time, on a body, an item or a location feature:
wet, frozen, spoiling, and for bodies only pain, shivering. The same kind of state for all
three.
_Avoid_: status, debuff

**Wet**:
The effect of water on a body or on a thing that soaks it up, as most solids but stone and bone do, read as "x%
wet". At 0 it is dry and at 100 it is soaked; a body's wet cools it, and a thing's wet lights worse, burns
cooler and wears out faster. What is foraged comes up as wet as the ground's weather has left it.
_Avoid_: damp, moisture

**Desperation**:
How far an animal's hunger has pushed it past caution: 0 at or below its species' hungry mark, 1 at or
above its starving mark, between them in proportion. It is read from hunger, never kept. It does not
change what a hunt would cost, only what the animal will risk: the more desperate, the worse the odds of
getting hurt it will take for a meal.
_Avoid_: boldness, aggression, and hunger but for the stat

**Injury chance**:
How likely a hunt is to leave the hunter hurt, worked out from its species, the hunters it has with it
and the quarry. A hunt is a food source to an animal only if its kill chance clears a floor and its
injury chance is no more than the animal will risk at its desperation.
_Avoid_: danger, risk score

**Deprivation**:
A state from an unmet need for food, water or rest: hungry, thirsty, tired. It wears a body down
without harming it, and it lifts when the need is met; nothing treats it. It is read each minute from
the body's stores, never stored. On the faculties it acts only through consciousness, blood or
wasting; hunger and thirst also slow healing. It never alone stops a verb: its endings are collapsing asleep, and death from thirst or starvation.
_Avoid_: discomfort, debuff, need effect

**Sleep debt**:
The minutes a body has been awake that sleep has not yet repaid. It drives tiredness, which is felt
only past a normal waking day, and it repays faster the deeper it runs.
_Avoid_: energy, fatigue, rest meter

**Condition**:
What a verb sees about a location feature or an item: a fact read from its effects, its place and the
minds near it, never stored. A blocking condition stands in
front of the verb until a verb, waiting or the world changing clears it; a modifying
condition blocks nothing and only changes how the verb goes. A condition can hold for some and not others: a cache shuts
out who lacks the abilities it lets in, and a carcass frozen to the ground bars only hands.
_Avoid_: tag, flag, status

**Occupied**:
The blocking condition of a location feature predators are attending right now: wolves feeding on a
carcass, a bear in a den. It holds off people and animals that are no predators, never over what you made; another predator
meets the occupants in a fight. It clears when the occupants leave, take fright, or are met in an encounter.
_Avoid_: guarded, claimed, owned

**Ground air**:
The air standing over a place, the top layer of its ground. It takes up what the ground gives off, wind clears it toward
the wider air, and what cooling air cannot hold settles as dew. Everything dries into it, the ground included, and the
fuller it is the slower they dry; a fire makes its own room. Worked out with the ground, never saved.
_Avoid_: humidity stat, air dampness

**Sun**:
How high the sun stands, by the day of the year and the hour: the one source of day and night. Light, the sun's
warmth on bodies and things, the air's swing from afternoon to dawn and the hours animals keep are all read from it.
_Avoid_: daytime, and a season's sunrise or sunset hour kept anywhere else

**Light**:
How much there is to see and work by at a place, from full dark to full day. It follows the sun's height
for the season and rises and falls smoothly through dusk and dawn; a flame raises it where it burns and around it,
less the farther off, and a hotter fire farther. Dim light makes work slower and riskier and shortens sight to what
stands in it; only dark, with no flame near, stops work, and even then a person sees the tiles next to them.
_Avoid_: daylight or night as a yes or no, work hours

**Light phase**:
The part of the day the light puts it in, named from how dim the open sky is for eyes and hands and
which half of the day it is: **Day**, **Dawn**, **Dusk**, **Last light** or **Night**. `Weather.LightPhaseAt` holds
where each begins. It follows the light, not the clock.
_Avoid_: morning, evening, twilight

**Companion**:
The one person who made the crossing with the player: named, spawned at the player's camp at the start
of a run, and living from its fire and pile like any NPC with a camp. It starts with a high opinion of
the player.
_Avoid_: partner, ally, follower

**Interact**:
The single verb shown for a location feature that offers several; it opens that feature's menu.
_Avoid_: use, open

**Pile**:
Whatever items lie on a tile, outside any cache: no limit and no protection. Any animal whose diet
takes a food in it can eat it.
_Avoid_: stash, supplies, ground items

**Cache**:
A location feature that holds food up to a capacity and keeps out every animal except those with an
ability it lists. Built or found; food buried in snow is a cache that
diggers and hands get into. An animal without hands breaks in once, which leaves it **torn open**: it lets
everyone in until a person repairs it.
_Avoid_: storage, stash, camp storage

**Ability**:
What a species' body lets it do to get at food: flies, climbs, digs, strong, hands. People have hands,
and every cache lets hands in.
_Avoid_: access, and capability but for what tools give a person

**Base scent**:
How strongly a species' body smells for its mass; a body's scent is read from it
and its weight.
_Avoid_: scent level but for a source's strength

**Dirty**:
An effect on a body that builds with time, sweat and carcass work and only adds to its scent. It does
not fade on its own; washing removes it, with Bloody.
_Avoid_: sweaty, grimy, unwashed

**Sore**:
An effect on a person that builds with hard work, anything harder than busy hands, fades slowly
awake and fast asleep, and costs a little moving and manipulation.
_Avoid_: aching, tired muscles

**Stiff**:
An effect on a person that builds asleep on the ground, less on bedding by its ground protection, and fades
within an hour or two awake. It costs a little moving.
_Avoid_: cramped, sore

**Exposed**:
Of food: reachable by a given animal, because it lies in a pile, sits at a station as what it is now, or
is in a cache that animal gets into.
Worked out each time, never stored.
_Avoid_: unprotected, unguarded

**Scent**:
What a source gives off to a nose, an animal's or a person's: a strength scaled by a cache's scent
multiplier and, for food and a carcass, raised by its Spoiling, carried further downwind than upwind and read through the species' sense of smell. An
agent's sources add as amounts given off: their strengths combine as the root of the sum of squares,
with no cap. So do a herd's members: a nose reads a tile's scent per species, and where it smells a herd
it has every member. Piles and caches are found only by scent or by standing on their tile.
_Avoid_: smell radius, signal

**Diet**:
Which foods an animal eats from piles, caches and carcasses: carnivore, omnivore or herbivore. What an
animal grazes from the ground is its species' own grazing list: every herbivore has one, naming pasture
fields, and so do the omnivores that forage, naming the forage table's foods.
_Avoid_: browser and grazer as diets

**Pasture**:
A herbivore's food on a forage pool that no person sees or forages, in two fields: grass, the ground's
growth, and shrub, twigs, buds and leaves. Each forage table says how much of each a tile of it holds; a tile's
grazing capacity for a herbivore is that, times the tile's density, times what is left of each field it
eats after grazing. Grazing a field never thins a person's finds.
_Avoid_: browse and grass as items; fodder, which in code is anything grazed, a field or an item

## Items

**Item**:
Anything a person can carry: a resource or gear.
_Avoid_: thing, object, loot

**Resource**:
A carried material, either discrete, made of pieces, as every solid is, or continuous, one amount with one set
of effects, as what pours or spreads is: water, honey, tallow, resin and wax.
_Avoid_: divisible, bulk, stackable

**Stack**:
All of one resource in one place: its pieces, or its one amount.
_Avoid_: pile, heap

**Piece**:
One unit of a discrete resource, with its own weight and its own effects: one cut can be spoiling while
the next is fresh, one handful of tinder wet while the next is dry.

**Spoiling**:
The effect food holds as it rots, 0 fresh to 1 fully spoiled, on each piece, each continuous stack and each
carcass. It rises every minute in a pack, on a pile, in a cache, at a station or on the carcass, faster in
warmer air and by the food's own rate, and goes with the food through cutting, cooking,
drying and every move. Fully spoiled food stays and smells stronger, and a person's meal of food past a set
Spoiling can bring nausea; an animal's never does.
Read as "40% spoiled".
_Avoid_: spoilage, going off, decay

**Stagnant**:
The effect water holds when it was drawn from still water while that was not ice, 0 to 1 by the share of it that was,
mixed by weight with the rest of a container's water. Which sources are still is content. Drinking Stagnant water,
carried or straight from the source, can bring nausea, more the more of it; heat clears it. Running water, melted snow
and melted ice are never Stagnant, and neither is the water standing on the ground. A drink takes fresh water where it
stands over Stagnant water carried. Someone with hands neither drinks nor draws Stagnant water until thirst is bad
enough, the level the nausea row names; before that it goes for fresh water. It pours Stagnant water it carries out
where at least as much fresh water is there to take, and takes none into it otherwise. An animal drinks it as it comes.
Read as "50% stagnant".
_Avoid_: dirty water, foul, contaminated

**Frozen**:
The effect anything holding water takes in the cold, 0 thawed to 1 frozen through, on each piece and carcass: food
and raw hides always, what soaks water up once damp enough. It rises every minute in air below 32 °F and falls above it, faster the
further the air is from freezing, slower the heavier the thing, the more water it holds and the better insulated its
place; the sun and a fire's own heat thaw it, a pack's things as near the fire as who carries them. Not the same as wet: wet is how much water a thing holds,
frozen how much of that is ice. Spoiling stands still by it, and a frozen thing barely dries. Frozen food is slower to eat
and cook and a carcass to butcher, never refused; a frozen draught takes longer to drink; of carried
water what is liquid is drunk, poured or washed with first, and drinking its ice is slow and costs heat; frozen tinder takes no spark, a frozen hide is stiff and is not worked,
and frozen wood goes on a fire as slightly wetter wood. What is foraged comes up as frozen as its ground has left it; a
carcass lying still on the ground can be frozen in. Read as "60% frozen".

**Stick**:
A small piece of dead wood, about a hand's span to an arm's length: kindling, and the handle of a small
tool.
_Avoid_: kindling for the stick itself, twig

**Firewood**:
Wood cut to burn, only ever made with an axe, from a felled tree or big deadfall.
_Avoid_: log, chopped wood, split wood

**Trunk**:
A felled tree lying where it fell: the firewood still to cut from it, a piece at a time, over as many
trips as it takes.
_Avoid_: log, felled log

**Gear**:
A tool, weapon, garment or accessory, held one at a time, with its own condition that wears down.
_Avoid_: equipment, kit

## Making things

**Recipe**:
How one thing is made: what goes in, the tools by capability, what the place must have, the work, the
result, and what can go differently. The work is done by a person or by a station. Crafting and
building are both recipes.
_Avoid_: blueprint, formula, craft option

**Result**:
What a recipe makes when nothing goes differently: the thing the menu shows.
_Avoid_: output, product

**Repair**:
A recipe whose result is not a new thing but a share of one held piece of gear's missing condition
made good: mending a garment, sharpening a blade. The piece keeps its identity, and what went in
joins its parts record. Its target is the gear kind it works on.
_Avoid_: fix, restore

**Outcome**:
One way a finished piece of work can turn out besides the plain result, with its base odds: a
success or failure, plus any effects. One outcome is rolled per finished piece of work; whatever odds are left are the plain result.
_Avoid_: roll, event

**Step outcome**:
How one step of an activity ended: finished, refused or interrupted, with the reason in the system's
words. Not an Outcome, which is how a piece of making turns out.
_Avoid_: result, status

**Project**:
Work on a recipe that is not finished yet, keeping its progress: on the tile for something placed, as
an unfinished item in the pack for something carried, or on a pile once a dead person's kit is laid there.
_Avoid_: task, build in progress

**Transformation**:
Inputs at a station being turned into a recipe's result by the station, with no person working: meat
cooking at a fire, a hide curing on a rack. It makes a different thing and never goes back, which is
what tells it from an effect. Its rate comes from the exposure at the station. Melting snow at a fire holds no input: set going, it takes the tile's snow while there
is any and adds its result each unit of work until its cap waits there. In code, `Ongoing`.
_Avoid_: project, process

**Station**:
A location feature that works transformations, with room for a set number at once: a fire, a curing
rack.
_Avoid_: workbench, slot, crafting station

## How the game is built

**Feature**:
A piece of gameplay the player meets, such as a new location, weather type, animal, recipe, effect,
condition, item, verb, terrain or discovery.
_Avoid_: feature alone for something at a place

**Location feature**:
Anything at a place that can be seen, used or taken from: a fire, a shelter, a bed, a pile, a cache, a
carcass, a herd, prints, a stand of trees, a berry bush, forage ground, a lake, a rock overhang. A place's
terrain, and the named place it belongs to, are not location features. Location
features are told apart by the verbs they offer, not by sub-kinds.
_Avoid_: thing, structure, landmark, site feature, object

**Harvestable**:
A location feature you gather from again and again, whose supply runs down and may regrow: a berry
bush, deadfall, a stand of trees, forage ground.
_Avoid_: pool, patch, resource node

**Small game**:
Prey too small to live as agents: ambient on every land tile, read from the ground's
density and how far it has been taken down, and made into a carcass only when a snare, a hunt or a raid on a den takes
one. Every taker draws from the same stock, which regrows over weeks. Small animals that behave
are agents, not small game.
_Avoid_: small animals, critters

**Shelter**:
A location feature that keeps weather off a person, built or natural: a lean-to, a pitched tent, a
rock overhang, a cave.
_Avoid_: structure, building

**Surface**:
The ground at a place as it is: snow depth, the top snow's packing, slush, crust, mud, dampness,
standing liquid and its ice. One read gives it, and every effect of the ground is worked
out from it alone.
_Avoid_: surface summary, and ground state but inside Ground

**Trodden**:
How packed by feet a place's snow is, from 0 to 1. An edge's trodden amount comes from completed
crossings, each walker by its weight, saturating so the first count most; it settles away in about a
month, and snow fallen on it since its last stamp hides it until the next. Read at an edge's half of a
tile, it raises the top snow's packing. Trail tiers are derived from it, and in any season a tier eases a
crossing of the edge: it takes a share of the terrain's, mud's and water's slowdown off, and lowers the shortest crossing. A tile's
trodden amount comes only from time spent on it, stamped on a fixed clock, an average over the tile; it settles away in a fortnight,
and is read within the tile. From 0.2 the tile reads as trodden ground, such as a bedding ground.
_Avoid_: path wear, trail wear

**Discovery**:
A location feature or items hidden at a place until searching turns them up.
_Avoid_: find, hidden feature

**Sign**:
What a location feature tells about the agent that left it and when: tracks, a kill, a cold fire,
grazed ground. A sign is a reading of one location feature, never a thing of its own, and a person has
it only once they have noticed it. It shows what can be seen of the trace, never what it means. A living agent is noticed, not read as a sign.
_Avoid_: clue, evidence

**System**:
The one owner of a set of rules about the world, such as fire, body, ground, weather, animals, fights,
making or travel. Its rules live only there; everything else asks it.
_Avoid_: manager, module, service

**Verb**:
Something an agent could do here and now, offered with its refusal, odds and cost in time. A move in
a fight is a verb too, costing seconds rather than minutes.
_Avoid_: action, combat action, option, command

**Activity**:
A verb an agent has chosen and is carrying out.
_Avoid_: task, action

**Refusal**:
Why a verb can't start now, naming what is missing and how much where getting it would help.
_Avoid_: error, block, requirement

**Tutorial**:
A once-per-game teaching line, kept so it never repeats. Not a refusal, a status or narration.
_Avoid_: hint, tip

**Forecast**:
A system's rough, probabilistic expectation of how its own part of the world goes on, worked out
from the world as it is now and assuming everything else stays that way; the same for the player and
every other person. A forecast
may assume its own agent goes on tending what it started, and still assumes everything else stays as it is.
_Avoid_: prediction, simulation, estimate

**Combat forecast**:
Combat's forecast of how a fight between these agents, as they are now, would go: the chance of a kill,
an injury or a death on each side. Whether to hunt, flee, stand, press, or take or yield a kill is
decided from it.
_Avoid_: kill chance, hunt odds, kill table, contest forecast

**Noticing**:
An agent becoming aware of another agent or of a sign by sight, scent or sound, decided the same way
for people and animals: what the watcher can sense, and how closely it is looking, against what the
other gives off or how plain the sign is.
_Avoid_: detection, vigilance, spotting

**Body plan**:
What a species' body is built from: its mass and build, limbs and gait, muscle, natural weapons and
sense organs.
_Avoid_: species stats, kind

**Agent**:
Anything that decides and moves in the world on its own: a person or an animal.
_Avoid_: actor, entity, unit

**Opportunist**:
An animal living on what it finds
because no hunt pays it: what it does, not a kind of animal. Ravens and foxes, mostly.
_Avoid_: carrion, flock

**Herd**:
The animals of one species on one tile, from a lone bear to a hundred caribou: what they make
together, not a thing of its own. A herd smells of all its members. A pack is a herd of wolves or hyenas, those whose company line is above a stranger's start, so their herd is only those they think well of.
_Avoid_: group, flock

**Cohesion**:
How strongly an animal sticks with its group, from a bear's none to a caribou's strong pull: going
somewhere its kin aren't costs it more, apart from them its company drains faster, and under attack it holds with them. Its kin are its company,
of any species. People travelling together keep with each other by the same rules, at one
cohesion for every person.
_Avoid_: herding instinct, sociality

**Come along**:
The job of travelling together, held by one person: asked "come with me" and agreed, it follows the one who asked
until released. It is company with the one who asked, a Want as every job is, from when the one it follows
moves away from it until it is beside them
again; one standing still pulls it from nothing. Their setting out stops what it is doing, asleep or not, and it then
drops any Want of its own to follow. It is never met: only a release ends it. Its
company is the plain stat. Any Need of its own is seen to first. It ends when either thinks less than
nothing of the other, when one dies or leaves the world, or when either ends it. Sharing a camp
is not travelling together.
_Avoid_: following, party, group

**Proposal**:
What one person puts to another on its tile: give it something, ask it for water or food, come with me,
would you...?, go your own way. A person at Need for water or food asks too, before going for its own: the player
is offered a give for ten minutes, and letting it lapse is the refusal. The other decides from its own needs and its opinion of the one proposing, at once, and
its answer is a line in the log; when it says no, the line says why. A gift moves its opinion of the giver;
asked, it hands over only what it holds beyond its camp's stock; it comes along, or takes on
a **job**, at the amount asked, only thinking well enough of the one asking, with nothing at Critical and knowing how;
a job's takings go to the asker's camp. Going its own way releases any job, and needs no consent.
_Avoid_: command, order, request, invite

**Camp**:
The place an agent lives from for now: a person's pile and bed, an animal's den. A person has one camp at a
time, made on purpose; a fire lit elsewhere does not make one, and an old camp's pile stays where it was.
_Avoid_: home, base

**Memory**:
What an agent has seen and remembers of the world, kept through one interface for every agent. A person's
holds their map, the ground as last seen, piles and caches, fires, dangers; an agent that knows the land
reads the slow world as it is and keeps only what moves. It can be out of date or wrong.
_Avoid_: beliefs, knowledge, explored

**Opinion**:
What one agent thinks of another particular agent, -1 to 1: zero a stranger, below zero one who has
wronged it. Every agent may hold one of any other, people and animals alike, each side its own. It
starts at 0.2 for one of its own species, so strangers of its kind keep it company, and at zero otherwise; time on the same tile
raises it toward a cap, never from below zero, apart it fades back toward the start, and an attack
leaves both sides below zero. What it witnesses on its tile while awake moves it too, by the rows of
`OpinionWriters`: a kindness closes a share of the gap to its row's ceiling, a wrong subtracts, and the
last few causes are kept beside it for the telling. One counts as **company** when the holder's opinion of it is at or above
its species' company line and the holder would not run from it: an animal's herd, its side in a fight
and its cohesion are its company. A person keeps the camp of the person it thinks best of, above a
threshold, among the player and those who came before it, and makes none of its own while that camp stands; a companion starts thinking well of the player.
A death changes no one's opinion: seeing the body unlearns it.
_Avoid_: familiarity, relationship, bond

**Settling pass**:
A step of making the world, run before the player's game begins and only when asked for: a band sets
out from the starting camp for the crossing and is simulated for as many days, and with a band
as large, as the new world was asked for. Whoever reaches the far side leaves the world; the rest live on as ordinary
NPCs, and the player arrives when it ends, or when it is stopped part way. A marcher
walks by day when nothing but hunger is at Need, halts before dusk, starts into the
pass only warm and watered, and stops for nothing but its own Critical once in it. The march belongs to the pass and ends
with it: nothing of it is in a save.
_Avoid_: migration, pre-simulation

**Slow clock**:
A year of 120 game days, 30 to a season, while a day keeps its 24 hours. The calendar and the rules
that run by it are on the slow clock: healing, infection, regrowth, births and arrivals, and how fast fat
and muscle are spent. A game day is about three calendar days to them. Hunger, thirst, cold, fire and
spoiling are on the fast clock, the hours of the day. In code, `SlowClock`.
_Avoid_: compressed year

**Household**:
The people of the band who set out thinking well of each other, two to four of them. During the settling
pass, household members ahead on the way pull a marcher on past the dusk halt and past any stat short
of Critical. After it a household is only their opinion of each other.
_Avoid_: family, group

**Observer mode**:
A development view of a world with no player in it: the whole map as it truly is, not anyone's
Memory, with time run at a chosen rate and people, animals or things placed by hand to watch what
the world does.
_Avoid_: debug mode, god mode, spectator, fog-of-war off

**Band**:
The people who start out together at the camp. In the settling pass they are the marchers; in band
play they are the people the player leads from outside, asking each a **job** at dawn, which they hold until it is
met, and reading the dusk report of how far each has come. The player is no agent in a band's world.
_Avoid_: colony, clan

**Playtest log**:
A record of one play session in the browser: every call the page made to the game with its
wall-clock time, the player's marks and drawers opened, and a save now and then. Replayed on a fresh
client from its seed, it rebuilds the same world. The CLI keeps its own with `--log FILE`: a line for each
command with its wall-clock and game time, the player's tile and the journal lines it printed, appended
across the many processes one run is played in.
_Avoid_: telemetry, analytics, and journal but for the player's own log

## Bodies

**Damage**:
How hard a blow is, measured in tissue condition: a tissue of toughness 1 in a body of reference
size loses one whole condition for every unit it takes. Weapons, bites and falls are all on this one
unit.
_Avoid_: damage scale, hit points, 0-1 damage

**Toughness**:
How many units of damage a tissue takes to destroy. It grows with the size of the body. How much of
it one blow meets depends on the kind of blow: a point meets little of the soft tissue it passes, a
club little of the flesh and all of the bone. What a blow does not meet, it passes on.
_Avoid_: armor, hardness

**Body function**:
What a part of the body supplies, from none to whole: moving, manipulation, breath, blood,
consciousness, sight, hearing, digestion. Organs supply them in proportion to their condition, the
muscle supplies moving and manipulation, and an effect takes from them. Five of them are the
capacities; blood and breath feed those, and digestion is the gut's, read by eating and healing
alone. In code, `BodyFunction`.
_Avoid_: capacity

**Capacity**:
How much of one thing a body can still do, from none to whole: moving, manipulation, consciousness,
sight, hearing. Read from its tissue, its blood and breath, and its effects. Blood and breath are
not capacities; they feed them. Capacities are the body's own business: nothing outside a body
reads one.
_Avoid_: stat, ability

**Crippled**:
Of a faculty: at zero, so every verb that needs it is refused. Hands are crippled when no arm works
at all; one working limb, however weak, is not crippled.
_Avoid_: incapacitated, disabled

**Lame**:
Speed is crippled: the body cannot walk.
_Avoid_: immobile, downed

**Consciousness**:
The capacity for being awake and clear-headed. A blow to the head, lost blood, cold, pain and going
without sleep or water all lower it.
_Avoid_: alertness, awareness

**Unconscious**:
Consciousness is at zero. The limbs and the eyes give nothing, so speed, dexterity, perception and vision are at zero and
every verb that needs a faculty is refused; strength stays above zero. Time passes until the body
comes round or dies.
_Avoid_: incapacitated, knocked out, downed

**Faculty**:
What a body can do right now, from its capacities and its build: strength, speed, dexterity,
perception, vision. Faculties are all that anything outside a body reads of it: a verb is refused when the
faculty it needs is at zero, and slowed by how far that faculty is below whole. Vision is how far a
body sees, from its eyes and its consciousness; no verb needs it, and fitness leaves it out.
_Avoid_: ability, stat, attribute, skill

**Vitality**:
How near death a body is: the lowest of its breath, its blood and its consciousness, read from tissue and blood,
which thirst thins, since effects disable but never kill. Thirst lowers it and never ends it. At zero the body is dead: its death is named that moment, for people and
animals alike, and dead is read from that name, never worked out again. It is the player's health bar.
_Avoid_: hit points, condition, and health anywhere but the bar's label

**Fitness**:
One overall read of what a body can do right now, taken from its faculties but vision against a fresh body of its
kind. Nothing inside a body reads it; it is for whoever is looking at the body: a fight's threat and courage, a
hunter singling out the weakest.
_Avoid_: vitality, condition

**Injury**:
One hurt on a body: the region and the site within it where it landed, its kind, how deep it reaches, and whether it is open, bleeding,
dressed or infected. A tissue's condition is read from the injuries on it; healing closes injuries.
_Avoid_: damage, hurt, and wound anywhere but narration

**Bleeding**:
Of an injury: how fast it bleeds, as a share of a full bleed, set by the blow and
clotting on its own. A body bleeds the sum of its injuries', at most a full bleed. A cut bleeds
outside; a bruise or fracture whose bone or organ bleeds bleeds inside. Not an effect.
_Avoid_: blood loss

**Open**:
Of an injury: skin broken, by a cut, a puncture, a burn or frostbite, until it heals closed. Only an
open injury takes a dressing or becomes infected; a bruise is never open, though a bone or organ
under it can still bleed inside.
_Avoid_: exposed, raw

**Frostbite**:
An open injury at a hand or a foot whose skin has cooled below freezing. It takes the skin first and the
muscle beneath as it goes on, and heals like any wound. The core does not bring it.
_Avoid_: frozen

**Numb**:
Of hands or feet: an effect of their skin cooling, before any frostbite. The skin cools and warms over
minutes, by the air at it, what is worn on it and the wind through that, and wet. Numb hands are clumsy, numb feet
slow the walk, and both pass as they warm.
_Avoid_: frostnip, cold hands

**Tucked**:
Of hands an activity leaves with nothing to do, such as walking or resting: kept inside what is worn on
the chest, and as warm as that makes them.
_Avoid_: pockets, sheltered

**Remedy**:
An item a body uses, like food, to answer an effect: a dressing, a cleanser, or a draught that eases a
symptom over hours. Raw medicines count, weaker than the made ones.
_Avoid_: treatment item, cure, heal, and medicine but for the forage category

**Infection**:
Of an open injury: 0 to 1. Undressed, it builds with the wound's open size, faster on a Dirty or Bloody
body; a dressing stops it, and dressed or closed it fades. Past 0.4 it
**festers**: it grows, hurts, and the injury stops healing and stays open until a cleanser brings it
below. Past 0.5 it brings a fever.
_Avoid_: sepsis, rot

**Fever**:
An effect a festering wound brings: it heats the core, drains water and clouds the mind, and fades once
every infection is back below 0.5. It never kills by itself; heat and thirst do.
_Avoid_: illness

**Nauseous**:
An effect a bad meal or drink brings on: spoiled food, more the further gone, now and then raw meat, or Stagnant
water. When it
comes on the body loses part of its stomach and some water; it clouds the mind, refuses eating while
severe, and fades in hours. Juniper, chewed, eases it.
_Avoid_: food poisoning, sick, vomiting

**Cough**:
An effect a long chill brings on: it builds each hour by how hypothermic the body is, makes sleep
heal and rest less, and costs a little breath, and fades slowly on its own, over a day or more. Pine
needles, chewed or as tea, leave the body soothed, and a cough fades three times as fast.
_Avoid_: cold, chest infection, sick

**Dressed**:
Of an open injury: under a dressing, for the hours it has left. A dressed injury clots three times as
fast; wet, a dressing wears out twice as fast, unless it stays on when wet.
_Avoid_: bandaged, treated

## Danger

**Boldness**:
How much an animal is willing to risk right now, from its nature, hunger, numbers and what it is
defending.
_Avoid_: morale, courage, aggression

**Threat**:
How dangerous something looks to an animal weighing whether to press it: the harm the combat forecast
says it could do.
_Avoid_: danger score, strength

**Resolve**:
What is left of an animal's boldness once threat, fire and pressure are weighed against it. High
resolve presses; when it is gone the animal backs off or flees.
_Avoid_: margin, nerve, morale

**Encounter**:
One meeting between agents close enough to act on each other, from the moment they are aware of
each other until one side leaves or dies. Combat is the system that runs it; an encounter may end
without a blow.
_Avoid_: fight, battle, and combat for the meeting itself
