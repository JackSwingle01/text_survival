# Sound: a recorded campfire replaces the generated fire

Hypothesis: Jack picked "Campfire 01" by HECKFRICKER (Freesound 729395, CC0) and asked for it to replace the
generated fire as a whole, not only its rumble. `fire-sound.js` keeps its interface (`createFireSound(bus)`,
`set(heatK, loudnessPct)`), so the popup and the tile change nothing; inside, one decoded buffer, shared by both,
loops on the bus at a gain that follows the fire's heat. Heat now scales only loudness, so `heatScale` loses
`ratePct`. The engine's buffers are made in code, so this is the page's first fetched sound: it loads once the
engine exists (after a gesture), and a failed load is reported in the console.
Revised: Freesound's full WAV needs a login, so the file is its 128 kbps MP3 preview (2.8 MB, 1:49). An MP3 carries
encoder padding at its ends that some browsers keep when decoding, which would click at each loop; the loop points
skip the near-silent samples at either end of the decoded buffer.
Revised: the recording is a quiet roar under loud crackles (mean -47 dB, peaks at 0 dB), about 32 dB under the generated fire. A compressor lifts the roar and evens the crackles; Jack found the old fire too loud, so the makeup gain sets it about 6 dB under it (measured in headless Chrome with an analyser on the fire bus).
Follow-up: the original WAV (or a re-encode from it) would loop more cleanly and sound better than the preview.
