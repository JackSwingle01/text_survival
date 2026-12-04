Last modified: 2026-12-04

# Blind playthrough — seed 7

## Playthrough

**Day 1, 09:00.** The game opens with one line of story: "Separated from the tribe in the crossing. Hesk made it to the camp with you." Who is Hesk? A companion, I assume. It's Summer but 39°F with wind, "feels 35°F". I'm at "Forest Camp" with an overhang shelter, 180 g tinder, 3 sticks, a hand drill, and fur/hide clothes. Food 72% "(want)", water 75% "(want)". I'm not sure what "(want)" means — that I want food? That it's a want rather than a need?

`verbs` dumps ~75 numbered actions, most of them "Make X (refused: you need 1 stone)". It's a wall. The useful ones are near the top: forage (fuel/food/medicine/materials), take firewood from a pile, improve the overhang, walk N/E/S/W, wait, sleep, start a fire (50%).

`map` prints a 220-column grid of dots with a few letters (F, M, W, R) and my `@`. No legend. I guess F=forest, W=water, M=mountain? R=?

First instinct: fire. `do 18` → "odds: Hand drill 35% +15% Tinder = 50%" … "The fire fails to catch (50% chance)." Then, oddly: "[day 1 09:01] You are wet." It's clear and dry — why am I wet? Nothing explains it. The failed attempt ate 50 g tinder (180 → 130 g); the sticks survived.

Also odd: when I `load run.json` the game first boots a *different* world (a companion named Sura, cloudy 52°F) and prints its status before loading mine. And after loading, the **pine firewood pile is gone** from verbs — only birch remains. Did Hesk take it in that one minute? No message says so. Verbs also renumber between calls (Start a fire was 18, now 17), so I have to re-read the list every time.

**09:02 – 10:09.** Second fire attempt fails too (tinder now 80 g). Rather than gamble my last tinder I `Forage for fuel` 30 min: "You've learned to read the land. Signs like these tell you what might be found nearby." — what signs? Nothing was shown. Then a helpful nudge: "You'll want about 2 more kg of fuel for tonight." I like that. Got 98 g birch bark and 2 birch branches (5 kg!). It started raining.

The birch-firewood pile also vanished from verbs now. `map` shows "sighting 6,42: 1 Hesk" and fresh human tracks heading west. So my companion apparently wandered off — possibly with our firewood. The game never told me.

Fire verb now reads "[65%] … uses 50 g birch bark" — the game auto-picked the better tinder. Nice. "odds: Hand drill 35% +30% Birch bark -0% Hands (sore) = 65%" — sore hands for -0%? Why list it? It catches: "You light a fire." Immediately the fire is "Dying, 0.7 h of fuel". I add a birch branch → "Firecraft rises to 1." and "Building, 3.0 h". Good, clear.

There's a "Melt snow" verb under the fire. It's raining, there's no snow, and `Wash` says "no water or snow here". I tried it anyway: "Melt snow: finished after 1 min" — no message. Then, during my next action: "1 L water waits at the fire." So apparently it catches rain? The label is misleading but the result was a lifesaver. Took 2 L, drank 1 L → water 97%.

`Forage for food` (30 min) gave me… "193 g tinder" and "You've found a rich patch. (jackpot luck)". A jackpot of tinder from a food search. Confusing. Also the status read "feels 113°F" next to the fire while my warmth slipped to 99% and I stayed "Wet 10%" — feels-like 113°F while getting wetter is hard to believe.

**10:09 – 14:04.** `Forage for food` for an hour: four more "1 L water waits at the fire" lines and… "1 stick, 1 birch polypore". Food falls 72% → 62%. The forage verb's own label says "Forage (barren)" here. I decide to go look.

Walking north the verb list promised "Walk north [5 min to Forest, 0.1% injury risk]" and the next step "0.2% injury risk", but the walk itself printed "injury risk: Ground 4% +2% Heavy rain +0% Bad legs = 6%". Which is it, 0.2% or 6%? And "Bad legs +0%" — I have bad legs? Nothing told me. At the water tile "feels 6°F" (air 43°F). Brr.

