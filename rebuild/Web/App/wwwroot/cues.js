// The page's one-shot sounds, by name. Callers ask for a name (cue, play); this file decides what it sounds like,
// so a sound can change, or become a recorded file, without touching its callers. Every press makes a sound:
// one with no cue of its own gets the tick (cueForVerb, drawerCue), and the more particular cue asked for in the
// same press wins over it (chooseCue).
import { hit, tone, swell, rand, unlock } from './sound.js';

const crunch = (
  at,
  { n = 5, lo = 1500, hi = 3800, gain = [0.05, 0.13], span = 0.08, pan = 0, bus = 'actions' } = {},
) => {
  for (let i = 0; i < n; i++)
    hit({
      f0: rand(lo, hi),
      q: rand(2, 5),
      gain: rand(...gain),
      dur: rand(0.012, 0.03),
      at: at + rand(0, span),
      pan,
      bus,
    });
};
const thud = (at, { f0 = 500, f1 = 150, gain = 0.25, dur = 0.12, pan = 0, bus = 'actions' } = {}) =>
  hit({ buf: 'brown', type: 'lowpass', f0, f1, gain, attack: 0.004, dur, at, pan, bus });
/** A pebble and a full load (Items.BaseCapacityKg): the ends of the thud's one curve; lighter or heavier sounds as the end. */
const PEBBLE_KG = 0.05,
  FULL_LOAD_KG = 15;
/** How a thing of `kg` thuds as it is taken or put: lower and longer the heavier, by its weight's order of magnitude
 *  (a stone to a log is as far as a log to a load). */
export function thudOf(kg) {
  const t = Math.min(
    1,
    Math.max(0, Math.log(Math.max(kg, PEBBLE_KG) / PEBBLE_KG) / Math.log(FULL_LOAD_KG / PEBBLE_KG)),
  );
  const along = (a, b) => a + (b - a) * t;
  return { f0: along(1000, 180), f1: along(320, 55), dur: along(0.07, 0.3), gain: along(0.18, 0.34) };
}
const weighed = (kg, pitch) => {
  const t = thudOf(kg);
  thud(0, { ...t, f0: t.f0 * pitch * rand(0.9, 1.1), f1: t.f1 * pitch });
};

const rustle = (at, { len = 0.35, f = 1200, gain = 0.14 } = {}) => {
  swell({
    type: 'bandpass',
    q: 1.2,
    f: [
      [0, f * 0.6],
      [len * 0.4, f * 1.3],
      [len, f * 0.8],
    ],
    g: [
      [len * 0.3, gain],
      [len, 0],
    ],
    at,
  });
  for (let i = 0; i < 4; i++) hit({ f0: rand(f, f * 2.5), q: 3, gain: gain * 0.4, dur: 0.02, at: at + rand(0, len) });
};

/** Every one-shot, by name. 'none' is a press whose sound is made elsewhere (a walk's steps, the fire popup's strike). */
export const CUES = {
  none: () => {},
  // A pitched knock with a noise edge: a tone stands out of the wind and the fire, which are noise, where a noise click is lost in them.
  tick: () => {
    const f = 1050 * rand(0.95, 1.05);
    tone({ wave: 'triangle', f0: f, f1: f * 0.75, gain: 0.3, attack: 0.001, dur: 0.05 });
    hit({ f0: 2400, q: 3, gain: 0.22, attack: 0.001, dur: 0.02 });
  },
  refused: () =>
    [0, 0.09].forEach((at) => {
      tone({ wave: 'triangle', f0: 160, f1: 115, gain: 0.22, dur: 0.07, at });
      thud(at, { f0: 400, f1: 150, gain: 0.1, dur: 0.05 });
    }),
  packOpen: () => rustle(0, { len: 0.38, f: 1300, gain: 0.16 }),
  packClose: () => rustle(0, { len: 0.22, f: 850, gain: 0.13 }),
  // The thing taken or put, by the kg it moved (thudOf); set down, it lands a little lower than it is lifted.
  take: (kg = PEBBLE_KG) => weighed(kg, 1),
  put: (kg = PEBBLE_KG) => weighed(kg, 0.7),
  eat: () => {
    crunch(0, { n: 7, lo: 1300, hi: 3600, gain: [0.06, 0.13], span: 0.09 });
    tone({ f0: 240, f1: 110, gain: 0.14, attack: 0.02, dur: 0.18, at: 0.42, lp: 600 });
  },
  drink: () =>
    [0, 0.3].forEach((at) => {
      tone({ f0: 270 * rand(0.95, 1.05), f1: 150, gain: 0.16, attack: 0.015, dur: 0.15, at, lp: 900 });
      swell({
        buf: 'brown',
        type: 'lowpass',
        f: [
          [0, 300],
          [0.12, 160],
        ],
        g: [
          [0.03, 0.12],
          [0.14, 0],
        ],
        at,
      });
    }),
  // A find dropped in the pack, heard as it turns up in the search (hearFinds): a soft knock and a small bright note.
  forageFind: (at = 0) => {
    thud(at, { f0: 750 * rand(0.92, 1.08), f1: 260, gain: 0.16, dur: 0.08 });
    tone({ f0: 660 * rand(0.97, 1.03), gain: 0.06, dur: 0.16, at, lp: 3000 });
  },
  forageNothing: () => {
    rustle(0, { len: 0.35, f: 1100, gain: 0.12 });
    tone({ f0: 330, gain: 0.05, dur: 0.25, at: 0.3, lp: 1200 });
  },
  // A blow landing: a heavy low thud under a short falling groan of a tone.
  hurt: () => {
    thud(0, { f0: 320, f1: 70, gain: 0.4, dur: 0.18 });
    tone({ wave: 'triangle', f0: 190, f1: 95, gain: 0.18, attack: 0.01, dur: 0.3, at: 0.02, lp: 700 });
  },
  // Frostbite landing: no thud, a thin high falling whistle over a brittle crackle, like ice taking the skin.
  hurtCold: () => {
    crunch(0, { n: 6, lo: 3000, hi: 6000, gain: [0.03, 0.07], span: 0.14 });
    tone({ wave: 'sine', f0: 1500, f1: 700, gain: 0.12, attack: 0.02, dur: 0.45, at: 0.03, partials: [1, 3] });
  },
  // A footstep on the ground underfoot (ambience.js, stepOf): its thud and its crunch.
  step: (pan, ground) => {
    thud(0, { ...ground.thud, f0: ground.thud.f0 * rand(0.85, 1.15), pan, bus: 'ambient' });
    crunch(0.03, { ...ground.crunch, pan, bus: 'ambient' });
  },
};

