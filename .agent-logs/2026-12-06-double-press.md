Last modified: 2026-12-06

# Double press: pressing twice does what pressing once does

Hypothesis: every red of `shots.mjs --steady --twice` is one shape: the second half of a double click, a double tap or
a bounced key lands within a few hundred ms at the same point (or is the same key) and is taken as a press of its own.
Depending on what the first press changed, the second then falls through a closed sheet to the map, presses what the
first brought up (Stop after Search, a menu row), toggles shut what the first opened, or sends a verb again. One gate
ahead of every other listener (pressGate, util.js), which drops a press within 400 ms and 24 px of the last one that
counted (or of the same key), should clear them all without a guard in each handler. A held key's repeats are not
doubles, and pass.
