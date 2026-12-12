Last modified: 2026-12-12

# Band: a tribe game in turns on the existing sim

*A direction for the game, from a brainstorm with Jack on 2026-12-12. Nothing here is decided or
built. It is for review: keep, change or drop.*

## The idea

You lead a band, not one person. Each turn is a day. At dawn you set each person's goal for the day.
Through the day everyone acts on their own mind, with your goal added to their own needs. At dusk
those who come back say what they did and why. Night passes and the next turn begins.

It is Civ crossed with RimWorld, played on the sim we already have. The planner, priorities,
activities, recipes, stations, caches, weather and body physics stay as they are. What changes is who
the player is, and how often they decide.

## Why this direction

The sim has had more work than the gameplay. Today the player uses it as one survivor with stat bars,
and most of what is built (other people's minds, opinions, the ecology, stations, caches, renewal)
runs where the player rarely looks. Leading a band puts those systems in front of the player: every
person is a body under the same physics, every goal goes through the same planner, and the camp is
built from the same recipes.

## The turn

- **Dawn.** A goal for each person or small work group. Yesterday's goals carry over, so a quiet
  morning costs a few seconds.
- **Day.** It plays at speed, or skips to dusk. No control during the day at first. If it is missed,
  the one control to add is a **recall**: everyone drops what they are doing and comes back to camp.
- **Dusk.** A report from those who came back: what they got, what went wrong, and the reason the
  planner already has for it.
- **Night.** Everyone sleeps. The turn ends.

## Goals are the activities we already have

A goal is a target plus a priority handed to the planner. Each kind is something an NPC already does,
or nearly does:

- **Forage** a resource at a place: fuel, plants, stone, bark.
- **Trap:** set snares on a stretch of ground, or check them.
- **Hunt** a herd or an area.
- **Build** a project at camp.
- **Process:** run the stations, such as racks, curing and cooking.
- **Keep** the fire, the water, or watch a cache.
- **Scout:** walk somewhere new and come back.
- **Research** (below).

A goal goes in at **Need**. A person who is cold, thirsty, hungry or hurt sees to that first, and a
stat at Critical drops everything. Shortage therefore costs work before it costs lives. A band hungry
in late winter misses half its goals, and the dusk report says who and why ("Tor came back early: he
was at Need for food"). The player never has to be told the band is starving: they watch their plans
fail for that reason.

## A shorter year, every day played

No day is skipped. The year is shorter instead. That makes two clocks, and every system has to say
which one it is on:

- **The fast clock stays real:** minutes and hours. Heat balance, fire, travel, work, wetness and
  drying, bleeding, frostbite, sleep, water. A night at −30°C kills at the same rate it does now.
- **The slow clock is counted in seasons:** anything that takes days or weeks. On a short year,
  real rates would lose their bite: a three-week wound would outlast two seasons.
- **Spoiling stays on the fast clock** (revised while building #967): raw meat spoils in hours, and three
  times as fast it would rot a noon kill by supper and dried meat on the rack.

One constant sets the season's length, and every slow rate is written as a share of a season, so the
year can be tuned without touching each rate. **Decided 2026-12-12: 30 days a season, 120 turns a
year.** A real season is about 91 days, so slow rates run about three times as fast as they do now. At
about a minute a turn, a year is about two hours, and a game that starts in autumn reaches winter
about 30 minutes in.

What is on the slow clock today (a first pass, by grep, not checked line by line):

| What | Where | Today |
|---|---|---|
| Injury healing | `injuries.json` (`healDays`, `skinDays`), `Body.Heal`, `Region.Heal` | days per injury kind |
| Healing pace | `BodySurvival.NormalDayHealingHours`, `BaseHealingPerHour` | per hour |
| Infection, fever | `Infection.cs`, `injuries.json` rates | per hour, over days |
| Forage regrowth | `Pools.ForageRespawnHours` (672 h, four weeks) | hours |
| Small game breeding | `SmallGame.BreedingStartDay`, `BreedingEndDay` | day of year |
| Animal renewal | `Population` `RenewalRow` (season days, `BirthsPerHeadPerDay`) | day of year, per day |
| Seasons, daylight, temperature | `Weather.SeasonAt`, `DayOfYear`, `SeasonalRanges` | 365-day year |
| Body reserves | `BodySurvival.ReserveBurn`, `KcalPerKgFat`, `KcalPerKgMuscle` (fat and muscle, Forbes) | kcal, real rates |

**Decided 2026-12-12: body reserves move to the slow clock.** At real rates starvation takes weeks, so
in a 30-day winter a band would lose weight but rarely die of hunger. Instead, a kilogram of fat or
muscle is worth a third as many kcal, for burning and for putting on alike, so weight moves about three
times as fast for the same deficit or surplus. Meals, and the kcal burned in a day, stay on the fast
clock: what a person eats and spends each day is real. Everything that reads the reserves (basal
metabolism from lean mass, the Forbes fat-to-muscle split, deprivation) then swings three times as
fast, which is the point. It is a change to the body model, not a tuning, and it changes the current
single-person game's balance too.

The split is hard to reverse and every later system has to pick a side, so it gets a decision record
when the first slow rate moves.

## Research

**A technology is a set of recipe rows a person knows.** Recipes already define both crafting and
building, so research is a gate on content that already exists. Unlocking one adds recipes, stations
and verbs, and those plug into exposure, spoiling and boldness like everything else.

How a band learns:

- **By doing.** Each day of related work moves a person toward the next technology in that line.
  Setting snares moves toward deadfalls; running racks moves toward smoking. A band discovers what it
  works at without planning to.
- **By research as a goal.** Someone spends the day working bone at the fire: a day's work given up
  for faster progress. Food today or a needle in two weeks. A breakthrough has visible odds each day,
  as fire-starting does.
- **By teaching, at the fire in the evening.** A technology only one person knows dies with them.
  Who knows what is always worth knowing, and elders, weak in body, carry the most.
- **From neighbours.** Bands left by the settling pass may know what yours does not: a reason to stay
  on good terms.

The lines, from the Upper Palaeolithic:

- **Shelter:** windbreak → lean-to → hide tent → mammoth-bone hut (Mezhyrich).
- **Clothing:** hide wraps → eyed bone needle → tailored, layered clothing. The biggest single gain in
  cold survival; eyed needles appear about 40,000 years ago.
- **Food storage:** drying rack → smoking → storage pits dug into frozen ground → bone grease (boiling
  with fire-heated stones).
- **Trapping:** snares → deadfalls → pit traps → fish weirs and nets.
- **Hunting:** spear → spear-thrower → driving herds.
- **Fire:** carrying embers → stone-lined hearth that holds heat → fat lamps for work after dark.
- **Animals:** wolves tolerated near camp → dogs. Opinion already lets this happen without authoring.

## Camp

Camp is where the band's progress shows. Structures are recipes placed on the map, and each changes
physics that is already modelled:

- **Shelter** lowers exposure for whoever sleeps in it.
- **A thorn or bone fence** adds to the boldness a predator needs to come in.
- **Racks and a smoking hut** are stations.
- **Storage pits** are caches, kept by the abilities they let in.
- **A stone hearth** holds heat through the night on less fuel.
- **A latrine away from the water** ties to Dirty and infection.

Layout matters because the physics does: a rack far from the fire dries slowly, and a cache upwind of
the wolves' ground brings them to the door. Later, a hunting camp at the ford and caches across the
valley are the band's territory: the Civ side.

## The band over years

- **Births** come from surplus: fat in store at the end of winter means births the next season.
  Children grow on the slow clock. They are mouths for years before they are hands.
- **Newcomers:** survivors of the settling pass and stragglers join a camp that is warm and fed.
- **The leader** is a person in the band. How readily people take your goals depends on what they
  think of the leader, which is Opinion. Shared food and good kills raise it; a cache lost through
  neglect lowers it. When the leader dies a successor takes over with less standing, and a rival
  thought of better can split the band.
- **A run ends** when the band dies out. Campaign goals could be a band of a given size, getting
  through a great cold, or crossing the pass with everyone fit to travel.

## Risks

- **The planner becomes the game.** Once the day plays itself, the NPC planner is what the player
  judges. If routine work fails with no reason the player can read, they blame the game, not the band.
  The NPC bench becomes a quality bar for play, not a report on the side.
- **Watching can be dull.** RimWorld works because something always goes a little wrong. The dusk
  report has to carry a story most days, and the recall may be needed sooner than expected.
- **The slow clock touches the body model.** Faster reserves change the balance of everything that
  feeds or starves a body, NPCs and animals included; the balance report and the benches will move.
- **Turn count.** 120 turns a year is a two-hour year. Children reaching hunting age in 12 years is
  about 1,440 turns, so aging needs its own rate: generations cannot run on the year as it stands.

## Considered and dropped

From the same brainstorm, for whoever reopens this:

- **Dropping into a person for the fight** (a tactical layer, like Total War's battles). Dropped
  because combat is not where it needs to be to carry that weight.
- **Skipping quiet days or weeks.** Dropped in favour of the shorter year, so every turn is a day.
- **Multiplayer.** Parked. The turn makes night the sync point, which answers the "whose clock"
  question if it comes back.
- **The Long Song** (knowledge passed down as songs that go stale). Dropped: it leaned on Memory,
  which is one of the weaker systems.
- **The Larder** (moving autumn's food through to spring, fat versus lean) lives on inside this: it
  is what the band's year is about, and fat versus lean is still worth adding.

## The prototype

A band of four in the current valley, on 30-day seasons, from autumn through winter:

- the dawn: duties set with five goals: forage, trap, hunt, build, process;
- a dusk report that gives reasons;
- one research line: drying rack → smoking;
- two camp structures: lean-to and storage pit.

It answers three questions:

1. Are the choices at dawn still interesting in the second week?
2. Does the dusk report make clear why the day went as it did?
3. Does finishing a lean-to or a smoking rack feel like progress?

New code, in order:

1. A turn controller in `GameHost`: dawn, the day, dusk, night.
2. A goal handed to the planner at Need for a named person.
3. The season-length constant, with each slow rate moved onto it.
4. Recipes gated by the technologies a person knows.
5. The band screen and the dusk report.
