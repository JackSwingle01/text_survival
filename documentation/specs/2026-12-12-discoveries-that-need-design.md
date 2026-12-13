Last modified: 2026-12-13

# Discoveries that need design

Spec for issue #57, part of the map #49. Written 2026-12-12 from the grilling with Jack. A dated record of what
was planned; the lasting term is **Discovery** in `GLOSSARY.md`. It builds on the decision records "Authored
discoveries stay until the world produces them" (amended by this grilling), "No moments and no director", "The
settling pass is world generation, and off by default" (amended by this grilling) and "No lazy catch-up unless
it is necessary", and on the comment on #57 from PR #65 listing the old outcomes that were not ported.

## Problem Statement

Five discoveries in `rebuild/Sim/Content/discoveries.json` are `waitsFor` draws: the frozen traveller, the
mushroom patch, the beehive, the deep hole and the fish run. Each rolls in a search and leaves nothing. Eight
site events in `locations.json` and the twelve first-visit events are carried as data that nothing reads
(audit WLD-7). PR #65 left a list of old discovery outcomes unported: rolled fights at kill sites, fear
effects, thin ice, nausea from water, meat in salvage that never rots, a cache's tool that cannot be taken.

A dead person lies as a body, but it offers the player only "Eat", and its pack comes out only when it has
rotted to bones. People can eat people. Nothing buries a body. Water never makes anyone sick.

The settling pass would produce real dead travellers and abandoned camps, but it takes 64 to 87 s natively for
10 days and a band of 20, and an estimated 15 minutes or more in the browser, so it is off and hidden behind a
URL flag.

## Solution

Discoveries place real things, and human leftovers are left by real people. The settling pass is the only
source of new bodies, camps and caches left by travellers: no frozen traveller, old fire pit or salvageable
shelter is authored. The pass is made cheaper, and it becomes a world-generation option on the new-game screen,
under Advanced, with a generation screen that counts the days, estimates the time left and can be stopped.

A body can be searched and buried. People never eat or butcher a person; animals still do.

The mushroom patch and the beehive become stocks, and the deadfall den becomes a den whose occupant is the
tile's real small game. The site events that real systems already replace are cut, and their data goes. Water
from a stagnant source can make you sick. The deep hole and the fish run move to the fishing and ice grillings.

## User Stories

1. As a player, I want to search a dead person's body, so that what they carried is mine to take.
2. As a player, I want searching a body to put their pack and worn gear on a pile beside it, so that I choose
   what to take as I would from any pile.
3. As a player, I want to search a fresh body, not wait weeks for it to rot to bones, so that finding the dead
   matters now.
4. As an NPC, I want to search a body through the same verb, so that people scavenge the dead as the player can.
5. As a player, I want people never to eat or butcher a human body, so that the world keeps that line.
6. As a player, I want wolves, hyenas and ravens still to feed on the dead, so that bodies left out draw
   scavengers.
7. As a player, I want to bury a body, so that I can lay the dead to rest and keep scavengers off it.
8. As a player, I want burial to take 30 minutes with a shovel and an hour without, so that the tool matters.
9. As a player, I want a body buried with whatever is still on it, so that searching first is my choice.
10. As a player, I want to find mushrooms on rotting logs and old birches, so that birch polypore, amadou and
    chaga have a place to be found.
11. As a player, I want a mushroom patch to regrow slowly after I pick it, so that it is a place worth
    remembering.
12. As a player, I want to find a beehive in an old tree, so that honey and beeswax have a source.
13. As a player, I want to take from a hive safely with a lit torch in hand or a fire on the tile, so that
    smoke is the way to do it.
14. As a player, I want working a hive without smoke to sting me, so that rushing it has a cost.
15. As a player, I want a hive in winter to be safe but to hold only what is left, so that the season matters.
16. As a player, I want to find a den in a deadfall and smoke out or reach in for what lives there, so that
    the den is real small game.
17. As a player, I want reaching into a den to risk a bite, so that a torch to smoke it out is worth carrying.
18. As a player, I want stagnant water to risk making me sick, so that where I drink is a choice.
19. As a player, I want running water, snowmelt and melted ice to be safe, so that I can find water I trust.
20. As a player, I want a cache to let me take the gear it holds, so that a found tool is not locked away.
21. As a player, I want salvage to hold no meat, so that found meat comes from a real carcass that rots.
22. As a player, I want the message when a stock runs out to be true for every stock, so that a flint outcrop
    is not "picked clean".
23. As Jack, I want the settling pass offered on the new-game screen under Advanced, so that I can settle a world
    while tuning it without a URL flag.
24. As Jack, I want to set the number of days and the band size for a settle, so that I can tune both.
25. As a first-time player, I want the Advanced section closed by default, so that I start a game without
    choices I cannot judge yet.
