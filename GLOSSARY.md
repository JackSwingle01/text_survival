# Text Survival

An Ice Age survival game: a person alone in a valley, surviving until the pass clears. These are the
terms the design and the simulation share.

An entry names a concept, not a piece of content. A word gets its own entry when it carries a rule of
its own: something the simulation does differently because of what it is. A thing that differs from its
siblings only by its numbers (one species, recipe, pit, effect or resource) is a member of a kind. Its
content row is its definition, and the glossary names it, if at all, inside its kind's entry. The test:
if another one could be added by editing a content file alone, it is a member.

## Needs

**Stat**:
One of the things a body must keep up: warmth, water, food, rest. Every person (player or NPC) has
all four; an animal has water, food and rest. An NPC also ranks two that are not kept up but answered:
Health, first (`Priorities.HealthPriority`: bleeding out or failing tissue is Critical, a bleed, low blood
or weak tissue Need, any harm left Want), and Dirty, last and never above Want.

**Priority**:
How urgent a stat is right now: Critical, Need or Want. Priority decides first; within a priority the
stats rank health, then warmth, then water, then rest, then food. An agent acts on its top-ranked stat.
_Avoid_: tier, level, urgency score

**Critical**:
The priority where a stat means imminent death: drop whatever you are doing.
_Avoid_: urgent, emergency

**Need**:
The priority for what it takes to survive the day, or to bring a stat back up to its baseline.
_Avoid_: wanted, required

**Want**:
The priority for anything beyond the day's survival: stockpiling, a surplus, comfort.
_Avoid_: optional, luxury

**Source**:
A place where a stat can be met right now, with what it offers there: grazing, open water, snow, a
den, a carcass, a pile, a cache.
_Avoid_: offer, patch, spot

**Route**:
The way an agent will walk to a source: the tiles in order, with the minutes and calories it costs.
_Avoid_: path, trip

**Goal**:
What a plan is for: one stat at a priority, the top-ranked one with a step. Met when the stat falls below
that priority, which is the plan's done test.
_Avoid_: aim, purpose, need (a Need is a priority)

**Plan**:
What an agent has decided to do about its goal: a checklist of steps, a done test (the goal met) and a
time limit. Made when the agent sets out, and made again only
on news: a step failing, an interrupt, the time limit. Out of steps but not done, it makes the next
trip's steps under the same plan.
_Avoid_: goal, errand, task

**Step**:
One item on a plan: a target, the verb to do there, a done test and a time limit. Walked to and done
as chosen; it is never chosen again on the way. A step that fails (refused, nothing there, no way there,
out of time) ends the plan, and the plan is made again.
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
A step pushed on the head of a plan by something that comes up on the way, after which the plan carries
on: a flee, making room in the pack. Every other interrupt ends the plan instead.
_Avoid_: sub-plan

**Interrupt**:
An event that ends a step or a plan before its done test: a stat worse than the plan's goal, a
Critical core, a failed step, the time limit, one it travels with setting out (Travelling together).
The agent plans again.
_Avoid_: abort, cancel

**Failed source**:
A source a step failed at, marked with the minute; the planner passes it over for a while, so the plan
made next does not choose it again.
_Avoid_: blacklist, exhausted

## Things in the world

**Exposure**:
What the world is doing to a body, an item or a location feature in one place right now: air
temperature (fire included), wind at it, precipitation, ground wetting, sun, and how covered it is.
_Avoid_: environment, weather effects

**Felt air**:
The one temperature that says how cold a person is where they are, read from their exposure and what
they are doing: the air, then a share for each thing that moves it (the place's own cold, wind, sun,
rain or snow, shelter, fire, torch, bedding). The shares add up to it exactly. Shown to the player as
"feels like".
_Avoid_: wind chill (one share of it), apparent temperature

**Effect**:
A state that builds up and fades under exposure and time, on a body, an item or a location feature:
wet, frozen, spoiling, and for bodies only pain, shivering. The same kind of state for all
three.
_Avoid_: status, debuff

**Wet**:
The effect of water on a body or on a wettable thing (tinder, fuel, a dressing, a garment), read as "x%
wet". At 0 it is dry and at 100 it is soaked; a body's wet cools it, and a thing's wet lights worse, burns
cooler and wears out faster.
_Avoid_: damp, moisture

