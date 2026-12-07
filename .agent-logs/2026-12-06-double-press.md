Last modified: 2026-12-06

# Double press: pressing twice does what pressing once does

Hypothesis: every red of `shots.mjs --steady --twice` is one shape: the second half of a double click, a double tap or
a bounced key lands within a few hundred ms at the same point (or is the same key) and is taken as a press of its own.
Depending on what the first press changed, the second then falls through a closed sheet to the map, presses what the
first brought up (Stop after Search, a menu row), toggles shut what the first opened, or sends a verb again. One gate
ahead of every other listener (pressGate, util.js), which drops a press within 400 ms and 24 px of the last one that
counted (or of the same key), should clear them all without a guard in each handler. A held key's repeats are not
doubles, and pass.

Revised: confirmed in part. On main, 172 red double presses across seven screens; the desktop's run did not finish in
50 min, since each red replays its scene. With the gate, all eight finish, with 26 red, and none was a double press let
through: they were the check's own faults. Two steps in the start scene were both called "close its sheet", so one's
snapshot stood in for the other's (steps' names must now differ). "Start it" begins a game on a random seed, so once
and twice played different games (the scene now fixes Math.random). A hunt stopped by Escape stops where the wall clock
had got to, so every step after it reached a different minute (the clock is now compared by the minutes a step took).
And CDP stamps synthetic input with the time Chrome handles it: with eight Chromes on four cores, the second tap of a
"120 ms" double came more than 400 ms after the first and counted, as it never would from a real screen, which stamps
the touch. The check now stamps each press itself (Chrome takes the stamp for mouse, touch and keys; probed).
Revised: two more of the check's own. A new game comes without the page going busy, so the snapshot after "start it"
caught the old game (the step now waits for minute 0); and "hunt and stop it" took a minute more when doubled, the
stop landing a beat later on the wall clock (a step a stop ends is marked `timed`, and its minutes are not compared).
With the check fixed: the gate's build has 0 red steps and 0 actions never pressed on all eight screens; main's build
has 413 red, on every screen, so the fixes to the check hid nothing.
Revised: wired `--steady --twice` into the nightly run, one job a screen on the web job's AOT build.
Revised: on the branch's nightly run (47723421609) seven screens passed in about 11 min a job; the desktop's failed
before its first step, "Chrome did not start", within shots.mjs's 12 s wait. It now waits up to a minute.

Follow-up: the rule's other half, a control that has just appeared takes no input until the player could have seen it,
is enforced only within the gate's 400 ms at the same point; a press that lands on a new control after that counts.
