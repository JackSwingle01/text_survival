// The page's one sound engine: a single AudioContext, three buses of the world (ambient, actions, fire) through one
// muffle (a lowpass the body's state closes: cold, exhaustion, blood loss dull what you hear) and the world's level (a
// death fades it), and a fourth, the body's own (breath, heart), which nothing muffles, all under one master,
// the noise buffers every sound is filtered from (made by noise.js), the building blocks they are made of, and the one mute.
// Nothing here knows the game: cues.js names the one-shots, ambience.js the loops, fire-fx.js the fire popup.
// Browsers start audio only from a gesture, so the context is made on the first press (unlock).
import * as noise from './noise.js';

const MUTE_KEY = 'soundOff';
const MASTER = 0.9;
/** How long each noise buffer is: the beds loop them, so long enough that the repeat is not heard. */
const NOISE_S = 10;
/** How long a noise buffer's end fades into its start. */
const SEAM_S = 0.08;

/** The muffle's cutoff open, and shut as far as it goes. */
const OPEN_HZ = 16000,
  SHUT_HZ = 500;

let E = null;
let muted = null;
const silent = () => !E || isMuted() || globalThis.document?.hidden;
const store = () => {
  try {
    return globalThis.localStorage;
  } catch {
    return null;
  }
};

/** Whether sound is off, as the player last set it (the fire popup's old setting counts until it is changed). */
export function isMuted() {
  if (muted == null) {
    const s = store();
    muted = (s?.getItem(MUTE_KEY) ?? s?.getItem('fireSoundOff')) === '1';
  }
  return muted;
}
export function setMuted(m) {
  muted = m;
  try {
    store()?.setItem(MUTE_KEY, m ? '1' : '0');
  } catch {
    /* private mode: the setting lasts the session */
  }
  if (E) E.master.gain.setTargetAtTime(m ? 0 : MASTER, E.ctx.currentTime, 0.02);
}

const listeners = new Set();
/** fn(engine) once the engine exists: at once if it already does. */
export function onReady(fn) {
  if (E) fn(E);
  else listeners.add(fn);
}

/** The engine, made on the first call; null until a gesture has unlocked audio. */
export function engine() {
  return E;
}

/** Makes the engine and resumes it; call from a gesture. */
export function unlock() {
  if (E) {
    if (E.ctx.state === 'suspended') E.ctx.resume();
    return E;
  }
  const Ctx = globalThis.AudioContext ?? globalThis.webkitAudioContext;
  if (!Ctx) return null;
  const ctx = new Ctx();
  const comp = ctx.createDynamicsCompressor();
  comp.connect(ctx.destination);
  const master = ctx.createGain();
  master.gain.value = isMuted() ? 0 : MASTER;
  master.connect(comp);
  // the world's level under the muffle: a death fades it out while the body's last heartbeats are still heard
  const world = ctx.createGain();
  world.connect(master);
  const muffle = ctx.createBiquadFilter();
  muffle.type = 'lowpass';
  muffle.frequency.value = OPEN_HZ;
  muffle.connect(world);
  const bus = (to = muffle) => {
    const g = ctx.createGain();
    g.connect(to);
    return g;
  };
  const buffer = (next) => {
    const b = ctx.createBuffer(1, Math.floor(ctx.sampleRate * NOISE_S), ctx.sampleRate);
    noise.loopable(next, b.length, Math.floor(ctx.sampleRate * SEAM_S), b.getChannelData(0));
    return b;
  };
  const white = buffer(noise.white(Math.random)),
    brown = buffer(noise.brown(Math.random)),
    pink = buffer(noise.pink(Math.random));
  E = {
    ctx,
    master,
    world,
    muffle,
    bus: { ambient: bus(), actions: bus(), fire: bus(), body: bus(master) },
    buf: { white, brown, pink },
  };
  // A hidden tab is silent, and costs nothing.
  globalThis.document?.addEventListener('visibilitychange', () => {
    if (document.hidden) ctx.suspend();
    else ctx.resume();
  });
  for (const fn of listeners) fn(E);
  listeners.clear();
  return E;
}

/** How muffled the world sounds, 0 (clear) to 1; eased over a second or so. */
export function muffleWorld(k) {
  if (E) E.muffle.frequency.setTargetAtTime(SHUT_HZ + (OPEN_HZ - SHUT_HZ) * (1 - k) ** 2, E.ctx.currentTime, 0.4);
}

/** How loud the world is, 0 (gone) to 1, under the body's own sounds; eased over a tenth of a second. */
export function fadeWorld(k) {
  if (E) E.world.gain.setTargetAtTime(k, E.ctx.currentTime, 0.1);
}

export const rand = (a, b) => a + Math.random() * (b - a);
/** Glides an AudioParam toward v with time constant k seconds. */
export const glide = (param, v, k = 0.05) => E && param.setTargetAtTime(v, E.ctx.currentTime, k);