26. As a player settling a world, I want a generation screen that counts the days and shows who still marches
    and who has crossed, so that I can see the valley's history being made.
27. As a player settling a world, I want an estimate of the time left, measured from how fast my browser runs
    it, so that I know how long to wait.
28. As a player settling a world, I want to stop the settle early and play from that day, so that I am never
    stuck waiting.
29. As a player, I want a settle to be fast, so that settling the valley is something I would choose.

## Implementation Decisions

### Bodies

- **Search the body** is a verb on a human body in its flesh or skeleton stage. It takes about 10 minutes and
  moves the body's pack and worn gear onto a pile on the body's tile, as `Remains.Scatter` does at the bones
  stage. The body stays, with its decay and scavengers unchanged. It is offered to every agent through
  `Verbs.At`, so NPCs can use it.
- **People never eat or butcher a human body.** The refusal goes through the shared refusal gate, so the player
  and NPCs obey it alike. The "Eat" verb is not offered on a human body to a person. Animals feeding on
  remains (`Fauna`, `Remains.Pick`) are unchanged.
- **Bury** is a verb on a human body in any stage. It takes 30 minutes with a shovel carried and 60 without, and
  then the body and everything still on it are gone from the world. It works on any ground, frozen included,
  until digging is fleshed out; then burial joins digging. There is no cairn and no "mark the spot": map memory
  already holds where a body was seen.

### Human leftovers come only from the settling pass

- No frozen traveller, old fire pit under an overhang (`previous_use`) or salvageable shelter is authored. The
  `waitsFor: frozen_traveler` draws are deleted. With the pass on, the bodies, fire pits, piles and shelters the
  band leaves are these discoveries; with it off, there are none.