**Desperation**:
How far an animal's hunger has pushed it past caution: 0 at or below its species' hungry mark, 1 at or
above its starving mark, between them in proportion. It is read from hunger, never kept. It does not
change what a hunt would cost, only what the animal will risk: the more desperate, the worse the odds of
getting hurt it will take for a meal.
_Avoid_: hunger (that is the stat), boldness, aggression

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
minds near it (frozen to the ground, buried under snow, occupied, shut), never stored. A blocking condition stands in
front of the verb until something clears it (a verb, waiting, or the world changing); a modifying
condition blocks nothing and only changes how the verb goes. A condition can hold for some and not others: a cache shuts
out who lacks the abilities it lets in, and a carcass frozen to the ground bars only hands (an animal gnaws it where it
lies).
_Avoid_: tag, flag, status

**Occupied**:
The blocking condition of a location feature predators are attending right now: wolves feeding on a
carcass, a bear in a den. It holds off people and animals that are no predators (a predator meets another in
a fight), never over what you made, and clears when the occupants leave, take fright (a flame does it), or are
met in an encounter.
_Avoid_: guarded, claimed, owned

**Light**:
How much there is to see and work by at a place, from full dark to full day. It follows the sun's height
for the season and rises and falls smoothly through dusk and dawn; a flame raises it where it burns. Dim
light makes work slower and riskier; only dark, with no flame, stops it.
_Avoid_: daylight or night as a yes or no, work hours

**Light phase**:
The part of the day the light puts it in, named from how dim the open sky is for eyes and hands and
which half of the day it is: **Day** (in full sight), **Dawn** (dim, before noon), **Dusk** (dim, after
noon, less than half dim), **Last light** (after noon, half dim or more, not yet dark) and **Night** (too
dark to work by without a flame). It follows the light, not the clock.
_Avoid_: morning, evening, twilight

**Companion**:
The one person who made the crossing with the player: named, spawned at the player's camp at the start
of a run, and living from its fire and pile like any NPC with a camp. It starts with a high opinion of
the player (Opinion).
_Avoid_: partner, ally, follower

**Interact**:
The single verb shown for a location feature that offers several (a fire, a carcass, a pile, a
cache, a shelter); it opens that feature's menu.
_Avoid_: use, open

**Pile**:
Whatever items lie on a tile, outside any cache: no limit and no protection. Any animal whose diet
takes a food in it can eat it.
_Avoid_: stash, supplies, ground items

**Cache**:
A location feature that holds food up to a capacity and keeps out every animal except those with an
ability it lists (flies, climbs, digs, strong, hands). Built or found; food buried in snow is a cache that
diggers and hands get into. An animal without hands breaks in once, which leaves it **torn open**: it lets
everyone in until a person repairs it.
_Avoid_: storage, stash, camp storage

**Ability**:
What a species' body lets it do to get at food: flies, climbs, digs, strong, hands. People have hands,
and every cache lets hands in.
_Avoid_: capability (that is what tools give a person), access

