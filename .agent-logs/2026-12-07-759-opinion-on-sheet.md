# #759: A person's opinion of you on their sheet: a bar and its causes

Hypothesis:
- Changes: Web/Host Dto.cs (SheetEntryDto gains an optional OpinionDto: value and causes, newest first, each a SheetFactDto with its minute), TileSheet.Animals (a person on the player's own tile, there now, gets it), the causes' wording by OpinionCause in TileSheet; util.js sheetHtml (a number, a bar centred at zero, the cause lines); style.css (the bar); Cli ViewText.Sheet (the number and the lines); a scenario and a shots state for the screenshots.
- Affects: the tile sheet's Animals group, a person's entry only; a herd's entry and a person seen on another tile or remembered are as before.
- Stays green: TileSheetTests, CliTests, page.test.mjs, OpinionWriterTests.
- First red: TileSheetTests' new host test fails on the companion's entry carrying no opinion.

Revised (review): taking from the pile at the shared camp writes no cause (Items.TakeFrom sets Taken only off the taker's own camp) → the host tests write the causes with Opinion.Write, a fight for the negative one; the screenshot scenario plays real acts (a stick in the pit, one on the pile), positive only.
Revised (review): gate on the live agent, not the sighting → a person gets the opinion only when the sheet is of the player's own tile and they stand on it, alive, now; a person seen elsewhere or remembered, and a herd, carry none (host test).
Revised: no person sheet exists; a person is an entry of the tile sheet's Animals group → the opinion rides on SheetEntryDto as an optional OpinionDto, under that entry and on its band.
Revised: Attacked is written both ways for two sides of a fight → it reads "You fought her/him", not "attacked"; FoughtTogether "You fought beside her/him"; pronoun from Body.Sex.
Revised: the pile's give had no glyph in SYMBOL → added 'ui/give' (volunteer_activism); fights share the fight's 'ui/spear' (swords).
Revised: the companion has no camp of her own; at start it is the player's → "at her camp" reads oddly there but is the issue's own wording and what the row checks; kept.
Revised: tests written after the code in one pass, not red first → each host test's oracle is Opinion.Of/CausesOf and the setup, not the sheet's code.
Follow-up: shots.mjs --steady not run on the new state (no new verb or drawer); the nightly shots run covers it.
Revised (review): the opinion line borrowed 'ui/person', the Body sheet's icon → its own 'ui/opinion' (thumbs_up_down).
Revised (review): CauseLine and CauseIcon switched twice on OpinionCause → one switch giving both.
Revised (review): a rounded opinion could be −0 and print "-0.00" in the CLI → the host sends 0; the bar no longer clamps a value the DTO promises is in range.
Revised (review): CliTests' look test gained assertions, and .Single tied it to one person with an opinion → it checks every entry carrying one, and that at least one does.
Follow-up: TookFromThePile is unreachable at a camp the player shares (Items.TakeFrom marks Taken only off the taker's own camp), so the companion can never hold "You took from her pile" in play; the issue's own example. A ticket on whether taking from a shared camp's pile should count.
Follow-up: the CLI prints a cause's minute as the clock time, as its other sheet facts do, where the page says how long ago.
