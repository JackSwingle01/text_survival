# A person's dock button shows the person (#1137)

## Hypothesis
The dock builds a person's button from `t.menu[0]`, so it borrows Give's `ui/give` icon. The
tile menu and tile sheet show the same person by `Words.SpeciesIcon` (`npc/male_0`), but
`LocationFeatureDto` carries no icon, so the page can't reach it. Add `Icon` to
`LocationFeatureDto`, set for an Agent feature to its group leader's `Words.SpeciesIcon`, null for
the rest; the page picks `t.icon ?? FEATURE_ICON[t.kind] ?? 'ui/inspect'` in one helper and uses it
for the dock button, the Here row and the feature drawer's head. Behaviour otherwise unchanged:
the button still opens the person's drawer, with the same name, count and refusal.

## Revised
- Skipped the scout and adversarial design-review sub-agents: the ticket names the cause, the file
  and the choice of picture; the blast radius is one DTO field and three call sites in `main.js`,
  read directly.
- The icon comes from the host, not a client-side guess: only the host knows the species, and
  `Words.SpeciesIcon` is already the one choice the tile menu and tile sheet use. An Agent feature
  that is a herd gets its animal's portrait the same way, where `ui/person` would have been wrong.
- Only a person's dock button takes the feature's icon. The other drawer buttons (the pile's Items, a
  carcass) still borrow a verb's icon, the pile's on purpose through its `take` kind; changing those
  is a design call the ticket does not make.
- Test seam: `TileMenuTests`, the host's view against the tile menu's row for the same person. The
  page's `main.js` has no node seam for `dockVerbs`, so the page side is checked in Chrome.
- Review: read the diff myself instead of the code-review sub-agents; it is four files and one field.

## Evidence
- `TileMenuTests.The_companion_as_a_location_feature_carries_the_icon_her_tile_menu_row_shows`: red
  on a missing `Icon`, then green. Host.Tests fast suite: 217 passed, 0 failed.
- Node suites: 259 passed, 0 failed. `shots.mjs --run`: staff made, save restored.
- `shots.mjs --shot start --shot here`: Sura's dock button and Here row show her `npc/male_0` portrait.
- `./run lint`: Biome and C# pass; ruff, actionlint and shfmt are not installed on this runner.

## Follow-ups
- The pile's and other features' dock buttons borrow a verb's icon where the Here row shows the
  feature's own; whether they should match is the same ui-rule, left for a person to decide.
