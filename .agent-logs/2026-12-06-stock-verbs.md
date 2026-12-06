Last modified: 2026-12-06

# Stock verbs named by their find

Jack, from a phone screenshot: two "Examine" buttons for two finds on one tile, neither saying which,
and the press takes things rather than examining.

Hypothesis: the label is hard-coded per stock kind (Verbs.PoolVerbs: Harvest, Salvage, Examine) and
the dock shows a lone action without its find's name, so each find should carry its own verb in
content. The second button was a hollow tree already picked clean: a one-shot stock stays listed,
refused forever.

- Verb on FindDef, SiteStock and StockPool; every stock in discoveries.json and locations.json names
  one (ContentTests fails one without); open site water is "Draw water" in code.
- A stock emptied for good (nothing left, nothing regrowing) offers no verb; a regrowing harvest stays,
  refused till it regrows.
- The rule for writing a verb, with its exceptions, heads discoveries.json; locations.json points to it.

Revised: the forage-before-152 fixture's locations.json (loaded by HaulReport) needed verbs too, or
Content refuses it.
Revised: Pools.cs went over its comment ratchet; trimmed the new comments to fit.

Follow-up: two finds of one kind on a tile still show identical dock buttons; only showing the find's
name on the button fixes that (a page layout question).

Revised (Jack): check the labels on a phone. The phone dock holds a label to one line and clips it mid-letter, no
ellipsis: 21 of the 54 verbs at 390 px, 41 at 360 px, old ones too ("Walk north carefully"). A character cap can't fix
that (proportional font, 71-92 px of room by phone, verbs that are not content). Jack chose: a smaller font, on two lines
if need be, in the button's own height. main.js fitDockLabels shrinks a label until it fits one line, else two, never
taller than the button; at every phone size the dock keeps its height and no label is clipped.
Revised (review): a stock without a verb fell back to Harvest/Salvage, a stand-in → Verb is required on StockPool, and a stock in content without one throws where it is made.