function route(node, pan, bus) {
  if (pan && E.ctx.createStereoPanner) {
    const p = E.ctx.createStereoPanner();
    p.pan.value = pan;
    node.connect(p).connect(bus);
  } else node.connect(bus);
}

/** A burst of noise through a filter sliding from f0 to f1 over dur seconds. */
export function hit({
  buf = 'white',
  type = 'bandpass',
  f0 = 2000,
  f1 = f0,
  q = 1,
  gain = 0.2,
  attack = 0.002,
  dur = 0.06,
  at = 0,
  pan = 0,
  bus = 'actions',
}) {
  if (silent()) return;
  const t = E.ctx.currentTime + at,
    s = E.ctx.createBufferSource();
  s.buffer = E.buf[buf];
  const f = E.ctx.createBiquadFilter();
  f.type = type;
  f.Q.value = q;
  f.frequency.setValueAtTime(f0, t);
  f.frequency.exponentialRampToValueAtTime(Math.max(30, f1), t + dur);
  const g = E.ctx.createGain();
  g.gain.setValueAtTime(0.0001, t);
  g.gain.exponentialRampToValueAtTime(gain, t + attack);
  g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
  s.connect(f).connect(g);
  route(g, pan, E.bus[bus]);
  s.start(t, Math.random() * Math.max(0, s.buffer.duration - dur - 0.1));
  s.stop(t + dur + 0.05);
}

/** A pitched blip sliding from f0 to f1; partials are frequency multiples, each quieter than the last. */
export function tone({
  wave = 'sine',
  f0 = 440,
  f1 = f0,
  gain = 0.1,
  attack = 0.004,
  dur = 0.1,
  at = 0,
  lp = 0,
  pan = 0,
  partials = [1],
  bus = 'actions',
}) {
  if (silent()) return;
  const t = E.ctx.currentTime + at,
    g = E.ctx.createGain();
  g.gain.setValueAtTime(0.0001, t);
  g.gain.exponentialRampToValueAtTime(gain, t + attack);
  g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
  let node = g;
  if (lp) {
    const f = E.ctx.createBiquadFilter();
    f.type = 'lowpass';
    f.frequency.value = lp;
    g.connect(f);
    node = f;
  }
  route(node, pan, E.bus[bus]);
  partials.forEach((m, i) => {
    const o = E.ctx.createOscillator();
    o.type = wave;
    o.frequency.setValueAtTime(f0 * m, t);
    o.frequency.exponentialRampToValueAtTime(Math.max(20, f1 * m), t + dur);
    const pg = E.ctx.createGain();
    pg.gain.value = 1 / (i + 1);
    o.connect(pg).connect(g);
    o.start(t);
    o.stop(t + dur + 0.05);
  });
}

/** Noise swelling through a moving filter: f and g are [seconds, value] points; gain ramps linearly so nothing hits at once. */
export function swell({ buf = 'pink', type = 'bandpass', q = 0.7, f, g, at = 0, pan = 0, bus = 'actions' }) {
  if (silent()) return;
  const t = E.ctx.currentTime + at,
    end = g.at(-1)[0];
  const s = E.ctx.createBufferSource();
  s.buffer = E.buf[buf];
  const fl = E.ctx.createBiquadFilter();
  fl.type = type;
  fl.Q.value = q;
  fl.frequency.setValueAtTime(f[0][1], t);
  for (const [d, v] of f.slice(1)) fl.frequency.exponentialRampToValueAtTime(v, t + d);
  const gn = E.ctx.createGain();
  gn.gain.setValueAtTime(0.0001, t);
  for (const [d, v] of g) gn.gain.linearRampToValueAtTime(v, t + d);
  s.connect(fl).connect(gn);
  route(gn, pan, E.bus[bus]);
  s.start(t, Math.random() * Math.max(0, s.buffer.duration - end - 0.1));
  s.stop(t + end + 0.05);
}

/** A looping noise bed through a filter, silent until its gain is raised. */
export function loop(buf, type, freq, { q = 0, bus = 'ambient' } = {}) {
  const s = E.ctx.createBufferSource();
  s.buffer = E.buf[buf];
  s.loop = true;
  const f = E.ctx.createBiquadFilter();
  f.type = type;
  f.frequency.value = freq;
  if (q) f.Q.value = q;
  const g = E.ctx.createGain();
  g.gain.value = 0;
  s.connect(f).connect(g).connect(E.bus[bus]);
  s.start(0, Math.random() * s.buffer.duration);
  return { f, g };
}

/** Calls fn at random gaps of lo to hi ms (either may be a function, read each time) until the returned stop is called. */
export function every(lo, hi, fn) {
  let id = 0,
    on = true;
  const val = (x) => (typeof x === 'function' ? x() : x);
  const next = () => {
    if (!on) return;
    fn();
    id = setTimeout(next, rand(val(lo), val(hi)));
  };
  id = setTimeout(next, rand(0, val(lo)));
  return () => {
    on = false;
    clearTimeout(id);
  };
}
