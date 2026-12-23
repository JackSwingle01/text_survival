# #1188: A feature's dock button shows the feature's own icon

Hypothesis:
- Changes: `main.js`'s dock and Here row, moved into modules node can load; the host's icon for a location feature.
- Affects: every dock button that opens a feature's menu. Today, off camp, a lone rack or cache shows the camp button's cabin; a pile its `take` box; a carcass a knife; a body and a snare the inspect glass; a den the target. Each one's Here row shows another icon. A person or animal already shows its own.
- Stays: a one-press button (`t.action`) keeps its verb's icon, since it opens no menu. On the camp's own tile the button is the camp's and keeps the cabin, as the camp drawer's and the Here drawer's heads show. The Fire and Forage buttons already match their rows.
- Stays green: the node suites, `Host.Tests`.
- First red: a node test in `dock.test.mjs` that draws the dock and the Here row for a pile, a rack and a cache, fails on the pile's button showing `inventory_2` where its row shows `category`.

Revised: `main.js` touches the DOM as it loads, so no node test can draw its dock → move `dockVerbs` and `hereFeature`, both pure reads of the view, into `dock.js` and `features.js`, and test at those two functions.
Revised: a rack, a cache and a shelter have no button of their own: they share the camp button, named off camp for its first feature → off camp that button, and the drawer it opens, take that feature's icon too.
Revised: `FEATURE_ICON` draws every pool as a water drop, so `featureIcon` alone would turn a den's button from the target to a drop → the host sends a den's icon, the target the tile sheet already draws it by, and the forage ground's, which `hereFeature` special-cased.
Revised: `FEATURE_ICON` draws a snare as the target, hunting's icon, where the map and the tile sheet draw the trap → a snare is the trap here too, as its button now shows this icon.
Revised: seams, decided without a person: `dockVerbs(v)` against `hereFeature(v, t)` in node, which catches a button and its row drifting apart and misses what the host sends; `GameHost.View()` in `TileMenuTests` for the icons the host sends.
Revised (review): the tile sheet already draws each kind of pool: forage, trees, a den, a find → one `Words.PoolIcon` for the sheet and the Here row, instead of a shared den icon, and no pool falls back to a water drop but water.
Revised (review): off camp with no camp feature left, `campFeatures` is empty and the camp drawer must still draw a head → `campMenu` falls back to "Camp" and the shelter there.
Revised (review): `TileMenuTests` asserts that only a person's or animal's feature carries an icon → that line now holds the icon each pool on the tile is drawn by.
Revised: no scenario stood the player by a rack or a cache off camp → two scenarios, `rack` and `cache`, each with a pile of two things, and a shot of each.
Revised: with pools drawn by the host, the page's `ui/inspect` fallback only hid a kind with no icon, and a grave had none → the fallback goes, a grave takes the map's burial icon, and a node test reads `LocationFeatureKind` and holds that each kind has one.
Follow-up: a one-press button for a stock shows the forage leaf, its verb's kind, where the stock's Here row shows the magnifying glass, as the "Break up the pine" button beside "Massive fallen pine" does. The ticket covers only buttons that open a menu.
Follow-up: the pile's icon on the map is `loot`, where Here and the dock show `ui/materials`.
Revised (review): `FEATURE_ICON` copied eight of the map's mark icons, which is how the snare drifted → it is built from `MARK_ICON`, with its own only for a pile, a fire and tracks.
Revised (review): the old tile sheet drew every found stock, a spring too, by the magnifying glass → `PoolIcon` draws a stock of water as the water drop there as well as in Here.
Revised (review): the rewritten `TileMenuTests` line held only that a pile carries no icon → it holds again that no kind but a person, an animal or a pool does.
Follow-up: the tile sheet draws a pile as the storage box, where Here and the dock show the pile's `ui/materials`.
