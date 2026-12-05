# Sound: one engine, named sounds with a default tick, ambient weather and fire (#765)

Hypothesis: the fire popup's audio lifts out of `fire-fx.js` whole (context, compressor, noise buffers,
burst/swell/loop) into `sound.js`, with the popup's chain kept as it was (its sounds into a 0.9 master and
the compressor), so the fire sounds the same. One-shots are named in `cues.js`; callers never build a sound.
Consistency comes from two places every action already passes through: a capture-phase click listener asks
for the tick on every press, and `run`, `openDrawer` and `closeDrawer` ask for their own sound; the press's
asks are weighed together after the click is handled (`setTimeout 0`, since a microtask would flush between
the capture and bubble listeners), and the particular one wins. Ambient sound is a pure function of the view
(`ambienceOf`, `mixOf`), so it is tested in node without a browser.

Revised: the view has the sky's words ("light snow") but no precipitation amount; `map.js` already parses
the words. Rather than parse them again, `ClockDto` gains `Falling` and `FallingPct` from `WeatherSample`.

Revised: a press can come back as two ticks, the press's and the drawer it opens a moment later (the phone's
job drawer opens after the first `act`). Ticks closer than 120 ms are one.

Revised: the popup played its roar only after a strike or a feed had made its context, so opening it on a
fire already lit was silent. Opening it now starts the engine (it opens from a press), so the roar plays at
once.

Follow-up: the sounds are variant A of the variants board; Jack's picks replace them in `cues.js` and
`ambience.js`.
Follow-up: footsteps sound the same on any ground; a snow-or-earth step needs the ground under the player in
the view.
