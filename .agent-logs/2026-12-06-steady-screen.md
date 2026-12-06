Last modified: 2026-12-06

# Steady screen: name the principles, a layout-shift check

Hypothesis: the phone's jump on tapping the tile beyond a neighbour is the sheet hiding the dock (the map's
box grows) plus the camera re-aiming above the sheet; Chrome's layout-shift standard (500 ms input grace)
will go red first somewhere else, since it forgives shifts right after a tap and cannot see inside the canvas.

Revised: confirmed by a frame probe on 390×664: the player's tile snaps 49 px down in one frame (map 479 → 591 px
tall), then glides 86 px up; the narrative line jumps 113 px. The standard exempts all of it (within 500 ms of the tap).
Revised: the standard goes red first on the phones during load: 0.177 (390×664) and 0.164 (402×714), the map down
43 px, the dock up 96 px, the narrative line up 118 px as the page assembles.
Revised: a tile two north lies under its own trip card (it opens above for north), so the script taps east, else west.

Follow-up: the page's first render shifts the phone layout (CLS 0.177): reserve the top strip's and the dock's height.
Follow-up: on a phone an open sheet hides the dock (style.css `.app:has(#drawer:not([hidden])) .dock`), resizing the map;
  in landscape it changes the grid's columns and the vitals reflow 30 px. The sheet should cover, not reflow.
Follow-up: cameraTarget re-centres from the view's middle; a dead zone (clamp the current camera) would not move it
  while the player and the picked tile stay uncovered. A node test of that every PR.
Follow-up: a stricter Chrome check than the standard: the boxes of the map, dock and narrative line do not change
  on any step, and the player's tile never moves more than 2 px in one frame.
Follow-up: --steady is not in nightly.yml yet: wired now it would file a nightly issue for the load shift.

## Second pass: one scripted run, every check on every step

Hypothesis: the three checks (layout shift, the main boxes, a lazy camera) can share one recorder and one scripted run of
scenes by real input, measured per step by a pure `measure()` in tools/steady.mjs that node tests every PR; the box
check catches the phone's sheet (the map resizing as the dock hides); the camera check mostly passes, since the move
on opening a sheet is needed to keep the player out from under it.
Revised: the camera check is red on every close on a phone: closing a sheet re-centres the camera 95 px though the
player was in view. Opening is not (the sheet covers the player's tile at the map's middle).
Revised: coverage first came from clicks on [data-verb]; a key or the fight grid sends a verb without one, so the
recorder also wraps client.act.
Revised: on a phone a tap on "Add tinder" in the fire popup lands on its arrow (.fp-arrow): the press now fails where
its target is covered at the point it would be tapped.
Revised: the walk pan pulsed because placeWalker ignored the frame's share of a chunk: the walker jumped a chunk at a
time and the camera chased each jump; the last chunk never animated and the walker snapped onto the tile at the end.
walkerAt (util.js) interpolates within the chunk and carries the last one onto the tile reached.
Revised: walkerAt alone did not smooth the walk: measured frame by frame (interpreter build), the walker still moved in
three 16 px jumps a tile. playClock had no time left to animate a chunk because the game's answer took longer than the
chunk's pace, and the first answer already counts a minute walked. The walker now starts from what it has shown, goes
on at the walk's pace while the game answers (walkedSoFar) and eases onto the true place: biggest frame 3.7 px.
Revised: double presses (--twice) on the desktop are red where expected and more: a double click on a sheet's close
falls through to the map and opens a tile's sheet; on your own tile it presses the Here drawer's Forage row; on a
feature's row it takes firewood from the menu the first click opened; the sheet buttons toggle shut.

Follow-up: one stall remains mid-walk where the game answers a chunk slower than its pace: ask for the next chunk while
the current one plays.
Follow-up: on a phone the fire popup's arrow (.fp-arrow) covers the first fuel button where it would be tapped.
Revised: the double-press snapshot missed the expanded pack item or feature row, so a double press that toggled one
shut showed up a step later as "could not play"; it now compares the row too.
Revised: one full run with --twice took 30 min for the desktop alone (each red double press replays the scene up to
it): the viewports run as parallel processes (--viewport, --report each) and tools/steady-report.mjs merges them;
all five took 29 min on 4 cores.

