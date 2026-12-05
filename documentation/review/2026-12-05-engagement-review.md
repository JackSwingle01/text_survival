Last modified: 2026-12-05

# Engagement review: toys, decisions, and the world doing the playing

The rebuild, read against the first half of "Your Game Must Do These 2 Things" (engagement): every small
interaction should be pleasing in itself, like a toy; a game is a series of interesting decisions, not a series of
challenges; and a game built world-first, with no activity designed first, is a place rather than a game. The
evidence is the [blind playtest](2026-12-04-blind-playtest-answers.md) and my own play of `main` at `9beffe6`
(seed 7, CLI, Release).

## What I saw

**Doing nothing is safe.** I idled from 09:00 with stops off. Shivering came at 12:57 and hypothermia at 17:18
(Body 93.4°F). I then slept 600 minutes and woke at 98.9°F "by a fire" I had never lit. `--dev` shows Hesk's day:
they took sticks and tinder, came back with 2.2 kg of berries and 471 g of roots, ate, stocked the pile, and kept a
fire going. After two days with 0 kcal in the stomach, fat had fallen only from 11.9 to 11.5 kg. What finally
lowered vitality, to 62%, was dehydration, not hunger.

**The companion plays better than the player.** In the same hour, my "Forage for food" in the camp forest
found tinder, chaga, a stick, a pine branch and fibre, under "You've found a rich patch. (jackpot luck)". Hesk
came back with berries. To the player they show as about twenty "Hesk puts down …" lines a day.

**The core verbs are dice.**
- Start a fire: one minute, "Hand drill 35% +15% Tinder = 50%", then "The fire fails to catch". You can only retry.
- Hunt small game at camp: "Catch 1%" for 30 minutes.
- Forage: a timer, then a list of what turned up.

None of the three asks the player anything once it has started. The principles' fourth goal is "Agency: your
choices caused this outcome, not dice rolls", and the first verbs a player meets break it.

**Effort goes to the world.** Since 2026-11-28 there have been 154 commits. Those under `rebuild/Sim/Minds`
(the AI of NPCs and animals) are the largest single group at 51, about a third. `rebuild/Web` has 49, mostly
legibility. `rebuild/Sim/Fire`, the game's best toy, has 11. The playtester's quit points were "the sixth food
forage, still nothing edible" and "walking 20 tiles back out of a sealed pocket". Neither is about how deep the
world is.

## Read against the video

**1. The world is the environment, and the player isn't needed in it.** The video's warning is about environment
art, and here it applies to simulation. Hesk's trip kits, Wants and routes are deep, but from the player's seat
they do one thing: they take the decisions away. Hesk stocks the fuel, finds the food and lights the fire, so
Hesk is doing the activity in the player's place. The playtest's flattest moment was "a world with one other
person in it and no relationship at all". The NPC work is not wasted. Today it simply comes out as service, when
it should come out as pressure.

**2. Hunting and fire are hard because of numbers, not because of decisions.** The video says making an activity
harder (more health, shorter time) appeals only to a small niche. What most players want are decisions they have
to think about. A 1% hunt and a 50% drill both make you sit through a roll. The pieces that would make them
decisions already exist:
- signs that are remembered (#716)
- small-game quality shown on the map (#736)
- snares you choose where to set and when to check (#745)
- the fire's heat ladder, which the playtester called "the hidden skill of the game"

They sit behind verbs that never ask a question.

**3. The "but" test.** The video's test is to say your game in one sentence and see whether a *but* sits in the
middle. Try it on the game as it plays: "Cross the pass in the east, *but* …". Nothing fits after the *but*:
- hunger costs almost nothing in a week
- the camp is stocked for you
- nothing in the season or the trail punishes waiting

The principles are full of *buts*, such as butcher here or drag it home, stay for the forage or beat the dark.
The game in its first hours has none. #482 ("the first hours ask nothing of the player") is the same finding from
Jack's own playtest.

**4. No vertical slice.** There are 65 recipes, a mammoth coat among them, and the first five minutes are a coin
flip. The video's rule is not to make ten weapons until the first one feels good.

## Proposals, ranked by how much each changes the first hour

**1. Hesk as a "but", not a servant.** The cheapest big change.
- Hesk eats from the shared pile, sits by your fire, and shivers when it dies.
- They stop lighting the player's fire and stocking the player's camp unasked.
- Their acts at camp are summed up ("Hesk brought in berries and sticks while you were out"), not listed line by
  line.
- The decision this creates: feed two or travel light. "A companion who shivers at night would have made me care
  about fuel far more than my own warmth bar." That is the playtest's #2 want, and it ties to #704.

**2. A cost of waiting: the tribe's trail goes cold.**
- The tribe went east. Its signs (fire scars, prints, a dropped tool) are real world signs on a route to the
  pass, and they fade, using the decay the signs system already has.
- Go early and you can follow the trail, but you are under-equipped. Gear up first and you go safer, but blind.
- This is the run's central *but*. It is also the video's appeal half, done the Pacific Drive way: the fantasy
  ("catch up to your people") suggests the mechanic.
- Hunger with teeth (#206) is the second clock. It should land next, not first: it adds pressure, but no
  direction.

**3. Make the fire the first toy.** It is the game's first act and its deepest system.
- Starting it: a few minutes of drilling rather than one, with the odds read from inputs the player chose:
  - the tinder (birch bark beats grass)
  - the wind cut (in the lee of the overhang or in the open)
  - how long to keep drilling, paid for in sweat and energy
- Once caught, the fire shows its stage (ember, flame, coals) and how hot it is. Feeding it is the heat ladder
  in plain sight: sticks now, or save the oak for when it can take it.
- This is the video's sword that "makes a really nice sound": the act the player repeats most should feel good
  on its own.

**4. Make food verbs honest and give them a decision.**
- A food forage that finds no food says so, and says what grows here and where the player remembers better
  ground.
- No "jackpot" banner over a pile of tinder: that was the moment the playtester stopped trusting the food system.
- Where the odds are near zero, "Hunt small game" says why ("no game sign here") and where the memory or the map
  holds sign.
- The snare line (#699) is the hunt that asks questions (where to set, when to check, what else comes for the
  catch). It should be the main way to get food early, not the 1% hunt.

**5. A slice gate before more world.**
- Pause new NPC and animal behaviour work until the first night passes a gate taken from the principles' own
  design tests:
  - from the start, a player reaches a decision in under 5 minutes where two players would choose differently
  - idling through day 1 is unsafe
  - every core verb (fire, forage, snare, shelter, walk) asks the player something and says why it came out as
    it did
- Measure it with the blind playtest agent (#652), run on each change.
- Track the debrief's "when did you want to quit" and "when did you feel clever" answers as the metric.

## What not to do

- **Add content.** More recipes or species won't help: the playtester had a spear and no reason to use it.
- **Fix it with harder numbers.** A colder start or thinner stores, on their own, would give #482 the pressure
  it lacks but not the decisions. They are a "challenge" fix in the video's sense, and only worth doing alongside
  proposals 1 to 3.
- **Hide the NPC simulation.** Point it at the player instead: Hesk's needs, and the tribe's trail, are the same
  minds with a different output.
