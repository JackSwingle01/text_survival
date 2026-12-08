// The body heard: your own breath and heart, on the engine's body bus (sound.js), which the world's muffle doesn't reach.
// listenerOf turns body-feel.js's feelings into what is heard each frame (pure, tested); createBodySound plays it.
// A body sound comes in on a change and fades as you get used to it (createNoticing); the heart of a bleeding or dying
// body doesn't fade, since there the constancy is the point.
//
// The breathing is two CC0 recordings from Freesound, their MP3 previews: calm breathing by giddster
// (freesound.org/s/336531) and hard breathing by Nox_Sound (freesound.org/s/554907).
import { onReady, muffleWorld } from './sound.js';
import { createNoticing, NOTHING } from './body-feel.js';

/** How long the breath of a walk ended under strain takes to settle, s. */
const WINDED_S = 5;
/** The breath rate a winded stop adds, per minute. */
const WINDED_PER_MIN = 8;

/** Each frame's hearing of the body: feel (body-feel.js), whether the walker walks, dtS. Returns
 *  { breath: {level, perMin, hardness}, heart } with levels 0 to 1, and muffle (how dull the world sounds). */
export function createListener() {
  const breath = createNoticing(),
    heart = createNoticing();
  let wasWalking = false,
    winded = 0;
  return {
    step(feel, walking, dtS) {
      const b = breath.update(feel.breath, dtS),
        h = heart.update(feel.heart, dtS);
      if (wasWalking && !walking && feel.breath > 0.1) {
        breath.renew(0.85);
        winded = 1;
      }
      wasWalking = walking;
      winded *= Math.exp(-dtS / WINDED_S);
      const perMin = feel.breathPerMin + WINDED_PER_MIN * winded;
      return {
        breath: {
          level: Math.max(feel.breath, 0.5 * winded) * Math.max(b, breath.heard),
          perMin,
          hardness: Math.max((perMin - 17) / 12, feel.spent),
        },
        heart: Math.max(feel.heart * h, feel.bleed),
        muffle: feel.muffle,
      };
    },
  };
}
export const SILENCE = Object.freeze({
  breath: { level: 0, perMin: NOTHING.breathPerMin, hardness: 0 },
  heart: 0,
  muffle: 0,
});

/** Which breath plays: hard above HARD_FROM, calm again below CALM_BELOW, so it doesn't flicker between two. */
const HARD_FROM = 0.6,
  CALM_BELOW = 0.35;
export const breathKind = (was, hardness) =>
  was === 'hard' ? (hardness < CALM_BELOW ? 'calm' : 'hard') : hardness > HARD_FROM ? 'hard' : 'calm';

// A calm recording is cut into single breaths (units, in and out, between its quiet gaps), played one per breath at the
// body's own rate. The hard one loops between two quiet gaps, sped toward the body's rate. gain levels each to one loudness.
const BREATHS = {
  calm: {
    file: 'audio/breath-calm.mp3',
    gain: 20,
    units: [
      [0.9, 2.45],
      [4.85, 7.45],
      [8.4, 9.35],
      [10.9, 13.3],
      [17.25, 18.5],
    ],
  },
  hard: { file: 'audio/breath-hard.mp3', gain: 6.7, loop: [0, 5.15], perMin: 34 },
};
/** The breath's loudness against the world's, as heard in the prototype. */
const BREATH_LEVEL = 0.6;
/** Every several breaths one goes deeper, with a longer pause after. */
const SIGH_EVERY = [6, 10];

