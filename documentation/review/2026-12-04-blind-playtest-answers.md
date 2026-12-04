Last modified: 2026-12-04

# Blind playtest: debrief and what the player felt was missing

An agent played the rebuild's CLI blind, two runs, and narrated as a first-time player. Its logs are
[run 1, seed 7](2026-12-04-blind-playtest-run1-seed7.md) and [run 2, seed 11](2026-12-04-blind-playtest-run2-seed11.md).
This file holds its answers to the questions put to it after the runs: a player debrief, and what it felt was
missing. The two were asked separately (see the debrief's note). Afterwards it read the code and checked all of
this against it: [codebase review](2026-12-04-blind-playtest-codebase-review.md).

## How it was played

- **Build:** `rebuild/Cli`, Release, published from commit `7189402` (main on 2026-12-04).
- **Blind:** the agent could touch only a folder holding the published binary and a launcher. It read no
  source, docs or DLLs, didn't use `--dev`, and had no web access. It learned the game only from what the
  game printed and the command list from `help`.
- **Driving it:** each call was one process, `play.sh [--seed N] "load run.json" "cmd" ... "save run.json"`,
  usually a few commands at a time, reacting to the output.
- **Run 1, seed 7:** no goal given. It played to the end of day 4 (stopped at day 5 02:58), alive, in about
  115 calls.
- **Run 2, seed 11:** told only "the win condition is to travel to the mountain pass on the east side of the
  map". It won on day 7 15:27 ("You crossed the pass... The run is won.") after about 170 calls. It was the
  same agent as run 1, so it already knew the controls.
- **Caveat:** the agent knows survival-game conventions and reads every line of output. A human playing
  for the first time is likelier to skim and to get stuck on what it worked out, so its confusions weigh
  more than its successes.

## Debrief

A standard player debrief, asked after both runs. The agent answered from memory, with no more play and no
rereading of its logs. Its session had been cut back to the end of run 2 first, so it had not yet been asked
what felt missing (the next section) and had seen no code. Lightly edited for format.

### Recall

**Walk me through what happened.**

*Run 1 (seed 7, no goal):*
- It started at a forest camp with an overhang, a hand drill, 180 g of tinder, and a companion, Hesk, "who
  never did anything I could see".
- Two hand-drill fires failed; birch bark got the third to catch.
- It spent four days in a small radius: foraging, feeding the fire, stuffing moss and fibre into the shelter,
  sleeping.
- "Forage for food" in the forest gave tinder and moss again and again, under "jackpot luck" banners. Food
  came only from plains and one southern clearing, in handfuls of roots and berries.
- It never saw an animal. It made stone tools, a bone knife and a spear it never used.
- It ended day 4 hypothermic after a wait ran past the fire dying and it slept through shivering.

*Run 2 (seed 11, goal: the pass in the east):*
- A fire kit on day 1, then east through a valley ringed by mountains, a long canyon, and a snowstorm on an
  open plain.
- A river, and a line of rock tiles across it: stepping stones. "I felt very clever." Then it learned it could
  have walked round the river's source anyway.
- Wall after wall of north–south ridges, two near-hypothermic nights, a dead-end pocket on day 6.
- On day 7 a one-tile rock corridor through the last ridge was the pass: "You cross the pass… The run is won."

**What do you remember most?**
1. Stepping off the last rock tile onto the river's far bank. The best moment of both runs.
2. Waking at "warmth 50% (critical), Body 94.3°F, Hypothermic", because a fire it thought it had lit hadn't
   caught, and nothing told it.
3. "Jackpot" next to a pile of tinder while starving: "that's the moment the food system lost my trust".

### Mental model

**What was the goal?**
- Run 1: none was stated. It assumed "survive", and took day 4 as the finish line it had been given.
- Run 2: "cross the mountain pass in the east", from us; the game never said it. The only hint in play was the
  opening line, "Separated from the tribe in the crossing". The `map` command's named places ("Pass
  Approach", "The Pass Proper", "Far Side") were the guide, and it noticed them only once over the top.

**Hunger.**
- Its guess at the rules:
  - the stomach holds kcal (about 1500 at the start) and drains around 100 kcal an hour when active
  - the food % is stomach fill; "(want)" becomes "(need)" at about 30%
  - an empty stomach burns body fat (11.9 kg at the start, about 0.1 kg a day, "which seemed slow")
  - effects: "Hungry" up to 100%, then "foggy head" (a small fire-odds penalty) and "Consciousness 90%"
  - starving to death must exist further out, but in 7 days at food near 0% vitality never left 100%
- Confidence: high that hunger isn't a short-term threat; medium on the fat-burn rate.
- Evidence: fat went 11.9 → 11.4 kg over four days; "Hungry 100%" held 60+ hours with vitality at 100%; the
  want→need flip came at 29%.
- "The game made me *feel* starving (a red-ish 'need' for days) while the body said I was fine. I stopped
  believing the bar."

**Temperature.**
- Its guess at the rules:
  - `body` shows "feels" as air plus terms for wind, sun, snow, shelter and fire
  - core temperature drifts toward what clothing (1.15 clo) lets "feels" pull it to
  - warmth % is a buffer from core temperature, with "need" and "critical" bands; shivering from about 97°F,
    hypothermia about 94–95°F
  - wetness is a separate % that rain, marsh and snow raise and a fire dries in about 30 minutes; it makes cold
    worse
  - an improved shelter keeps you warm after the fire dies
- Confidence: medium-high on the shape, low on the numbers.
- Evidence: the `body` breakdown ("Shelter +10°F, Fire +103°F"); a night at 100% in a moss-stuffed overhang with
  no fire; 94°F after sleeping in the open at 36°F.
- What it couldn't square: "feels 113°F" by a fire while warmth fell; "Wind +16°F" in a snowstorm; summer
  with heavy snow at 21°F; "frozen ground" on a 47°F day.

**Crafting.**
- Its guess at the rules:
  - a recipe needs materials plus tool *properties* ("cutting", "striking", "sewing", "light", sometimes "a
    fire burning"), and any item with the property counts. A thrown "Stone" hunting weapon counts as
    striking, "which I'd never have guessed".
  - some crafts can fail and eat their inputs; the flint knife did, and that recipe showed no failure chance
    (the torch recipe did show one)
  - fuel has a heat ladder: tinder catches a spark, sticks raise the heat, then pine or birch, then oak, which is
    refused until the fire is hot ("not hot enough for oak branches")
  - building counts only what is in the pack, not the pile underfoot
- Confidence: high on tool properties (it saw them in refusals); medium on the fuel ladder (trial and error over
  two runs).
- Evidence: refusals name only the *first* missing input ("you need 1 bone", then later "you need something
  for striking"); `inv` lines such as "Needs a fire of 250°F".

### Specific moments

**When were you confused?**
- Forest food forages giving tinder plus "(jackpot luck)", five times; it never knew whether food grew there.
- "Melt snow" offered in rain with no snow; it turned out to mean "make water".
- `try`, which it couldn't explain for about 20 calls.
- `do Move X Y`, listed in `help`, answering "No verb 'Move' here".
- Verb numbers shifting under it, so `do 30 3` dropped its water.
- Labels it couldn't type back ("Take 5 sticks, 82% wet").
- Walls it couldn't see until it walked into them, and cliffs not drawn at all.
- Injuries on entering clearings, on walks listed at 0.1–0.2% risk.
- The pine firewood pile vanishing in the first half hour with no message.

**When did you feel clever?**
- Reading the river: R tiles crossing the D tiles, and the opening line saying "crossing".
- Guessing a hunting-weapon stone would serve as its hammer.
- Working out that ridges open at their ends, and then the pass looking like exactly that.
- Carrying two pine branches as an emergency fire after the snowstorm.
- "Two of those clever moments were me reverse-engineering what the game could simply have told me."

**When did you want to quit?**
- Run 1, day 2 morning: the sixth food forage, still nothing edible, no animals, nothing to aim for.
- Run 2, day 6: walking 20 tiles back out of a sealed pocket in the north-east.
- "I'd honestly have quit run 1 at home. Run 2 I wouldn't have, because the goal pulled me through."

### Positioning

**What does this remind you of?** The Long Dark (temperature, fire, scavenging, cold as the killer), crossed
with a text roguelike and "a bit of Dwarf Fortress-style simulation you can't see into". The pass journey
felt like Oregon Trail without the guidebook.

**How would you describe it to a friend?** "A really deep Ice Age survival sim where fire, wet and cold are
modelled seriously. Right now you mostly play the interface and the map rather than the survival, but once you
know where you're going, crossing it is tense and great."

### Retention signal

**If you were home right now, would you keep playing?**
- After run 1 alone: no.
- After run 2: yes, a couple more times: to try a run knowing the goal and the named places from minute one, and
  to finally see an animal and hunt it. After that, "it depends on whether hunting and food become real".

**What would you do next?** Start a seed, read `map`'s named places early and plan a route; build a proper
shelter kit for the road; look for "Game Trail" or "Kill Site" to find animals and use the spear; test whether
hunger ever kills.

### Sean Ellis test

**How would you feel if you could no longer play this?** **Somewhat disappointed.** "The simulation underneath
(heat ladder, wetness, the river crossing, weather on the road) is good enough that I'd miss it. But the
friction around it is too high for 'very'."

### Feature requests, and what it was trying to do

1. **Tell me the goal exists, and roughly where.** Run 2 day 1, at camp facing a 224-column empty map, trying to
   decide which way to go and what to prepare. And day 6, half a day lost in a sealed pocket, not knowing the
   pass lay further south.
2. **A map legend.** Run 1's first `map`, trying to tell water from mountain to go and find food. Run 2 at the
   river, trying to work out whether R tiles in D water could be walked on.
3. **Show walls and cliffs a little further than one tile.** Run 2, every batch ending "mountains block the way",
   trying to plan more than three tiles ahead. And at 64,70, a "sheer cliff" between tiles drawn as plain.
4. **When a food forage finds no food, say so, and where food grows.** Run 1's forest food forages, trying to get
   any calories at all and to learn whether it was doing it wrong or the place was barren.
5. **Sleep and wait should stop or warn when the fire dies or shivering starts.** Run 1's end and run 2 night 5,
   trying to rest and wake up alive; woke at about 94–95°F both times.
6. **`do` should report every refusal and failure, and `try` should be explained.** Run 2: `do Walk north` ×5 did
   nothing silently, and `try do Start a fire` failed silently before night 5. It was trying to chain actions
   safely without checking every line.
7. **Let a build use materials from the pile underfoot.** Run 2 night 1 at Deadfall Maze, 11 pine branches on the
   ground, trying to build a lean-to so as not to wake stiff and cold; the pack limit made six branches
   impossible.
8. **Announce named places, and the pass, when they enter the `map` list.** Run 2 day 7, learning at "Upper
   Descent" that it had already walked through "The Pass Proper"; it wanted to know when it was close, to push
   on and to enjoy it.
9. **Make `do Move X Y` work, or take it out of `help`.** Run 2, the first attempt to cross the map, trying to
   travel without typing every step.

## What did you feel was missing?

Its answer, ranked by how much each would have changed its experience, each tied to the moment it felt
the gap. Lightly edited for format.

**1. A reason to go somewhere, and a sense of where.**
- Run 1 had no goal, so it became chores at camp: forage, feed the fire, sleep. By day 3 it was passing time.
- Run 2 had a goal only because it was told one. The game never says the tribe went east or that a pass
  exists.
- The opening line, "Separated from the tribe in the crossing", was the only thread, and it was strong:
  hunting for a river crossing, and finding it, was the best moment of both runs. But it was the only hint
  in seven days.
- `map`'s named-places list was quietly naming "Pass Approach" while it bumped walls from x=13 to x=186.
- **Wanted:** the tribe's trail to follow (old fire scars, tracks, a dropped tool pointing east), and one
  line when "Pass" first shows on the horizon. That alone would have turned run 1 into a journey and run 2
  from wall-bumping into planning.

**2. Other people who matter.**
- "Hesk made it to the camp with you" set up a companion. Then Hesk was a map sighting and five "Hesk takes
  144 g tinder" lines.
- It took Hesk's oak and stones and nothing happened. It never saw Ubik (run 2) again and didn't miss them.
- **Wanted:** to talk, share a fire, split work, argue over the pile, travel together or leave them behind.
  "A companion who shivers at night would have made me care about fuel far more than my own warmth bar."
- This was the flattest part of run 1: a world with one other person in it and no relationship at all.

**3. Animals and hunting.**
- It made a wooden spear on day 3 of run 1 and never had a use for it.
- The recipe list is full of hide, sinew, bone needles, tents and mammoth coats, a whole hunting-and-crafting
  economy, and it never saw an animal to start it.
- One fox at the start of run 2 ("1 animals/fox, grazing"), then nothing.
- It walked past "Kill Site", "Game Trail", "Herd Crossing" and "Mammoth Wallow" and found no life in any of
  them. At Mammoth Wallow it only hurt its arm.
- "One hunt, even a failed one, would have changed how I felt about the whole land."

**4. Hunger that means something, and food worth seeking.**
- Food sat at 0% "(need)" with "Hungry 100%" for most of both runs, while vitality stayed at 100% and fat fell
  less than a kilo. Once it saw that (run 1, day 2), it ignored food completely.
- Foraging gave tiny amounts: 184 kcal of berries for an hour's work. There was never a meal, a cache or a
  feast.
- **Wanted:** hunger that bites (weakness, slower walking, worse fire odds) and a reward big enough to plan
  around: a carcass, a fish, a nut cache.
- It notes the absence was partly fine: it let run 2 be about cold and distance.

**5. Knowing what the world is.**
- There is no map legend. It learned F, P, M, W, R, H, C, X, D, e and c from walk verbs and refusals.
- Cliffs aren't drawn ("a sheer cliff blocks the way" between ordinary tiles).
- Forests never said nothing edible grows there. Six fruitless "Forage for food" runs in forest came under
  "(jackpot luck)" banners.
- "Melt snow" made water in summer rain, unexplained.
- "Discovery is good. Guessing what a symbol means is not."

**6. Seeing what it built.**
- It stuffed moss, fibre and needles into the overhang and never saw what that was worth until `body`
  showed "Shelter +10°F".
- It couldn't build a lean-to on the road: six branches don't fit a 15 kg pack. So it slept in the open every
  night of run 2, and camp was "a fire and nothing else".
- **Wanted:** a camp that grows, makes leaving it a decision, and gives a place to come back to.

**7. Sound and texture on the road.**
- The best lines were small and specific: "Forest flattened by some ancient storm", "Weathered bones in the
  snow. Still useful.", "The far valley glimmers below." There were too few of them.
- Most of the walking was "Forest (Forest) at x,y" a hundred times.
- **Wanted:** the land to change going east (different trees, colder air, signs of people), so distance felt
  like progress and not a column number.

**8. A payoff at the end.**
- "You made it... the first green ground past the pass" landed: after a week of grey rock and snow it gave
  real relief.
- But it was one line, and the run ended mid-shiver: no tribe to rejoin, no "you crossed with X days of food
  and Hesk behind you", no look back at the journey.

**Absences that were fine or good:**
- No hand-holding on survival mechanics. Working out the fire's heat order (sticks, then softwood, then oak)
  and the bow drill odds felt earned.
- No tutorial pop-ups. The alerts ("Hypothermia... Get to a fire now") taught enough when they fired.
- Sparse story. One opening line plus the place names was evocative; no cutscenes wanted.
- No combat. "I missed *animals*, not enemies."

## Findings to check before acting

The [codebase review](2026-12-04-blind-playtest-codebase-review.md) settles several of these. Its retractions:
- Refusals always printed; the player's own output filters hid them (feature request 6).
- The forest has food, just thin.
- The injury risk numbers came from a stale verb list.
- "The crossing" in the opening line is the mountain crossing, not the river.


These are one player's reports, not verified against the code:
- **Animals:** the nightly NPC and food benches show animals living and hunting. Run `FOOD_BENCH`/`NPC_BENCH` on
  seeds 7 and 11 to see whether animals were near this player's routes at all.
- **Hunger:** run `BALANCE_REPORT` to see whether a week at 0% food with 11.9 kg of fat is meant to cost nothing.
  If it is, a bar reading "(need)" overstates it.
