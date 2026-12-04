Last modified: 2026-12-03

# Authored Content Catalog

> **Not authoritative.** Jack has not reviewed these entries. Do not build from this catalog without
> checking with him first.

*The paper exercise from `documentation/rebuild/2026-11-20-emergent-world-design.md` §9 step 4. Every authored event and discovery in the
old game, marked **Replaced** (and by what), **Left** (cannot come from the system; migrate later) or
**Cut** (redundant, never fires, or against the current design). The rule: anything the system can replace,
it replaces. Nothing old is ported by default.*

**Status:** paper exercise, 2026-11-20. Entries checked against `rebuild/Sim` on 2026-12-02: the "Built today"
column says whether what replaces each entry is built (`Replaced, built`: the mechanism it relies on exists and
would produce the situation, even if no moment or text shows it; `Replaced, not built`: a dependency it names does
not exist yet), or repeats `Left` or `Cut`. "Exists" in the Mechanism column means it existed on 2026-11-20.

Mechanism words used below: **real state** (an agent or system already holds the fact), **sign** (`Signs.At`
over existing state), **moment** (a real dynamic crosses a threshold the player can perceive), **verb** (what a
person can do at a location feature: `rebuild/Sim/Core/Verbs.cs`; gear it needs is named as a Capability, e.g.
Cutting), **universal verb** (investigate, take / take some, wait and watch, avoid,
press on, detour), **world-gen** (placement by cause or as an attractor), **settling pass** (the sim run forward
at world-gen).

---

## 1. Summary

**301 entries:** 244 replaced, 12 left, 45 cut. (Was 17 left, 40 cut: the five false-perception entries were cut on
2026-11-21, because the player is never shown something that is not there; see challenge 2.)
Plus 22 old tension types, all derived (§4).

**Checked 2026-12-02:** of the 244 replaced, 112 are replaced and built, 132 replaced but not built. Most of the
not-built ones wait on moments (none exist yet), travellers, small game, fishing, ice that grows and thaws, or
dens. Built today among the §1 dependencies: packs that come for and go after a person they sense
(`Fauna.ComeForPeople`, packs only, not by prints), wound infection and fever with remedies, gear and cache
repair, ravens over a carcass, kills fought over (`Scavenging`), animals breaking into piles and caches, and
nausea from spoiled meat.

| Source | Entries | Replaced | Built | Not built | Left | Cut |
|---|---|---|---|---|---|---|
| Random and arc events (GameEventRegistry partials, edge, tension, predator factories) | 167 | 133 | 48 | 85 | 7 | 27 |
| First-visit events | 12 | 10 | 6 | 4 | 2 | 0 |
| Discovery events (DiscoveryEventFactory) | 21 | 19 | 8 | 11 | 1 | 1 |
| Discovery pools (DiscoveryGenerator) | 36 | 36 | 15 | 21 | 0 | 0 |
| Environmental details | 16 | 11 | 10 | 1 | 0 | 5 |
| Named-location content (locations.json) | 6 | 4 | 0 | 4 | 2 | 0 |
| Building blocks (Situations, Variants, OutcomeTemplates) | 43 | 31 | 25 | 6 | 0 | 12 |

Most of the Replaced pile collapses. About a dozen body and weather events become five moments (cold,
hungry, thirsty, exhausted, infection). Some twenty predator events become one follower dynamic seen at
different distances. The discovery pools become settling-pass output.

### Systems the replacements depend on, ranked by entries unlocked

Moments and the minimal director (build step 4 itself) sit under 37 entries and are not ranked as a gap.
Counts are Replaced entries that name the dependency. One entry can need several.

| Rank | Dependency | Entries | In the plan? |
|---|---|---|---|
| 1 | NPC travellers in the settling pass: camps, stashes, fire pits, graves (step 6; needs NPC competence) | 24 | step 6 |
| 2 | Small game as a live system: encounters from `SiteSmallGame` density, occupancy of burrows/dens, prints (carried in content, no system) | 16 | no |
| 3 | A predator mind that picks the player as prey and follows prints (extends the star row 'pack follows fresh prey prints') | 15 | partly (star row is prey prints, not the player) |
| 4 | Wound infection and fever effects, plus a Treat activity and medicine use | 9 | no (effects comment: 'arrive with the events port') |
| 5 | Dens and occupancy: bear claims a den for winter, torpor, vacated dens (step 5) | 9 | step 5 |
| 6 | Kills fought over: pack scavenges another's carcass, yields to a bear, scavengers strip yours (step 5 star rows) | 8 | step 5 |
| 7 | Fishing: ice holes, fish stock, seasonal runs, nets | 8 | no |
| 8 | Lake and river ice that grows and thaws (thickness decides whether ice holds the one crossing it) | 7 | no (Content.cs: 'wait for ice that grows and thaws') |
| 9 | Repair activity for gear and shelters (crafting-adjacent) | 7 | no (crafting) |
| 10 | Human body pipeline: body -> skeletal -> bones, frozen bodies, loot, bury, graves (design 5) | 6 | design 5, no step |
| 11 | Missing effect rows: Fear/Shaken (with Cause), Sprain, Nausea | 6 | no (same comment) |
| 12 | Trapping: snare lines, catches, bait | 6 | no |
| 13 | Ravens over a carcass or body, findable at range (step 3) | 5 | step 3 |
| 14 | Predators/scavengers raid stashes, snares and camps (star rows) | 4 | step 5 |
| 15 | Navigation error: believed position drifts from true position in whiteout/fog/low consciousness | 3 | no |
| 16 | Fire spread (embers, lightning) and burn-scar succession | 3 | design 5 'only matters once wildfire exists' |
| 17 | Food that sickens: spoiled meat, toxic look-alike fungi | 3 | no |
| 18 | Bleeding agents leave blood signs that thin as the bleeding slows | 3 | no |
| 19 | Perception by sound at range (herds, trumpeting, the silence before a predator) | 3 | no |
| 20 | Fire smoke under overhead cover (Breathing), and fires visible at range to other minds | 2 | no |
| 21 | Escape terrain that large predators will not path into | 2 | no |
| 22 | Megafauna herd structure: lone bulls, matriarch threat display before a charge | 2 | no |
| 23 | Storms create deadfall with Cause 'storm' | 1 | no |
| 24 | Uncertain perception: sightings carry confidence (plan decision 7) | 1 | plan decision 7 |
| 25 | A fleeing herd tramples what is in its path | 1 | no |
| 26 | Rut: antler sheds along the real path | 1 | design 4 row, unstarred |

### Vocabulary additions the catalog asks for

*Rewritten 2026-12-02.* This section was written against a closed Tag enum crossed with Capability. Tags are
being replaced by blocking conditions computed from real facts (a Conditions module;
`documentation/specs/2026-11-30-architecture-refactors.md`), so each addition below now names what carries the
fact. Old events wait on occupancy, smoking or baiting out, prying, digging under snow, cutting, fire
deterrence, vantage, ice, open water, scent, who made a thing, and ravens over a carcass. The gaps are mostly about **agents as things** and
the **actor's own body**:

| Addition | Entries |
|---|---|
| **An animal set against you, carried by the encounter and fire deterrence**: a predator whose mind targets the viewer is in an encounter with them (`rebuild/Sim/Combat*.cs`), and a torch or fire holds it off through fire deterrence in its boldness (`Fire.Deterrence`). Every 'wave a torch at the wolf', 'shout and stand tall' and 'drop meat' choice is aimed at the animal, not at a thing it holds. | 15 |
| **Self-directed choices**: moments about your own body offer eat, drink, rest, treat, warm hands and press on. These are activities on the actor, not `Verbs(thing)`. Moments need `Verbs(present things)` plus the actor's relevant self-activities, stated as a rule. | 13 |
| **`ThingKind.Item`** (carried gear): repair, sharpen, patch act on a thing in your pack, which `ThingRef(Kind, Tile, Index)` cannot name. *2026-12-02: `LocationFeatureKind.Item` exists, and a repair recipe works on a held piece (`Make.RepairTarget`).* | 5 |
| **Occupancy without an agent**: bees in a hive, rabbits in a burrow, something in the deadfall. Small game is a density, not agents, so occupancy (an animal attending a feature) never arises. Either it reads pool parameters or small game becomes agents. | 4 |
| **`ThingKind.Body`**: design 5 has a body pipeline and 4 has 'bury a body' and 'loot a body', but `ThingKind` has no Body. A human body is not a Carcass (not food to the player, can be buried, carries kit). *2026-12-02: `LocationFeatureKind.Body` exists, with no verbs yet.* | 3 |
| **Universal verb `follow`** for a Track or a seen agent (a verb that needs no gear). 'Follow them' is the commonest choice in the old catalog and is not in the universal list. | 3 |
| **Universal verb `intimidate` / make noise** toward an agent: needs no gear. Combat has an intimidate move today (`CombatAI`); outside a fight there is none. | 3 |
| **Unaware, carried by combat awareness** (`Awareness.Unaware`): a resting, feeding or sleeping agent that has not noticed you; a hunt opens on it unaware. 'Strike while it sleeps', ambush a grazing herd. | 2 |
| **Wounded, carried by wound level** (`CombatAftermath.WoundLevel`): a weakened or bleeding agent. 'Finish it', 'hunt the stragglers'. | 2 |
| **Gear-free verbs** (climb, wade, take shelter): verbs that need no gear. The real gate is the body (Moving, Manipulation), which belongs in the refusal, not in `Capability`. | 2 |

**No enum budget to spend.** The 2026-11-20 draft worried that adding three values would overflow a capped
enum. With tags replaced by conditions and real facts, the encounter, combat awareness and wound level carry
these, and open water is a property of an edge or tile. No new **Capability** is required. Fishing gear maps to Piercing (spear) and Binding (line, net), and a
torch is Light. Firestarters are Spark.

### What challenges the design

1. **Self-directed moments (13 entries).** §7 says a moment's choices are `Verbs` over what is present.
   But the body moments (shakes, thirst, frostbite, fever, festering wound) offer eat, drink, rest, treat,
   warm your hands. Those are activities on the actor, not affordances of a thing. Either the actor is a
   location feature with conditions of its own body, or the rule becomes `Verbs(present) + SelfActivities(cause)`.
   Say which.
