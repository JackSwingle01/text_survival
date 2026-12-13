# #1000: Stagnant water can make you sick

Hypothesis:
- Changes: a new item effect `Stagnant` (effects.json, EffectKind appended, names.json), a `stagnantChance` on Nauseous's nausea row,
  a `Nausea.AfterDrink`; a `stagnant` flag on terrain rows (water lying there, a puddle; a lake's and river's are not), site
  water rows (SiteWater) and stock finds (discoveries.json, locations.json stock); `Work.Begin`'s Drink reads which water
  it drinks; a stagnant stock's water, drawn while its water is not ice, goes into the pack as Stagnant 1 and mixes by weight.
- Affects: a person's drink (player and NPC, both through Work.Begin), a stock's water gather, the pack's water line
  ("1 L water, 100% stagnant"), the save format (an enum name added: regenerate the fixture).
- Stays green: NauseaTests, the feeding and drink tests, ContentTests, SaveFixtureTests after regeneration.
- First red: a drink from a puddle never brings Nauseous over many seeds.

Revised (review): the design review found ground water is mostly snowmelt, so a terrain flag would sicken every plain → the flag sits on the substrate, stated on each; a puddle on any ground that holds water is still, as the spec lists "a puddle"; kept.
Revised (review): teas brewed from stagnant water kept the tag through ItemEffects.MadeFrom → heat clears Stagnant there, which is where the boiling note lives.
Revised (review): many small NPC top-ups would each roll a full chance → the chance is per litre, 1 − (1 − 0.1·stagnant)^litres.
Revised: drinking where one stands needs which water it is → Work.StagnantHere follows HasOpenWater's order, a river before a puddle.
Revised: ContentStrictTests' holdsStandingWater row matched the line's end, which now carries stagnant → its match moved, and a row added for stagnant.
Revised: the first tests passed at once, as the code was written before them → checked they fail with stagnantChancePerLiter 0 (two failed), then restored.
Revised: no map holds a stagnant site water on a lake tile, so a test of a frozen lake site being safe has no ground → covered by the ice-season stock test only.
Revised: the save fixture did not change on regeneration: the enum's new name changes only the derived format hash.
Revised (review): both reviewers found the substrate flag true on every ground that holds water, so a snowmelt or rain pond sickened as a puddle would, against the spec's "snowmelt … safe" → the flag is gone; the ground's standing water is safe, the puddle details stay stagnant, and Meltwater Puddle, "where snowmelt collects", is not stagnant. ContentStrictTests' row is back as it was.
Revised (review): StagnantHere copied HasOpenWater branch by branch → one Work.OpenWaterAt names the water a drink takes, and both read it.
Revised (review): Stagnant carries rules of its own and had no GLOSSARY entry → added, and Nauseous now names a drink.
Revised (review): comments copied facts (examples, the issue number, the test's "one in ten") → trimmed.
Revised (review): the naming review asked stagnant → stagnantPct for the 0–1 share → kept bare, as Nausea.Chance's spoiling already is.
Follow-up: NPCs plan water with Work.WaterAt and View.OpenWater, which know nothing of Stagnant, so an NPC drinks a bog pool as readily as a river; the mind could prefer safe water once it matters.
Follow-up: no map holds a stagnant site water on a lake tile, so the safe-once-ice rule for a site's lake is checked only through the ice-season stock test; a test map with such a site would check it.
