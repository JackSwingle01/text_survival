Last modified: 2026-12-05

# UI Rules

Rules for every screen, panel and line of the game's page. What the UI may show at all is the
decision record "The UI shows what a competent survivor would perceive"; how it looks is "The old web
game's look for the UI".

**One fact to a line.** Each fact gets its own line, with its icon where there is one. Never join
facts with a separator such as `·` ("26 cm snow · crusted · footing poor"): run together, they are
hard to parse. When there are many, group them under headings, in an expander or a menu, rather than
packing a line.

**One word beats two.** A value that one word can say gets one word: "Starved", not "starved thin";
"Frozen", not "frozen solid".

**Stripe each entry in a list of facts.** In a list of labels and values (a tile sheet, an
inventory), alternate a faint band entry by entry, so the eye follows a row from its label to its
value. An entry's sub-lines share its band, which keeps them with it.

**A row that only opens is a disclosure, not a button.** When tapping a row reveals more (a
feature's menu, an item's actions), the whole row is the target and a chevron at its end says it
opens, turning when it is open. A labelled button ("Interact", "Open") is for an action that does
something in the world; on a row that only expands, it promises an action that isn't there.

**Siblings share a form.** Rows side by side in one list, and headings side by side in one drawer,
each carry an icon of what they are, or none do: an icon on one and not its neighbour reads as a
difference that isn't there. A thing has the same icon wherever it shows (the pile in the Here list
and in the camp drawer).

**An icon means one thing.** Never borrow a glyph from another meaning because it is close: hunting
is not the fight's crossed swords. Pick it for what the player does or what the thing is.

**Say it once.** A heading names its subject and the lines under it don't repeat it ("Crude edge",
then "Comes out as planned", not "Comes out as planned: crude edge"). A title doesn't repeat what the
screen already shows, such as the place's name, which the Here drawer has.

**A secondary value trails in the muted colour.** A time, weight or count that goes with a label
sits after it, dimmer ("1 piece of firewood  5 min"), not after a separator, and never breaks from
its unit across lines.

**The world holds still (spatial stability).** Things stay where the player last saw them unless the
player moved them. People find things by where they were, and a tap lands where its target was: a map
or a button that has moved since the eye last fixed it costs a second look, or a wrong tap. Opening,
closing or switching a panel covers the map; it never resizes the map, the dock or the lines around them.

**Nothing moves on its own (layout stability).** No box on the page shifts without the player having
just done something: not as the page loads, not as time passes, not when a job ends. The web measures
this as Cumulative Layout Shift, and forgives a shift within half a second of a tap, so passing it is
the floor, not the rule above.

**A lazy camera (a dead zone).** The camera moves only when what the player is looking at (where they
stand, the tile they picked) would be covered or leave the screen, and then only as far as it must. It
never re-centres for its own sake, and it never jumps: every move eases. A walk is the one exception:
the camera follows the walker, gliding with it a frame at a time.

**One action, one motion.** Movement draws the eye before the player chooses to look, so every motion
the player did not ask for spends their attention. A tap may start one movement, the one it asked for;
two at once (the map jumps down, then glides up) read as the screen breaking.

`rebuild/Web/tools/shots.mjs --steady` checks the first three on the desktop and each phone, every step
of a scripted run of the game's actions by real taps (`--report <dir>` writes each step's screenshot
and verdicts as a page): the main boxes never change, the layout shift score stays within the web's
standard, and the camera moves only to keep the player in view. A press whose target is covered where
it would be tapped fails too, and so does any action the page offered that no step pressed: a new
verb or drawer needs a step in its `SCENES`.

**It fits a phone.** Check every screen at phone width (390 px). Nothing is clipped at an edge, and
no label is cut short until it says nothing ("choose how …"). When a line doesn't fit, cut words,
stack it, or let it scroll where the scrolling shows; a control that is half off the screen looks broken.
