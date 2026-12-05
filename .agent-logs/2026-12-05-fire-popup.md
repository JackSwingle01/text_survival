# The fire popup: the old FireOverlay back, with a strike bar and a fire that shows its heat

Hypothesis: the fire moves out of the camp drawer into a popup of its own, after the old web game's
`FireOverlay.js` (found in git history before `bfdcdfaf`, rendered from its own fixtures): what goes in on
the left, an arrow, the fire on the right. The right pane is the prototype Jack picked (artifact "Strike a
Fire"): the game's fire icon on a canvas, tinted by heat, with smoke, sparks, embers and Web Audio sound
(Kindle on a catch, Breath on a feed). The sim is not touched: a strike is still one game minute, and the
page plays a 20-second bar over the answer it already has, a failure landing anywhere past a fifth of the
bar but mostly late. Jack's call, on the conversation that asked for it.

Seams chosen:
- `fire-fx.js` owns the canvas and the sound; `main.js` tells it the fire (heat, burning, embers) and the
  strike's answer. Its pure parts (the ramp, where a failure lands, a fuel's size) are tested in
  `page.test.mjs`.
- The popup is its own element (`#firepop`), not the drawer: the drawer's HTML is morphed on every render
  and the canvas must persist. `S.drawer.kind === 'fire'` still names it, so Esc, the dock and
  `openDrawer` work unchanged.
- The camp drawer is now `camp`: the pile, shelter, rack and cache, with a row that opens the fire.
- The strike bar runs inside `run()`: `S.busy` holds through it, so no other verb starts mid-strike. Esc,
  Done or a click beside the popup skips to the end; closing it any other way ends the bar at once.
- `S.strikeMs` (20000) is the bar's length; `shots.mjs`'s strike step sets it to 0.

Revised: the narrative, the Fire panel and the clock told a strike's result while its bar still ran → the
view that answers a strike is held (`S.held`) and shown only when the bar ends.

Revised: on a phone on its side the panes stacked and the fuel fell below the fold → side by side there;
stacked, fire first, only upright.

The heat strip and the colour use 950°F as the top (oak's peak in `fire.json`), the one number the page
holds about the fire's content.

Follow-up: the sim offers no choice of tinder or tool; the popup shows what the strike will use rather than
the old overlay's radio buttons.
