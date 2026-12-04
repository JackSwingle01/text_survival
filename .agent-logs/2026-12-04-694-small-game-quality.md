# #694: Small-game quality in memory and on screen

Hypothesis:
- Changes: `TileMemory` (a new remembered small-game reading: the density times the stock left, and the minute), `SmallGame.Minute` (each minute hunted writes it, caught or not, as `Work.cs` sets `Foraged`), `TileSheet.Forage` (a "Small game" entry with its word and minute), `MapView`/`PlaceMarkDto` (a `SmallGame` word and its minute), the CLI map line, the save fixture.
- Affects: nothing that exists changes. Forage quality stays as it is (refreshed by every receipt); small game is refreshed only by hunting, because the issue says the word holds until the person hunts there again. The page's map draws no forage word today (only the Host DTO and the CLI carry it), so small game goes the same way.
- Stays green: SmallGameTests, TileSheetTests, GameHostTests, SaveTests, MemoryTests.
- First red: a new SmallGameTests test fails because `TileMemory` has no small-game reading after a hunt.
Revised (review): the first minute of a game's hunt can run before the receipt makes the tile's memory, and a catch returns early → the hunt writes the reading in both branches and makes the tile's memory if it is missing, as `Pools.Search` does.
Revised (review): small-game densities (0.2 to 0.7 on terrain) read low on forage's tiers → kept the same tiers as the issue says; said so in the PR for Jack to tune by eye.
Revised (review): "unknown" on the sheet and map is no entry, as forage's is → kept forage's way.
Revised (review): a remembered tile with only a small-game reading would not reach the map's places → it counts as notable, so the CLI map lists it.
Follow-up: the Hunt small game verb's Catch odds read the live stock (`SmallGame.cs:36`), so they show a drop made out of sight before the person hunts again; the odds could read the remembered reading.
Revised: `LazyCatchUpTests` lists every stored clock → added `SmallGameSeen.Minute` to its NotCatchUps (only when it was hunted; nothing is worked out from it).
Revised: `SaveFixtureTests.SampleWorld`'s remembered tile now carries a small-game reading, so the fixture holds the new field; fixture regenerated.
Revised: the page's screenshots had no state with a hunted tile → the "sheet" scenario hunts a minute at the old camp, so its sheet shows the small-game word.
Revised (review): that scenario hunt skipped itself quietly when refused → it throws, naming the seed and the refusal.
Revised (review): small-game words skew low on forage's tiers (terrain densities 0.2 to 0.7) → kept, as the issue asks for forage's tiers; raised in the PR for Jack.
Follow-up: the page's map draws neither the forage word nor the small-game word; both reach only the map's data and the CLI map. Drawing them is a UI choice for Jack.
