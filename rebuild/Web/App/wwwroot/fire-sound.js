// A burning fire's sound, heard in the fire popup and, quieter, on the fire's tile: a recorded campfire, looped.
// The recording is "Campfire 01" by HECKFRICKER (freesound.org/s/729395), CC0, Freesound's MP3 preview of it.
import { onReady } from './sound.js';

const RECORDING = 'audio/campfire.mp3';

/** The recording is a quiet roar under loud crackles (mean -47 dB, peaks at 0 dB): a compressor lifts the roar
 *  and evens the crackles. LEVEL sets it about 6 dB under the generated fire it replaced, which was too loud (about -30 dB
 *  RMS against -24, measured in Chrome at heat 0.6). */
const SQUEEZE = { threshold: -50, knee: 10, ratio: 10, attack: 0.003, release: 0.25 };
const LEVEL = 1.2;

/** How a fire's heat (heatK, 0-1) scales it: a small fire is quieter, a roaring one louder. */
export const heatScale = (k) => ({ levelPct: 0.4 + 0.84 * k });

/** Below this, a sample at either end of the decoded recording is the MP3 encoder's padding, which would click on each loop. */
const SILENCE = 0.001;

let decoded = null;
/** The recording, decoded once and shared by every fire sound. */
function recording(ctx) {
  decoded ??= fetch(RECORDING)
    .then((r) => {
      if (!r.ok) throw new Error(`${RECORDING}: HTTP ${r.status}`);
      return r.arrayBuffer();
    })
    .then((b) => ctx.decodeAudioData(b));
  return decoded;
}

/** Where the sound starts and ends in the buffer, past the silent padding some browsers leave from the MP3. */
function loopPoints(buf) {
  const d = buf.getChannelData(0);
  let a = 0,
    b = d.length - 1;
  while (a < b && Math.abs(d[a]) < SILENCE) a++;
  while (b > a && Math.abs(d[b]) < SILENCE) b--;
  return { start: a / buf.sampleRate, end: (b + 1) / buf.sampleRate };
}

/** A fire's sound on a bus: set(heatK, loudnessPct) follows the fire; loudnessPct 0 is silence. */
export function createFireSound(bus) {
  let k = 0,
    loud = 0,
    gain = null,
    ctx = null;
  const apply = () => gain?.gain.setTargetAtTime(LEVEL * heatScale(k).levelPct * loud, ctx.currentTime, 0.3);

  onReady((E) => {
    ctx = E.ctx;
    recording(ctx)
      .then((buf) => {
        const { start, end } = loopPoints(buf);
        const s = ctx.createBufferSource();
        s.buffer = buf;
        s.loop = true;
        s.loopStart = start;
        s.loopEnd = end;
        const squeeze = ctx.createDynamicsCompressor();
        for (const [key, v] of Object.entries(SQUEEZE)) squeeze[key].value = v;
        gain = ctx.createGain();
        gain.gain.value = 0;
        s.connect(squeeze).connect(gain).connect(E.bus[bus]);
        // Each fire starts somewhere else in the loop, so the popup and the tile never play in step.
        s.start(0, start + Math.random() * (end - start));
        apply();
      })
      .catch((e) => console.error('The fire recording did not load:', e));
  });

  return {
    set(heatK, loudnessPct) {
      k = heatK;
      loud = loudnessPct;
      apply();
    },
  };
}
