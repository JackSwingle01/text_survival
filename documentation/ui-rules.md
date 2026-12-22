Last modified: 2026-12-22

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

**Here is for looking.** The Here drawer (the place's name in the dock, X, a tap on the player's own tile) says
what is on this tile and nothing more: the fire's state, each thing with its conditions, what lies in the pile. No
button in it acts in the world or opens another menu. Doing belongs to the dock.

**One button, one menu.** Each dock button that needs a menu opens a menu of its own, holding that button's actions
and nothing else: a person's button opens what can be done with that person, Items opens the takes, Fire the fire
popup. A button never opens a shared drawer scrolled or expanded to its part, and a menu never reaches across to
another button's actions. An action a button can do in one press (Wait, Drink) needs no menu.

**Siblings share a form.** Rows side by side in one list, and headings side by side in one drawer,
each carry an icon of what they are, or none do: an icon on one and not its neighbour reads as a
difference that isn't there. A thing has the same icon wherever it shows (the shelter in the Here list
and in the camp drawer).

**An icon means one thing.** Never borrow a glyph from another meaning because it is close: hunting
is not the fight's crossed swords. Pick it for what the player does or what the thing is.

**Say it once.** A heading names its subject and the lines under it don't repeat it ("Crude edge",
then "Comes out as planned", not "Comes out as planned: crude edge"). A title doesn't repeat what the
screen already shows, such as the place's name, which the Here drawer has.

**A secondary value trails in the muted colour.** A time, weight or count that goes with a label
sits after it, dimmer ("1 piece of firewood  5 min"), not after a separator, and never breaks from
its unit across lines.

**Things stay where they were (spatial stability).** Things stay where the player last saw them unless the
player, or the world, moved them. People find things by where they were, and a click or tap lands where its target
was: a map or a button that has moved since the eye last fixed it costs a second look, or a wrong
press. Opening, closing or switching a panel covers the map; it never resizes the map, the dock or the
lines around them.

**Nothing moves on its own (layout stability).** No box on the page shifts without the player having
just done something: not as the page loads, not as time passes, idle or not, not when an activity ends. The web measures
this as Cumulative Layout Shift, and forgives a shift within half a second of a tap, so passing it is
the floor, not the rule above.

**A lazy camera (a dead zone).** The camera moves only when the player's own tile, or the tile they
picked, would otherwise be covered or leave the screen, and then only as far as it must. It never
re-centres for its own sake, and it never jumps: every move eases. A walk is the one exception: the
camera follows the walker, gliding with it a frame at a time. A walk puts the picked tile away, so nothing
draws the camera back once it lands. Once the player pans the map off
themselves, by dragging it or holding an arrow key, it is theirs: the camera lets the player go and keeps only the
picked tile clear, until they move. A pan stops at the map's edge and where the picked tile would leave the view. The
next walk brings the camera back to the player in one motion.

**One action, one motion (the controls and the camera).** Movement draws the eye before the player chooses to
look, so every motion of the page the player did not ask for spends their attention. An action may start one
movement of the page or the camera, the one it asked for. Two at once, such as the map jumping down and then
gliding back up, read as the screen breaking. This governs the frame around the world, not the world inside it
(next rule).

**The world lives; the controls hold still.** The map, and the fire in the fire popup, are the world, and the
world moves on its own: a fire flickers and its glow breathes, snow falls, animals walk, the light turns with
the day. That motion is the world being alive, and often what tells the player how it is (a fire burning low
flickers small), so it isn't a motion the player must have asked for. Its limits:

- It stays in place: it never moves a thing to somewhere new, the camera, or the tile a tap would pick.
- It says something true, and never more than the survivor perceives: a glow as big as the fire's heat, not a
  pulse for attention.
- What goes on as long as a state does (a shiver, a fire's glow, warmth at the edges, a heartbeat's pulse,
  falling snow) is felt without being watched: present, never demanding. A waver that lasts as long as you sit by
  a fire is slow, and a blink that repeats while you are spent dims the world rather than shutting it.
- What happens once (a blow landing, skin breaking, nearly dying) may be loud, as loud as it matters: a graze a
  small jolt, a heavy blow a hard shake and flash, the brink of death the loudest of all. It is over in a moment
  and the world settles back.

The controls around the world (the dock, panels, bars, buttons) never move or tint for it: they are the
player's hands. Under reduced motion the world keeps its colours and its light, and stops flickering, twitching,
shaking and blinking.

**The body is felt in the world.** The map is seen through the survivor's eyes, so the body's state colours and
moves it within the limits above, as `body-feel.js` and `body-fx.js` draw it. A shake moves only the world's
drawing, never the camera, so a tap still lands where it was aimed. A vital bar with nothing to say steps back, dimmed and greyed, so the one that is
falling is the one that shows.

**A panel holds the page (modality).** A menu, a sheet, an activity under way or a dialog, once open, is the only thing on the
page that takes input: everything else dims, and a press anywhere outside the panel puts it away and does nothing else,
unless the panel is waiting on the player, as an activity under way or the end of a game is. The arrow keys keep
their use inside an open panel and pan nothing behind it. The panel of an activity under way is the one exception: it has
no use for them, so they pan the map until the activity ends. A dialog sits above any panel it
was asked from. This works the same on every screen, whatever its size or zoom; the room only decides where a panel
sits. It sits along an edge of the map, never over its middle, so the tile it describes can stay in view beside it.

**A press means what the player saw (error prevention).** Input is aimed at what was on screen when the
player chose it, not at what has appeared or moved since. A control that has just appeared takes no
input until the player could have seen it, and pressing twice does what pressing once does: the second
press never undoes the first, nor presses what the first brought up. The harder an action is to take
back, the longer its control waits before it accepts input. Starting a new game over a run in progress
is the hardest to take back, so its confirm button waits the longest. A second press within 400 ms and 24 px of the
last (or the same key again) is that press doubled: one gate ahead of every handler drops it (`pressGate`, util.js),
so no handler guards itself. The walk keys, W, A, S and D, are the exception: each tap of one is a step, so two quick taps walk
two, and one pressed while a step plays is kept, the last one only, to walk when that step lands. Any other key
or press drops it. The arrow keys pass the gate too, as they pan only while held. What is typed in a field is the
field's: no key of it is dropped, or does anything else. A key held since before a dialog came up does not answer it.

`rebuild/Web/tools/shots.mjs --steady` checks these rules on every screen it knows: the desktop, the desktop at
double zoom, a tablet and two phones, each upright and on its side, at every step
of a scripted run through the game's actions by real input. Each step fails if the main boxes change,
if the page's layout shift goes over the web's standard, if the camera moves while the player, or on a panned map the picked tile, was in
view without it, if a walk leaves a tile picked or the camera turns back once it lands or on its way to the player, or if the control it presses is covered where it would be pressed. With `--twice`,
each step is played again with every press doubled, and fails if that leaves the page differently
from a single press. The run also fails on any action the page offered that no step pressed, so a new
verb or drawer needs a step in `SCENES`. `--report <dir>` writes each step's screenshot and verdicts
as a page. The nightly run plays every screen with `--twice`.

**It fits every screen.** Check every screen on each size `shots.mjs --phone` shoots, down to a phone's 390 px.
Nothing is clipped at an edge, and nothing scrolls the page sideways, and
no label is cut short until it says nothing ("choose how …"). When a line doesn't fit, cut words,
stack it, or let it scroll where the scrolling shows; a control that is half off the screen looks broken.