**Base scent**:
How strongly a species' body smells for its mass (1 an average mammal); a body's scent is read from it
and its weight.
_Avoid_: scent level (that is a source's strength)

**Dirty**:
An effect on a body that builds with time, sweat and carcass work and only adds to its scent. It does
not fade on its own; washing removes it, with Bloody.
_Avoid_: sweaty, grimy, unwashed

**Sore**:
An effect on a person that builds with hard work (an activity level above idle), fades slowly awake and fast
asleep, and costs a little moving and manipulation.
_Avoid_: aching, tired muscles

**Stiff**:
An effect on a person that builds asleep on the ground, less on bedding by its ground protection, and fades
within an hour or two awake. It costs a little moving.
_Avoid_: cramped, sore (that is hard work's)

**Exposed**:
Of food: reachable by a given animal, because it lies in a pile, sits at a station (a fire or a rack, working or
finished, as what it is now), or is in a cache that animal gets into.
Worked out each time, never stored.
_Avoid_: unprotected, unguarded

**Scent**:
What a source gives off to a nose, an animal's or a person's: a strength (per food; for Bloody and Dirty; for a carcass;
for Bleeding, read from how fast the body bleeds; for a body, read from its weight and its species' base
scent) scaled by a cache's scent
multiplier and, for food and a carcass, raised by its Spoiling, carried further downwind than upwind and read through the species' sense of smell. An
agent's sources add as amounts given off: their strengths combine as the root of the sum of squares,
with no cap. So do a herd's members: a nose reads a tile's scent per species, and where it smells a herd
it has every member. Piles and caches are found only by scent or by standing on their tile.
_Avoid_: smell radius, signal (signal is the wider set: noise, scent, fire light)

**Diet**:
Which foods an animal eats from piles, caches and carcasses: carnivore, omnivore or herbivore. What an
animal grazes from the ground is its species' own grazing list: every herbivore has one, and so do the
omnivores that forage.
_Avoid_: browser, grazer (as diets)

## Items

**Item**:
Anything a person can carry: a resource or gear.
_Avoid_: thing, object, loot

**Resource**:
A carried material, either discrete (counted in pieces, each with its own weight and effects: a branch,
a stick, a stone) or continuous (measured as one amount with one set of effects: water, tinder, resin).
_Avoid_: divisible, bulk, stackable

**Stack**:
All of one resource in one place (a pack, a pile, a cache, a station): its pieces, or its one amount.
_Avoid_: pile (a pile is a place that holds stacks), heap

**Piece**:
One unit of a discrete resource, with its own weight and its own effects: one cut can be spoiling while
the next is fresh.

**Spoiling**:
The effect food holds as it rots, 0 fresh to 1 fully spoiled, on each piece, each continuous stack and each
carcass. It rises every minute in a pack, on a pile, in a cache, at a station or on the carcass, faster in
warmer air and by the food's own rate (dried food never), and goes with the food through cutting, cooking,
drying and every move. Fully spoiled food stays and smells stronger, and a person's meal of food past a set
Spoiling can bring nausea; an animal's never does.
Read as "40% spoiled".
_Avoid_: spoilage, going off, decay (a carcass's rot is its Spoiling)

**Frozen**:
The effect meat, fish and carcasses hold as they freeze, 0 thawed to 1 frozen through, on each piece and
carcass. It rises every minute in air below 32 °F and falls above it, faster the further the air is from
freezing, slower the heavier the thing and the better insulated its place. Spoiling stands still by it.
Frozen meat is slower to eat, butcher and cook, never refused for being frozen; a carcass lying still on the ground can
be frozen in (a condition, read from its Frozen). Read as "60% frozen".

**Stick**:
A small piece of dead wood, about a hand's span to an arm's length: kindling, and the handle of a small
tool.
_Avoid_: kindling (that is a stick's job in a fire), twig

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
success or failure, plus any effects (wasted or saved material, an extra product, an injury, a broken
tool). One outcome is rolled per finished piece of work; whatever odds are left are the plain result.
_Avoid_: roll, event

**Step outcome**:
How one step of an activity ended: finished (it did what it set out to, or ran its minutes), refused
(it could not start, and no time passed), or interrupted (something cut it short), with the reason in
the system's words. Not an Outcome, which is how a piece of making turns out.
_Avoid_: result, status

**Project**:
Work on a recipe that is not finished yet, keeping its progress: on the tile for something placed, as
an unfinished item in the pack for something carried.
_Avoid_: job, task, build in progress

**Transformation**:
Inputs at a station being turned into a recipe's result by the station, with no person working: meat
cooking at a fire, a hide curing on a rack. It makes a different thing and never goes back, which is
what tells it from an effect. Its rate comes from the exposure at the station. One with no input held (snow
melting at a fire) is set going and, while the tile has snow, takes it and adds its result each unit of
work until its cap waits there (`Ongoing` in the code).
_Avoid_: job, project (a project is a person's work), process

**Station**:
A location feature that works transformations, with room for a set number at once: a fire, a curing
rack.
_Avoid_: workbench, slot (say a station's room), crafting station

## How the game is built

**Feature**:
A piece of gameplay the player meets, such as a new location, weather type, animal, recipe, effect,
condition, item, verb, terrain or discovery.
_Avoid_: feature on its own for something at a place (say location feature)

**Location feature**:
Anything at a place that can be seen, used or taken from: a fire, a shelter, a bed, a pile, a cache, a
carcass, a herd, prints, a stand of trees, a berry bush, forage ground, a lake, a rock overhang. What the
place itself is (its terrain, or the named place it belongs to) is not a location feature. Location
features are told apart by the verbs they offer, not by sub-kinds.
_Avoid_: thing, structure, landmark, site feature, object

**Harvestable**:
A location feature you gather from again and again, whose supply runs down and may regrow: a berry
bush, deadfall, a stand of trees, forage ground.
_Avoid_: pool, patch, resource node

**Small game**:
Prey too small to live as agents (hare, ptarmigan): ambient on every land tile, read from the ground's
density (richer where a hotspot such as a game trail is hidden) and how far it has been taken down, and made into a carcass only when a snare or a hunt takes
one. Every taker draws from the same stock, which regrows over weeks. Small animals that behave (fox,
raven) are agents, not small game.
_Avoid_: small animals (a fox is small but an agent), critters

**Shelter**:
A location feature that keeps weather off a person, built or natural: a lean-to, a pitched tent, a
rock overhang, a cave.
_Avoid_: structure, building

**Surface**:
The ground at a place as it is: snow depth, the top snow's packing, slush, crust, mud, dampness,
standing liquid and its ice. One read gives it (underfoot at a place), and every effect of the
ground (traversal, footing hazard, search, wetting, drinkable water) is worked out from it alone.
_Avoid_: surface summary, ground state (the column the physics steps, which only Ground and its tests read)

**Trodden**:
How packed by feet a place's snow is, from 0 to 1. An edge's trodden amount comes from completed
crossings, each walker by its weight, saturating so the first count most; it settles away in about a
month, and snow fallen on it since its last stamp hides it until the next. Read at an edge's half of a
tile, it raises the top snow's packing. Trail tiers (trace, path, trail) are derived from it. A tile's
trodden amount comes only from time spent on it (grazing, bedding, feeding, working), stamped every
15 minutes on the clock (a lot), an average over the tile; it settles away in a fortnight, and is read
within the tile (Ground.Within). From 0.2 the tile reads as trodden ground, such as a bedding ground.
_Avoid_: path wear, trail wear

**Discovery**:
A location feature or items hidden at a place until searching turns them up.
_Avoid_: find, hidden feature

**Clue**:
What a forager notices before searching a place, drawn from what grows there, the ground, the sky, the
hour and the animals near: an authored line, not a trace an agent left. A resource clue points to a
focus and pays off when that focus is chosen; a scavenge clue leaves remains when the search ends.
_Avoid_: hint, sign (a sign is a real trace)

**Sign**:
What a location feature tells about the agent that left it and when: tracks, a kill, a cold fire,
grazed ground. A sign is a reading of one location feature, never a thing of its own, and a person has
it only once they have noticed it. It shows what can be seen of the trace (its kind, count, direction
and age), never what it means. A living agent is noticed, not read as a sign.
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
_Avoid_: task, job, action

**Refusal**:
Why a verb can't start now, naming what is missing and how much where getting it would help.
_Avoid_: error, block, requirement

**Tutorial**:
A once-per-game teaching line, kept so it never repeats (the day-1 line about gathering fuel before
dark). Not a refusal, a status or narration.
_Avoid_: hint, tip

**Forecast**:
A system's rough, probabilistic expectation of how its own part of the world goes on, worked out
from the world as it is now and assuming everything else stays that way; the same for the player and
every other person. A forecast
may assume its own agent goes on tending what it started (a fire fed in the order it catches),
and still assumes everything else stays as it is.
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
An animal living on what it finds (forage, piles and carrion, carcass meat and a dead person's flesh)
because no hunt pays it: what it does, not a kind of animal. Ravens and foxes, mostly.
_Avoid_: carrion (that is the food, not the animal), flock

**Herd**:
The animals of one species on one tile, from a lone bear to a hundred caribou: what they make
together, not a thing of its own. A herd smells of all its members (Scent). A pack is a herd of wolves or hyenas, those whose company line is above a stranger's start, so their herd is only those they think well of (Opinion).
_Avoid_: group, flock

**Cohesion**:
How strongly an animal sticks with its group, from a bear's none to a caribou's strong pull: going
somewhere its kin aren't costs it more, and under attack it holds with them. Its kin are its company
(Opinion), of any species. People travelling together keep with each other by the same rules, at one
cohesion for every person.
_Avoid_: herding instinct, sociality

**Travelling together**:
An agreement between two people to keep together, held by both and saved: no leader. While it holds,
one setting out from the other's tile interrupts the other, asleep or not, and is followed to where it
is going; one alone with nothing at Need waits for the other coming, or goes to the nearest within sight;
a trip to where none of them are costs more (Cohesion). A stat at Critical, or a plan at Need, is seen to
first, and nothing stops a person eating, drinking or warming up. It ends when either thinks less than
nothing of the other (Opinion), when one dies or leaves the world, or when either ends it. Sharing a camp
is not travelling together.
_Avoid_: following, party, group

**Proposal**:
What one person puts to another on its tile: give it something, ask it for water or food, come with me,
go your own way. A person at Need for water or food asks too, before going for its own: the player
is offered a give for ten minutes, and letting it lapse is the refusal. The other decides from its own needs and its opinion of the one proposing, at once, and
its answer is a line in the log; when it says no, the line says why. A gift moves its opinion of the giver
(more when it was needed); asked, it hands over only what it holds beyond its camp's stock; it comes along
only thinking well enough of the one asking and with nothing at Critical. Parting needs no consent.
_Avoid_: command, order, request, invite

**Camp**:
The place an agent lives from for now: a person's pile and bed, an animal's den. A person has one camp at a
time, made on purpose (Make camp); a fire lit elsewhere does not make one, and an old camp's pile stays where it was.
_Avoid_: home, base

**Memory**:
What an agent has seen and remembers of the world, kept through one interface for every agent. A person's
holds their map, the ground as last seen, piles and caches, fires, dangers; an agent that knows the land
reads the slow world as it is and keeps only what moves. It can be out of date or wrong.
_Avoid_: beliefs, knowledge, explored

**Opinion**:
What one agent thinks of another particular agent, -1 to 1: zero a stranger, below zero one who has
wronged it. Every agent may hold one of any other, people and animals alike, each side its own. It
starts a little above zero for one of its own species and at zero otherwise; time on the same tile
raises it (only from zero up, and only so far), apart it fades back toward the start, and an attack
leaves both sides below zero. What it witnesses (on the tile and awake) moves it too, by one table of rows
(`OpinionWriters`): a kindness closes a share of the gap to its row's ceiling, a wrong subtracts, and the
last few causes are kept beside it for the telling. One counts as **company** when the holder's opinion of it is at or above
its species' company line and the holder would not run from it: an animal's herd, its side in a fight
and its cohesion are its company. A person keeps the camp of the person it thinks best of, above a
threshold, among those who came before it (the player first), and makes none of its own while that camp stands; a companion starts thinking well of the player.
_Avoid_: familiarity, relationship, bond

**Settling pass**:
A step of making the world, run before the player's game begins and only when asked for: a band sets
out from the starting camp for the crossing and is simulated for ten days. Whoever reaches the far side
leaves the world; the rest live on as ordinary NPCs, and the player arrives when it ends. A marcher
walks by day when nothing is at Need (hunger is marched through), halts before dusk, starts into the
pass only warm and watered, and stops for nothing once in it. The march belongs to the pass and ends
with it: nothing of it is in a save.
_Avoid_: migration, pre-simulation

**Household**:
The people of the band who set out thinking well of each other (Opinion), two to four of them. During the settling
pass, household members ahead on the way pull a marcher on past the dusk halt and past any stat short
of Critical. After it a household is only their opinion of each other.
_Avoid_: family, group

**Observer mode**:
A development view of a world with no player in it: the whole map as it truly is, not anyone's
Memory, with time run at a chosen rate and people, animals or things placed by hand to watch what
the world does.
_Avoid_: debug mode, god mode, spectator, fog-of-war off

**Playtest log**:
A record of one play session in the browser (`?log`): every call the page made to the game with its
wall-clock time, the player's marks and drawers opened, and a save now and then. Replayed on a fresh
client from its seed, it rebuilds the same world. The CLI keeps its own with `--log FILE`: a line for each
command with its wall-clock and game time, the player's tile and the journal lines it printed, appended
across the many processes one run is played in.
_Avoid_: telemetry, analytics, journal (the journal is the player's own log of the game)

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
_Avoid_: capacity (that is one of the five)

**Capacity**:
How much of one thing a body can still do, from none to whole: moving, manipulation, consciousness,
sight, hearing. Read from its tissue, its blood and breath, and its effects. Blood and breath are
not capacities; they feed them. Capacities are the body's own business: nothing outside a body
reads one.
_Avoid_: stat (that is a need), ability (that is what a species can get at)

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
_Avoid_: ability (that is what a species can get at), stat (that is a need), attribute, skill

**Vitality**:
How near death a body is: the lowest of its breath, its blood and its consciousness, read from tissue and blood
alone (effects disable but never kill). At zero the body is dead: its death is named that moment, for people and
animals alike, and dead is read from that name, never worked out again. It is the player's health bar.
_Avoid_: health (in code and rules; the bar's label is fine), hit points, condition

**Fitness**:
One overall read of what a body can do right now, taken from its faculties but vision against a fresh body of its
kind. Nothing inside a body reads it; it is for whoever is looking at the body: a fight's threat and courage, a
hunter singling out the weakest.
_Avoid_: vitality (that is how near death), condition

**Injury**:
One hurt on a body, where it landed (a region, and a site within it such as a hand): its kind (cut,
puncture, bruise, burn, frostbite, fracture), how deep it reaches, and whether it is open, bleeding,
dressed or infected. A tissue's condition is read from the injuries on it; healing closes injuries.
_Avoid_: wound (in code and rules; fine in narration), damage (that is how hard a blow is), hurt

**Bleeding**:
Of an injury: how fast it bleeds, as a share of a full bleed (a severed limb), set by the blow and
clotting on its own. A body bleeds the sum of its injuries', at most a full bleed. A cut bleeds
outside; a bruise or fracture whose bone or organ bleeds bleeds inside. Not an effect.
_Avoid_: blood loss (that is the blood gone)

**Open**:
Of an injury: skin broken, by a cut, a puncture, a burn or frostbite, until it heals closed. Only an
open injury takes a dressing or becomes infected; a bruise is never open, though a bone or organ
under it can still bleed inside.
_Avoid_: exposed (that is food an animal can reach), raw

**Frostbite**:
An open injury at a hand or a foot, from the cold that hand or foot feels: the air and the wind at it,
less what is worn on it, worse when wet. It takes the skin first and the muscle beneath as it goes on,
and heals like any wound. The core does not bring it.
_Avoid_: frozen (that is food or ground)

**Remedy**:
An item a body uses, like food, to answer an effect: a dressing (stops bleeding and keeps a wound
clean while it is on), a cleanser (clears an infection) or a draught (drunk or chewed; eases a
symptom over hours). Raw medicines count, weaker than the made ones.
_Avoid_: treatment item, medicine (that is the forage category), cure, heal

**Infection**:
Of an open injury: 0 to 1. Undressed, it builds with the wound's open size, faster on a Dirty or Bloody
body; a dressing stops it (a fibre wrap only halves it), and dressed or closed it fades. Past 0.4 it
**festers**: it grows, hurts, and the injury stops healing and stays open until a cleanser brings it
below. Past 0.5 it brings a fever.
_Avoid_: sepsis, rot

**Fever**:
An effect a festering wound brings: it heats the core, drains water and clouds the mind, and fades once
every infection is back below 0.5. It never kills by itself; heat and thirst do.
_Avoid_: illness (the wider class: cough, nausea)

**Nauseous**:
An effect a bad meal brings on: spoiled food, more the further gone, or now and then raw meat. When it
comes on the body loses part of its stomach and some water; it clouds the mind, refuses eating while
severe, and fades in hours. Juniper, chewed, eases it.
_Avoid_: food poisoning, sick, vomiting

**Cough**:
An effect a long chill brings on: it builds each hour by how hypothermic the body is, spoils sleep (it
heals and rests less) and costs a little breath, and fades slowly on its own, over a day or more. Pine
needles, chewed or as tea, leave the body soothed, and a cough fades three times as fast.
_Avoid_: cold, chest infection, sick

**Dressed**:
Of an open injury: under a dressing, for the hours it has left. A dressed injury clots three times as
fast; wet, a dressing wears out twice as fast, unless it stays on when wet (the sealed bandage).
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
_Avoid_: fight, battle, combat (for the meeting itself)