2. **Hallucinations and false percepts (5 entries, now Cut).** *Decided 2026-11-21: false perception is
   scrapped and all five are Cut. What the player perceives is always real.* The original challenge: The fever and fear content (Fire Illusion,
   Footsteps Outside, Paranoia, Night Terrors, the hallucination pools) needs the player to perceive what
   is not there. Commitment 5 forbids creating facts, but a false belief is not a fact, and plan decision 7
   says beliefs can be wrong. Recommendation: allow fever and fear to add *confidence noise to real
   percepts* (a real fox heard as a wolf, a dying fire seen as out). Do not allow inventing things. That
   replaces Footsteps Outside and Shadow Movement and most of the rest. The old IllnessVariant pools were
   already weighted toward real threats ("sometimes the fever dream is real").
3. **Half the old content is about the animal itself, not a thing it holds.** Occupancy is a feature an
   animal attends. 'Wave a torch at the wolf' (the design's own example) targets the wolf. The encounter and
   fire deterrence carry that (see above). It is the most-needed addition (15 entries).
4. **`ThingKind` has no Body and no Item.** Design 4 and 5 rely on bodies (bury, loot, the frozen
   traveller), and wear moments rely on carried gear. Both must be in the exhaustive switch from the start,
   or the compiler-shows-the-empty-cell guarantee misses them.
5. **The largest block of discovery content waits for the last build step.** 24 entries need travellers
   (step 6): old camps, stashes, fire pits, knapping scatters, hunter's blinds, human trail signs, and the
   Old Campsite stories. Step 6 depends on NPC competence. Until then those finds either stay as dice
   placement or vanish. Decide whether a degraded settle (static 'ghost traveller' camps with a Cause, but
   no live traveller) ships first. The ghost camps would be facts with an invented cause, so that is a real
   trade.
6. **Static place text can lie.** Eleven `discoveryText` strings in `locations.json` assert live dynamics:
   'Wolf tracks everywhere', 'Ravens circle overhead', 'Fresh dung steams'. That is the tension problem
   in miniature: the text says a wolf is there whether or not one exists. They must be read from state at
   the visit or rewritten as static description. *Handled 2026-11-21: all eleven rewritten as static
   description of the place (plus ten smaller live claims in other place texts); live facts come from real signs.*
7. **Two old mechanisms were already dead, and one design row assumes them.** No `TrapLineActive`
   tension is ever created, so all six trapping events never fire. `SmokeSpotted` is never created either,
   yet the §1 table maps it as if it worked. Its replacement needs fire visibility to other minds, which
   no plan step builds.
8. **Collapsing into moments cuts the count of distinct moment types.** About 12 body and weather events
   become 5 moments, and about 20 predator events become one follower dynamic. That is right, but the §8
   metric 'distinct moment types per 10 days' should be measured against the old game's baseline before
   it is used as a floor.
9. **Perception is sight-only.** Hearing (herd thunder, trumpeting, the silence) unlocks 3 entries.
   That is small, but it is the only sense the old content leans on that the sim lacks entirely.
10. **Small game is a density, not agents.** That blocks 16 entries: prints, burrows, occupancy and
    encounters. Folding small game into scavenger-style lightweight agents may be cheaper than
    special-casing a density everywhere.

---

## 2. The left pile (migrate later)

### Psychological and character moments

| Entry | Source | Why it is left | Built today |
|---|---|---|---|
| Intrusive Thought | `Actions/Events/GameEventRegistry.Expedition.cs:453` | Psychological scene over the Disturbed tension; no simulated dynamic beyond a fear scalar. | Left |
| Lost Time | `Actions/Events/GameEventRegistry.Expedition.cs:496` | Psychological scene (dissociation); no simulated dynamic. | Left |
| Processing | `Actions/Events/GameEventRegistry.Camp.cs:388` | Psychological scene (sit with grief); no simulated dynamic. | Left |

*To migrate:* the Fear effect (with Cause). Night Terrors, Paranoia, The Fire Illusion, Footsteps Outside and the hallucination pools were here; they are Cut (false perception is scrapped, challenge 2). Intrusive Thought, Lost Time and Processing stay as authored text layered on a high-Fear state; they need a 'cause of fear' template, not a system. Also here: the 'familiar face in death' variant of The Frozen One (`DiscoveryEventFactory.cs:117`). A tribe member's body needs the player's backstory as data.

### Hydrology: the Beaver Dam chain

| Entry | Source | Why it is left | Built today |
|---|---|---|---|
| Weakening Structure (Beaver Dam) | `Actions/Events/GameEventRegistry.Locations.cs:410` | Hydrology: dam depletion draining a pond. Water routing is deferred by the Ground design; no beaver species. | Left |
| What's Left Behind (Beaver Dam) | `Actions/Events/GameEventRegistry.Locations.cs:448` | Same dam chain. | Left |
| The Lodge (Beaver Dam) | `Actions/Events/GameEventRegistry.Locations.cs:477` | Same dam chain; a lodge would need Prying to open if beavers existed. | Left |
| Dam Builders (beaver_activity) | `Actions/Events/DiscoveryEventFactory.cs:669` | Beavers are not a species; belongs to the Beaver Dam chain. | Left |

*To migrate:* a structure pool whose depletion changes the tile's water (pond to mud flat), plus beavers as a species or a pool something lives in. Ground defers water routing between tiles, so this waits for that.

### Landmarks and set pieces

| Entry | Source | Why it is left | Built today |
|---|---|---|---|
| The Old Forest (Ancient Grove) | `Actions/Events/GameEventRegistry.FirstVisit.cs:109` | Landmark mood with no decision; migrate as the place's discovery text, not an event. | Left |
| The Elephant Graveyard (Bone Hollow) | `Actions/Events/GameEventRegistry.FirstVisit.cs:198` | Landmark set piece ('something draws them'); needs a dying-megafauna attractor the sim does not have (no ageing). | Left |
| discoveryText for static landmarks (the other ~75 places, the pass stages, caves) | `rebuild/Sim/Content/locations.json:15` | Place description, not an event; stays authored. The pass, dens and caves are the expected landmark pile. | Left |
| Standing Stones, Rock Shelter paintings, Cairn Marker, Sacred Center / Offering Stones (ancient_grove) | `rebuild/Sim/Content/locations.json:841` | Human-made landmarks from long before the run: no agent in a 1-2 year settle made them. Landmark set pieces. | Left |

*To migrate:* keep as authored place text in `locations.json`. The Elephant Graveyard could become a settle product if megafauna age and seek an attractor to die. The ancient human sites predate any settle, so they stay authored.

### Authored records

| Entry | Source | Why it is left | Built today |
|---|---|---|---|
| A Record (Old Campsite) | `Actions/Events/GameEventRegistry.Locations.cs:663` | An authored message from a predecessor; a traveller's own record is a saga, out of scope (commitment 3). | Left |

*To migrate:* a traveller's own record is a saga, which commitment 3 rules out. It could become a one-hop template ('a tally: N days') over a settled traveller's stay. That would move it to Replaced once travellers exist.

---

## 3. Full table

Dependencies name systems the rebuild did not have on 2026-11-20 (§1 ranking); "Built today" says which are built
now. Bold flags name vocabulary additions from §1.
Line numbers are the factory method (events) or the template line (pools).

### Weather (GameEventRegistry.Weather.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Storm Approaching | `GameEventRegistry.Weather.cs:11` | Replaced | Moment: a front's leading edge enters sight while away from shelter (Weather fronts are regional). Verbs: press on, take shelter, detour/turn back. | moments | Replaced, not built |
| Whiteout (via WeatherEventFactory) | `GameEventRegistry.Weather.cs:60` | Replaced | Moment on transition to Blizzard/Whiteout mid-travel. Verbs: press on, wait, make fire (Spark). Losing direction needs navigation error. | nav, moments | Replaced, not built |
| Cold Exposure (ExtremeCold/WetCold/WindChill variants) | `GameEventRegistry.Weather.cs:109` | Replaced | Merged into one cold moment at Hypothermia/Frostbite onset (heat model + effects exist). Variants become text keyed by the dominant heat-loss term. | moments | Replaced, not built |
| Lost in Fog (via WeatherEventFactory) | `GameEventRegistry.Weather.cs:240` | Replaced | Moment on visibility drop mid-travel; consequence is navigation error. | nav, moments | Replaced, not built |
| Sudden Clearing (via WeatherEventFactory) | `GameEventRegistry.Weather.cs:324` | Replaced | Real state: visibility rises, sight budget reveals tiles and agents; moment only if something real comes into view. | moments | Replaced, not built |
| Gear Holding Up | `GameEventRegistry.Weather.cs:363` | Cut | No decision; feedback belongs in the odds/HUD (short-loop: conditions shown inside the decision). | - | Cut |
| Soaked Through | `GameEventRegistry.Weather.cs:384` | Replaced | Moment at Wet effect threshold in rain. Verbs: take shelter, press on. | moments | Replaced, not built |

### Cold Snap arc (GameEventRegistry.ColdSnap.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| The Wind Shifts | `GameEventRegistry.ColdSnap.cs:16` | Replaced | Real state: FrontType.ColdSnap arrives; merged into the cold moment (far from fire = distance to nearest fire). | moments | Replaced, not built |
| Going Numb | `GameEventRegistry.ColdSnap.cs:75` | Replaced | Moment: Hypothermia/Frostbite onset (DeadlyCold derived). Verbs: make fire (Spark), take shelter, press on. | moments | Replaced, not built |
| Frostbite Setting In | `GameEventRegistry.ColdSnap.cs:138` | Replaced | Moment: Frostbite severity threshold. 'Sacrifice fingers / bivouac / final push' = self-verb warm hands, take shelter, press on. | moments; **self-verbs** | Replaced, not built |

### Expedition (GameEventRegistry.Expedition.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Treacherous Footing | `GameEventRegistry.Expedition.cs:14` | Replaced | Real state: Travel hazard injury with Quick/Careful pace (exists in rebuild Travel); the tile's footing sets the risk. | - | Replaced, built |
| Something Catches Your Eye | `GameEventRegistry.Expedition.cs:50` | Replaced | Discovery: scouting accumulator reveal; director may lower the next real find's reveal threshold. | moments | Replaced, not built |
| Minor Accident | `GameEventRegistry.Expedition.cs:77` | Replaced | Real state: existing hazard injury (Injured WorldEvent); moment only if it starts Bleeding. Injury variants become templates over Injured. | - | Replaced, built |
| Glint in the Ashes | `GameEventRegistry.Expedition.cs:123` | Cut | Fabricates loot in your own fire's ash; nothing put it there. Charcoal collection is real fire state. | - | Cut |
| Old Campsite | `GameEventRegistry.Expedition.cs:156` | Replaced | Settling pass: traveller camps (fire pit, shelter, stash with Cause). Verbs: investigate, take/take some. | traveller | Replaced, not built |
| Water Source (registry copy) | `GameEventRegistry.Expedition.cs:207` | Cut | Not registered (dead code); duplicate of discovery water_source. | - | Cut |
| Unexpected Yield | `GameEventRegistry.Expedition.cs:247` | Cut | Random bonus loot during forage; forage yield already models it, and its 'following animal signs leads to finds' link has no cause. | - | Cut |
| Trail Goes Cold | `GameEventRegistry.Expedition.cs:278` | Replaced | Real state: prints erode on the erosion clock; moment when the trail you follow becomes unreadable. Universal verbs. | moments | Replaced, not built |
| Exposed Position | `GameEventRegistry.Expedition.cs:302` | Cut | Duplicates the heat model (tile wind/exposure) and the cold moment; the map already shows exposure before you go. | - | Cut |
| Natural Shelter Spotted | `GameEventRegistry.Expedition.cs:367` | Replaced | World-gen pools (NaturalShelter/RockOverhang shelters) revealed by scouting; improve = existing shelter build (needs Cutting/Binding). | - | Replaced, built |
| Debris | `GameEventRegistry.Expedition.cs:416` | Replaced | Real state: storms add deadfall (windthrow) with Cause 'storm'; found by scouting. | windthrow | Replaced, not built |
| Intrusive Thought | `GameEventRegistry.Expedition.cs:453` | Left | Psychological scene over the Disturbed tension; no simulated dynamic beyond a fear scalar. | - | Left |
| Lost Time | `GameEventRegistry.Expedition.cs:496` | Left | Psychological scene (dissociation); no simulated dynamic. | - | Left |
| Facing the Source | `GameEventRegistry.Expedition.cs:527` | Replaced | Bury/search verbs on a body (design People row: bury a body -> grave). The 'resolve Disturbed' payoff drops; fear decays on its own. | body, effects; **+kind Body** | Replaced, not built |
| Dark Passage | `GameEventRegistry.Expedition.cs:596` | Replaced | Access.Refusal (dark without Light) + darkness travel hazard; verbs: wait, light torch (Spark/Light). | - | Replaced, built |
| Water Crossing (registry copy) | `GameEventRegistry.Expedition.cs:643` | Cut | Superseded by EdgeEvents.WaterCrossing (comment says migrated) but still registered: fires twice. | - | Cut |
| Exposed on the Ridge | `GameEventRegistry.Expedition.cs:711` | Replaced | Real state: elevated tile sees and is seen (vantage both ways); moment when a predator detects you. Merged with Seen and Seeing. | moments | Replaced, not built |
| Ambush Opportunity | `GameEventRegistry.Expedition.cs:762` | Replaced | Real state: a hunt opens with the prey unaware (combat awareness, `Awareness.Unaware`) in low visibility. Verb hunt on a resting/feeding herd. | - | Replaced, built |
| Edge of the Ice | `GameEventRegistry.Expedition.cs:811` | Replaced | Real state: lake ice thickness decides whether the ice holds. Verbs: investigate (test), detour, press on. | ice | Replaced, not built |
| Reading the Land (TrailSignEvent) | `GameEventRegistry.Expedition.cs:843` | Replaced | Signs.At: predator/prey signs already read real prints; human signs (now fabricated at weight 0.12) come from travellers; weather signs from Ground/erosion; danger signs = thin ice. | traveller | Replaced, not built |
| Massive Prints (TrackingSomething) | `GameEventRegistry.Expedition.cs:1041` | Replaced | World-gen placement: a mammoth herd's range within reach of the start (attractor). Sign: deep Hoof prints (depth derives from weight). Moment on first reading. Today it asserts prints that may not exist. | moments | Replaced, not built |

### Water (GameEventRegistry.Water.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Thin Ice (FallThroughIce) | `GameEventRegistry.Water.cs:18` | Replaced | Real state: ice thickness + traversal pace. Verbs: investigate (test), detour, press on. | ice | Replaced, not built |
| Wet Footing | `GameEventRegistry.Water.cs:67` | Cut | Duplicates Ground contact wetting, which is continuous and already exists. | - | Cut |

### Camp (GameEventRegistry.Camp.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Vermin Raid | `GameEventRegistry.Camp.cs:12` | Replaced | Scavenger 'raid a stash' row (small scavenger raids camp food); moment when audible. Verbs: drive off, set snare. Replaces the Infested tension. | raid, snare | Replaced, not built |
| Shelter Groans | `GameEventRegistry.Camp.cs:74` | Replaced | Real state: Shelter.Damage (exists) from snow load/wind; moment at a condition threshold. Verbs: repair (needs Binding), avoid (evacuate). | repair | Replaced, built |
| Choking Smoke | `GameEventRegistry.Camp.cs:124` | Replaced | Needs fire smoke under overhead cover (Breathing). Merged with Smoke Building. | smoke | Replaced, not built |
| Embers Scatter | `GameEventRegistry.Camp.cs:162` | Replaced | Needs fire spread (embers onto bedding/fuel in wind). | wildfire | Replaced, not built |
| Rustle at Camp Edge | `GameEventRegistry.Camp.cs:199` | Replaced | Real state: a predator/scavenger agent enters sight of camp at night (already sourced from a real herd); fire deterrence holds it off, and if it comes on, the encounter. Verbs: drive off with fire (Light), Bait, wait and watch. | moments | Replaced, not built |
| Melting Reveal | `GameEventRegistry.Camp.cs:249` | Cut | Fabricates a buried find under your fire; nothing was buried there. If fire ever melts ground snow, real buried things would surface generically. | - | Cut |
| Nightmare | `GameEventRegistry.Camp.cs:288` | Replaced | Moment: Fear effect (with Cause) breaks sleep. Text from the Fear effect's cause. | effects, moments | Replaced, not built |
| Night Terrors | `GameEventRegistry.Camp.cs:339` | Cut | False perception at night. Cut: false perception is scrapped (user decision 2026-11-21; `documentation/rebuild/2026-11-20-emergent-world-design.md` §0 decision 8). | - | Cut |
| Processing | `GameEventRegistry.Camp.cs:388` | Left | Psychological scene (sit with grief); no simulated dynamic. | - | Left |

### Threats and body (GameEventRegistry.Threats.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Fresh Carcass | `GameEventRegistry.Threats.cs:15` | Replaced | Settling/kill chain: a pack's kill with Cause (exists). Verbs: butcher (needs Cutting), take some, avoid; refused as occupied while the pack attends it. | - | Replaced, built |
| Tracks | `GameEventRegistry.Threats.cs:54` | Replaced | Signs.At over real prints (exists). Follow needs a verb. | **+verb follow** | Replaced, not built |
| Something Watching | `GameEventRegistry.Threats.cs:93` | Replaced | Real state: a predator whose mind targets you, detected at sight range; the encounter if it comes on. Moment on detection. | stalk, moments | Replaced, not built |
| Raven Call | `GameEventRegistry.Threats.cs:147` | Replaced | Ravens over a carcass or body (`Fauna.RavensAt`), findable at range. | beacon | Replaced, built |
| Stalker Circling | `GameEventRegistry.Threats.cs:179` | Replaced | Real state: follower closes to reach; fire deterrence holds it off, and confronting it opens the encounter. Verbs: drive off with fire (Light), make fire (Spark), confront, detour. | stalk, moments | Replaced, not built |
| The Predator Revealed | `GameEventRegistry.Threats.cs:257` | Replaced | Same follower dynamic at reach: the encounter and fire deterrence. | stalk, moments | Replaced, not built |
| Ambush | `GameEventRegistry.Threats.cs:283` | Replaced | Combat Opening.Ambush (exists) when an unseen predator attacks. No moment: the fight is the decision. | stalk | Replaced, built |
| The Shakes | `GameEventRegistry.Threats.cs:316` | Replaced | Moment: Hungry severe (+cold). Choices are self-verbs: eat, warm at fire, press on. | moments; **self-verbs** | Replaced, not built |
| Gut Wrench | `GameEventRegistry.Threats.cs:358` | Replaced | Real state: eating Questionable/spoiled meat (carcass freshness exists) causes nausea; moment at onset; treat. | toxic, effects; **self-verbs** | Replaced, built |
| Muscle Cramp | `GameEventRegistry.Threats.cs:400` | Cut | Random injury with no simulated cause; Tired/Exhausted already impair. | - | Cut |
| Vision Blur | `GameEventRegistry.Threats.cs:463` | Replaced | Merged into the Thirsty-severe moment (self-verb drink). | moments; **self-verbs** | Replaced, not built |
| Paranoia | `GameEventRegistry.Threats.cs:508` | Cut | False perception at camp. Cut: false perception is scrapped (user decision 2026-11-21; `documentation/rebuild/2026-11-20-emergent-world-design.md` §0 decision 8). | - | Cut |
| Moment of Clarity | `GameEventRegistry.Threats.cs:546` | Cut | Random buff, no cause. | - | Cut |
| The Wound Festers | `GameEventRegistry.Threats.cs:571` | Replaced | Real state: an untreated wound becomes infected; moment at onset. Verbs: treat, cauterize (Light/fire). | infection; **self-verbs** | Replaced, built |
| Fever Sets In | `GameEventRegistry.Threats.cs:636` | Replaced | Infection -> fever effect threshold. | infection; **self-verbs** | Replaced, built |
| Frozen Fingers | `GameEventRegistry.Threats.cs:685` | Replaced | Merged into the cold/frostbite moment. | moments; **self-verbs** | Replaced, not built |
| Old Ache | `GameEventRegistry.Threats.cs:732` | Cut | Random, no cause. | - | Cut |
| Toothbreaker | `GameEventRegistry.Threats.cs:775` | Cut | Random, no cause. | - | Cut |
| Fugue State | `GameEventRegistry.Threats.cs:813` | Replaced | Merged into the Exhausted moment (WorldEvent Exhausted exists). | moments | Replaced, not built |
| Distant Carcass Stench | `GameEventRegistry.Threats.cs:844` | Replaced | Real state: a carcass's scent (`Scent`) perceived at range, or ravens over it. | beacon | Replaced, built |
| Shadow Movement | `GameEventRegistry.Threats.cs:881` | Replaced | A real follower perceived with low confidence: a belief with uncertainty (plan decision 7). | stalk, belief | Replaced, not built |
| Cut Off | `GameEventRegistry.Threats.cs:931` | Replaced | Real state: terrain bottleneck (Map edges, cliffs, water) with a predator within reach; moment. Verbs: press on, detour. | stalk, moments | Replaced, not built |
| Carcass Investigation | `GameEventRegistry.Threats.cs:991` | Replaced | Real Paw prints on the carcass tile (already read). Signs + investigate. | - | Replaced, built |
| Scavenger Approach | `GameEventRegistry.Threats.cs:1029` | Replaced | Real scavenger agent approaches your carcass (Fauna scavengers exist). Verbs: Bait (throw meat), make noise, take some. | moments; **+verb intimidate** | Replaced, not built |
| Contested Kill | `GameEventRegistry.Threats.cs:1077` | Replaced | A carcass a predator attends while another predator or a person is there too (who attends it; `Scavenging`). Verbs: drive off with fire, take some and go, confront. | contest | Replaced, built |
| Carcass Claimed | `GameEventRegistry.Threats.cs:1129` | Replaced | Real state: scavengers ate your carcass while you were away; Cause on the carcass; investigate on return. | contest | Replaced, built |

### Blood trail arc (GameEventRegistry.BloodTrail.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Blood in the Snow | `GameEventRegistry.BloodTrail.cs:14` | Replaced | Real state: WoundedEscaped split agent (exists) leaving prints and blood. Verbs: follow, avoid. | bloodsign; **+verb follow** | Replaced, not built |
| The Dying Animal | `GameEventRegistry.BloodTrail.cs:56` | Replaced | An agent with a high wound level (`CombatAftermath.WoundLevel`) weakening. Verbs: finish it, wait and watch, drive off scavengers (Light). | bloodsign | Replaced, not built |
| Scavengers Converge | `GameEventRegistry.BloodTrail.cs:138` | Replaced | Real state: scavengers/predators reach the dying animal (carcass search radius exists) and the ravens over it. | beacon, contest | Replaced, built |

### Herd (GameEventRegistry.Herd.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Distant Thunder | `GameEventRegistry.Herd.cs:18` | Replaced | Real state: a moving prey herd within hearing range. Verbs: follow, detour. | hearing | Replaced, not built |
| Edge of the Herd | `GameEventRegistry.Herd.cs:59` | Replaced | Herd agent in range; the weakest member by wound level (`CombatAftermath.WoundLevel`). Verbs: hunt the weakest member, wait for predator leftovers (wait and watch). | - | Replaced, built |
| Stampede | `GameEventRegistry.Herd.cs:135` | Replaced | Needs a fleeing herd to trample what's in its path. Moment when it flees toward you. | stampede | Replaced, not built |
| The Followers | `GameEventRegistry.Herd.cs:209` | Replaced | Real follower (old PredatorInteractions.ObservedFollowing); the encounter when it closes. | stalk | Replaced, built |

### Pack arc (GameEventRegistry.Pack.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Pack Signs | `GameEventRegistry.Pack.cs:15` | Replaced | Signs.At: real Paw prints (already required). Universal verbs. | - | Replaced, built |
| Eyes in the Treeline | `GameEventRegistry.Pack.cs:57` | Replaced | Follower pack enters sight; fire deterrence holds it off. Verbs: drive off with fire, make noise, press on. | stalk; **+verb intimidate** | Replaced, built |
| Circling | `GameEventRegistry.Pack.cs:99` | Replaced | Follower pack within reach; combat Surround formation exists; fire deterrence holds it off. Verbs: make fire (Spark), take shelter at defensible ground, flee. | stalk | Replaced, built |
| The Pack Commits | `GameEventRegistry.Pack.cs:134` | Replaced | Combat start (the encounter). Verbs before it: feed fire (Light; fire deterrence), drop meat (Bait), fight. | stalk | Replaced, built |

### Den arc (GameEventRegistry.Den.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| The Find | `GameEventRegistry.Den.cs:16` | Replaced | World-gen dens on high rock + bear claims a den (occupancy). Signs: tracks, scat. | den | Replaced, not built |
| Assessing the Claim | `GameEventRegistry.Den.cs:56` | Replaced | Verbs at an occupied den: drive out with smoke (Smoke), lure out (Bait), wait and watch, confront. | den | Replaced, not built |
| The Confrontation | `GameEventRegistry.Den.cs:147` | Replaced | Combat with the occupant (the encounter). | den | Replaced, not built |
| Claiming the Den | `GameEventRegistry.Den.cs:197` | Replaced | Real state: an unoccupied den is a Cave shelter; existing make camp. | den | Replaced, not built |

### Named-location events (GameEventRegistry.Locations.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Exposed (Burnt Stand) | `GameEventRegistry.Locations.cs:19` | Replaced | Mutual visibility on open ground: a predator detects you. No location name needed. | stalk | Replaced, built |
| Shifting Logs | `GameEventRegistry.Locations.cs:57` | Replaced | Existing traversal hazard + pace (the tile's footing). | - | Replaced, built |
| Smoke Building (Rock Overhang) | `GameEventRegistry.Locations.cs:90` | Replaced | Fire smoke under overhead cover (merge with Choking Smoke). | smoke | Replaced, not built |
| Seen and Seeing (Granite Outcrop) | `GameEventRegistry.Locations.cs:121` | Replaced | The tile's vantage (sight budget): sees and is seen both ways. | stalk | Replaced, built |
| Weather Turning (Meltwater Pool) | `GameEventRegistry.Locations.cs:160` | Replaced | Merged into Storm Approaching. 'Fill containers quickly' = take some. | moments | Replaced, not built |
| The Silence (Ancient Grove) | `GameEventRegistry.Locations.cs:195` | Replaced | Sign derived from predator proximity (small life goes quiet); listen = investigate. | hearing | Replaced, not built |
| Escape Route (Dense Thicket) | `GameEventRegistry.Locations.cs:225` | Replaced | Real state: escape terrain large predators will not enter (json 'escape' flag). | escape | Replaced, not built |
| Caught in the Brush (Dense Thicket) | `GameEventRegistry.Locations.cs:254` | Cut | Duplicates tile traversal cost and hazard. | - | Cut |
| Unstable Footing (Boulder Field) | `GameEventRegistry.Locations.cs:281` | Replaced | Existing traversal injury; needs a Sprain effect row. | effects | Replaced, built |
| Ridge Wind (Rocky Ridge) | `GameEventRegistry.Locations.cs:309` | Cut | Duplicates the tile's wind factor in the heat model. | - | Cut |
| The Bear's Domain (Bear Cave) | `GameEventRegistry.Locations.cs:347` | Replaced | Sign: claw marks (design row 'bear marks trees') with Cause. | den | Replaced, not built |
| Winter Sleep (Bear Cave) | `GameEventRegistry.Locations.cs:372` | Replaced | Real state: bear claims a den for winter (torpor); combat opens with the bear unaware (combat awareness). Verbs: hunt, avoid, take (refused as occupied while the bear attends the den). | den | Replaced, not built |
| Weakening Structure (Beaver Dam) | `GameEventRegistry.Locations.cs:410` | Left | Hydrology: dam depletion draining a pond. Water routing is deferred by the Ground design; no beaver species. | - | Left |
| What's Left Behind (Beaver Dam) | `GameEventRegistry.Locations.cs:448` | Left | Same dam chain. | - | Left |
| The Lodge (Beaver Dam) | `GameEventRegistry.Locations.cs:477` | Left | Same dam chain; a lodge would need Prying to open if beavers existed. | - | Left |
| The Climb (The Lookout) | `GameEventRegistry.Locations.cs:511` | Replaced | The tile's vantage + a 'climb' verb that needs no gear; vantage sight budget. | **gear-free verb** | Replaced, not built |
| The View (The Lookout) | `GameEventRegistry.Locations.cs:549` | Replaced | Real state: vantage reveals tiles, the pass and agents. | - | Replaced, built |
| Storm Building (The Lookout) | `GameEventRegistry.Locations.cs:579` | Replaced | Regional weather visible from height; moment. | moments | Replaced, not built |
| Movement Below (The Lookout) | `GameEventRegistry.Locations.cs:607` | Replaced | Vantage sight of real agents; moment when one enters sight. | moments | Replaced, not built |
| What Happened Here (Old Campsite) | `GameEventRegistry.Locations.cs:636` | Replaced | Settled traveller camp; investigate surfaces Cause. | traveller | Replaced, not built |
| A Record (Old Campsite) | `GameEventRegistry.Locations.cs:663` | Left | An authored message from a predecessor; a traveller's own record is a saga, out of scope (commitment 3). | - | Left |
| Still Here (Old Campsite) | `GameEventRegistry.Locations.cs:689` | Replaced | The body's Cause.Who is a real agent still holding territory; connection surfacing links them. | body, traveller; **+kind Body** | Replaced, not built |
| Salvageable Shelter (Old Campsite) | `GameEventRegistry.Locations.cs:725` | Replaced | Damaged shelter structure (Shelter damage exists) left by a traveller; repair/salvage. | traveller, repair | Replaced, not built |

### First visits (GameEventRegistry.FirstVisit.cs, via Location.FirstVisitEvent)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Vantage Point (The Lookout) | `GameEventRegistry.FirstVisit.cs:23` | Replaced | Vantage reveal; the pass is visible by world-gen. 'Smoke to the north' must come from a real fire (traveller camp). | traveller | Replaced, not built |
| The Dark Mouth (Bear Cave) | `GameEventRegistry.FirstVisit.cs:43` | Replaced | Occupancy (a bear attending its den) + claw-mark signs; Dark needs Light. | den | Replaced, not built |
| Unexpected Warmth (Hot Spring) | `GameEventRegistry.FirstVisit.cs:65` | Replaced | Tile temperatureDeltaF in the heat model; real prints at a water attractor. | - | Replaced, built |
| Someone Else's Story (Old Campsite) | `GameEventRegistry.FirstVisit.cs:87` | Replaced | Settled traveller camp; the three outcomes (tally, bones, orderly departure) are templates over the traveller's fate and stay length. | traveller, body | Replaced, not built |
| The Old Forest (Ancient Grove) | `GameEventRegistry.FirstVisit.cs:109` | Left | Landmark mood with no decision; migrate as the place's discovery text, not an event. | - | Left |
| Exposed (Rocky Ridge) | `GameEventRegistry.FirstVisit.cs:131` | Replaced | Real wind/exposure + vantage; no event needed. | - | Replaced, built |
| Ancient Fuel (Peat Bog) | `GameEventRegistry.FirstVisit.cs:153` | Replaced | Ground peat substrate (ponds, wets you) + soft footing + peat Harvest pool. | - | Replaced, built |
| Frozen Sentinel (Ice Shelf) | `GameEventRegistry.FirstVisit.cs:175` | Replaced | Vantage sight of real agents. | - | Replaced, built |
| The Elephant Graveyard (Bone Hollow) | `GameEventRegistry.FirstVisit.cs:198` | Left | Landmark set piece ('something draws them'); needs a dying-megafauna attractor the sim does not have (no ageing). | - | Left |
| The Wind Gap | `GameEventRegistry.FirstVisit.cs:220` | Replaced | Real wind funnel (tile wind factor) + travel hazard; press on/detour. | - | Replaced, built |
| The Crossing (Snowfield Hollow) | `GameEventRegistry.FirstVisit.cs:245` | Replaced | Attractor for small game + their prints. | smallgame | Replaced, not built |
| Borrowed Heat (Sun-Warmed Cliff) | `GameEventRegistry.FirstVisit.cs:265` | Replaced | Tile temperatureDeltaF + sun warming in the heat model. | - | Replaced, built |

### Edge events (EdgeEvents.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Water Crossing | `EdgeEvents.cs:28` | Replaced | Open water on the way (an open lake is waded, slow and soaking: Ground). Verbs: wade, detour, improvise crossing (Binding); Ground wetting exists. | **gear-free verb** | Replaced, built |
| Difficult Terrain (ClimbingHazard) | `EdgeEvents.cs:77` | Replaced | Existing Climb edge traversal with pace. | - | Replaced, built |
| The Approach to X (FirstClimb) | `EdgeEvents.cs:119` | Replaced | Same as climbing hazard; no first-time special case needed. | - | Replaced, built |

### Fever arc (GameEventRegistry.Fever.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Something Wrong | `GameEventRegistry.Fever.cs:19` | Replaced | Infection onset moment. | infection; **self-verbs** | Replaced, built |
| Fever Takes Hold | `GameEventRegistry.Fever.cs:71` | Replaced | Fever threshold moment. Verbs: rest, treat, press on. | infection; **self-verbs** | Replaced, built |
| The Fire Illusion | `GameEventRegistry.Fever.cs:120` | Cut | Hallucination. Cut: false perception is scrapped (user decision 2026-11-21; `documentation/rebuild/2026-11-20-emergent-world-design.md` §0 decision 8). | - | Cut |
| Footsteps Outside | `GameEventRegistry.Fever.cs:180` | Cut | Hallucination that is sometimes real. Cut: false perception is scrapped (user decision 2026-11-21; `documentation/rebuild/2026-11-20-emergent-world-design.md` §0 decision 8). | - | Cut |
| Crisis Point | `GameEventRegistry.Fever.cs:247` | Replaced | Fever crisis threshold. | infection; **self-verbs** | Replaced, built |

### Equipment wear (GameEventRegistry.Equipment.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Boot Trouble | `GameEventRegistry.Equipment.cs:15` | Replaced | Real state: gear Durability (exists) crosses a threshold; moment. Verb field repair (Binding). | repair, moments; **+kind Item** | Replaced, not built |
| Gloves Fraying | `GameEventRegistry.Equipment.cs:62` | Replaced | Same. | repair, moments; **+kind Item** | Replaced, not built |
| Blade Dulling | `GameEventRegistry.Equipment.cs:107` | Replaced | Same; sharpen (Striking on stone). | repair, moments; **+kind Item** | Replaced, not built |
| Chest Wrap Failing | `GameEventRegistry.Equipment.cs:146` | Replaced | Same. | repair, moments; **+kind Item** | Replaced, not built |
| Firestarter Failing | `GameEventRegistry.Equipment.cs:197` | Replaced | Same; fire-start chance already shown. | repair, moments; **+kind Item** | Replaced, not built |

### Impairment (GameEventRegistry.Impairment.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Lost Your Bearings | `GameEventRegistry.Impairment.cs:12` | Replaced | Navigation error under low Consciousness. | nav | Replaced, not built |
| Fumbling Hands | `GameEventRegistry.Impairment.cs:47` | Cut | Manipulation already slows work. | - | Cut |
| Dulled Senses | `GameEventRegistry.Impairment.cs:81` | Cut | Perception already lowered by capacities. | - | Cut |
| Struggling to Keep Pace | `GameEventRegistry.Impairment.cs:115` | Cut | Moving capacity already slows travel. | - | Cut |

### Foraging (GameEventRegistry.Foraging.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Squirrel Cache (registry copy) | `GameEventRegistry.Foraging.cs:16` | Cut | Not registered (dead code); duplicate of discovery squirrel_cache. | - | Cut |
| Beehive Spotted | `GameEventRegistry.Foraging.cs:51` | Replaced | World-gen hive pool in old trees (warm season); drive out the bees with smoke (Smoke). | **occupancy without agent** | Replaced, not built |

### Fishing (GameEventRegistry.Fishing.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Ice Gives Way | `GameEventRegistry.Fishing.cs:17` | Replaced | Ice thickness under a worker. | ice, fish | Replaced, not built |
| Bear at Fishing Hole | `GameEventRegistry.Fishing.cs:62` | Replaced | Real bear drawn to fish scent (`Scent`); the encounter and fire deterrence when it comes. | fish | Replaced, not built |
| Wolves at the Nets | `GameEventRegistry.Fishing.cs:100` | Replaced | Real pack at a net line; the encounter and fire deterrence. | fish | Replaced, not built |
| Fumble on Ice | `GameEventRegistry.Fishing.cs:143` | Cut | Random fumble; Manipulation already penalizes. | - | Cut |
| Lucky Catch | `GameEventRegistry.Fishing.cs:186` | Replaced | Seasonal fish-stock dynamics (design step 5). | fish | Replaced, not built |

### Small game (GameEventRegistry.SmallGame.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Rabbit Freeze | `GameEventRegistry.SmallGame.cs:17` | Replaced | Encounter sampled from SiteSmallGame density (carried, no system). Verbs: throw (Striking/Piercing), wait, let go. | smallgame | Replaced, not built |
| Birds Roosting | `GameEventRegistry.SmallGame.cs:55` | Replaced | Same. | smallgame | Replaced, not built |
| Fish Visible | `GameEventRegistry.SmallGame.cs:93` | Replaced | Fish stock under an ice hole. | fish | Replaced, not built |
| Track Intersection | `GameEventRegistry.SmallGame.cs:137` | Replaced | Small-game prints (small game is a density, not agents: no prints today). | smallgame; **+verb follow** | Replaced, not built |
| Grouse Flushed | `GameEventRegistry.SmallGame.cs:176` | Replaced | Small-game encounter while travelling. | smallgame | Replaced, not built |

### Trapping (GameEventRegistry.Trapping.cs) - none can fire today: the TrapLineActive tension is never created

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Snare Tampered | `GameEventRegistry.Trapping.cs:16` | Replaced | Dead today. Scavenger raids a snare (raid row) + prints at the line. | snare, raid | Replaced, not built |
| Predator at Trap Line | `GameEventRegistry.Trapping.cs:58` | Replaced | Dead today. Real predator drawn to bait/catch (`Scent`); the encounter if it comes on. | snare | Replaced, not built |
| Good Catch | `GameEventRegistry.Trapping.cs:109` | Cut | Dead today; a catch is state shown on arrival, no decision. | - | Cut |
| Trap Line Plundered | `GameEventRegistry.Trapping.cs:138` | Replaced | Dead today. Raid row + Cause on the snare. | snare, raid | Replaced, not built |
| Trap Snaps | `GameEventRegistry.Trapping.cs:184` | Cut | Dead today; random injury. | - | Cut |
| Unwanted Attention | `GameEventRegistry.Trapping.cs:236` | Replaced | Dead today. Baited snare gives off scent (`Scent`) that draws predators. | snare | Replaced, not built |

### Scavengers (GameEventRegistry.Scavenger.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Circling Scavengers | `GameEventRegistry.Scavenger.cs:15` | Replaced | Ravens over a carcass + scavengers trail meat carriers. | beacon | Replaced, built |
| Contested Carcass | `GameEventRegistry.Scavenger.cs:64` | Replaced | A carcass a predator and scavengers both attend (`Scavenging`). Verbs: drive off with fire, Bait (throw a piece), take some and go. | contest | Replaced, built |
| The Pack's Leavings | `GameEventRegistry.Scavenger.cs:125` | Replaced | Kill chain: a pack-fed carcass with scavengers on it. | contest | Replaced, built |
| Opportunists | `GameEventRegistry.Scavenger.cs:172` | Replaced | Scavenger boldness vs your vulnerability at night (BoldnessToward exists; fire deterrence lowers it, and a bold one opens the encounter). Verbs: make fire, Bait, detour toward camp. | - | Replaced, built |
| Scavenger's Gambit | `GameEventRegistry.Scavenger.cs:242` | Replaced | Wolves feeding (occupying the carcass) + hyenas: take some once the pack is busy, afraid or gone. | contest | Replaced, built |

### Saber-tooth (GameEventRegistry.SaberTooth.cs, via MegafaunaStrategy)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Ancient Predator | `GameEventRegistry.SaberTooth.cs:17` | Replaced | Signs of a real saber-tooth (prints, kill with Cause). | - | Replaced, built |
| Something Watches | `GameEventRegistry.SaberTooth.cs:66` | Replaced | Follower saber-tooth (SaberToothStalked tension -> its mind); the encounter when it closes. | stalk | Replaced, not built |
| The Ambush | `GameEventRegistry.SaberTooth.cs:137` | Replaced | Combat Opening.Ambush. | stalk | Replaced, not built |

### Mammoth hunt (GameEventRegistry.Megafauna.cs, partly via MegafaunaStrategy)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Distant Trumpeting | `GameEventRegistry.Megafauna.cs:19` | Replaced | Mammoth herd within hearing range. | hearing | Replaced, not built |
| Fresh Spoor | `GameEventRegistry.Megafauna.cs:62` | Replaced | Signs (dung, deep prints). 'Build observation post' = wait and watch. | - | Replaced, built |
| The Bull | `GameEventRegistry.Megafauna.cs:116` | Replaced | A lone old bull as its own agent (herd structure). | mega | Replaced, not built |
| Cold Snap During Hunt | `GameEventRegistry.Megafauna.cs:175` | Cut | Coincidence of two real states; the cold moment already fires. | - | Cut |
| Wolves Smell Blood | `GameEventRegistry.Megafauna.cs:223` | Replaced | Pack scavenges a mammoth carcass (design star row). | contest | Replaced, built |
| The Herd | `GameEventRegistry.Megafauna.cs:267` | Replaced | Mammoth herd enters sight; moment. | moments | Replaced, not built |
| The Matriarch's Warning | `GameEventRegistry.Megafauna.cs:329` | Replaced | DangerousPrey threat display before a charge (the encounter). | mega | Replaced, not built |
| The Herd Moves | `GameEventRegistry.Megafauna.cs:380` | Replaced | Herd travel seen at range; knowledge records last-seen position (replaces MammothTracked). | - | Replaced, built |
| The Charge | `GameEventRegistry.Megafauna.cs:416` | Replaced | Combat with DangerousPrey (exists). | - | Replaced, built |

### Generic predator scene and binder

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Movement Nearby (PredatorEventFactory.Create) | `PredatorEventFactory.cs:13` | Replaced | Already a moment-with-verbs prototype: Watch=wait and watch, Stop=avoid, Shout=intimidate, Raise torch=fire deterrence (Light), Light torch=LightTorch activity, Leave meat=Bait row, Retreat=detour, Confront=the encounter. Port as the template for moments. | moments; **+verb intimidate** | Replaced, not built |
| AuthoredPredatorScenes binder (SceneAction, Source, Eligible) | `AuthoredPredatorScenes.cs:44` | Cut | Infrastructure that rebinds authored outcomes to real herds; Verbs + Access.Refusal make it unnecessary. | - | Cut |

### Tension stage events (TensionEventFactory.cs) and notices

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Something Wrong (FeverCreated) | `TensionEventFactory.cs:64` | Replaced | Infection onset moment (duplicate of Fever.cs Something Wrong). | infection; **self-verbs** | Replaced, built |
| Fever Rising / Fever Crisis (FeverStageEvent) | `TensionEventFactory.cs:83` | Replaced | Fever thresholds. | infection; **self-verbs** | Replaced, built |
| Blood trail thinning warning (WoundedPreyStageEvent) | `TensionEventFactory.cs:130` | Replaced | Sign: the wounded agent's blood sign thins as its bleeding slows. | bloodsign | Replaced, not built |
| Cold is dangerous warning (DeadlyColdCreated) | `TensionEventFactory.cs:143` | Replaced | Log line on EffectStarted(Hypothermia) (exists). | - | Replaced, built |
| Going Numb (DeadlyColdStageEvent) | `TensionEventFactory.cs:150` | Replaced | Merged into the cold moment. | moments; **self-verbs** | Replaced, not built |
| The Calm (CalmBeforeStormNotice) | `WeatherEventFactory.cs:59` | Replaced | FrontType.ProlongedBlizzard lead phase is a perceptible threshold: notice/moment. | moments | Replaced, not built |
| Threshold warnings (ThresholdWarnings) | `ThresholdWarnings.cs:47` | Replaced | Log templates over EffectStarted (Hungry/Thirsty/Tired) - exists as a stream. | - | Replaced, built |

### Discovery events (DiscoveryEventFactory.cs, fired by EventTriggerFeature)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Abandoned Camp (old_campsite) | `DiscoveryEventFactory.cs:71` | Replaced | Settled traveller camp + Cause; 'signs of violence' = body with predator Cause; Disturbed -> Fear. | traveller, body, effects | Replaced, not built |
| The Frozen One (frozen_traveler) | `DiscoveryEventFactory.cs:117` | Replaced | Body pipeline: a body kept frozen by local cold (design 5). Verbs: take (loot), bury (Digging), remember. The 'familiar face' variant (your tribe) is authored and goes to the left pile. | body, traveller; **+kind Body** | Replaced, not built |
| Hidden Cache (hidden_cache) | `DiscoveryEventFactory.cs:157` | Replaced | Traveller stash: force open (Prying), dig out from under the snow (Digging; snow depth). | traveller | Replaced, not built |
| Bone Scatter (bone_scatter) | `DiscoveryEventFactory.cs:193` | Replaced | Carcass -> bones with predator Cause (kill chain step 3). | - | Replaced, built |
| Old Kill Site (old_kill_site) | `DiscoveryEventFactory.cs:228` | Replaced | Settled pack kill (aged carcass); occupied when the pack returns to attend it. | - | Replaced, built |
| Water Source (water_source) | `DiscoveryEventFactory.cs:271` | Replaced | World-gen water by geology (hidden spring pool exists). | - | Replaced, built |
| Beehive (beehive) | `DiscoveryEventFactory.cs:310` | Replaced | World-gen hive pool; smoke out the bees (Smoke). | **occupancy without agent** | Replaced, not built |
| Squirrel Cache (squirrel_cache) | `DiscoveryEventFactory.cs:365` | Replaced | World-gen nut cache pool, the squirrel's own (take some leaves less trace). | - | Replaced, built |
| Mushroom Patch (mushroom_patch) | `DiscoveryEventFactory.cs:399` | Replaced | Harvest pool + a toxic look-alike resource (player knowledge: which ones sicken you). | toxic, effects | Replaced, not built |
| Something in There (deadfall_den) | `DiscoveryEventFactory.cs:439` | Replaced | Small-game occupant: smoke it out (Smoke), reach in (Reaching). | smallgame; **occupancy without agent** | Replaced, not built |
| Someone Was Here (previous_use) | `DiscoveryEventFactory.cs:475` | Replaced | Settled traveller fire pit under the overhang (fire pits persist with Cause). | traveller | Replaced, not built |
| The Fire's Origin (fire_origin) | `DiscoveryEventFactory.cs:499` | Replaced | World-gen lightning-struck snag with Cause 'lightning'; later wildfire + succession. | wildfire | Replaced, not built |
| Bear's Cache (bear_cache) | `DiscoveryEventFactory.cs:521` | Replaced | Design row 'bear claims and part-buries a carcass': under snow, the bear's, occupied while it attends it. | den, raid | Replaced, not built |
| Fresh Tracks (fresh_tracks) | `DiscoveryEventFactory.cs:559` | Replaced | Real prints on a real game trail (trail wear). WoundedPrey only if a real wounded agent passed. | - | Replaced, built |
| See for Miles (see_for_miles) | `DiscoveryEventFactory.cs:597` | Replaced | Vantage reveal. | - | Replaced, built |
| Need an Axe (need_an_axe) | `DiscoveryEventFactory.cs:621` | Cut | A tooltip: Access.Refusal on the trees pool already says it needs Cutting. | - | Cut |
| Sharp Edges (sharp_edges) | `DiscoveryEventFactory.cs:644` | Replaced | Tile hazard (sharp ground) in traversal injury. | - | Replaced, built |
| Dam Builders (beaver_activity) | `DiscoveryEventFactory.cs:669` | Left | Beavers are not a species; belongs to the Beaver Dam chain. | - | Left |
| Movement Below (spot_movement) | `DiscoveryEventFactory.cs:691` | Replaced | Vantage sight of real agents. | - | Replaced, built |
| Deep Hole (deep_hole) | `DiscoveryEventFactory.cs:724` | Replaced | Water depth from world-gen: better fishing, thinner ice. | ice, fish | Replaced, not built |
| Fish Run (fish_run) | `DiscoveryEventFactory.cs:767` | Replaced | Seasonal fish stock at a rapids attractor. | fish | Replaced, not built |

### Discovery pools: resources (DiscoveryGenerator.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Berry Bush | `DiscoveryGenerator.cs:121` | Replaced | World-gen pool emitted by cause (6.1 step 1); already ported to rebuild Pools.DiscoveryTable; ripeness and how much is picked. | - | Replaced, built |
| Mixed Deadfall | `DiscoveryGenerator.cs:124` | Replaced | World-gen pool emitted by cause (6.1 step 1); already ported to rebuild Pools.DiscoveryTable. | - | Replaced, built |
| Cattails | `DiscoveryGenerator.cs:127` | Replaced | World-gen pool emitted by cause (6.1 step 1); already ported to rebuild Pools.DiscoveryTable. | - | Replaced, built |
| Medicine Patch | `DiscoveryGenerator.cs:135` | Replaced | World-gen pool emitted by cause (6.1 step 1); already ported to rebuild Pools.DiscoveryTable. | - | Replaced, built |
| Resin Pocket | `DiscoveryGenerator.cs:138` | Replaced | World-gen pool emitted by cause (6.1 step 1); already ported to rebuild Pools.DiscoveryTable. | - | Replaced, built |
| Massive Deadfall | `DiscoveryGenerator.cs:170` | Replaced | World-gen pool emitted by cause (6.1 step 1); already ported to rebuild Pools.DiscoveryTable. | - | Replaced, built |
| Natural Shelter | `DiscoveryGenerator.cs:173` | Replaced | World-gen pool emitted by cause (6.1 step 1); already ported to rebuild Pools.DiscoveryTable (shelter). | - | Replaced, built |
| Meltwater Pool | `DiscoveryGenerator.cs:250` | Replaced | World-gen pool emitted by cause (6.1 step 1); already ported to rebuild Pools.DiscoveryTable. | - | Replaced, built |
| Flint Outcrop | `DiscoveryGenerator.cs:283` | Replaced | World-gen pool emitted by cause (6.1 step 1); already ported to rebuild Pools.DiscoveryTable (geology). | - | Replaced, built |
| Ice Cave | `DiscoveryGenerator.cs:308` | Replaced | World-gen pool emitted by cause (6.1 step 1); already ported to rebuild Pools.DiscoveryTable (shelter). | - | Replaced, built |
| Pyrite Seam | `DiscoveryGenerator.cs:311` | Replaced | World-gen pool emitted by cause (6.1 step 1); already ported to rebuild Pools.DiscoveryTable (geology). | - | Replaced, built |
| Hidden Spring | `DiscoveryGenerator.cs:315` | Replaced | World-gen pool emitted by cause (6.1 step 1); already ported to rebuild Pools.DiscoveryTable (geology). | - | Replaced, built |
| Marsh Water | `DiscoveryGenerator.cs:369` | Replaced | World-gen pool emitted by cause (6.1 step 1); already ported to rebuild Pools.DiscoveryTable. | - | Replaced, built |
| Ice Source | `DiscoveryGenerator.cs:399` | Replaced | World-gen pool emitted by cause (6.1 step 1); already ported to rebuild Pools.DiscoveryTable; ice holes need ICE. | ice | Replaced, not built |
| Cave: Seep, Sleeping Recess, Loose Shale | `DiscoveryGenerator.cs:104` | Replaced | World-gen pool emitted by cause (6.1 step 1); already ported to rebuild Pools.DiscoveryTable (cave floors). | - | Replaced, built |

### Discovery pools: small game habitat (DiscoveryGenerator.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Forest Game Trail | `DiscoveryGenerator.cs:131` | Replaced | Small-game density + real trail wear. | smallgame | Replaced, not built |
| Clearing Game Trail | `DiscoveryGenerator.cs:217` | Replaced | Same. | smallgame | Replaced, not built |
| Plain Small Game | `DiscoveryGenerator.cs:253` | Replaced | Same. | smallgame | Replaced, not built |
| Hills Small Game | `DiscoveryGenerator.cs:286` | Replaced | Same. | smallgame | Replaced, not built |
| Rocky Small Game | `DiscoveryGenerator.cs:337` | Replaced | Same. | smallgame | Replaced, not built |
| Marsh Waterfowl | `DiscoveryGenerator.cs:372` | Replaced | Same. | smallgame | Replaced, not built |

### Discovery pools: evidence of past agents (DiscoveryGenerator.cs) - placed by dice today, by the settling pass after

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Abandoned Den | `DiscoveryGenerator.cs:141` | Replaced | Den vacated by its occupant (occupancy). | den | Replaced, not built |
| Char Deposit | `DiscoveryGenerator.cs:144` | Replaced | Old fire pit with Cause (traveller) or burn scar (lightning). | traveller, wildfire | Replaced, not built |
| Antler Shed | `DiscoveryGenerator.cs:148` | Replaced | Design row 'rut -> antler sheds along the real path'. | rut | Replaced, not built |
| Old Butchering Site | `DiscoveryGenerator.cs:151` | Replaced | Traveller butchered here; carcass remains with Cause. | traveller | Replaced, not built |
| Tallow Pot | `DiscoveryGenerator.cs:154` | Replaced | Traveller stash (stash economy, open question 3). | traveller | Replaced, not built |
| Dry Wood Stack | `DiscoveryGenerator.cs:157` | Replaced | Traveller stash. | traveller | Replaced, not built |
| Cordage Bundle | `DiscoveryGenerator.cs:160` | Replaced | Traveller stash. | traveller | Replaced, not built |
| Tinder Cache | `DiscoveryGenerator.cs:163` | Replaced | Traveller stash. | traveller | Replaced, not built |
| Medicine Stash | `DiscoveryGenerator.cs:166` | Replaced | Traveller stash. | traveller | Replaced, not built |
| Abandoned Camp (salvage) | `DiscoveryGenerator.cs:177` | Replaced | Settled traveller camp. | traveller | Replaced, not built |
| Trapper's Stash | `DiscoveryGenerator.cs:181` | Replaced | Traveller stash near a snare line. | traveller | Replaced, not built |
| Hunter's Blind | `DiscoveryGenerator.cs:187` | Replaced | Traveller-built blind (structure with Cause). | traveller | Replaced, not built |
| Bone Pile | `DiscoveryGenerator.cs:247` | Replaced | Carcass -> bones (kill chain). | - | Replaced, built |
| Frozen Small Game | `DiscoveryGenerator.cs:260` | Replaced | Small animal dead of cold, Cause 'cold'. | smallgame | Replaced, not built |
| Knapping Scatter | `DiscoveryGenerator.cs:299` | Replaced | Traveller knapped here (item decay: tool -> flakes). | traveller | Replaced, not built |

### Environmental details (EnvironmentalDetail.cs via EnvironmentalDetailFactory)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Fallen Log | `EnvironmentalDetail.cs:108` | Replaced | Pool (ported to rebuild Pools.Details). | - | Replaced, built |
| Hollow Tree | `EnvironmentalDetail.cs:217` | Replaced | Pool (ported). | - | Replaced, built |
| Stone Pile | `EnvironmentalDetail.cs:199` | Replaced | Pool (ported). | - | Replaced, built |
| Scattered Bones | `EnvironmentalDetail.cs:235` | Replaced | Ported as a dice pool; should become settled bones with Cause. | - | Replaced, built |
| Dry Grass Tussock | `EnvironmentalDetail.cs:253` | Replaced | Pool (ported). | - | Replaced, built |
| Dead Reeds | `EnvironmentalDetail.cs:340` | Replaced | Pool (ported). | - | Replaced, built |
| Frozen Puddle | `EnvironmentalDetail.cs:143` | Replaced | Pool (ported). | - | Replaced, built |
| Forest Puddle | `EnvironmentalDetail.cs:157` | Replaced | Pool (ported). | - | Replaced, built |
| Old Nest | `EnvironmentalDetail.cs:305` | Replaced | Pool (ported). | - | Replaced, built |
| Bent Branches | `EnvironmentalDetail.cs:188` | Replaced | Sign kind over real large-animal passages (Hoof/Paw traffic). | - | Replaced, built |
| Animal Burrow | `EnvironmentalDetail.cs:271` | Replaced | Small-game occupancy (something lives in it). | smallgame; **occupancy without agent** | Replaced, not built |
| Windswept Depression | `EnvironmentalDetail.cs:289` | Cut | Ground snow depth already says where snow is thin. | - | Cut |
| Lichen-Covered Rocks | `EnvironmentalDetail.cs:324` | Cut | Examine-only flavour, nothing to take or decide. | - | Cut |
| Ice Formation | `EnvironmentalDetail.cs:358` | Cut | Examine-only flavour. | - | Cut |
| Animal Tracks | `EnvironmentalDetail.cs:126` | Cut | Unused by the factory; real tracks replace it. | - | Cut |
| Animal Droppings | `EnvironmentalDetail.cs:171` | Cut | Unused by the factory; stored scat signs replace it. | - | Cut |

### Building blocks: Situations (Situations.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Predator attraction (AttractiveToPredators, PredatorAttractionLevel) | `Situations.cs:17` | Replaced | Scent on the player (meat carried, Bloody effect; `Scent`). | - | Replaced, built |
| Vulnerability (Vulnerable, VulnerabilityLevel) | `Situations.cs:47` | Replaced | Body capacities, already read by BoldnessToward. | - | Replaced, built |
| Resource pressure (ResourceScarcity, SupplyPressure) | `Situations.cs:76` | Replaced | NPC needs + director inputs; never a fact. | - | Replaced, built |
| Exposure (Exposed, HarshConditions, ExtremeColdCrisis) | `Situations.cs:99` | Replaced | Heat model. | - | Replaced, built |
| Danger (UnderThreat, InCrisis, PackThreat) | `Situations.cs:111` | Replaced | Nearby index: predators within r whose mind targets you. | stalk | Replaced, built |
| Favourable (FavorableConditions, WellEquipped, HuntingAdvantage, GoodForStealth) | `Situations.cs:123` | Replaced | Capabilities + combat odds. | - | Replaced, built |
| Darkness (Detectable, NocturnalVulnerability, InDarkness, DarkPassageConditions) | `Situations.cs:146` | Replaced | Visibility + Light capability; Access.Refusal. | - | Replaced, built |
| Impairment (CriticallyDepleted, PsychologicallyCompromised, CognitivelyImpaired) | `Situations.cs:180` | Replaced | Effects and capacities. | - | Replaced, built |
| Trapping/fishing (TrapLineActive, Fishing*, CheckingNets, TrapLineAttractive) | `Situations.cs:206` | Replaced | Snare and fishing state. | snare, fish | Replaced, not built |
| Infection (InfectionRisk, HasUntreatedWound) | `Situations.cs:250` | Replaced | Wound treatment state. | infection | Replaced, built |
| Structure (StructuralStress) | `Situations.cs:259` | Replaced | Shelter condition (exists). | - | Replaced, built |
| Isolation (RemoteAndVulnerable, IsolationLevel) | `Situations.cs:273` | Replaced | Distance to camp/fire. | - | Replaced, built |
| Terrain (AtTerrainTransition, TrappedByTerrain, TerrainHazardWeight, IceHazard) | `Situations.cs:294` | Replaced | Map edges, terrain footing, ice. | ice | Replaced, not built |
| Storm (StormApproaching, InActiveStorm, StormDangerLevel) | `Situations.cs:329` | Replaced | Weather fronts (exist). | - | Replaced, built |
| Load (HeavilyEncumbered) | `Situations.cs:359` | Replaced | Carry weight (exists). | - | Replaced, built |
| Equipment (EquipmentDegraded, BootsWorn ... FirestarterCritical) | `Situations.cs:370` | Replaced | Gear Durability (exists). | - | Replaced, built |
| Species dynamics (ScavengerWolfDynamics, SaberTooth*, Mammoth*) | `Situations.cs:463` | Replaced | Agents near + their HerdState. | - | Replaced, built |
| Carcass (CarcassPresent, FreshCarcassPresent, CarcassContested) | `Situations.cs:552` | Replaced | The carcass's freshness (spoiling) and who attends it (occupancy, `Scavenging`). | contest | Replaced, built |
| Tracking beliefs (IsFollowingAnimalSigns, HasFreshTrail) | `Situations.cs:38` | Replaced | Player knowledge of real prints (decision 7). | - | Replaced, built |
| TensionOlderThan | `Situations.cs:41` | Cut | Tension bookkeeping; tensions are gone. | - | Cut |

### Building blocks: Variants (Actions/Events/Variants/)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Injury pools x19 (TripStumble ... Gore) | `AccidentVariants.cs:16` | Replaced | Text templates over the Injured WorldEvent (region, damage type, cause): text matches mechanics by construction. Keep the strings. | - | Replaced, built |
| Animal type variants x9 | `AnimalTypeVariant.cs:32` | Replaced | Species table text + sign templates; Squirrel/Grouse/Fish need small game/fish. | smallgame | Replaced, not built |
| Cold exposure variants x3 | `ColdExposureVariant.cs:37` | Replaced | Text for the cold moment keyed by the dominant heat-loss term. | - | Replaced, built |
| Discovery variants x8 | `DiscoveryVariant.cs:25` | Replaced | loot.json tables + Cause text. | - | Replaced, built |
| Equipment wear variants x7 | `EquipmentWearVariant.cs:22` | Replaced | Wear-moment text. | - | Replaced, built |
| Escape scenarios x4 | `EscapeScenarioVariant.cs:36` | Replaced | Text keyed by terrain of the escape tile. | escape | Replaced, not built |
| Examination variants x3 (tracks, droppings, branches) | `ExaminationVariant.cs:18` | Replaced | 'Investigate' text over signs. | - | Replaced, built |
| Forage clues x10 | `ForageClueVariant.cs:76` | Replaced | Clues must derive from real state (ripe and picked stock, grazed ground, real prints, windthrow); Negative/Generic clues become templates. | - | Replaced, built |
| Hunting encounter variants x6 | `HuntingEncounterVariant.cs:48` | Replaced | Derived from HerdState + vigilance (exist). | - | Replaced, built |
| Illness onset pools x4 | `IllnessVariant.cs:36` | Replaced | Cause on the infection/poisoning effect. | infection, toxic | Replaced, not built |
| Hallucination pools x4 | `IllnessVariant.cs:88` | Cut | Cut: false perception is scrapped (user decision 2026-11-21; `documentation/rebuild/2026-11-20-emergent-world-design.md` §0 decision 8). | - | Cut |
| Scavenge scenarios x5 | `ScavengeScenarioVariant.cs:143` | Replaced | Carcass size/freshness/remaining (exist). | - | Replaced, built |
| Trail signs x5 (predator, prey, human, weather, danger) | `TrailSignVariant.cs:42` | Replaced | Predator/prey read real prints today; human from travellers; weather from Ground; danger = thin ice. | traveller, ice | Replaced, not built |

### Building blocks: Outcome templates (OutcomeTemplates.cs)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| Cold/weather (MinorCold ... StormBattered, FellThroughIce) | `OutcomeTemplates.cs:15` | Cut | Outcomes go through the same activities and effects as everything else (7); the heat model produces cold. | - | Cut |
| Fear (Unsettling ... Shaken) | `OutcomeTemplates.cs:36` | Cut | Fear is an effect row, applied by what caused it. | effects | Cut |
| Damage (MinorFall ... PredatorAttack) | `OutcomeTemplates.cs:53` | Cut | Body.Damage via combat/traversal. | - | Cut |
| Scent (MinorBloody ... HeavilyBloody) | `OutcomeTemplates.cs:93` | Cut | Bloody effect exists. | - | Cut |
| Costs/rewards (StartsFire ... FindsFish, MarksFrozenTraveler) | `OutcomeTemplates.cs:102` | Cut | Real pools, carcasses and stashes, not conjured loot. | - | Cut |
| Shelter/carcass creation (AddsShelter, CreatesCarcass) | `OutcomeTemplates.cs:183` | Cut | Shelter build and Combat.LeaveCarcass exist. | - | Cut |
| Equipment (DamagesEquipment ... ProperRepair) | `OutcomeTemplates.cs:193` | Cut | Durability use + repair activity. | repair | Cut |
| Tension helpers (Scavengers, SaberTooth, Mammoth, DiscoversPreyHerd, FollowsTracks) | `OutcomeTemplates.cs:245` | Cut | Tensions are gone. | - | Cut |
| Herd/mammoth (AlertsHerd, TriggersHerdFlee, KillsMammoth, MammothCharge) | `OutcomeTemplates.cs:287` | Cut | Herd minds and combat. | - | Cut |
| Shelter damage (DamagesRoof ... SevereShelterDamage) | `OutcomeTemplates.cs:312` | Cut | Shelter.Damage exists. | - | Cut |

### Named-location content (rebuild/Sim/Content/locations.json)

| Entry | Source | Verdict | Mechanism | Depends on | Built today |
|---|---|---|---|---|---|
| old_campsite 'stories' x5 | `locations.json:745` | Replaced | Five fates of a predecessor (taken by a predator, fled, meant to return, 37-day tally, long gone) become templates over a settled traveller's fate and stay length. | traveller, body | Replaced, not built |
| discoveryText that asserts live dynamics (wolf_den, ravens_perch, herd_crossing, salt_lick, game_trail, mammoth_wallow, deer_meadow, mineral_spring, kill_site, fox_earth, rabbit_warren) | `locations.json:214` | Replaced | Each is a world-gen attractor; the claim ('wolf tracks everywhere', 'ravens circle', 'fresh dung steams') must be read from real state at the visit or dropped, or it lies like tensions did. **Handled 2026-11-21:** the text now describes only the permanent place; live facts come from real signs. | beacon, smallgame | Replaced, not built |
| discoveryText for static landmarks (the other ~75 places, the pass stages, caves) | `locations.json:15` | Left | Place description, not an event; stays authored. The pass, dens and caves are the expected landmark pile. | - | Left |
| firstVisitEvent hooks x12 | `locations.json:131` | Replaced | See First visits group; the hook goes once those are moments/verbs. | moments | Replaced, not built |
| event features x10 (need_an_axe, fire_origin, fresh_tracks, previous_use, spot_movement, sharp_edges, see_for_miles, bear_cache, beaver_activity, deadfall_den) | `locations.json:131` | Replaced | See Discovery events group (one Cut, one Left). The field goes once its rows land. | - | Replaced, not built |
| Standing Stones, Rock Shelter paintings, Cairn Marker, Sacred Center / Offering Stones (ancient_grove) | `locations.json:841` | Left | Human-made landmarks from long before the run: no agent in a 1-2 year settle made them. Landmark set pieces. | - | Left |

Dependency keys: `moments` = Moments + minimal director; `traveller` = NPC travellers in the settling pass; `smallgame` = Small game as a live system; `stalk` = A predator mind that picks the player as prey and follows prints; `infection` = Wound infection and fever effects, plus a Treat activity and medicine use; `den` = Dens and occupancy; `contest` = Kills fought over; `fish` = Fishing; `ice` = Lake and river ice that grows and thaws; `repair` = Repair activity for gear and shelters; `body` = Human body pipeline; `effects` = Missing effect rows; `snare` = Trapping; `beacon` = Ravens over a carcass or body; `raid` = Predators/scavengers raid stashes, snares and camps; `nav` = Navigation error; `wildfire` = Fire spread; `toxic` = Food that sickens; `bloodsign` = Bleeding agents leave blood signs that thin as the bleeding slows; `hearing` = Perception by sound at range; `smoke` = Fire smoke under overhead cover; `escape` = Escape terrain that large predators will not path into; `mega` = Megafauna herd structure; `windthrow` = Storms create deadfall with Cause 'storm'; `belief` = Uncertain perception; `stampede` = A fleeing herd tramples what is in its path; `rut` = Rut.

---

## 4. Tensions to derived state

The design's §1 table is confirmed with corrections, and extended to every tension the old code creates.
Source: `Actions/Tensions/ActiveTension.cs`, `CreateTension` call sites, and `Actions/Events/TensionEventFactory.cs`.

| Old tension | Derived replacement | Verdict on design §1 |
|---|---|---|
| Stalked, Hunted | A predator mind that picks you as prey and follows your prints | Confirm. These had already left the tension registry for `PredatorInteractions.FollowingPlayer` in the old game. The rebuild has no such mind yet; the star row 'pack follows fresh prey prints' must cover people. |
| PackNearby | Agents within range (Nearby index) | Confirm. Already gone from the old tension registry. |
| HerdNearby | Agents within range, plus the player's last-seen position and heading (knowledge) | Correct: the tension also carried *direction* and a closing window. That is a belief, not raw state. |
| WoundedPrey | The split-off wounded agent (`WoundedEscaped`, exists) | Confirm. Add a blood sign that thins as it stops bleeding (old 'trail thinning' warning). |
| FoodScentStrong | Scent: meat carried, Bloody effect (exists), a carcass on the tile | Confirm. Range is radius-based today (`CarcassSearchRadius`), with no wind. |
| WoundUntreated | A wound with no dressing, which progresses to infection | Correct: the rebuild has Bleeding and Pain but no infection row and no Treat activity. 'Body effects' undersells the work. |
| FeverRising | Fever effect driven by infection | Correct: no fever row exists yet. |
| DeadlyCold | Core temperature, Hypothermia effect, distance to the nearest fire | Confirm (exists). |
| SmokeSpotted | A burning fire other minds can see | Correct: **never created in the old game** (no call site). The replacement needs fire visibility to NPC and predator minds, which no plan step builds. |
| ShelterWeakened | Shelter condition (`Shelter.Damage`, melt; exists) | Confirm. Snow load is not modelled yet. |
| Infested | Scavengers raiding camp food (the 'raid a stash' row) | Correct: the design maps it to a structure's condition. It was vermin in the food stores (`VerminRaid`). |
| Disturbed | Fear effect with a Cause (the body that caused it) | Correct: there is no Fear row yet, and the tension carried a *source location*, so the effect needs Cause. |
| Shaken | Fear effect; learned fear in a herd's mind (exists for herds) | Confirm for herds; the player half needs the Fear row. |
| ClaimedTerritory | Den occupancy: who attends the den and who made it (step 5) | Missing from §1. |
| TrapLineActive | Snare state | Missing from §1. Never created in the old game, so every trapping event was dead. |
| MammothTracked | The player's beliefs: last-seen herd and prints read | Missing from §1. |
| FreshTrail | The player's beliefs about real prints (Track thing) | Missing from §1. |
| ScavengersWaiting | Scavenger agents near; ravens over the carcass | Missing from §1. |
| SaberToothStalked | Same as Stalked, for the saber-tooth's mind | Missing from §1. |
| PredatorTerritory (custom) | Territory scent posts and claw marks (star row 'packs clash, scent posts') | Missing from §1. Created by first-visit events. |
| DamCollapsed (custom) | Left with the Beaver Dam chain | Missing from §1. No replacement (hydrology). |
| HerdNearbyUrgent / WoundedPreyHigh / WoundedPreyCritical / DeadlyColdCritical / ClaimedTerritoryHigh / FeverHigh / FeverCritical (stage conditions) | Thresholds on the derived state above: they become moments | Stages go; a moment fires on a perceptible threshold instead. |
