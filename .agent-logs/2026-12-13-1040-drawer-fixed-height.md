# #1040: Fixed-height place drawer on desktop

Hypothesis:
- Changes: style.css (the desktop .drawer rule and its comment, a shared --menu-h), tile-menu.js (a shared scroll keeper), main.js (renderDrawer), tools/shots.mjs (a --drawer-held check), nightly.yml
- Affects: every desktop drawer's height, the landscape phone drawer's rule, the body's scroll across redraws and openings
- Stays green: node suites, shots.mjs --phone layout checks, --steady
- First red: shots.mjs --drawer-held fails on the drawer's height changing as the idle clock runs with the player's tile open

Revised: the content-height rule and its comment came from #829 (commit 8fc6db46), written by its agent when the centred desktop modal moved to the map's edge; the modal before it was already content-height, and no decision record or comment of Jack's asks for it → rule and comment replaced.
Revised: the rule is one .drawer rule for every kind, as the phone's 52% is → every desktop drawer gets the one height, not only a tile's; the Save drawer now shows empty room under its buttons.
Revised: landscape phones set top and bottom and took the content height's max-height → they set height: auto so the new height does not override their bottom.
Revised: the main drawer's body is morphed, not replaced, so its scroll already held across redraws, but a new drawer kept the last one's scroll → renderDrawer draws through tile-menu.js's drawScrolled, from the top whenever S.drawer is a new opening.
Revised: on seed 3, desktop, before: 792 px tall at minute 0, 614 px from minute 6 (top 56 both); after: 533 px throughout, top 56; the phone 322 px at top 342 both ways.
Revised: #982 merged while this was open, with the band page's own min(62vh, 640px) and scroll keeping → merged main in; band.css takes --menu-h and band.js's showInspect draws through drawScrolled, so the two pages share one height and one scroll keeper; both checks sit side by side in shots.mjs and the nightly run.
Follow-up: shots.mjs --band-follow fails on main's interpreter build (seeds 1 and 3, main's page files too): "the one followed moved only 1 tiles in a minute"; its boxes held still. The nightly AOT run of it would show whether it is the build's speed or the sim since #982.
