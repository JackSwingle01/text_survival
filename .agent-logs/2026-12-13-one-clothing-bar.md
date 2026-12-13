Last modified: 2026-12-13

# One clothing bar: warmth held and insulation (#1065)

## Hypothesis

The page shows the clothing twice: the orange `bar--warmth` (heat stored, `clothingHeat`) and a
"Clothing … clo" row, in the Temperature panel (`main.js`) and a person's detail in the tile menu
(`tile-menu.js`, shown on both the game page and the Tribe page). The Tribe page's person cards
(`band.js`) show the bar too, but their `MemberDto` carries no clo. The two tooltip mechanisms differ:
the game page's `data-tip` (styled, `m:` muted lines) and a native `title` in the tile menu, because
`band.html` has no `data-tip` handler.

Plan: the bar's data becomes one record, `ClothingDto(Pct, CapacityF, Clo)`, replacing
`ClothingHeatDto` and `BodyDto.ClothingClo`, so every place the bar shows has both stats. One helper,
`clothingTip` in `util.js`, gives the tip's title and lines; the game page renders it with `tip`, the
tile menu with a new `titleTip` (native title, marks dropped). Drop the two clo rows; the pack's
Wearing header keeps its clo.

Checks: a node test on the helper and the tile menu (both stats, no "Clothing" row); Host tests for
the DTO; shots of the Temperature panel tip and the tile menu, desktop and phone.

## Log

- Revised: scout and adversarial design review run by me inline, not as sub-agents: the change is three
  JS call sites and one DTO, all read in full above; a sub-agent would re-read the same five files.
- Revised: the main panel's body is built inside `main.js`, which node can't import (DOM), so "no
  panel renders a second Clothing row" is tested on the tile menu in node, and on the Temperature panel by
  the shots. The Tribe page's person card (`band.js`, which imports the client) has no node test; it
  calls the same `clothingBar`.
- Revised: the label stays "Clothing", and the tip's title is "Clothing" too, not the ticket's example
  "Clothing warmth". The tile menu's label column is 64px at 13px (`.tile-vital`), where "Clothing
  warmth" wraps and makes that row taller than its neighbours; with the clo row gone, "Clothing" names one
  thing on each panel, and the tip, its two stats under one heading, says what the bar's share is.
- Revised: the Tribe page's person cards now carry the clo as well: `ClothingHeatDto` became
  `ClothingDto(Pct, CapacityF, Clo)` and `BodyDto.ClothingClo` went, so every bar has both stats from one
  record. The CLI's body line reads `Clothing.Clo`; its output is unchanged ("clothing: 1.15 clo").
- Revised: the tile menu's bar keeps a native `title`, as its neighbouring vitals do, because `band.html`
  has no `data-tip` handler; a new `titleTip` renders the same `[title, lines]` there, marks dropped.
  Headless Chrome does not draw native titles, so the shots show the tile menu's bar without its tip;
  the node test checks its text.
- Revised: pre-existing tests changed: `GameHostTests.The_body_view_carries_the_clothing_heat_store_and_its_capacity`
  and `BandHostTests.Each_person_carries_their_clothing_heat_store` were renamed for the clo they now also
  assert, and the node test of the person panel's clothing bar was rewritten for the new tip and the
  missing row; all three follow the DTO and the tip the ticket asked for.
- Revised (review): kept the tip's words in `util.js` though the architecture says words come from the
  Sim: the ticket names `util.js` as their home, and the page already words its own tips.
- Added the `sheet-person-clothing` shot: the person's menu scrolled to their Survival panel.