/** A verb's own sound, by its kind (VerbDto.Kind, as KIND_ICON in util.js); a kind not listed gets the tick. */
export const KIND_CUE = {
  eat: 'eat',
  drink: 'drink',
  melt: 'drink',
  wash: 'drink',
  take: 'take',
  takeback: 'take',
  wear: 'take',
  putdown: 'put',
  takeoff: 'put',
  puton: 'put',
  pack: 'put',
  fuel: 'put',
  give: 'put',
  walk: 'none',
  fire: 'none',
};

/** The sound of pressing a verb: refused, its kind's own, or the tick. In the fire popup, the popup sounds a refusal and a feed. */
export function cueForVerb(verb, { firePopup = false } = {}) {
  if (verb.refused) return firePopup ? 'none' : 'refused';
  if (firePopup && verb.kind === 'fuel') return 'none';
  return KIND_CUE[verb.kind] ?? 'tick';
}

/** Cues weighed by what they moved: the press ticks, and the cue sounds when the move lands (kgMoved). */
const WEIGHED = new Set(['take', 'put']);
export const isWeighed = (name) => WEIGHED.has(name);
/** What a press sounds of a verb whose own cue is `name`: the tick, for a cue that waits to land. */
export const pressCue = (name) => (isWeighed(name) ? 'tick' : name);
/** The kg a take or put moved, from the pack before it (PackDto) and the view it ended on: the pack's change. A move that
 *  failed and changed nothing moved null (no thud); one that finished and changed nothing (a stack swapped for its
 *  like) moved 0, a pebble's thud. */
export function kgMoved(before, after) {
  const kg = Math.abs(after.pack.packKg - before.packKg);
  return kg > 0 || after.underway.outcome === 'finished' ? Math.round(kg * 1000) / 1000 : null;
}

/** The sound of the drawer changing from one to another (either may be null): the pack's own, or the tick. */
export function drawerCue(from, to) {
  const was = from?.kind === 'pack',
    is = to?.kind === 'pack';
  return is && !was ? 'packOpen' : was && !is ? 'packClose' : 'tick';
}

/** Of the cues asked for in one press, the one that sounds: the first that is not the tick. */
export const chooseCue = (names) => names.find((n) => n !== 'tick') ?? names[0];

/** Ticks closer together than this are one: a press and the drawer it opens a moment later. */
const TICK_GAP_MS = 120;
let asked = [],
  lastMs = -Infinity;

/** Plays a cue now; its arguments may start it a moment later (forageFind's at). */
export function play(name, ...args) {
  const fn = CUES[name];
  if (!fn) throw new Error(`No sound named "${name}"`);
  if (!unlock()) return;
  lastMs = performance.now();
  fn(...args);
}

/** Asks for a cue for this press; the press's cues are weighed together once it has been handled. */
export function cue(name) {
  if (!CUES[name]) throw new Error(`No sound named "${name}"`);
  if (!asked.length) setTimeout(flush, 0);
  asked.push(name);
}
function flush() {
  const name = chooseCue(asked);
  asked = [];
  if (name === 'tick' && performance.now() - lastMs < TICK_GAP_MS) return;
  play(name);
}

/** How far apart the finds of one chunk sound: one at once, the rest after it, so each is heard. */
const FIND_GAP_S = 0.05;

/** How many finds a forage made between two of its views: each find of a resource adds one to its count. */
export function findsAdded(before, after) {
  const had = new Map((before?.finds ?? []).map((f) => [f.resource, f.count]));
  return (after?.finds ?? []).reduce((n, f) => n + Math.max(0, f.count - (had.get(f.resource) ?? 0)), 0);
}

/** Sounds each find a forage chunk brought, as the chunk shows: the first at once, the rest a moment apart. */
export function hearFinds(before, after) {
  if (after?.kind !== 'gather') return;
  const n = findsAdded(before, after);
  for (let i = 0; i < n; i++) play('forageFind', i * FIND_GAP_S);
}
