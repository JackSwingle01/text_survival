Last modified: 2026-12-04

# Blind playthrough 2 — seed 11, goal: reach the mountain pass in the east

## Playthrough

**Day 1, 09:00.** Same opening as last time, new name: "Separated from the tribe in the crossing. Ubik made it to the camp with you." Forest Camp at 3,38, 47°F, cloudy. Same kit: 180 g tinder, 3 sticks, hand drill, fur and hide clothes.

My goal is the mountain pass on the east side. Nothing in the opening text, `help`, `status` or `map` mentions a pass, a goal or a direction. The map is a ~220-column field of dots with my little patch of letters in the far west (x≈1–7). From run 1, `X` is mountains. A column of X runs along my *west* edge, the wrong side. If the map is ~220 wide and each forest tile takes 5 minutes, the east edge is 17+ hours of walking away, and that's before marsh and water.

New this time: the map's bottom says "sighting 5,41: 1 animals/fox". An animal! There were none in four days of run 1. There's also "Drink [standing water, 4 cm deep]" right at camp.

Lessons I'm carrying over from run 1: use labels, not numbers; save at the end of every call; rocks (R) give stones; stone → crude edge → bow drill; plains and clearings have food, forests don't; the shelter and the fire are what keep you alive at night, not food.

**09:00 – 13:02, kit.** Drank from the camp's puddle ("You are wet." again, the moment the game starts). Walked south "carefully" onto the Rock tile. `Forage for materials`: "2 stones, 1 flint". A second forage: 3 more stones. Made a crude edge and "Make stone" (my striking tool, learned in run 1). The clearing south of camp hurt me on entry: "You hurt your left arm. You are bleeding. You are in pain." That's the third time a clearing or wallow has injured me on the first step in. One forage there gave a whole kit: "193 g tinder, 52 g usnea, 1 stick, 234 g roots, 1 stone, 252 g plant fibre, 49 g pine resin", plus "You'll want about 6 more kg of fuel for tonight."

