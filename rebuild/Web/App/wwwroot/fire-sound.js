// A burning fire's sound, heard in the fire popup and, quieter, on the fire's tile: crackles in runs, a thin
// sizzle, the flames' fluttering rumble, and now and then a pop or a log settling. The numbers are Jack's mix
// from the fire sound tuner (2026-12-05), in place until a recorded fire replaces the rumble.
import { onReady, hit, rand } from './sound.js';

export const FIRE_MIX = {
  crackle: { runsPerSec: 2.5, longestRun: 4, size: 0.4, clickMs: 6, brightHz: 2500, ringQ: 2.5 },
  sizzle: { level: 0.005, hz: 6600, sputter: 0.3, paceMs: 47 },
  flame: { level: 0.5, hz: 250, flickersPerSec: 4, flutter: 0.5 },
  pops: { perMinute: 2, size: 0.5, settlesPerMinute: 1.5 },
};

/** How a fire's heat (heatK, 0-1) scales it: a small fire crackles less and is quieter; a roaring one more. */
export const heatScale = k => ({ ratePct: 0.3 + 0.98 * k, levelPct: 0.4 + 0.84 * k });

/** How often the random layers roll for a sound. */
const ROLL_MS = 20;

/** A fire's sound on a bus: set(heatK, loudnessPct) follows the fire; loudnessPct 0 is silence. */
export function createFireSound(bus) {
  let k = 0, loud = 0, L = null;
  const M = FIRE_MIX, lvl = () => heatScale(k).levelPct * loud;

  function crackleRun() {
    const c = M.crackle, n = 1 + Math.floor(Math.random() ** 2 * c.longestRun);
    for (let i = 0, at = 0; i < n; i++, at += rand(0.008, 0.07)) {
      const f = c.brightHz * 2 ** rand(-1, 1);
      hit({ f0: f, f1: f * 0.8, q: c.ringQ * rand(0.6, 1.4), gain: c.size * lvl() * (0.12 + 0.88 * Math.random() ** 3), attack: 0.0005, dur: c.clickMs / 1000 * rand(0.5, 1.5), at, pan: rand(-0.3, 0.3), bus });
    }
  }
  function pop() {
    const g = M.pops.size * lvl();
    hit({ f0: rand(900, 1600), f1: 500, q: 1.2, gain: g, attack: 0.0005, dur: 0.03, pan: rand(-0.3, 0.3), bus });
    hit({ f0: rand(3500, 6000), q: 2, gain: g * 0.6, attack: 0.0005, dur: 0.006, bus });
    hit({ type: 'highpass', f0: 5000, f1: 3500, q: 0.7, gain: g * 0.12, attack: 0.01, dur: 0.25, at: 0.02, bus });
  }
  function settle() {
    hit({ buf: 'brown', type: 'lowpass', f0: 300, f1: 90, gain: 0.14 * loud, attack: 0.006, dur: 0.22, bus });
    for (let i = 0; i < 4; i++) hit({ f0: rand(3000, 5500), q: 9, gain: rand(0.01, 0.03) * loud, dur: 0.03, at: 0.08 + rand(0, 0.35), pan: rand(-0.3, 0.3), bus });
  }

  onReady(E => {
    const filter = (type, hz, q = 0.7) => { const f = E.ctx.createBiquadFilter(); f.type = type; f.frequency.value = hz; f.Q.value = q; return f; };
    const bed = (buf, filters) => {
      const s = E.ctx.createBufferSource(); s.buffer = E.buf[buf]; s.loop = true;
      const g = E.ctx.createGain(); g.gain.value = 0;
      filters.reduce((node, f) => node.connect(f), s).connect(g).connect(E.bus[bus]); s.start(0, Math.random() * 1.5);
      return { g, f: filters[0] };
    };
    L = { sizzle: bed('white', [filter('bandpass', M.sizzle.hz, 1.1), filter('highpass', M.sizzle.hz * 0.6)]), flame: bed('brown', [filter('lowpass', M.flame.hz), filter('highpass', 35)]) };
    setInterval(() => {
      if (!loud) return;
      const roll = perSec => Math.random() < perSec * ROLL_MS / 1000;
      if (roll(M.crackle.runsPerSec * heatScale(k).ratePct)) crackleRun();
      if (roll(M.pops.perMinute / 60)) pop();
      if (roll(M.pops.settlesPerMinute / 60)) settle();
    }, ROLL_MS);
    // The sizzle's loudness is re-rolled every few tens of ms, so it sputters; the flames' a few times a second, so they flutter.
    const sizzle = () => {
      const z = M.sizzle, step = z.paceMs / 1000 * rand(0.6, 1.4);
      L.sizzle.g.gain.linearRampToValueAtTime(z.level * lvl() * ((1 - z.sputter) + z.sputter * Math.min(1.6, Math.random() ** 4 * 3)), E.ctx.currentTime + step);
      setTimeout(sizzle, step * 1000);
    };
    const flame = () => {
      const fl = M.flame, step = 1 / fl.flickersPerSec * rand(0.6, 1.4);
      L.flame.g.gain.linearRampToValueAtTime(fl.level * lvl() * ((1 - fl.flutter) + fl.flutter * Math.random() ** 2 * 1.8), E.ctx.currentTime + step);
      L.flame.f.frequency.setTargetAtTime(fl.hz * (0.8 + 0.4 * k), E.ctx.currentTime, 0.2);
      setTimeout(flame, step * 1000);
    };
    sizzle(); flame();
  });

  return {
    set(heatK, loudnessPct) { k = heatK; loud = loudnessPct; },
  };
}