Then I made a real player mistake the interface invited: I chained `"do Walk north" "verbs"` without `save`, so my next session reloaded the old position. Twice. Also an `Error: 'Sleep' does not run for 5 minutes` (I'd used a stale number — `do 16 5` meant "Improve overhead with pine needles" at camp but "Sleep" where I actually was) silently aborted the rest of my command list, save included. In a different case, `do 12` (add pine branch) removed an entry so `do 30 3` that was "Put down sticks" became "Put down water" and I dropped my water. Lesson learned: **use labels** (`do Add pine branches`, `do Put down sticks 3`), never numbers in a chain. The numbers are a trap.

Found a "Fallen Tree" (a "nature's woodpile" event) and harvested it: tinder, sticks, 3 pine branches — "No room in the pack: 1 pine branch left on the ground." Back at camp: "Improve overhead with pine needles" → "You are no longer wet." Satisfying cause and effect, though it never told me how much better the shelter got. Made a Staff (1 branch, 3 min). `Forage for materials`: oak branch + 204 g plant fibre.

The blocker is obvious now: nearly every useful recipe needs "something for cutting", and the only cutting recipe needs a stone I can't find. Food is 47% and nothing I've foraged is edible. Fat 11.9 kg suggests I won't starve in 4 days, but the food bar keeps sliding.

**14:04 – 19:21.** I go east looking for food. `Forage for food` at 8,42: birch bark, sticks, plant fibre. Into the Marsh (walked "carefully": "Bad legs -2% Careful = 1%"). `Forage for food 60`: "You notice something: dead reeds." (no verb appears for them), "Foraging rises to 1", and then "You gather 4 sticks, 346 g sphagnum moss. … Something about this spot feels right. (good luck)". Good luck — and still not one calorie. By now I've run "Forage for food" five times for zero food. Either there's no food to forage in this place/season or the verb is misnamed; the game never says which. I'm starting to feel stupid rather than challenged.

The marsh soaked me: "alert: Wet (Soaked 47 %; Dries by a fire; freezes in the cold)". That alert is excellent — it tells me what the state is, what fixes it and what it threatens. 30 minutes back at the fire took me from Wet 50% to 8%.

`map` has grown as I explored: new letters C and P to the north-east, still no legend. The bottom lists "place 10,42: forage modest" and a lot of tracks — mostly mine, I think, labelled "human". Hesk was sighted at 3,44, wandering on his/her own. The game never once has Hesk speak or do anything I can see.

17:45: "You are hungry." and food flips from "(want)" to "(need)" at 29%. Ah — so *that's* what (want) meant. Clear enough in hindsight.

Prepped for night: pine and oak branches, moss into the overhang's insulation, plant fibre into its wind wall ("You are no longer wet"). Still no readout of what the shelter is worth — I'm improving a number I can't see. One more hour foraging for materials north of camp (looking for a stone!): tinder, stick, fibre. No stone, so no cutting tool, so no spear, no knife, no bow drill. Food 23%.

**Night, day 1 → day 2.** Two oak branches take the fire to "9.7 h of fuel". On the way there, `do Take 1 oak branch` silently did nothing — no message, no error — because the branch didn't fit in my pack. Only `verbs` told me "(refused: no room in your pack …)". I dropped my tinder and tried again.

`do Sleep 600` at 19:30. I wake at **day 2, 01:17** "rest 100%", in light snow, 29°F — though the status line says "feels 109°F" by the fire. Fine, I'm warm. Food 12%.

(Out of curiosity I also replayed that sleep from the 01:17 save without saving: sleeping on from there, I slept straight through "The fire goes out", "You are wet", "You are thirsty" and "You are shivering", waking at 11:17 with Body 96.7°F and warmth 78%. Sleep does not wake you when the fire dies or you start shivering. That would kill someone in winter.)

Now there's snow, the "Melt snow" verb finally makes sense: "Take 4 L water" → "No room in the pack: 0.33 L water left on the ground." printed *before* "You gather 4 L water." Drank to 100%. Waited for dawn (light at 03:19 — summer nights are short).

**Day 2, 03:22.** Food 5%, "Hungry 82%". I head east and north. The walk list labels the next tile: "Walk north [9 min to **Rock**]". So that's what R on the map means! The verb list is a better legend than the map. On Rock: `Forage for materials` → "You gather 2 stones." Finally. `Make crude edge` (6 min), `Make bow drill` (26 min) — fire odds jump from 50–67% to 79%. Real progress; this felt great.

Then `Forage for materials` again: "It's gone. All of it." Chilling line, but what's gone? I guessed: the patch is foraged out. It reads like a story beat instead of a status.

The map now shows Hesk has his own fire at 6,42 — right next to my camp. We have never interacted.

**05:21 – 07:09.** North-east to the "C" tile — it's a **Clearing**. `Forage for food 60` in the clearing: "34 g amadou, 111 g pine needles." Food 0%, 0 kcal in the stomach, and fat finally ticks 11.9 → 11.8 kg. Six food forages, zero food. I'm out of ideas for what "food" means in this game.

**07:14 – 13:07.** `Keep walking` — 5 minutes pass, nothing is said. No idea what it's for. East, then north: "You reach the plain." (P = Plain.) Walking further: "Walk north (refused: mountains block the way)" — X = mountains. Again the verb list is my map legend.

`Forage for food 60` on the Plain: **"tinder 199 g, roots 437 g, plant fibre 76 g, berries 368 g"**. FOOD! Real relief, and a real lesson: the forest really is barren for food, plains are where plants are. I wish the forest had said "nothing edible grows here" instead of handing me tinder and a "jackpot luck" banner. `Eat berries` "[368 g · 184 kcal]" + `Eat roots` "[437 g · 175 kcal]": food 0% → 16%. That's ~360 kcal total from an hour of work, and the next hour on the same tile gave plant fibre and burned ~100 kcal. Not a sustainable loop.

Rain and wind on the plain: warmth 85% "(need)", Wet 31%. Lit a fire (bow drill + amadou 90%: "-2% Hands (sore, foggy head, wet)" — "foggy head" is a new one; hunger, I assume). 30 min by the fire: Wet 30% → 7%. Then foraging for fuel at that fire for 30 min got Wet back to 12% (it's raining).

Next plain tile north, `Forage for food 60`: **"Frozen ground makes digging pointless."** It's Summer and 47°F. "The pickings feel thin here today. (lean luck)". Zero items. That line flatly contradicts the weather readout.

I've seen zero animals in 28 hours. The only living thing is Hesk, who keeps his own fire next to my camp. Fat is 11.8 kg and vitality is 100% — I'm not actually in danger, just perpetually "Hungry 100%". The food bar says I'm starving; the body says I'm fine. I can't tell how worried to be.

**13:07 – 16:45.** Retreat to camp. The weather turns to **"Heavy snow, 21°F"** — in Summer. I start "Shivering". Back at camp the game replays what happened while I was away, indented: "[day 2 05:12] The fire burns down to embers. / [day 2 05:36] The fire goes out." Nice touch. My dropped tinder and sticks are now "82% wet".

Relit the fire (bow drill 78%, "-4% Hands (sore, shivering, foggy head, wet)"). Tried `do Take 5 sticks, 82% wet 3` by its label: "Error: No verb 'Take 5 sticks, 82% wet' here". The label with a comma can't be typed back, so I'm forced back to numbers for piles.

`body` is the best screen in the game: "feels: 25°F, Air +21°F, Wind -15°F, Sun +1°F, Snow -2°F, Shelter +10°F, Fire +11°F" then after 30 min "Fire +58°F", plus "impaired: Consciousness 90%" from hunger. Finally I can see *why* I'm cold. But status said "feels 88°F" while my warmth bar crawled 79% → 82% — the big "feels" number by a fire keeps overpromising.

Visited Hesk's fire one tile west. Hesk is "sighted" there, but there is no verb to talk to, trade with, or even look at Hesk. There *is* a pile: oak firewood, 2.61 L water, 2 stones, 0.9 kg plant fibre, polypores, pine needles. I took the oak firewood and the stones. No reaction at all, no ownership, no "Hesk watches you". Taking from my only companion felt like it should matter, and it didn't.

**Night 2 → Day 3.** Oak firewood gives "7.9 h of fuel". A last forage for food south of camp: tinder, fibre, pine needles, "Foraging rises to 2". Sleep 480 at 18:36. The fire dies at 01:06 but the overhang (moss, fibre, needles) holds me at **warmth 100%**. Whatever I did to that shelter, it works — I just can't see it.

**Day 3, 02:36.** Thirsty; drank two litres — and the game replayed "The fire burns down to embers… The fire goes out" a *second* time, plus a new "The fire was roaring. Now it is cold." Same news three times. "Take 4 L water" from the cold fire's melt still worked.

Dawn at 03:21. Back north through Rock and Marsh to the plains basin (map now shows it ringed by X mountains). Each plain tile gives a small handful per hour:
- 9,35: "You find some bone fragments." 1 bone + 209 g roots (~85 kcal)
- 9,34: 104 g plant fibre
- 9,33: 200 g berries + fibre, "(lean luck)"

An hour of foraging costs me ~100 kcal and returns ~0–180. It's a treadmill that never gets me off "Hungry 100%". Fat has gone 11.9 → 11.7 kg in two days, so I'm not dying, but nothing I do moves the food bar meaningfully, and the game offers no hint of a better food source. No animal has been seen, tracked or heard in 47 hours.

**Day 3, 08:00 – 13:26.** `try` — I hoped it previewed an action. `try Make bone knife` → "(skipped: No command 'Make'…)". `try do Make bone knife` just *does* it ("refused: you need 1 stick"); `try do Forage for food` spent 30 minutes. I still don't know what `try` is for — maybe "do it but don't abort the command list on error"?

`Forage` (plain, unlabelled) at 10,33: "You notice a clump of dry grass nearby." → 442 g plant fibre. At 12,32: "Ice covers a small pool. Drinkable water, perhaps." — no verb for the pool appears. Then "You find some bone fragments." 1 bone, "(good luck)". The "luck" banners are everywhere and never correlate with anything I care about.

Walking south from 12,32 I stumble into a named place: **"You reach Mammoth Wallow." "You hurt your left arm." "You are bleeding." "You are in pain."** A jolt — the walk list had said "0% injury risk". The bleeding stopped by itself in five minutes. I went back to look: no mammoths, no tracks, just "Forage" (468 g tinder, "good luck"). The name promised something the place didn't deliver. A new pack verb did appear: "Put 50 g sphagnum moss on a shallow cut on the left upper arm [dressed for 6 h]" — specific and satisfying.

Back in the forest: 3 sticks + a birch branch. `Make bone knife` → "refused: you need something for striking". The earlier recipe line *did* say "striking", but the refusal at the time only named the first missing thing (bone), so I never noticed. What gives "striking"? I guessed the hunting weapon "Make stone" (2 min, "makes Stone (hunting weapon)") — and that worked: bone knife made. A rock "hunting weapon" being my hammer is not something I'd have guessed from the names.

**Day 3, 14:48 – Day 4, 03:13.** Back at camp the game tells me what happened while I was gone, and this time it's personal: "Hesk takes 144 g tinder from the pile." ×4, "Hesk takes 62 g tinder from the pile.", "The tinder in the pile is gone." Ha — so piles really are shared, and Hesk was doing to me what I did to Hesk. That's a nice bit of emergent fairness. But five near-identical lines for one act of theft is noisy, and I still can't talk to Hesk about it.

Fuel run east of camp is the best forage of the game: "A hollow tree catches your eye." / "A tangle of deadfall. Dry wood, there for the taking." These appear as `[Hollow Tree] Examine` and `[Deadfall] Harvest`. Deadfall: "8 sticks, 4 oak branches" — but my pack holds almost nothing, and "No room in the pack: 7 sticks, 3 oak branches left on the ground." I'd been hauling 4 L of water around; dropping it fixed things. A weight-vs-usefulness readout in `inv` would have shown me sooner.

`do Examine` → "Error: 'Examine' names 2 verbs: 8. Examine, 9. Examine; give its number". A good error, but errors abort the rest of the command list, save included.

`do Add oak branches` on a 401°F fire silently did nothing. The inventory line says oak "Needs a fire of …°F", so I can work it out, but the action itself said nothing. Second silent refusal I've hit. After sticks got the fire "Steady, 773°F", oak went in: "Roaring, 858°F, 6.7 h".

Made a **wooden spear** (53 min) at last. I have a spear and nothing to throw it at. Slept 480: the fire went out at 01:27, but the shelter kept me at warmth 100%. Day 4 dawn: fat 11.5 kg, food 0%, Hungry 100% for ~44 hours now, vitality still "100%, Breath, blood and consciousness whole".

**Day 4.** I drink, then walk nine tiles south through endless forest. The map shows two "C" clearings at the bottom. `Forage for food 60` in the first: "tinder 351 g, 135 g amadou, 3 sticks, 2 birch branches, **441 g berries**, 122 g plant fibre … No room in the pack: 1 stick, 1 birch branch, **227 g berries** left on the ground. … (jackpot luck)". The pack auto-filled with fuel and **dropped the food**. I had to put down tinder and pick the berries back up — and `do Take 227 g berries` failed because the label had grown a suffix: "labels with it: 10. Take 227 g berries, 1% spoiled". (At least that error tells me the right label.) A second hour: "You find an old bird's nest. Useful materials." + 263 g berries + 32 g pine resin. Third hour: 1 stick. Patch exhausted, as usual.

Next clearing south: **"You hurt your chest." "You are bleeding." "You are in pain."** — on a walk whose verb said "0.2% injury risk". Second time a short walk has hurt me. Then "You find old fire scar." (missing "an") and "It's gone. All of it." Same cryptic line as day 2.

Walked home. Lit the fire at 89% ("Firecraft rises to 2"), washed ("You wash with carried water, and are left damp" — nice honesty), fetched the last 2 oak branches from the deadfall pile. "Take 8 sticks → 3) all 8 sticks" gave me 4 because my pack was full, without saying so.

Then my worst mistake, and the game let me make it quietly. I added an oak branch and ran `wait 300`. **Wait does not stop when the fire dies**: "The fire burns down to embers." (18:16), "The fire goes out." (18:40), and I'm still waiting until 18:57. Then `do Add sticks` on a **Cold** fire: "You add 2 sticks to the fire." The fire stayed "Cold, 0°F". Did the sticks just vanish? I didn't relight it — I assumed adding fuel would bring the fire back.

`do Sleep 480` at 18:58 with no fire. "[day 5 00:13] You are shivering." — and I sleep on for nearly three more hours.

## Death / end

I survived to the end of day 4. The run stops at **day 5, 02:58**: Cloudy 27°F, wind 23 mph, "warmth: 59% (need), Body 95.1°F", "Shivering 38%", "impaired: Manipulation 92%, Consciousness 90%". Food has been 0% "(need)" with "Hungry 100%" for about two and a half days, yet "vitality: 100%, Breath, blood and consciousness whole" and fat 11.9 → 11.4 kg. If I'd kept playing, the next thing to do was clearly to light that fire — I'd just woken up in real danger, from the cold, not from hunger.

## Debrief

**What the game taught me well**
- The **fire loop** is the best-taught system. `do 18` → "odds: Hand drill 35% +15% Tinder = 50%" shows the whole formula; switching to birch bark showed "+30% Birch bark = 65%"; bow drill + amadou → 90%. I could see each choice pay off. "Firecraft rises to 1/2" lands at the right moments.
- **Alerts** are excellent: "alert: Wet (Soaked 47 %; Dries by a fire; freezes in the cold)", "alert: Shivering (Body 96.7°F; Stops by a fire)". They say the state, the fix and the threat in one line.
- `body` → "feels: 25°F, Air +21°F, Wind -15°F, … Shelter +10°F, Fire +11°F". The best screen in the game, and the only place I could see that my shelter was worth anything.
- "You'll want about 2 more kg of fuel for tonight." — the one forward-looking hint I got, and exactly right.
- Off-screen events replayed on return ("Hesk takes 144 g tinder from the pile") made the world feel like it carried on without me.
- Walk verbs name the next tile ("9 min to Rock"), which taught me the map letters.

**Where I was lost / what I guessed wrong**
- **Food.** I ran `Forage for food` about 8 times in forest, clearing and marsh and got tinder, moss, polypores and "(jackpot luck)" but **no food**. Only plains and one southern clearing ever gave roots or berries. Nothing said "nothing edible grows here". The verb name, the luck banner and the result contradict each other. In four days I saw **zero animals**: no sightings, no tracks, no sounds. So the spear and the "hunting weapon" recipes had no use.
- **Recipe refusals name only the first missing input.** "Make bone knife (refused: you need 1 bone)", and later, with a bone, "refused: you need something for striking". The fix was "Make stone" (a *hunting weapon*) — I'd never have guessed that's my hammer.
- `try` is listed in `help` with no explanation. `try Make bone knife` → "No command 'Make'"; `try do Forage for food` just did it.
- `map` has no legend (F/W/M/R/C/P/X). I learned them from walk verbs, except W = Water, which I only found by stepping there.
- "(want)" vs "(need)" on bars — I got it on day 1 at 17:45 when food flipped, but it was opaque for 9 hours.
- `Keep walking [5 min]` — ran it, 5 minutes passed, nothing printed. Still no idea what it does.
- **Hesk.** "Hesk made it to the camp with you." Then no verbs, no dialogue, no presence except a map sighting and pile thefts. I took Hesk's oak and stones with no reaction.

**Unclear or contradictory text/numbers**
- **Injury risk:** verbs said "Walk north [… 0.1% injury risk]" and the walk printed "Ground 4% +2% Heavy rain … = 6%". On day 3 I was hurt walking into Mammoth Wallow and on day 4 into a clearing (both listed at 0–0.2%): "You hurt your chest. You are bleeding."
- **"Feels" by the fire:** "feels 113°F" / "feels 120°F" while warmth slipped 100 → 99% and I got *wetter* (Wet 10%). It reads like a bug.
- **Season vs weather:** "Summer" with "Heavy snow, 21°F", and "Frozen ground makes digging pointless." on a 47°F rainy plain.
- **"Melt snow"** under the fire while raining with no snow (Wash: "no water or snow here"). It silently started catching ~1 L of water per 10 min, which I only learned from "1 L water waits at the fire" spam (4–6 lines per hour).
- **Fire state labels:** "Dying, 683°F, 1.5 h of fuel", "Dying, 724°F, 1.8 h" vs "Igniting, 383°F, 0.5 h". "Dying" with hours of fuel left misled me.
- "You are wet." on the very first failed fire attempt in clear, dry weather.
- "No room in the pack: 0.33 L water left on the ground." printed *before* "You gather 4 L water."
- "Stop: melt snow [not getting on]" — unclear phrase.
- "odds: … -0% Hands (sore)" — a modifier worth 0% that is still listed.
- "It's gone. All of it." (day 2 and day 4) — it seems to mean the forage patch is used up, but reads like a story event.
- Fire news repeated: "The fire burns down to embers / goes out" shown live, again on drinking, again as "The fire was roaring. Now it is cold."

**Things that felt like bugs**
- **Silent refusals via `do`:** `do Take 1 oak branch` (pack full) and `do Add oak branches` (fire too cool) printed *nothing*. `do Add sticks` on a **Cold** fire printed "You add 2 sticks to the fire." and the fire stayed "Cold, 0°F".
- **Sleep and wait don't interrupt for danger:** sleeping through "The fire goes out", "You are shivering" (day 5 00:13 → woke 02:58 at Body 95.1°F). `wait 300` ran on past the fire dying.
- **Pile vanished with no message on day 1:** the pine pile and then the birch firewood pile at camp vanished within my first 30 minutes. The day-3 Hesk thefts *were* reported, so this inconsistency looks like a reporting gap.
- **Loading without `--seed` boots a different world first** (Sura, cloudy 52°F at 3,40) and prints its status before loading mine.
- **Verb numbers shift between commands.** `do 12` (add pine branch) removed an entry, so the next `do 30 3` meant "Put down water" not "Put down sticks". A stale number `do 16 5` hit "Sleep" → "Error: 'Sleep' does not run for 5 minutes". Any error aborts the rest of the command list, `save` included.
- Labels with commas can't be typed: `do Take 5 sticks, 82% wet 3` → "No verb … here".
- Sub-option "all N" silently takes fewer when the pack is full ("Take 8 sticks → all" took 4).

**Did the stakes feel real?**
Cold, yes. Getting soaked in the marsh, shivering in summer snow, and waking at 95.1°F all made me act. Hunger, no. 60+ hours at "food 0% / Hungry 100%" with "vitality 100%" and fat going down only 0.5 kg taught me the food bar was a scare light without teeth. I stopped worrying about it, and then food was just a chore.

**When I was bored**
The forage → "you gather sticks/tinder" → forage loop in barren forest (day 1 midday, day 2 morning), and long walks with 5-minute steps. Also scrolling 75 verbs, ~60 of them "refused".

**The single biggest thing that would have helped**
Tell me **where food is and what's possible here**. When `Forage for food` finds no food, say "Nothing edible grows in this forest; plains and clearings have roots and berries." And show animals (or say none are around). After that: a `verbs` view that hides refused recipes by default. The 75-line wall buried the 10 actions that mattered.
