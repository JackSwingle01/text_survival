# Cleanup: the deferred list says what is deferred today

## Hypothesis

`dev/active/rebuild-deferred.md` is the one list of what the rebuild knowingly leaves out, "with where
the code says so". Its pointers had rotted: 51 `File.cs:NNN` line numbers pointing at unrelated code,
15 references to files that are gone (`Knowledge.cs`, `Renewal.cs`, `Populate.cs`, `Tags.cs`,
`Things.cs`), and members the NPC mind rewrite deleted (`Npc.Afford`, `WouldHunt`, `CampFuelHours`...).
About a third of its entries describe gaps since closed (packs now come for people, crafting and caches
exist, sight rays and an explored-tile memory exist, tags are gone). A reader taking it at its word is
misled (`principles-code.md`, "Write down only what was decided"; the cleanup brief's "doc notes the
code contradicts", "stale line references", "sections describing work already done"). Docs only, so the
proof's class is docs.

## Revisions

- Audited each entry against the code in four parallel passes (one per section), then spot-checked
  the DONE verdicts: none of `Opinions`, `Afford`, `Beacon`, `ThreatTile`, `LethalCoreF`, `TripHomeCoreF`,
  `KindlingReserveKg`, `CampFireBurning`, `WarmingReserveMinutes` exists in `rebuild/Sim`; seed 5's figure
  is main's NPC bench on `baselines`.
- Kept "no route packing": `Ground.cs`'s own comment still names `Column.Compact` as not built, though
  trodden edges pack trails on read.
- Every backticked name in the new list is checked to exist in the rebuild, or is an old-game or
  proposed name (`SolitaryPredatorBehavior`, `CarcassGone`).

## Dropped as done

Caches and general crafting (`Caches.cs`, `Make.cs`), herds reading snow on crossings (`Trip`), the
organ hit threshold, cut meat not rotting, the NPC trip budget and its warming walks, the tinder
threshold, the stale camp-fire read, the starving-fat copy, the trip-home line, food on the stash, the
makings fetch, the 2-5 kg fat note, the oak reserve, the bare-tile memory, `ThreatTile`, crafting skill
paying nothing, the shelter wind question (one `Exposure.WindAt`), `ThingKind.Sign`/`Item`, `Tag.Beacon`,
and stored bone signs (the 2026-12-03 spec stores no signs).

## Follow-ups

- Several entries carry measurements from runs before the NPC mind rewrite and #444 (the wind ratios,
  the 23 s populated year); they are kept as dated measurements, not re-run.