Follow-up: on desktop the fire popup hides the dock (its box changes); in landscape a sheet takes the dock's column and
the map narrows 844 → 632 px, and the camera moves 50 px each way though the player stays in view.
Follow-up: a double press on a sheet's close falls through to whatever is under it (the map on desktop and portrait,
the dock's Fire button in landscape); on Search or Make the second press lands on Stop, ending the job early.
Follow-up: wear, stopwork and the desktop's Here button (open:here) have no step yet.

Hypothesis: the phone sheets' jank is one cause: an open sheet hid the dock (portrait) or took its column (landscape),
so the map resized, and the camera, aimed from the map's middle every frame, re-centred on each open and close. Laying
the drawer and veil on the page's grid over the map and dock, and making the camera lazy (lazyCamera: move only when the
player's or the picked tile is partly covered, then far enough to leave the margin), should clear the box and camera
reds on phones without changing what a sheet shows.
Revised: the first lazy camera kept a two-tile margin as its trigger, so it still nudged 37 px when the picked tile sat
within the margin of the sheet but in full view; the margin now applies only once the camera has to move.
Revised: with the drawer out of the map, the desktop menu's backdrop (a 100vmax box-shadow the map used to clip) dimmed
the panels and verbs too; the map alone dims now, under a pseudo-element that lets clicks through. And the lazy camera
kept a game's first framing from wherever it first drew, so a game loaded with the player off-centre; any move of the
player that is not a walk now centres the camera.
Revised: Jack prefers the desktop menu's backdrop over the whole page, dimming and blocking everything but the menu, so
it is a pseudo-element over .app that takes clicks and puts the menu away (main.js); a phone's sheet has none. The
scripted run had switched from Body to how-you-feel through the side panel, now behind the backdrop: it closes Body
first. The phone layout check counts the fire popup, which now covers the dock rather than hiding it, as cover.
Revised: Jack asked for one model across panels and devices, not a fix per layout. Behaviour branched on screen size in
four places (onPhone: the job's form, the progress bar, click-outside, the camera's cover), and a desktop zoomed past
about 150% took the phone layout and its other behaviour. Now: every panel holds the page (dims it, takes all input, a
press outside puts it away) on every layout; a job is a drawer everywhere (the progress bar is gone); the drawer sits
along an edge of the map on every layout, never over its middle (the desktop's centred modal moved to the map's right);
the camera reads the largest clear part of the map from wherever the drawer is (clearOf) and stays put when that part
is too small to show a tile. Jack chose modal over live tile sheets on a phone, and the job as a panel over the bar.
Revised: checking more screens (an iPad Air both ways, the desktop at 200% zoom) found the top strip 1239 px wide at
1180: the weather now shows the items that fit, in order, and drops the rest whole (its tip has them all).
Revised: the run on all eight screens found, besides what was listed: on a phone or tablet upright the fire popup's
arrow cell itself was turned, a 28 px row stood on its end across the fuel buttons (now the icon turns); the page's
load shift (0.16 to 0.18 upright) was the top strip, the dock and the narrative line growing from empty when the game
was ready (each now holds its height from the start: no box moves on load on any screen); a mouse on the phone layout
(the zoomed desktop) moved the floating tip while shown, a layout shift, so it is placed by a transform; and the run
closed the wash under the "what changed" receipt, which now sits above the job's panel: it answers it first.
Revised: Jack asked for every UI action in the measured run. The run now records each press by kind (a verb's kind, a
drawer, an act, a choice, a map tap, a key, a drag or zoom, a tip) and lists anything the page offered that no step
pressed, by scene; the scenes gained the trip card, the tile sheet, Save (save, load, download, upload, mute, new
game), forage and hunt choices, stopping a job, building, drag and zoom, the full keyboard and the fire popup's keys.
A drag or zoom moves the camera because the player asked, so its step reports the move and never fails. Pressing the
desktop's short menu showed the lazy camera moving 177 px with the player in plain view below it: it had asked whether
each tile was inside the largest clear part (left of the menu), not whether it was under the menu. It now stays while
every tile is in view and under no panel or the status strip (mapCoverPx gives the panel's rect), and only then moves
into the largest clear part.
