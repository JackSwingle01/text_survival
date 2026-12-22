# #1185: Unfinished work is lost or hidden when it is all a pack or a pile holds

Hypothesis:
- Changes: `Items` (`IsEmpty` counts projects, `Describe` names them), `Making` (one wording for a project that lies somewhere), `Save` (workaround dropped), the host's `LocationFeatureDto` with the page's Here drawer and the CLI's `verbs`, which list a pile by its takes and so miss what no one can take
- Affects: `Remains.CarriesAnything` and `LayOutKit`, `Items.TidyPile` and `PileAt`, `LocationFeatures.PileAt` (a project-only pile becomes a location feature and a sign), `Memory.Staked`, `Report`, `LiveView`. The other `IsEmpty` callers (`Receive`, `TellReceived`, `Work.Keep`, `Work.End`, the stock sting, `Caches.Tidy`) only see finds or caches, which never hold a project
- Stays green: the whole fast suite, the save fixture among it, as no saved type changes
- First red: a dead person's pack holding only a project leaves no pile once the skeleton scatters

Revised: `mp:tdd` asks for the seams to be confirmed → chose `Sim.Step`/`Sim.Refusal`/`Remains.Hour` with the pile read back for the three acceptance tests, `Items.Describe` for the words, and `GameHost`'s view and `ViewText.Verbs` for what the player reads; each is the interface its caller uses
Revised (review): "unfinished mending of" is wrong for sharpening, and "unfinished scrape a hide" reads badly → one wording for every recipe, `Making.Label` after a colon: "unfinished: stone club", "unfinished: sharpen flint knife", as the CLI's pack already says it
Revised (review): `verbs pile` would answer "no heading 'pile'" for a pile holding only a project → the CLI's line counts as that heading
Revised (review): the comment on `Inventory.Projects` promises one per recipe, which two people's kits on one pile break → it now says so of a pack, and a pile lists each
Revised (review): a pile keeps its first cause until it is emptied, so one left with a project keeps the dead person's → accepted: it is what a piece of gear left lying already does
Follow-up: the Slow test `ConservationItemsTests.Items_AreNeitherMadeNorLost_Many` fails with this branch's Sim still unchanged, at CsCheck seed 00vkcGxutrD1: `StartFire` with a fire striker takes 0.05 kg of tinder where it declares 0.0006 kg. Nightly runs it; #1082 is the open nightly ticket
Revised: Here lists a pile by its take verbs, and no verb takes a project → the view carries a pile's unfinished work in words, which the page and the CLI add to it
Revised: no prepared state shows such a pile on the page → added the `unfinished` scenario and the `here-unfinished` shot
Revised: `GLOSSARY.md`'s Project covers one in a pack or on a tile only → added that it is left on a pile when its maker dies
Follow-up: no one can take a project off a pile or go on with it there, so what a search finds of it is only seen; a piece under repair, such as the boots being mended, stays locked in it
Follow-up: a pile's projects do not wet, dry or spoil, where a pack's do (`ItemEffects.Minute`)
Follow-up: the tile sheet, the map mark and what a person remembers of a pile know resources only, so gear and unfinished work on a pile are missing from all three; remembering them changes the save format
Revised (review): the tile sheet said a bare "Pile" even underfoot, which the ticket's "wherever piles are described" covers and no save change is needed for → underfoot the sheet names a pile's unfinished work, under Pile or, with other goods, in its Other part; `PileEntry` takes it, so `TileSheetTests`' one call passes an empty list
Revised (review): the host read the pile's projects off the raw world, where a view field needs a Sim read → added `Making.UnfinishedOnPile`, which the view and the sheet share
Revised (review): the glossary said a project is left on a pile when its maker dies → it says when the kit is laid there, by a search or as the skeleton scatters
Revised (review): the save test passes before the change too, thanks to the workaround it replaces → kept as the guard for dropping it
Revised (review): the pile's lasting cause was raised again, since a project can't be taken off as gear can → still accepted: any pile kept in use holds its first cause just as long, and it ends once projects can be taken
Follow-up: narrowing the one above, the sheet underfoot now names unfinished work; gear on a pile, and either of them from memory or on the map mark, is still missing
