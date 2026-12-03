# #604: A herd in sight shows what it is doing

Hypothesis:
- Changes: `Sighting` (Memory.cs) gains an `Activity` (a new `HerdActivity` enum: Resting, Grazing, Hunting, Traveling), filled by `Memories.SightingOf` from the first animal's `HerdMind` through one table, `Fauna.ActivityOf`; the tile sheet's Animals group (TileSheet.cs) gives Count, Activity and Seen as sub-lines; `SightingDto` carries the word and the map's hover (main.js) shows it on its own row; the CLI's sighting line names it; the save fixture is regenerated with a herd sighting in the player's memory.
- Affects: the Animals entry's value (the count today) moves to a Count line; save format (a new nullable field on Sighting); nothing the sim decides reads it.
- Stays green: MemoryTests, SaveTests, TileSheetTests, GameHostTests, ObserverTests, the page's node suites.
- First red: a `HerdActivityTests` table test fails to compile on `Fauna.ActivityOf`; then a sighting test reads no activity.

Revised: the skill asks for a scout sub-agent; the blast radius was four files found by one grep (`Sighting`), so I scouted inline → the hypothesis above is the scout's record.
Revised: herd choices (`HerdMind.Choice`, set only in `Fauna.Decide`) are Rest, Wait, Graze, Feed, Watering, Hunt, Travel → table: Rest and Wait read resting; Graze, Feed and Watering grazing (eating or drinking, head down: one word for "feeding"); Hunt hunting; Travel traveling, except a step taken inside a grazing bout (`HerdMind.Grazing`) reads grazing; fleeing is Travel and reads traveling even mid-bout. A herd that has not yet decided (Choice null) and a person carry no activity.
Revised: a pack walking toward quarry is Travel and reads traveling, not hunting → kept to the spec's one table keyed on the choice; reading the plan would be a second rule.
Revised (review): `HerdMind.Grazing` stays true through a flee's Travel and on kin following a fleeing herd, and the sim's own watchfulness (`SightingDetectionFactor`) reads a grazing step as moving → no grazing-bout rule: Travel always reads traveling, and the table is keyed on the choice alone.
Revised (review): a pack held off a tile with people, or waiting to strike quarry it cannot yet reach, chooses Wait and so reads resting → kept: Wait is its choice, and the word follows the choice; telling a poised pack apart needs its own choice in the sim (Follow-up).
Revised (review): wolves or ravens at a carcass (Feed) read grazing → kept: the spec fixes four words, and Feed is eating.
Revised (review): each animal decides alone, so the herd's first animal can be resting while the rest graze → kept: a sighting already takes its tile and species from its first animal; the word comes from the same one.
Follow-up: a pack poised to hunt (Wait when held off by people, `Fauna.Decide`, or waiting to strike, `Needs.cs` HuntAt) reads "resting"; a distinct choice for it in the sim would let it read "hunting".
Follow-up: in a fight with the player the herd's `Choice` is not refreshed (its animals skip deciding), so a sighting then keeps the word from before the fight.
Revised: `TileSheetTests.Prints_and_a_herd_in_sight_show_with_their_count_and_when` (pre-existing) asserted the count as the entry's value → rewritten to read Count, Activity and Seen as the entry's lines, as the ticket asks, and renamed for the activity.
Revised: `SaveTests.SampleWorld` (pre-existing) held no herd sighting, so regenerating the fixture changed nothing → the player's memory gains the wolf pack, last seen hunting.
Revised (review): the sheet's Count line was kept from people by a species check → keyed on the sighting being unnamed (MapView.PersonSeen), the one place that tells a person apart.
Revised (review): `Words.ActivityIcon` gave Traveling through its default arm → an explicit arm, and an unknown activity throws.
Revised (review): "Activity" in GLOSSARY.md is a person's chosen verb; the new word a herd is read by is `HerdActivity`, and `Sighting.Activity` keeps the ticket's word → kept: the enum's name says whose it is.
Revised (review): Watering reads grazing while `Fauna.Eating` (watchfulness) leaves it out → kept: the word is what a watcher reads, head down at water or grass; watchfulness is its own rule.
