# #467 Conditions replace tags: Buried and Shut on

Spec: issue #467; `documentation/specs/2026-11-30-architecture-refactors.md`, "Conditions".
Branch `467-conditions-replace-tags-buried-and-shut`, unattended run.

## Hypothesis

Today (scout, main at bfb7ee05):
- `Tags.Of` works out 20 flags per location feature; only `Access.Blocker` reads them (Buried, Occupied).
- `Access` has a gate switch, `Wired = Gate.None`, so in play no Buried/Occupied/FrozenIn/AcrossWater
  refusal ever fires; tests switch them on through `World.AccessGates` (internal, never saved).
- Shut (`Access.GetsInto`, a cache's `LetsIn` against the species' abilities) is always on. Every cache lets
  hands in, so only animals are ever shut out; wolves have no abilities, bears Digs+Strong. A cache opens
  when torn open (an animal's break-in) or when the snow over a buried cache thins.
- Buried with a digging tool or the Digs ability was *excused*, not cleared. There is no dig verb; snow is
  kept per ground class, not per tile (`Ground.Underfoot`), so nothing can lower the snow on one tile.
  Only the bone shovel has `Capability.Digging`.
- Next-tile reach: only `Access.Blocker`'s Manhattan==1 branch, and only one test uses it. `Verbs.At` lists
  the agent's own tile. `Work.HasOpenWater` counts an open lake a step away as drinkable: terrain, not a
  location feature; left alone.
- The menu's conditions come from `Verbs.Conditions` (`Access.Blocker` + a carcass's effect names).

Change: a `Conditions` module (Sim/Conditions.cs) replaces Tags.cs and Access.cs.
- `Conditions.Of(world, who, feature)`: each condition with Kind, Name, Blocking, Reason, Missing; the
  blocking ones (Buried, Shut, Occupied) and the modifying ones read off a carcass's effects.
- `Conditions.Refusal(world, who, feature)`: out of reach (another tile) or the first blocking condition.
- Buried: a hidden stock pool or a shelter find whose placement height the snow over the tile reaches.
  The snow over the tile's placements is `Ground.SnowOverPlacementsM`: the class's depth, or, where it was
  dug out, the lesser of that and the snow fallen since (TileState.DugAtSnowFallenM, saved). Melting lowers
  the class depth, so it clears with no action; new snow refills the hole.
- `DigOut` activity (Work): refused without a digging tool or the Digs ability, `MissingCapability(Digging)`;
  takes minutes by the depth; ends by marking the tile dug. It is the Buried condition's Clear verb.
- Shut: the existing `GetsInto` rule, as a condition. Opening = a break-in tearing it open, or the snow thinning.
- Occupied: computed (moved to `Fauna.Occupants`, `Fauna.Attending`, `Fauna.AfraidLevel`), listed, but
  Blocking: false until #468. The torch / fire-on-the-tile exemption goes (spec: fire works through fear).
- FrozenIn and AcrossWater go (FrozenIn waits for #434).
- Tag enum, Tags class, Access gate switch, World.AccessGates go. `Capability`/`Capabilities` move to Items.

## Revised

- Seams (decided unattended, mp:tdd): the acceptance tests go through `Verbs.At` and `Sim.Step` (ConditionsTests);
  Occupied through `Conditions.Occupied`, since it blocks nothing yet; the code rules through ArchUnitNET
  (ConditionsArchitectureTests), as the spec names.
- Design review: a found natural shelter is buried too (the Shelter feature whose `FromFind` is a ShelterFind, at its
  2.0 m height), not only the ShelterFind pool, which has no verbs once found.
- Design review: NPCs skip a pool a condition blocks (`Npc.Offers`), or they would stand at a buried pool for good;
  no plan digs yet (follow-up). A shovel no longer excuses Buried, so an NPC with one loses buried stocks until a plan digs.
- Design review: the dig marker is named for the snow (`TileState.SnowFallenWhenDugM`), per tile, not per pool:
  one hole uncovers every placement on the tile. Snow over = min(class depth, snow fallen since the dig), read only
  when the marker is set. It stays on the tile once set (digs are rare); the save fixture's sample world has one.
- Design review: Occupied is not listed on menus or in `Conditions.Of` (it would tell the player something false while
  it bars nothing); `Conditions.Occupied` computes it for #468. The `confronting` flag went with it: no condition
  applies to an agent feature, so the hunt and fight refusals no longer ask.
- The torch / fire-on-the-tile exemption is dropped now (spec: fire clears occupants only through fear); with
  Occupied off it changes nothing in play. `Occupied_HasItsExemptions` asserts a fire is no exemption of its own.
- Shut: no person-facing Open verb. Every cache lets hands in, so only animals are shut; "opening" is a break-in by an
  animal that gets in (a bear at a stone pit) or the snow thinning. Shut has no `Clear` verb.
- "tag" out of the code: the site rows' `tags` became `traits` (locations.json, the #152 fixture, `LocationDef`,
  `Clues.HasTrait`), and test locals named tag became label. "Contest" the noun ("contest forecast") stays.
- `Here.All` includes the conditions' clearing verbs, so the every-verb-is-true check and NPC readers see DigOut.
- DigOut: 60 min per metre of snow over, at least 10; refused "nothing buried here" or "you have nothing to dig with"
  with `MissingCapability(Digging)`. Not light-gated, not splittable (as Wash).

- Page: the web view put the action's id into the menu by index, so a feature's clearing verb now leads its menu
  (`LocationFeatureVerbs.Verbs`, shared with `Here.All`), and a `buried` scenario screenshots it.
- Review: Buried is strict ("deeper than its height"), a buried found shelter has a test, the glossary's Condition
  names shut and the minds near it. Tag-probe checks in old tests (ScentSource, Fresh, Wounded, Unaware, Hostile,
  Contested, Beacon) went with the tags: no condition replaces them, and Beacon now reads `Fauna.RavensAt` directly.
  The fight-is-the-confrontation check went with `confronting`; #468 brings it back with Occupied.
- Review, kept: Verbs attaches Buried's clearing verb by kind (Conditions makes no Verbs; Verbs.Ready does), and
  the torch-through-fear acceptance test belongs to #468, which turns Occupied on.
- NPC bench (20 seeds, 60 days): same four deaths count as the baseline; seeds 303 (cold, day 17.4) and 404
  (thirst, day 53.9) die on this branch and on main at bfb7ee05 alike, so they come from the merges after the
  baseline, not this change. Seed 101 lives (it died to wolves in the baseline).

## Follow-ups

- NPC plans do not dig out a buried pool (they skip it); "NPCs choose from the verbs" should offer DigOut.
- `Pools.Search` reads the class's snow, not `Ground.SnowOverPlacementsM`: a dug tile still searches as deep snow.
- `Caches.Uncovered` reads the class depth; a buried cache is not dug by DigOut (a snow cache needs no tool to open).
- `Work.HasOpenWater` counts an open lake a step away as drinkable: terrain, not a location feature, left as is.
- A tile's dig marker is never dropped once the hole has refilled.
- Shut has no person-facing Open: every cache lets hands in. If people should be shut out of some caches, that is Jack's call.
- Occupied stays off the menus until #468; the torch acceptance test and the fight-confrontation check land there.
