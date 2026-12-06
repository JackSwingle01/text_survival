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