`Make flint knife` → "The flint knife fails." My only flint is gone. The menu had said nothing about a failure chance (unlike the torch's "5% Fails"). Bow drill made. A "Forest Puddle" Examine gave 0.36 L water, then "picked clean".

**13:02 – 16:30, heading east, and the first wall.** I tried the `do Move X Y` command from `help`: "Error: No verb 'Move' here". It's in the help text but doesn't work, so I'm walking tile by tile, chaining "do Walk east" eight at a time. Forest → Plain → Marsh at 11,41. The verb list says east is Water, and the newly revealed map shows **X mountains right behind it**: a wall down the east side at x=12–14. H on the map turned out to be **Hills** (from a walk verb again).

I followed the wall north. At 11,34, `do Walk north` ×5 printed **nothing at all**: no move, no message. In run 1 the verb list said "(refused: mountains block the way)", but through `do` it's silent. I only noticed because my position didn't change. Worked west and north: "You reach Deadfall Maze." (a named forest). North of that, mountains again (row 31). So the whole start area is a valley ringed by mountains, west, east and north. The game hasn't hinted where a way out might be. The "crossing" from the opening line is the only clue, and I don't know where it is.

**Night 1.** Deadfall Maze ("story: Forest flattened by some ancient storm. Logs stacked chaotically") is a fuel bonanza. `Forage for fuel 60` gave "23 sticks, 9 pine branches, 1 birch branch". But "No room in the pack: 17 sticks, 8 pine branches left on the ground". I tried to build a lean-to (6 branches). The game only counts branches *in my pack*, and six pine branches weigh ~12 kg against a 15 kg limit that includes my worn clothes. "Take 11 pine branches (5 pine branches)" took 4, and the build was refused. In practice a lean-to can't be built from the pile sitting right next to me. I fed the branches to the fire and slept in the open: warm (100%), but woke "Stiff 45%".

"Melt snow" on a clear summer night still made "1 L water waits at the fire" every ten minutes. I now read it as "boil water", whatever the label says. Filled up to 100% and carried 3 L.

**Day 2, 03:30 – 05:30, south along the wall.** I finally worked out `try`: `try do Walk south` prints "Walk south: refused: mountains block the way" and carries on, while plain `do` is silent or aborts the whole command list. It's the right tool for walking blind, but nothing told me so, and I needed 20 calls in two runs to find out.

Walking the east wall south, the plains end at 11,43 ("mountains block the way"). One step west and: **"You reach Standing Stones."** Map note: "10,44: Stone Circle". It's a landmark but nothing happens there, no verb or story line. Then two clearings and a forest at 10,48, and here the map finally opens to the **south-east** (forest at 11–13,47–50). The map also remembers where I got hurt ("3,41: hurt here") and how good each tile's foraging is ("9,32: … forage lush"). Those notes are genuinely useful for planning a route back.

**Day 2, 05:57 – 08:24, the corridor.** East from 10,48 the land is a twisting corridor between mountain spurs. I walk in `try do Walk east` batches of eight. When "mountains block the way" comes up, I print a map window and pick the next dogleg (north, east, south, east…). Passed "Hollow Oak" (16,48), Rock tiles, then out onto a plain at 38,47 with more X behind it. The map width is 224 columns and I'm at x=38. A sixth of the way, in one morning. That felt like real progress.

It also nearly killed me. I'd been reading only `place:` lines, and when I finally ran `status`: **"Heavy snow, 27°F … warmth: 73% (need), Body 96.3°F … Wet 61%, Shivering 13%"**. Nothing interrupted the walk to warn me. A human at a keyboard would have seen each step's status block, but in eight-step batches I didn't, so that's partly on me. Still, "You are wet" / "You are shivering" lines would have been worth stopping a batch for.

**08:24 – 09:52, emergency fire.** Four tiles back to forest, bow drill, sticks. Body kept falling by the fire (95.4 → 95.1°F, Wet 64%, Shivering 39%) while it was small. `Forage for fuel` threw up "1 pine branch, 2 oak branches" ("No room in the pack: 2 oak branches left on the ground"), so I dropped my 3 L of water to carry the oak. Two oak branches → "Roaring, 948°F, 10.9 h of fuel", and 30 minutes later: "You are no longer wet", Body 97.0°F. `body`: "feels: 147°F, Air +27°F, Wind +16°F (?), … Fire +103°F". Wind is a *plus* 16°F? In a snowstorm? I don't understand that.

This was the first time either run felt dangerous, and the danger came from travel, which is exactly where it should come from.

**Day 2, 11:46 – 18:27, the long canyon.** Waited out the storm by the fire (water "made" with Melt snow again). Set off with 2 pine branches in the pack as an emergency fire, which I'd learned to do the hard way. "You reach Tall Grass." Promising, but there is **no "Forage for food" verb there**. `do Forage for food 60` aborted with an error my grep hid. Plain `Forage`: "1.0 kg plant fibre … (jackpot luck)". A tall-grass meadow with no food in it.

Then a long, narrow canyon south: one or two tiles wide, X on both sides, from 45,53 down to 50,68. It's going south, not east. I followed it because there was nothing else. I'm still at x≈50 of 224 and haven't had one clue about where the pass is. The game has never used the word "pass".

**Night 2, 50,68.** Forage for fuel told me about two features at once: "You find a fallen tree. Dry wood, ready to use." and "Wind-thrown deadwood, grey and dry. Branches by hand, and more with an axe." Harvesting the fallen tree gave pine branches, and I fed the fire through the night in two sleeps. Waking to refuel works. `do Sleep 180` → "Error: 'Sleep' does not run for 180 minutes". Only 60/120/240/360/480/600 are allowed, but the plain `sleep N` command and `wait N` take anything. Waking at day 3 02:35: warm, "Stiff 43%" from sleeping on the ground, food 0% for 30 hours, fat 11.5 kg.

**Day 3, 03:30 – 10:52, out of the canyon and up to the river.** At dawn the canyon opened into forest and then a huge plain. On the map it looked like I could walk straight north-east, but at 64,70: "Walk north (refused: **a sheer cliff** blocks the way)", "Walk east (refused: a sheer cliff …)". **Cliffs are invisible on the map**: the tiles beyond show as ordinary P and F. I had to find a way round by trial and error. A plain at 67,69 gave "129 g roots" for an hour (food 0% → still 0%). I've stopped foraging for food. Fat 11.4 kg will outlast this trip, and run 1 taught me the hunger bar has no teeth.

East across the plain to a second N–S mountain wall at x≈73, then north along it to a gap at row 62, south-east down a one-tile diagonal strip (a dead end at 80,67), back north, and east to **"Marsh (river)" at 84,66**. A new map letter, D, turns out to be deep water: "Walk east (refused: **deep water** blocks the way)". The tile names carry "(river)" now.

And a thought clicks: the very first line of both games was "Separated from the tribe **in the crossing**". There's a river, so maybe there's a crossing. I'm guessing; the game hasn't said a word about it since the opening. Reading the map by hand, the D band seems to bend east around rows 68–71, with plain tiles south of it. I'm going to try going around the south end.

**Day 3, 13:05 – Day 4, 01:32, the river wins.** I crossed one arm of the river through a "Marsh" tile without knowing I'd done it. Then deep water blocked north and east at 90,70. I followed the west bank south: "Marsh (river)", "Plain (river)", "Rock (river)", "Forest (river)", every step refused east by "deep water". At 91,79: "mountains block the way" south, deep water east. **Dead end.** The far bank (x=93–95) is right there, a strip of F with mountains behind it, and I can't reach it. There's no swim, wade or ford verb, and nothing tells me where the river can be crossed. "You are tired." Same here.

Camped in riverside forest. Forage gave tinder and sticks but no branches. I ended up carrying **2.2 kg of tinder** because every fuel forage adds more, so I dropped half. The fire went out at night; I woke at 96% warmth, Thirsty 27%, Stiff 45%. Night at 46°F without a fire is survivable in summer, apparently.

Day 4, 01:32, at x=91 of 224. Halfway to day 8, less than halfway across, and a river between me and everything east. The only plan is to go back north and follow the river upstream, hoping for "the crossing".

**Day 4, 01:32 – 08:15, the crossing.** Instead of guessing, I read the map tile by tile. In the wide northern part of the river, among the D tiles, there's a chain of **R (Rock) tiles**, a diagonal line of rocks across the water from 85,62 to 87,54. Stepping stones! That has to be "the crossing".

The walk back north along the west bank took 2.5 hours ("You are shivering." at 03:41 with no fire; warmth 79%). From 84,63 into the shallow "Water" at 84,62, then "Rock (river)" tiles: east, north, north… At one point "Walk east: refused: deep water", but north was always open. Out on the far side: **"Plain (Plain) at 92,54"**. Across, at 08:15 on day 4.

This was the best moment of either run. And the reason it felt good is also the problem: the map shows *where* to cross only to someone who knows that D is deep water, that R in the river is a stepping stone and that M/W tiles can be waded. None of that is explained. The opening line "in the crossing" was the only hint, three days ago. A map legend, or a single line like "Rocks break the river's surface here" when you stand at the bank, would turn a lucky deduction into a skill the game teaches.

There's also a strange lowercase **e** on the map at 80,52, the only lowercase letter I've seen. No idea what it is; it's off my route.

**Day 4, 08:15 – 19:35, and the joke's on me.** East of the crossing: another mountain wall at x=96, from row 53 down to the dead end I'd already found on day 3. The land between river and wall is a sealed pocket. The only way on is **north**, back past the river's upper end at rows 52–54, where the D tiles simply stop. Plain all the way across. **I could have walked round the river's source without crossing it at all.** The stepping stones were real (they worked), but the morning's careful deduction was unnecessary, and the map gave no hint either way because the water starts at the edge of what I'd revealed.

North through a two-tile neck at 86–87,44–51, east along a ragged plain (X on every side, map windows after every batch), around a spur ("Walk south: refused: mountains block the way" when I misread a column), then south-east and east through forest to **x=116 by 17:00**. Over halfway. "You hurt your left arm" on a rock tile; my `status` now lists "injuries: a bruise on the left hand, a bruise on the left forearm, a bruise on the left thigh, a bruise on the right thigh". The walking itself is hurting me in small ways, which is fair.

Camp in a clearing at 118,46. I'd burnt my last two sticks starting the fire ("Add sticks: skipped: No verb"), so I foraged and relit. `Forage for food 60` in the clearing: "tinder 50 g, sticks ×2". Fat 11.7 → 11.1 kg in four days on almost no food.

**Day 5, 03:37 – Day 6, 09:15, the long east.** Woke at **warmth 60% (need), Body 95.2°F, Shivering 37%**. The fire had died early in a clear 46°F night with a 15 mph wind. A tussock of tinder and a kilo of birch bark burned for half an hour and got me to 70%; walking did the rest.

Then a day of staircase walking: north–east–north–east along a diagonal wall, into dead-end pockets (122,28: mountains north and east), back out through a north-west notch, south-east over another spur, onto a big plain at 140,34, north-east to x=154, where a wall runs north, then north through forest to a gap at 155,14 and down a gully to 161,21. Every few batches the route was a dead end I could only find by bumping into it. The map draws one tile ahead of me, so I can't plan more than a few tiles at a time. My map-window script (cutting the `map` output to the area around `@`) did more for navigation than anything the game itself provides.

**Night 5 nearly killed me.** I chained "Forage for fuel 60 → try Start a fire → try Add … → Sleep 480". The fire **failed to light** (52% with one stick), and `try` swallowed that silently. I slept 8 hours in the open at 36°F with a 22 mph wind and woke to: **"warmth: 50% (critical), Body 94.3°F … Shivering 54%, Hypothermic 7%, Coughing 4%"** and "alert: Hypothermia (Body 94.3°F; Get to a fire now)". That alert is perfect, and it came eight hours too late. Sleep should refuse, or at least warn, with no fire burning and the forecast this cold. Second attempt: fire. I also discovered **409 g of berries (27% spoiled)** that a fuel forage had given me a day earlier, buried in the log. I ate them: Hungry 100% → 68%. 40 minutes by the fire: 71%, Body 96.1°F.

**Day 6.** Past a lowercase **e** on the map, which turns out to be a **Cave Entrance** (163,27), with **c** for "Cave Passage" tiles running west. A cave is a mystery the game sets up and I had no time for. North-east through forest and plain to x=183, a wall at x=184/186 again, north along it to **185,16** at 09:15. Here I hit my call budget.

## End

Stopped at **day 6, 09:15, at 185,16**, alive. Warmth 80% (need), Body 96.8°F, Shivering 3%, Hungry 100%, fat 11.7 → ~11.0 kg. That's 185 of 224 columns, about **83% of the way across**, with ~40 columns and an unknown number of walls left. I never found the pass and never saw one word about it. The east edge is still blank on my map.

## Debrief

**How the game guided me to the pass: it didn't.**
- No line in `help`, `status`, `map`, events or place names mentions a pass, a goal, east, or a direction. The only story hint in six days was "Separated from the tribe in the crossing" on the first line. That *was* useful: it made me look for a river crossing, and I found one, a chain of R tiles across D water at 85–87,54–62.
- The map reveals about one tile around everywhere I've been. With mountain walls every 10–30 columns (x=13, 73, 96, 127, 155, 184…), most of my time went into dead ends I could only find by walking into them (`try do Walk east` → "refused: mountains block the way").
- **No map legend.** I learned F/P/M/W/R/H/C/X/D/e/c only from walk-verb tile names ("9 min to **Hills**"), refusal reasons ("**deep water** blocks the way") and arrival lines ("You reach **Cave Entrance**").
- **Cliffs are invisible**: at 64,70, "Walk north (refused: a sheer cliff blocks the way)" between two tiles drawn as ordinary F and P.
- `do Move X Y` is advertised in `help` and returns "Error: No verb 'Move' here".

**Moments that worked**
- The river crossing (see above). Reading R tiles across D water and stepping across — "Rock (river) … Plain (Plain) at 92,54" — was the best minute of both runs. It loses some shine because it turned out I could have walked round the river's source at rows 52–54.
- Weather made the journey dangerous in a way the run-1 camp never was: heavy snow at 27°F caught me on an open plain ("Wet 61%, Shivering 13%"), and an unlit fire left me hypothermic. Both were my fault, and both were fair.
- Map notes: "3,41: hurt here", "9,32: … forage lush", "10,44: Stone Circle". Useful memory.
- Alerts: "alert: Hypothermia (Body 94.3°F; Get to a fire now)".

**Interface problems (with commands)**
- `do` walks into walls silently. `do Walk north` ×5 at 11,34 printed nothing. `try do Walk north` prints "refused: mountains block the way". Nothing explains `try`; I needed ~20 calls across two runs to understand it's "do, but report refusals and don't abort the list".
- `try` also hides failures I needed to see: `try do Start a fire` printed nothing when it **failed** before my night-5 sleep.
- `Sleep` accepts only 60/120/240/360/480/600 ("Error: 'Sleep' does not run for 180 minutes"), while `wait N` and `sleep N` accept anything.
- Labels drift: "Take 4 L water" becomes "Take 3.39 L water", "Take 227 g berries, 1% spoiled". Chains by label break, so I had to use `try`.
- `Forage for food` simply doesn't exist on some tiles (Tall Grass), and `do Forage for food 60` there **aborted the rest of my commands, save included**.
- Pack limits: a lean-to needs 6 branches *in the pack* (~12 kg of 15 kg, clothes included). "No room in the pack: 17 sticks, 8 pine branches left on the ground" was right next to me and couldn't be used. A fuel forage also handed me 2.2 kg of tinder.
- Food arrives buried in fuel forages ("You gather … 441 g berries …"), and I only found 409 g of berries in my pack a day later via `inv`.
- `Make flint knife` → "The flint knife fails." It consumed my only flint, and the recipe listed no failure chance (the torch's does: "5% Fails").
- Injury on entering named tiles again: clearings, Deadfall Maze ("You hurt your right leg"), a rock tile. Bruises piled up ("injuries: a bruise on the left hand, … left forearm, … left thigh, … right thigh").

**Compared with run 1**
- **The goal changed everything.** Run 1 was chores around a camp: forage, feed the fire, sleep. Here, every resource choice was about the next leg: carry two pine branches as an emergency fire, how much water vs fuel, when to stop and camp before 20:43 dark. Travel made fire, water and warmth *matter*, which run 1 never did.
- **Tense or tedious?** Both, in stretches. Tense: the snowstorm on the plain, the dead end at the river, waking hypothermic. Tedious: eight walls in a row, found one bump at a time, and long batches of "Forest (Forest) at x,y". I spent more effort navigating the interface than making survival decisions.
- **What held up from run 1:** labels beat numbers (but `try` beats both for walking); rock tiles → stone → crude edge → bow drill; Melt snow is really "make water" in any weather; forests have no food; hunger has no teeth (food 0% for ~5 days, vitality 100%, fat -0.7 kg); sleep doesn't wake you for cold.
- **What turned out wrong or different:** I thought animals didn't exist. This time a fox was *sighted* at the start ("1 animals/fox, grazing"), but I never saw another. I thought clearings were reliable food; here they gave tinder and sticks. And in run 1 the cold felt like a background number. On the road at night it is the main killer.

**Single biggest thing that would have helped:** tell the player the goal exists and roughly where it is. A line at the start ("The tribe went east, over the pass") and a map legend, plus a revealed map that shows walls a few tiles further than one step, would turn this from blind wall-bumping into planning.

## Days 6–8

**Day 6, 09:15 – 10:30.** Picking up at 185,16 against the x=186 wall. North along it: 182,12, then 180,11, and "Walk north: refused: mountains block the way", "Walk east: refused" — a pocket sealed by mountains along row 10, near the top edge of the map. To the west there's only water (175–176,11). Another dead end, and this time an expensive one: the whole north-east forest from x=167 to 186 is a sack.

The only unexplored lead I have is a thin corridor of P/H tiles running *south* from the cave entrance at 165–167, 29–34. That's twenty tiles back the way I came. The pattern is clear by now: each mountain ridge runs roughly north–south and the gaps are at their ends. Having tried the north end of this one, I'll try the south.

**Day 6, 10:30 – Day 7, 04:47.** Back south along the plain. A new revealed patch showed a gap at 173–175, 27–29, east of the cave corridor and therefore closer to my goal. I took it: Rock, Forest, "Marsh" at 174,30, then forest at 177,29, **through the x=170 ridge**. The pattern held: ridges run north–south and the way through is at an end.

The cold caught up with me again: clear, 36°F, 22 mph wind, "warmth: 59% (need), Body 95.1°F, Shivering 39%". My first `do Start a fire` failed. I'd hidden its "fails to catch" line with my own output filter, which is partly on me, but it's the third time a failed or refused action has slipped by unnoticed. Second try lit. Then the classic loop: the fire is "Dying, 420°F", oak is "refused: the fire is not hot enough for oak branches", there aren't enough sticks to get it hotter, and a 60-minute fuel forage gave "2 sticks, 1 birch branch … No room in the pack" because I was carrying 1.4 kg of plant fibre and 1 kg of tinder I'd never use. Dropped them, picked up the birch and pine branches from the pile → "Roaring, 876°F", then oak → "10.5 h of fuel". A clean night: woke at day 7 04:47, warmth 100%, "Stiff 59%".

What I've learned about fire, finally: **sticks to get it hot, a soft branch (pine/birch) to make it roar, then oak for the night.** The game shows all the numbers for this ("Needs a fire of 250°F" in `inv`), but only as one line inside a long inventory row.

**Day 7, 04:47 – 15:27, the pass.** East from camp through a gap at 182,29 onto "Snowfield Basin" plain. **Past the x=186 ridge at 189,28**, the one I'd spent day 6 walking along from the other side. The ridge's south end was the way, exactly as the pattern predicted. A long plain south-east to x=204, a wall at x=205, south along it… and at 204,38 the map showed a single R tile at 205,39 in the wall.

Through it: a **one-tile corridor of rock heading due east between two lines of X**, rows 38 and 40. I recognised it before the game said anything. The walk got slower (14–27 minutes a tile), colder (wind, 37°F, "Shivering 30%", Body 95.5°F) and wetter. I pushed on rather than stop for a fire, because I could feel it was close. At 215,39: **"Upper Descent … story: Downhill but still exposed. The far valley glimmers below."** Only then did I check `map`'s list of named places and find it had been naming the route since I got near: "Pass Approach at 205,39", "Lower Pass at 208,39", "**The Pass Proper at 212,39**", "Upper Descent", "Lower Descent at 219,39", "Far Side at 223,39". I'd walked through The Pass Proper without noticing, because my batch output only kept `place:` lines.

Four more rock tiles, and:

> [day 7 15:27] You reach Far Side.
> [day 7 15:27] You cross the pass.
> story: You made it. The valley stretches before you, sheltered, the first green ground past the pass.
> You crossed the pass on day 7 15:27. The run is won.

Genuine relief, and the "first green ground" line lands after a week of grey rock and snow. I was shivering at 95.6°F when it happened, which felt right.

One last oddity: the win ended the process before my `save run2.json` ran, so the save file is the state one call earlier (217,39, day 7 13:55).

## End (updated)

**Won: crossed the pass on day 7 at 15:27**, at Far Side (223,39). Alive but cold: warmth 65% (need), Body 95.6°F, Shivering 28%, Hungry 100% (food ~0% for most of 7 days), Dirty 60%, fat ~10.9 kg. About 170 CLI calls over the two sessions.

## Debrief (updated for days 6–8)

**Did I get closer, and did travel get easier?** Yes, and much faster. Days 6–7 covered x=185 → 223 *and* recovered from a dead end, compared with days 1–2 covering x=3 → 38. The reason was learning the land's grammar: **mountain ridges run north–south; you get through at their ends, or through a single R tile in the wall.** Once I saw that, I stopped bumping and started predicting. The day-6 dead end (a sealed pocket north of x=180) cost half a day, and I solved it by going to the ridge's *other* end. The pass itself is drawn like every other gap, a line of R between X walls, so the same pattern found it.

**The `map` command was guiding me, and I didn't know.** Below the grid, `map` prints "named:" lines for places within some distance of where I've been. At the start it listed only "Forest Camp", so I stopped reading it. By day 7 it listed "Pass Approach at 205,39 … The Pass Proper at 212,39 … Far Side at 223,39", along with dozens of places I never visited ("Herd Crossing", "Kill Site", "Game Trail", "Salt Lick", "Fox Earth"). In hindsight those names were the game's real guidance: game trails and kill sites point to animals, salt licks to food, and "Pass Approach" to the goal. But they're a flat, unsorted list under a 224×82 grid, so I didn't look until the story line told me I was already over the top. A single line when a "Pass" name first enters that list ("You can see the pass to the east") would have changed the whole run.

**New findings from days 6–8**
- **Winning skips the rest of the command list, including `save`.** The final save is one call before the win.
- The pass gives no on-entry message at "Pass Approach", "Lower Pass" or "The Pass Proper" that I saw in my filtered output. The first story line I read was at "Upper Descent". (I may have filtered one out; the place names themselves are evocative.)
- The fire's heat ladder is the hidden skill of the game: oak is refused below some temperature ("refused: the fire is not hot enough for oak branches"), and only sticks plus a softwood branch get it there. Pack weight fights this all the time: a forage gave me the branch I needed and simultaneously left it on the ground ("No room in the pack") because of 1.4 kg of plant fibre I never used.
- Cold is the real enemy on the road: three separate times (day 2 snow, day 5 night, day 6 afternoon) warmth fell below 60%. Food never mattered: 0% food for almost a week, vitality 100% throughout.

**Compared with run 1 (final word):** the goal turned a pleasant chore loop into a real survival journey. Fire, water and warmth became decisions with stakes, and the last day was genuinely tense. What held up from run 1: hunger never threatened me; forests don't feed you; sleep won't wake you when you're freezing; labels and numbers both break chains. What changed: the game *does* have a guide — the named-places list in `map` — and run 1 never got far enough to notice it. The biggest improvement would still be to surface that guide: say the goal exists, add a map legend, and announce the pass's name when it first appears.
