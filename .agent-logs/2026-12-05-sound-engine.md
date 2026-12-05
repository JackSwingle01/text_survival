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

Revised: on the phone's upright layout the top strip has no room for the mute (the daylight's words were
cut); there it is hidden, and the Save drawer has the same switch on every layout.

Revised: Jack's picks are in: wind C (moan and whistle), rain A (hiss), campfire A, footsteps C (thud and
crunch), tick A, refused A, pack A, take and put A, eat C (bite and swallow), drink A, forage A. The hiss
was right for rain and wrong for snow. From a snow-only card Jack picked "Muffled world": falling snow has
no sound of its own and deadens the wind (quieter, duller, less whistle) the harder it falls.
Revised (review): `swell` drew its start offset as if every buffer were the 3 s pink one; a drink's swells
on the 2 s brown buffer often started past its end and were silent. `hit` (and the popup's own burst and
swell) had the same flaw for long bursts. Each now sizes the offset from the buffer it plays.
Revised: the fire's roar and crackles read as wind: the same slow, held, filtered noise, with crackles of 15-65 ms
and up to 16 a second. On the fire sound tuner Jack mixed four layers (short crackles in runs, a faint sizzle,
a fluttering rumble, pops and settling); `fire-sound.js` plays that mix for the popup and, at a third, the tile.
Farnell's published fire (Designing Sound, Practical 11) was tried on the tuner and dropped: its clipped 30 Hz
lapping rattled small speakers and still did not sound like fire once tamed.
Follow-up: a recorded campfire loop (CC0 or Sonniss) for the rumble, with the generated crackles on top.
Follow-up: footsteps sound the same on any ground; a snow-or-earth step needs the ground under the player in
the view.
