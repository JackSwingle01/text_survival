Last modified: 2026-12-04

# Blind playtest: what the player felt was missing

An agent played the rebuild's CLI blind, two runs, and narrated as a first-time player. Its logs are
[run 1, seed 7](2026-12-04-blind-playtest-run1-seed7.md) and [run 2, seed 11](2026-12-04-blind-playtest-run2-seed11.md).
This file holds its answers to the questions put to it after the runs.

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

These are one player's reports, not verified against the code:
- **Animals:** the nightly NPC and food benches show animals living and hunting. Run `FOOD_BENCH`/`NPC_BENCH` on
  seeds 7 and 11 to see whether animals were near this player's routes at all.
- **Hunger:** run `BALANCE_REPORT` to see whether a week at 0% food with 11.9 kg of fat is meant to cost nothing.
  If it is, a bar reading "(need)" overstates it.
