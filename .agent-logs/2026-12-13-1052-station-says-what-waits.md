# #1052: The fire's waiting line says what is there, not a meal

Hypothesis:
- Changes: Sim `Stations` (StationMark becomes a stage plus the resource, `Stations.Contents`), `TileMemory.Station` (saved: fixture regenerated), Host `TileSheet`, `MapView`, `LiveView`, `Words` (a resource's icon), `PlaceMarkDto`, Cli `ViewText`, page `util.js`/`main.js`, `App.csproj` (the canvas's ui/ files).
- Affects: the place drawer's "At the fire" line (always the meat icon, "Ready"/"Working"), the map's station mark (always `ui/meat`), its hover row, the CLI's `station ready` place line, the observer's marks. Melting snow (Ongoing) makes no mark today and still makes none.
- Stays green: TileSheetTests, GameHostTests (station mark tests), SaveFixtureTests after regenerating, page.test.mjs.
- First red: a TileSheetTests test with melted water at the fire fails: the Fire pit's line is "At the fire" with `ui/meat`, not "Water" with `ui/water`.

Revised: the issue asks for a neutral station icon when the waiting resource is not known; the mark now always holds its resource, and saves from before do not load (no migrations), so no unknown case exists → no neutral icon; `MARK_ICON.station` goes and the map draws `p.stationIcon`.
Revised: which resource a mark names when several are ready is not in the spec → the heaviest, ready before working, ties by resource order: a rule that needs no ranking of resources.
Revised (review): with ~4 kg of water ready most nights, the heaviest rule would hide a cooked cut behind it on the map → ready before working, then any resource before water, then the heaviest; summed by resource across the tile's fire and racks first.
Revised (review): the remembered mark merges the fire's and the racks' work, so out of sight its line under the Fire pit may name a rack's work → kept as today (one mark, under the fire pit, now naming the resource), since splitting memory by station is beyond the ticket.
Revised: regenerating the save fixture also moves a den's RaidedMinute 107→108, and does on main without this change → kept the fixture's 107; only the Station lines change.
Follow-up: regenerating sample-save.json on main moves a den's RaidedMinute 107→108: SampleWorld is not what the committed fixture was made from, so every regeneration carries that stray hunk.
Revised: page.test.mjs's station cases read MARK_ICON.station, which went → they give each place its stationIcon, and the shipped-icons test lists Words.ResourceIcon's names.
Revised (review): MarkAt and the sheet's Rack entry each walked the tile's racks → one Stations.RackContentsAt.
Revised (review): the icon names live in Words.ResourceIcon, App.csproj and page.test.mjs's shipped list → kept: the node test is what checks the canvas ships them, and a C# test reading App.csproj would be more machinery than the three-name drift it guards.
