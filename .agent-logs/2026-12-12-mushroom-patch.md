# The mushroom patch as a stock (#995)

Hypothesis: content only. Today the Forest (0.03, 2 h) and Marsh (0.02, 2.5 h) draws `waitsFor: event:
mushroom_patch` roll their chance and leave nothing (`Pools.Roll`). A `MushroomPatch` Harvest find in
`discoveries.json` takes both places at the same odds: birch polypore, amadou and chaga, one of each a cycle
(`Pools.WorkStock` gives a unit of every item left), each regrowing on its own clock (`Pools.UnitsNow`). No
code changes: Harvest stocks with several items, Continuous items among them (Cattails' tinder), already
work. Animals graze only forage pools, so they are untouched; NPCs that have found a patch may now walk to
it for medicine or tinder (`Gathering.cs`).

- Seams: `ForageRestoreTests`, beside the other old event discoveries made real: the draw list from
  `Content.Tables.Discoveries`, and the stock worked by the player through `Sim.Step`, then the clock moved on
  and `Pools.UnitsNow` read (stepping through weeks of regrowth would break the 5 s budget).
- Revised (design review): found lines name a dying old birch with dead wood by it, since chaga grows on
  living birch and the stock always holds all three; then (code review) "amadou", not "hoof fungus", so the line names what the player gets.
- Revised: quantities and regrowth are mine; the spec says only "slowly". Polypore 2-4 of 0.08 kg at 336 h
  (the herb patch's polypore regrowth), amadou 2-3 of 0.04 kg at 504 h, chaga 1-2 of 0.1 kg at 720 h, 8 minutes a cycle
  as the old event's safe choice took. About 0.34-0.64 kg in all, against the old event's 0.16-0.64 kg with a
  30% chance of nothing. All slower than the berry bush's 168 h.
- Revised: the verb is "Gather fungi": several things come out, named by their kind as "Gather herbs" is.
- Revised (design review): the world fingerprint changes on purpose on Forest tiles that draw a patch: `Make`
  spends rolls on the units, so the Deadfall draw after it can come out otherwise.
- Checks: `ForageRestoreTests` red (no `MushroomPatch`), then green; the fast suite passes (3198). A throwaway
  probe over seeds 1-3 laid patches on Forest (46-50 of ~1850 tiles) and Marsh (2-9 of ~200) only. CLI, seed 1:
  walked to 2,37, foraged three hours, found "A dying birch grown over with fungi...", `Gather fungi` gave
  120 g amadou, 2 chagas, 2 birch polypores in 24 min, then "the Mushroom Patch is picked clean".
- Revised: no world fingerprint and no NPC bench. The fingerprint differs by design (new pools on Forest and
  Marsh tiles); the bench's change would be NPCs walking to a rare patch for tinder or medicine, a few tiles
  in a hundred.
- Follow-up: `names.json` pluralises chaga as "chagas" ("2 chagas"), which reads oddly; pre-existing.
- Code review: found lines say "amadou", the item's name, so the line and the haul match; a restating test
  comment out. Kept: the test pins the old draws' odds (the criterion is "drawn where they were") and measures
  "slowly" against the berry bush (the spec gives no number). Marsh tiles keep the birch lines: the draw is
  the old event's, terrain and all.
