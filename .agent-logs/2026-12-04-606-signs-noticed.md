# #606: Signs are noticed and remembered

Hypothesis:
- Changes: `Noticing` (a sign is a second kind of target: `Notices(Sign)`, its reach a share of the watcher's sight
  by how plain the sign is, from its kind and size, its age and the snow fallen since its making; searching the
  tile raises attention on it; a thing with verbs underfoot is noticed as piles are), `Signs` (a sign carries the
  facts of its trace: the prints' reading, stumps, a trail's tier, a name), `Memory` (`TileMemory.Signs`, the
  signs as read, replaced on each look at the tile: `Glance` for tiles in view, `Receipt` underfoot; a
  noticed cold pit is a known pit), `Work.Searches` (foraging), `TileSheet.Here` (held signs, in sight the
  signs noticed now), `MapView` (nearby prints from what is noticed, not `TrackReadTiles`), `Verbs.Seen` (prints,
  trails and trodden ground in the Here drawer only when held), `Receipt.Signs` and `Narration.Sign` deleted
  (no narration line for a noticed sign), the save fixture.
- Affects: the Here drawer and the map's prints read the true world within 3 tiles today; the receipt says
  "Wolf prints, heading north, fresh." on coming back; the sheet lists prints only in sight within 3 tiles and
  trodden ground from the explored ground; NPC glances (every 15 min and each decision) now also read signs.
- Held signs sit beside the per-kind marks: the marks keep what standing on the tile tells (fire's fuel,
  station, pile contents, remains reading, rack, cache) and the map's place icons; the sheet's Here lists
  every held sign as one entry and adds the mark's lines where the mark holds more (carcass by id, pile).
  Fire pit and shelter stay the glimpse entries (the look from afar as now), so their held signs are not
  listed twice.
- No darkness term: decision 2026-12-04 "Noticing starts at map scale" says darkness comes as one change in
  the module that reaches every agent; signs read the same watcher side agents do.
- Within reach is certain, as for agents: "chance" in the criteria is the reach (0 or 1), no roll.
- Stays green: NoticingTests, MemoryTests (bar the receipt-signs ones), TileSheetTests, GameHostTests, SaveTests,
  ArchitectureTests.OnlyNoticing_DecidesWhoNotices.
- First red: SignNoticingTests.ACarcassInPlainViewByDay_IsNoticed fails to compile on `Noticing.Notices(Sign)`.
Revised (review): a look replacing all of a tile's held signs would wipe prints read underfoot as soon as the tile is seen from further off → a look refreshes the signs it notices and drops a held sign only when its location feature is gone; one it cannot make out from here stays as read.
Revised (review): darkness is still not a term (decision 2026-12-04 keeps it for one change that reaches every agent) → the night criterion holds through the snow and age alone; said in the PR, darkness filed as a Follow-up.
Revised (review): the sheet would list trodden ground twice (explored ground's level and the held Trodden sign) and bedding, pile and remains as both marks and signs → Here is built from the held signs alone, a mark adding its lines to the sign of the same location feature; fire pit and shelter stay the look from afar.
Revised (review): noticing every sign in sight on each render → the map's prints and the sheet read only the held signs (the look every 15 minutes and every minute underfoot).
Revised (review): prints at 0.2 × depth (up to 3) out-reached a shelter → the prints' factor is capped at a made thing's; felled ground has no clock and so no age term; remains go through reach (snow hides them) even underfoot, only clockless made things are noticed underfoot whatever.
Revised (review): Signs.OfTrack read the tile's tracks once per maker → read once per tile.
Revised: a day of World.New(17) with four NPCs at camp, Release, warm runs: main 7.05–7.14 s, 6,439 MB, save 676 KB; this branch 7.22–7.43 s, 6,520 MB, save 765 KB (the NPCs' held signs). The player alone: 1.81–1.86 s on both. Persons' tiles and calories after the day match main on seeds 17 and 3 → NPC memory keeps the shared model, no player-only path.
Revised: GameHostTests.The_daylight_countdown_runs_out_when_work_goes_dark fails on origin/main as well → left alone, not this ticket's.
Revised: the scenarios laid prints within MapView.TrackReadTiles (3) and relied on a look being due → prints within 2 tiles, where a few animals' fresh prints are noticed, and an explicit Memories.Glance after laying them.
Revised: pre-existing tests changed: MemoryTests' two receipt-sign tests now read the held signs and assert no Noticed line; NarrationTests reads Narration.Reading (Narration.Sign deleted); TracksTests drop their Narration.Sign asserts; GameHostTests' prints tests look first (a Receipt) and the far-prints test checks noticing instead of TrackReadTiles; TileSheetTests' prints test adds the Made line.
