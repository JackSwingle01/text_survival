Last modified: 2026-12-03

# What the player reads: signs, causes, herds and the tile sheet

Spec for issue #52, part of the map #49. Written 2026-12-03 from the grilling with Jack. A dated record
of what was planned; lasting terms are in `GLOSSARY.md` (sign, noticing, location feature), the lasting
decision is the record "The UI shows what a competent survivor would perceive" (which supersedes "The UI
shows what the game knows"), and the rules for every screen are in `documentation/ui-rules.md`. It builds
on "One noticing model for every agent", "Animals read the slow world true and sense what moves",
"Authored discoveries stay until the world produces them" and "The old web game's look for the UI". It
settles the parity-audit items EVT-9, EVT-10, EVT-14, CMB-6, CMB-14, WLD-1, WLD-3, WLD-4, WLD-5, WLD-6,
WLD-10, WLD-15 and WLD-16.

## Problem Statement

The world keeps a great deal the player cannot read. A tile holds bones, a cold fire pit, a bed of moss,
grazed ground, felled stumps and the prints of four wolves, and the player sees some of it as icons,
some as a word in a drawer, and much of it not at all. A carcass knows what killed it and the player
never learns. A herd is grazing or hunting and the player sees only "a caribou herd". The weather is in
the middle of a storm system and nothing names it. Ground is painted but never put in words. The death
screen says "The cold" and nothing else.

What the player does see is not always what their person could know. The Here drawer and nearby prints
read the true world, not anything the player noticed. The old rule, "the UI shows what the game knows",
was too loose to say what belongs on screen: it let the UI show the true world and conclusions drawn
from it.

Under the screen, the model is uneven. A sign is a reading of a location feature, but the code also
reserves a "sign" feature kind and an "item" kind that nothing uses. Bedding is built and slept on but
is not a location feature, so it leaves no sign. Ravens are read as a sign of the predator they follow,
which is a conclusion, not a trace. One named place carries five authored "stories" of traces that
nothing in the world backs.

## Solution

The player sees what a competent wilderness survivor in their place would perceive, without
interpretation, in modern units and percentages. What they see comes from their Memory: what they have
noticed, as it was when they last saw it. A tile in sight shows the present; a tile out of sight shows
the past, and says so.

Signs are noticed, not handed over. Every sign on a tile passes through the one noticing model: a raven
over a kill is plain from far off, a day-old fox track under fresh snow is easy to miss, and searching a
tile raises the odds. A sign shows its trace (what it is, how many, which way, how old), never what it
means. Prints say "4 wolves", not "a pack is hunting". Remains show their wounds by their maker,
"Starved" or "Frozen", and what ate them, never the cause's name or who did it.

On the map, every kind of built thing and remains has its own icon, and used ground (worked, grazed,
felled, picked) is painted on the terrain like trodden ground. Clicking a tile opens its sheet: the
place, what is here, the animals, the forage, then the ground and the shelter from the weather, one fact
to a line with its icon, entries striped so a row reads from its label to its value.

A herd in sight shows what it is doing in a word: resting, grazing, hunting, traveling. The weather
names its state and front, as the old game did. The death screen lists every fact of the death: the
cause and who did it, the injuries and effects, the needs that failed, where and when. It teaches
nothing; the player reads the story.

## User Stories

### Signs and noticing

1. As a player, I want the signs on a tile to reach me only when my person notices them, so that what I
   know is what I could know.
2. As a player, I want a large or fresh sign (a carcass, ravens circling, a fire pit) noticed from
   further off than a small or old one, so that the valley reads like real country.
3. As a player, I want fresh snow, dark and bad weather to hide faint signs, so that the conditions
   matter to what I learn.
4. As a player, I want searching a tile (foraging, scavenging) to make me likelier to notice its faint
   signs, so that time spent looking closely pays off in knowledge as well as goods.
5. As a player, I want a sign I noticed to stay in my Memory as I read it, so that I can plan from it
   after I leave.
6. As a player, I want a remembered sign replaced when I see the tile again, so that my Memory follows
   what I last saw.
7. As a player, I want a sign to show only its trace (kind, count, direction, age), so that working out
   what it means is my skill.
8. As a player, I want prints to show how many animals made them as a number, so that I can tell a lone
   wolf from four.
9. As a player, I want prints to show their heading and age, so that I can judge whether to follow or
   avoid them.
10. As a player, I want no narration line when I notice a sign, so that the journal is not noise
    repeating the map.
11. As a player, I want ravens circling to read as ravens and what they are doing, so that I draw the
    conclusion about the kill myself.
12. As a player, I want a thing's sign to last as long as the thing, so that what I see is real.

### The model

13. As a developer, I want every sign to be the reading of exactly one location feature, so that a sign
    never holds state of its own.
14. As a developer, I want the reserved, unused "sign" and "item" location feature kinds gone, so that
    the model has one answer to what a sign is.
15. As a player, I want bedding to be a location feature like a fire, shelter, rack or cache, with who
    made it, so that a bed in an old camp is something I can see and read.
16. As a developer, I want a fire's station kept as the state of that fire, as pool use is the state of a
    pool, so that nothing needs a feature of its own that is not a thing.
17. As a developer, I want the authored site stories and their story slot gone, so that no line on
    screen claims a trace the world does not hold.
18. As a developer, I want noticing a sign to use the one noticing model and add no field to any world
    object, so that an improvement to noticing reaches signs and agents at once.

### The map

19. As a player, I want a cold fire pit on the map, so that I can find old camps.
20. As a player, I want bones shown apart from a carcass, so that I know whether there is meat.
21. As a player, I want a person's body on the map, so that a death in the valley is not hidden.
22. As a player, I want racks, caches and bedding on the map, each with its own icon, so that I can see
    my camps and others' at a glance.
23. As a player, I want a cache to have its own icon and not a pile's, so that I can tell stored goods
    from things left lying.
24. As a player, I want a discovered find on the map, so that I can go back to it.
25. As a player, I want worked, grazed, felled and picked ground painted on the terrain, so that I can
    see where the land has been used without a crowd of icons.
26. As Jack, I want to judge the used-ground textures, alone and in combination on forest, plain, marsh
    and hills, before they are built, so that they read well together.
27. As a player, I want icons out of sight dimmed as they are now, so that I know they are as I last saw
    them.

### The tile sheet

28. As a player, I want clicking any tile I know to open its sheet with every fact I have of it, so that
    I can study a place before going there.
29. As a player, I want the sheet to say "As you last saw it" with how long ago when the tile is out of
    sight, so that I weigh old facts as old.
30. As a player, I want the sheet grouped as The place, Here, Animals, Forage, Ground, and Shelter from
    the weather, so that I find a fact where I expect it.
31. As a player, I want The place, Here, Animals and Forage open and Ground and Shelter as expanders, so
    that what changes a decision comes first.
32. As a player, I want The place to name the terrain properly and say how long the tile takes to
    cross, so that I can plan a route.
33. As a player, I want each location feature listed once under Here, with its sign's facts as
    sub-lines, so that a fire pit is one entry that says it is cold, when it last burned and who made
    it.
34. As a player, I want features with no verbs (prints, used ground, trodden ground, a trail) listed as
    their sign, so that every trace is on the sheet.
35. As a player, I want felled trees, grazed and worked ground listed under Here with what can be counted
    (stumps), so that the sheet gives what the texture cannot.
36. As a player, I want a sighted herd under Animals with its count, its activity and when I saw it, so
    that I know what was there and what it was doing.
37. As a player, I want Forage to show what I learned searching the tile, so that I know if it is worth
    another trip.
38. As a player, I want Ground to give the snow depth, the surface (crust, slush, mud, ice), standing
    water and its depth, and the footing, so that I can judge travel and danger.
39. As a player, I want footing as the survivor's judgement from the same numbers that set crossing
    time and hazard, so that I can bet on a route.
40. As a player, I want Shelter from the weather to give the wind cut and overhead cover, so that I can
    choose where to camp.
41. As a player, I want one fact to a line with its icon, and no facts joined by separators, so that the
    sheet is quick to read.
42. As a player, I want each entry and its sub-lines on a shared stripe, alternating entry by entry, so
    that my eye follows a row from label to value.
43. As a player, I want one word where one word says it ("Starved", "Frozen"), so that the sheet stays
    short.

### Herds, weather and ground

44. As a player, I want a herd in sight to show its current activity as a word: resting, grazing,
    hunting or traveling, so that I can time a hunt or an escape.
45. As a player, I want a remembered sighting to keep the activity it had when last seen, so that I know
    what it was doing then.
46. As a player, I want the weather to name its current state and its front ("Snow", "Storm system"), as
    the old game did, so that I can learn what a front brings.
47. As a player, I want no forecast chip or predicted temperature, so that reading what comes is my
    skill.

### Deaths

48. As a player who died, I want the death screen to give the final cause and who did it, so that I know
    what ended me.
49. As a player who died, I want every injury and effect my body had at death, so that I see what
    wore me down.
50. As a player who died, I want each need in a bad state at death in units and percentages (core
    temperature, hydration, calories, blood), so that I see how close each was.
51. As a player who died, I want where and when it happened, so that I can place it in my run.
52. As a player who died, I want facts and no lessons, so that I work out what I should have done.
53. As a player, I want found remains to show their wounds by maker ("Tooth marks: wolf", "Spear
    wound", "No wounds"), so that I can read what happened without being told.
54. As a player, I want found remains to show their condition as one word ("Starved", "Frozen"), so that
    I learn what the valley does to the unprepared.
55. As a player, I want found remains to show what ate them, so that I know who feeds here.
56. As a player, I want bones to show only the bones and their age once the wounds are gone, so that
    old remains read as old.
57. As a player, I want never to see a cause's name or a killer's identity on remains, so that a spear
    wound makes me think about who carries spears.
58. As a player, I want a kill I watch on my tile told in one journal line ("Wolves bring down a
    caribou."), so that what happened in front of me is not silent.

### Keeping it true

59. As a developer, I want a check that fails when player text joins facts with a separator, with the
    existing lines on an exception list that only shrinks, so that the rule holds and the old breaches
    burn down.
60. As Jack, I want a built page with a prepared scenario (a camp, prints, remains, a herd) served to
    me with steps, so that I can judge the sheet and the map before the page ticket merges.

## Implementation Decisions

**Signs and the location features.**
- A sign is a reading of exactly one location feature: its kind, when it was made where the feature
  keeps a clock, its cause where the feature keeps one, and the facts of its trace (count, heading,
  age). The world's projection of a tile's signs stays as it is, worked out on demand and never stored.
- The reserved "sign" and "item" location feature kinds are deleted. Items exist only in a pile, a cache
  or a pack.
- Bedding becomes a location feature, at most one to a tile, with who made it, so it gives a bedding
  sign. Sleep reads bedding through the feature, not a tile lookup.
- A station stays the state of its fire. It gets no feature kind.
- Ravens over a predator stop being a sign. They are agents and are noticed as a sighting.
- A sign lasts as long as its feature. Nothing records a thing that is gone.
- Remains give the facts a survivor reads: wounds by their maker (from the remains' injuries and its
  cause's kind, never the cause's words), condition as one word, and the species whose marks show. At
  the bones stage, only the stage and age.

**Noticing.**
- Signs pass through the one noticing model from issue #384, as a second kind of thing to notice
  beside agents. The watcher side is the same as for agents (senses, light, weather, distance), plus
  attention. The sign side is how plain it is, worked out from what its feature already holds (its kind
  and size, its age from its own clock, snow fallen since). A feature with no clock (a pile, a shelter,
  a fire pit) is as plain as it is for as long as it stands. No field is added to any world object.
- Searching a tile raises the watcher's attention on that tile, through the same model.
- This work is blocked by #384 and builds the sign side of its interface.

**Memory.**
- A person's Memory holds the signs they noticed on a tile, each as read (the feature, its facts, when
  seen). Seeing the tile again replaces what is held for it. Nothing is forgotten by a timer.
- The per-kind marks Memory already keeps for a tile (fire, station, carcasses, pile, shelter) are what
  the held signs cover; the build decides whether the held signs replace them or sit beside them, and
  says which in its PR.
- A herd sighting keeps its activity at the time it was seen.
- The save holds the new Memory and the bedding feature. Follow the save-format document and
  regenerate the fixture.

**The view the host builds.**
- The tile sheet is one view object per known tile, built only from Memory for tiles out of sight and
  from the present for tiles in sight. Its groups and their order: The place, Here, Animals, Forage,
  Ground, Shelter from the weather. Each fact is one line with an icon key. An entry with several facts
  carries them as sub-lines. The sheet carries when it was last seen.
- The remains entry has no field for a cause. A cause cannot reach the page.
- A herd's activity maps from its current choice to one of four words: resting, grazing, hunting,
  traveling. Fleeing and other choices map to the nearest of these; the table is one place.
- The clock and weather view carries the weather's state and the front's name.
- Ground on the sheet: snow depth in cm, crust, slush, mud, ice, standing water with depth in cm, and
  footing as a word from the same traversal and hazard numbers that set crossing time.
- The death screen view carries the final cause with the attacker named, the body's injuries and
  effects at death, each need in a bad state with its value, the place and the time.
- A watched kill on the player's tile is a journal event.

**The page.**
- New icons in the map's corner scheme: cold fire pit, bones, body, rack, cache, bedding, discovered
  find. A pile no longer borrows the cache sprite.
- Used ground is painted as terrain textures, like trodden ground. A throwaway prototype of the
  textures, alone and in combination on forest, plain, marsh and hills, goes to Jack before they are
  built.
- The tile sheet follows the mockup from the grilling: the old web game's look, groups as headings,
  Ground and Shelter as expanders, one fact to a line, a faint stripe alternating entry by entry with
  sub-lines sharing their entry's stripe, a highlight on hover.
- The weather shows its state and front by name.
- No narration line for a noticed sign.

**Content.**
- The site stories and the story slot in discovery text are deleted. Old Campsite keeps its collapsed
  lean-to and its stock.

**Order of the work.**
1. The model: bedding as a feature, the reserved kinds deleted, ravens out of signs, remains readings,
   site stories deleted.
2. Signs held in Memory and noticed, blocked by #384.
3. The host's views: the tile sheet, herd activity, the front, ground, the death screen, the watched
   kill.
4. The page: icons, the sheet, the weather, the separator ratchet. The used-ground prototype first, then
   the textures.

## Testing Decisions

A good test here checks what the player is shown, through the view the host builds from a world, worded
from a user story or the decision record, never from the code. It sets up a world, lets the player look
or step, and reads the view. It does not reach into Memory's or the sign projection's insides.

**Seams.**
- **The view the host builds for the player** is the main seam. The existing game-host tests are the
  prior art. Acceptance tests, one per user story where it applies: a camp with a cold pit, bedding and
  a rack; four wolves' prints; a starved carcass and a speared one; a grazing herd; a storm system; a
  death by blood loss.
- **A person's Memory after the world is stepped** is the seam for noticing odds only, since a chance
  cannot be seen in one view. The existing memory tests are the prior art.
- **The page's node tests** check which icon each tile gets. The nightly screenshot run checks layout.

**Checks by risk.**
- A tile out of sight shows the true world: a property test. The player looks, the world changes
  off-sight, the tile's sheet and map entry do not change. Few cases in the quick suite, many in the
  nightly search.
- A cause's name reaches the page: prevented by the type, since the remains entry has no field for it.
- Noticing goes the wrong way: a property test. A plainer sign or more attention never lowers the chance
  of noticing; dark and fresh snow never raise it.
- Saves break: the existing Memory round-trip test and the regenerated fixture.
- Bedding as a feature changes sleep or making: the existing shelter and making tests, and one test that
  sleeping on bedding reads it through the feature.
- Ravens still read as a sign: one test on a tile's signs.
- The wrong activity word: one table test from each herd choice to its word.
- Facts joined with a separator: a ratchet in the style of the player-text check, with the current lines
  as its exception list, and its section in the ratchets document.
- Noticing every sign in view slows the world: time a day of world stepping on main and on the change,
  same seed, in the PR.
- The sheet reads badly though it meets the spec: Jack reviews a served build with a prepared scenario
  before the page ticket merges.

## Out of Scope

- The noticing formula itself and hearing: #384 and #391.
- A blood trail (CMB-9): the sim makes no such trace yet.
- The fight screen: the risk of being noticed while stalking (CMB-1), throw odds and injuries on the
  combat panel (CMB-3).
- Stating the goal (EVT-11) and the journal (EVT-12).
- Injuries from walking seen in the status bar (EVT-16).
- A trace that lingers after a structure is removed.
- Abandoned camps produced by the world's history in place of the deleted stories.
- An audit of the 88 discovery texts for lines that claim traces the world does not hold.
- Moving the information hierarchy and placement rules still in force from the old UI plan into
  `documentation/ui-rules.md`, and repointing the docs that name the superseded record.

## Further Notes

- The ratchet replaces a one-off sweep of the roughly 30 places the page joins facts with `·`; the
  daily ratchet run files them in batches.
- The new decision record keeps a verb's odds as the survivor's judgement: hiding them leaves the player
  no more choices and makes outcomes feel arbitrary.
- The mockups from the grilling (the tile sheet with striped entries, and the four row styles) are the
  reference for the page; the striped one was chosen.