- The human leftovers already built as authored discoveries (the Abandoned Camp's salvage, the Hidden Cache)
  keep working, under the decision "Authored discoveries stay until the world produces them", until the pass is
  on by default.
- Making what people leave behind tell a story (a rack with meat still drying, a half-built lean-to, a cached
  tool) is NPC logic and content, and goes to its own grilling.

### The settling pass: cheaper, and a world-generation option

- **Cheaper, with every agent still stepped every minute.** Coarser stepping for animals far from people was
  proposed and rejected. The levers, from the profile (Further Notes), first those that keep the world
  fingerprint identical: count the tiles with signs once per minute instead of on every look
  (`Signs.TilesWith`, `Memory.SawLand`); walk the tiles in view instead of every remembered place
  (`Memory.cs:121`); cut allocation in the hot loops (`Nearby.InReach`, `Memories.Noticed`, `Ground.Underfoot`);
  reuse ground prices across route searches within a ground step where exact. Levers that change behaviour
  (caching `WarmthNow` for an hour, bounding carrion searches) are listed in their PR for Jack, not merged
  silently.
- **On by default** once a settle of the default days and band takes at most 20 s in Chrome on a laptop. Until
  then it stays off by default.
- **New-game screen, Advanced section**, collapsed by default. It is the first world-generation option, and a
  debugging config for Jack, to be dropped once a good feel is found. It holds: settle the valley first (off by
  default), days to settle (default 10), band size (default 20). The CLI's `--settle` takes the same two
  numbers. These replace the page's `?settle=1`.
- **Generation screen** while a settle runs: the day counting ("Day 3 of 10"), how many still march, have
  crossed and have died, and an estimate of the time left from the measured rate of the days run so far. A
  **Stop** ends the pass at the current minute: whoever has not crossed becomes an ordinary NPC, as at the end
  of a full pass, and the player enters on that day. The settle runs off the page's main thread, so the screen
  stays live.

### Mushrooms and the beehive

- **Mushroom patch**: a stock discovery on rotting logs and old birches, giving birch polypore, amadou and chaga,
  each regrowing slowly. No toxic look-alike: a competent survivor knows which fungi are poison (decision "The
  UI shows what a competent survivor would perceive"); the old event's gamble is cut. It replaces the
  `waitsFor: mushroom_patch` draws. New species (honey fungus, fly agaric) are their own issue, scoped later.
- **Beehive**: a stock discovery in an old tree, holding honey and beeswax that refill over the warm season. No
  bee agent. A press with a lit torch in hand or a burning fire on the tile is safe. Without smoke, each cycle
  stings: a small pierce injury to an arm or the head through the existing injury path, with a small chance of
  a worse one, as in the old event (pierce 0.08 to 0.2, at most a 5% bad reaction). In the cold season the bees
  are clustered: no stings, and the honey is what is left. It replaces the `waitsFor: beehive` draw. Honey's old
  energy boost stays cut (spec `2026-11-30-body-and-survival-flags.md`, BOD-13).

### The site events

- Cut, with their data: `need_an_axe` (the trees' refusal says it), `fresh_tracks` (real prints), `spot_movement`
  and `see_for_miles` (vantage sight), `sharp_edges` (the site's hazard in the fall roll), `beaver_activity`
  (beavers are not a species; the dam's text stays). `previous_use` is deleted (see human leftovers).
- **Deadfall den** (`deadfall_den`, the Deadfall Maze) is built as a discovery: a den whose occupant is drawn
  from the tile's small game. Smoke it out with a lit torch, or reach in by hand and risk a bite; a catch is a
  carcass, as a small-game hunt gives, and lowers the tile's small-game level.
- Then `SiteEvent` and `LocationDef.FirstVisitEvent` are deleted from the content and its loader. The first-visit
  text being easy to miss (WLD-8) stays with #60.

### Outcomes PR #65 did not port

- Kill site's growl and wolf fight, the bear's return and territory tension: cut. A real predator attending its
  kill is the danger.
- The old campsite's fear effects and Disturbed tension: cut (fear is what a mind learns).
- Bone scatter's "look for signs": cut. Real bones from real kills are read as signs already.
- Water source's thin ice: to #661. Its nausea from drinking at once: replaced by water sickness below.
- Salvage holds no meat: the `BasicMeat` loot comes out of the kill site, bear's cache and other salvage outcomes.
- A cache offers "Take <gear>" for the gear it holds, as a pile does.
- The refusal and stop when a stock runs out ("the {stock} is picked clean") gets wording true for any stock.
  The discovery texts that say "picked clean" stay, where scavengers really did pick it. Low priority: the log's
  text is to be relied on less over time.

### Water sickness

- Drinking from a stagnant source (a puddle, marsh water, a still pool, a hidden pool in the warm season) carries
  a chance of nausea through the same path as spoiled meat (`NauseaDef`). Running water, snowmelt and melted ice
  are safe. Boiling makes water safe once a vessel exists; there is none yet. This gives drinking straight from
  open water, a flagged change from the old game, a cost.

### Moved out

- The deep hole (better fish where the ice is thinner) and the fish run (a seasonal run at rapids) move to the
  fishing and ice grillings, #701 and #661. Their `waitsFor` draws are deleted.

## Testing Decisions

- Behaviour tests through `Verbs.At` and the activities, as the other verb tests do: searching a body puts its
  pack and worn gear on a pile and leaves the body; a person is refused eating or butchering a human, and an
  animal still feeds on one; burying takes 30 or 60 minutes by shovel and leaves nothing.
- Content tests: no draw in `discoveries.json` is a `waitsFor` for any of the five events; every new stock has a
  verb, as `ContentTests` already requires.
- The beehive: a press without smoke injures, with smoke does not; in winter it does not.
- Water sickness: a stagnant source can bring nausea on a seed; running water never does.
- The settling levers that keep behaviour: the world fingerprint (`rebuild/Tools/Fingerprint/fingerprint.sh
  --against origin/main`) with `--settle` is unchanged, and the settle's time is reported before and after.
- The generation screen: a scenario in `shots.mjs` that opens Advanced, settles a few days, stops, and enters.

## Out of Scope

- Honey fungus and fly agaric, and fly agaric as caribou bait (its own issue).
- What people leave behind, as NPC logic and content (its own grilling).
- Fishing, ice holes, the deep hole and the fish run (#701, #661).
- A cairn, a dug grave and digging (burial joins digging later).
- Other ways to have a settled world without the wait (a daily settled seed, precomputed seeds, a band
  marching ahead of the player, the march as the opening, a server): raised and left for now.
- Coarser stepping for distant animals: rejected.
- The first-visit text being easy to miss (WLD-8, #60).

## Further Notes

- **Settling profile, 2026-12-12, Release, natively, at `ee656d9`.** 64 to 87 s per seed for 10 days and 20
  people. People are 58% of the loop (about 250 µs a person-minute): their look (`Memory.SawLand`, 16 to 18%)
  and decide (`Deciding.WarmthNow` alone 10%). Animals are 37% (about 19 µs an animal-minute), mostly whole-map
  route searches, carrion searches by hyenas and ravens the worst. About 30 GB allocated per settle, which costs
  more in WASM, whose GC does not run in the background. Days 6 to 10 cost 31 s of 85; going from 20 people to
  10 saves about 24%. A settle costs less each day as the band crosses.
- The old discovery events this replaces are in `Actions/Events/DiscoveryEventFactory.cs`; the catalog's verdicts
  in `documentation/review/2026-11-20-authored-content-catalog.md`.