/** Plays the body's sounds. update(hearing) each frame; beat() on each heartbeat (map.js keeps the heart's time). */
export function createBodySound() {
  let E = null,
    kind = 'calm',
    voice = null,
    gen = 0,
    last = SILENCE;
  const decoded = new Map();
  const decode = (file) => {
    if (!decoded.has(file))
      decoded.set(
        file,
        fetch(file)
          .then((r) => {
            if (!r.ok) throw new Error(`${file}: ${r.status}`);
            return r.arrayBuffer();
          })
          .then((b) => E.ctx.decodeAudioData(b)),
      );
    return decoded.get(file);
  };
  const sighIn = () => SIGH_EVERY[0] + Math.floor(Math.random() * (SIGH_EVERY[1] - SIGH_EVERY[0] + 1));

  // One voice at a time: two at once sound like two people. The old one fades out as the new one starts.
  async function speak() {
    const my = ++gen,
      rec = BREATHS[kind],
      ctx = E.ctx,
      now = ctx.currentTime;
    if (voice) {
      voice.g.gain.cancelScheduledValues(now);
      voice.g.gain.setTargetAtTime(0, now, 0.08);
      voice.s?.stop(now + 0.6);
      voice = null;
    }
    let buf;
    try {
      buf = await decode(rec.file);
    } catch {
      return;
    } // no breath is better than a broken page
    if (my !== gen) return;
    const g = ctx.createGain(),
      hp = ctx.createBiquadFilter(),
      lo = ctx.createBiquadFilter();
    hp.type = 'highpass';
    hp.frequency.value = 180;
    lo.type = 'lowpass';
    lo.frequency.value = 1800;
    lo.Q.value = 0.5;
    hp.connect(lo);
    lo.connect(g);
    g.connect(E.bus.body);
    g.gain.value = 0;
    const v = {
      g,
      input: hp,
      rec,
      buf,
      next: ctx.currentTime + 0.15,
      unit: Math.floor(Math.random() * (rec.units?.length ?? 1)),
      toSigh: sighIn(),
    };
    if (rec.loop) {
      const s = ctx.createBufferSource();
      s.buffer = buf;
      s.loop = true;
      s.loopStart = rec.loop[0];
      s.loopEnd = Math.min(rec.loop[1], buf.duration);
      s.connect(hp);
      s.start(v.next, rec.loop[0]);
      v.s = s;
    }
    voice = v;
  }
  // One calm breath from one unit of the recording, faded at both ends so no cut clicks. Returns how long it lasts.
  function breathe(v, at, deep) {
    const [a, z] = v.rec.units[v.unit++ % v.rec.units.length],
      s = E.ctx.createBufferSource(),
      e = E.ctx.createGain();
    const rate = deep ? 0.9 : 0.96 + Math.random() * 0.08,
      len = (z - a) / rate,
      peak = deep ? 1.35 : 0.85 + Math.random() * 0.3;
    s.buffer = v.buf;
    s.playbackRate.value = rate;
    e.gain.setValueAtTime(0, at);
    e.gain.linearRampToValueAtTime(peak, at + 0.05);
    e.gain.setValueAtTime(peak, at + len - 0.12);
    e.gain.linearRampToValueAtTime(0, at + len);
    s.connect(e);
    e.connect(v.input);
    s.start(at, a, z - a + 0.05);
    return len;
  }
  function thump(at, gain, f0 = 62) {
    const o = E.ctx.createOscillator(),
      e = E.ctx.createGain();
    o.frequency.setValueAtTime(f0, at);
    o.frequency.exponentialRampToValueAtTime(38, at + 0.14);
    e.gain.setValueAtTime(0.0001, at);
    e.gain.exponentialRampToValueAtTime(gain, at + 0.008);
    e.gain.exponentialRampToValueAtTime(0.0001, at + 0.16);
    o.connect(e);
    e.connect(E.bus.body);
    o.start(at);
    o.stop(at + 0.2);
  }
  onReady((e) => {
    E = e;
    speak();
  });

  return {
    update(hearing) {
      last = hearing;
      if (!E) return;
      muffleWorld(hearing.muffle);
      const want = breathKind(kind, hearing.breath.hardness);
      if (want !== kind) {
        kind = want;
        speak();
      }
      const v = voice;
      if (!v) return;
      const now = E.ctx.currentTime,
        { level, perMin } = hearing.breath;
      v.g.gain.setTargetAtTime(level * BREATH_LEVEL * v.rec.gain, now, 0.3);
      if (v.s) v.s.playbackRate.setTargetAtTime(Math.min(1.12, Math.max(0.9, perMin / v.rec.perMin)), now, 0.5);
      else if (now > v.next - 0.1) {
        // real breathing drifts 10 to 20% a breath
        const at = Math.max(now, v.next),
          deep = --v.toSigh <= 0;
        if (deep) v.toSigh = sighIn();
        const len = level > 0.01 ? breathe(v, at, deep) : 0;
        v.next = at + Math.max(len + 0.4, (60 / perMin) * (0.85 + Math.random() * 0.3) * (deep ? 1.6 : 1));
      }
    },
    /** A heartbeat: a lub and a dub, as loud as the heart is heard, or as gain says (a death's last beats). */
    beat(g = last.heart) {
      if (!E || g < 0.02) return;
      const at = E.ctx.currentTime + 0.02;
      thump(at, 0.7 * g);
      thump(at + 0.27, 0.45 * g, 52);
    },
  };
}
