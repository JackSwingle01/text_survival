# #771: Sound: ambience runs unbroken across actions, and a fire that sounds like fire

Hypothesis:
- Changes: `sound.js` (the noise buffers the beds loop), a new pure `noise.js` that makes them, `cues.js` (nothing else expected)
- Affects: the wind, whistle, rain hiss and wash beds, and every hit and swell (they read the same buffers at random offsets)
- Stays green: `node --test rebuild/Web/tools/*.test.mjs`, the scripted run (`shots.mjs --run --replay`)
- First red: a new node suite that drives `createAmbience` on a fake AudioContext through moves, walks and re-renders fails because the noise buffers repeat every 2-3 s and step at their seam
- Existing behaviour, measured in headless Chrome on the published page (seed 1, wind 26 mph, two walks, a forage, the pack, five re-renders): one AudioContext, five looped sources started once at unlock (four beds and the fire recording), none restarted; the ambient bus's level repeats one 2-second pattern exactly, with a 5 dB step at the same point each cycle. The beds loop a 2 s brown and white buffer and a 3 s pink one, and the brown buffer's seam jumps 5x its mean sample step (node, 200 buffers).

Revised: the first guess was the master compressor ducking the wind under each press's cue → measured in Chrome (OfflineAudioContext, the tick over the wind bed at 0.15-0.5): the bed moves 0.1 dB at most, so the compressor stays as it is.
Revised: scouting was done in this session rather than by a sub-agent: the sound code is four files, read whole, and the probe above answered what a scout would.
Revised: the fire (item 2) was already replaced, after this issue was written, by the recording Jack picked in #782 (a low roar with crackles, loudness by heat) → kept as is; this ticket checks it plays in Firefox and Chrome and leaves the listening to Jack.
Revised (review): the test drives the page's order (createAmbience before unlock, through onReady), counts only looped sources (exactly five: four beds and the fire recording), and allows `.value` writes only before the first update → done that way.
Revised (review): a crossfade can keep a natural seam step and still dip in level → the noise suite checks both the seam step and the level across the fade, over many seeded buffers.
Revised (review): with 10 s buffers, `loop()`'s start offset of up to 1.5 s puts beds that share a buffer nearly in step → each loop starts anywhere in its buffer.
Revised (review): a move into shelter changed the wind only at the next gust, 1.2-3.8 s later → an update that changes the wind's levels glides it there at once, with the gust's own time constants.
Revised: headless Firefox here keeps its AudioContext suspended (no audio device; autoplay and null-backend prefs did not help) → the Firefox probe shows the five looped sources start once at unlock and the campfire MP3 decodes; the level trace is Chrome's only.
Revised: ten-second buffers cost the first press 37 ms in desktop Chrome to make, against 10 ms for the old sizes → kept: once a session, and a shorter buffer repeats under the gusts; a phone pays more.
Follow-up: the fire recording loops its 1:49 MP3 with no crossfade at the join, and decodes to roughly 60 MB of stereo floats; a re-encode from the original WAV with a crossfaded loop would fix both (#782's own note).
Follow-up: the realtime level probe ran in Chrome only: headless Firefox here keeps its AudioContext suspended. Jack's listen in Firefox is the check; a Firefox run on a machine with an audio device (or a null-audio build) would let an agent measure it.
Revised (review): the gust's shares were named `G.gain`, `G.hz`, `G.whistle`, against the rule that multipliers end in Factor → `gusting.gainFactor`, `hzFactor`, `whistleFactor`; the whistle's 700 Hz is one constant for the bed and the calm between gusts.
Revised (review): dropping the gust at unlock left the whistle at the top of its range until the first gust → the calm before the first gust sits mid-range (0.8, 0.85, 0.6).
Revised (review): sound.js's new seam constant shared `FADE_S` with ambience.js's level fade → renamed `SEAM_S`.
