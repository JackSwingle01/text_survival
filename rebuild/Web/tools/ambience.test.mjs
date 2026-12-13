// The ambient beds on a stand-in for the browser's audio: started once, never restarted, moved only by ramps, and
// looping noise that has no seam and does not repeat soon. Run with
//   node --test tools/ambience.test.mjs
import { test, mock } from 'node:test';
import assert from 'node:assert/strict';
import { white, brown, pink, loopable } from '../App/wwwroot/noise.js';

// ---- a stand-in AudioContext: records each source started and stopped, and each jump of a param ----

const rec = { loops: [], stopped: 0, playing: false, jumps: [] };

class Param {
  constructor(v = 0) {
    this.v = v;
    this.born = rec.playing;
  }
  jump(how) {
    if (!this.born && rec.playing) rec.jumps.push(how);
  }
  get value() {
    return this.v;
  }
  set value(v) {
    this.jump('.value =');
    this.v = v;
  }
  setValueAtTime(v) {
    this.jump('setValueAtTime');
    this.v = v;
    return this;
  }
  setTargetAtTime(v) {
    this.v = v;
    return this;
  }
  linearRampToValueAtTime(v) {
    this.v = v;
    return this;
  }
  exponentialRampToValueAtTime(v) {
    this.v = v;
    return this;
  }
}
class Node {
  constructor(params = []) {
    this.out = [];
    for (const p of params) this[p] = new Param(1);
  }
  connect(n) {
    this.out.push(n);
    return n;
  }
}
class Source extends Node {
  constructor() {
    super(['playbackRate']);
    this.loop = false;
  }
  start() {
    if (this.loop) rec.loops.push(this);
  }
  stop() {
    if (this.loop) rec.stopped++;
  }
}
const buffer = (length, sampleRate) => {
  const d = new Float32Array(length);
  return { length, sampleRate, duration: length / sampleRate, getChannelData: () => d };
};
class FakeContext {
  constructor() {
    this.sampleRate = 8000;
    this.currentTime = 0;
    this.state = 'running';
    this.destination = new Node();
  }
  createGain() {
    return new Node(['gain']);
  }
  createBiquadFilter() {
    return new Node(['frequency', 'Q']);
  }
  createStereoPanner() {
    return new Node(['pan']);
  }
  createDynamicsCompressor() {
    return new Node(['threshold', 'knee', 'ratio', 'attack', 'release']);
  }
  createOscillator() {
    const o = new Source();
    o.frequency = new Param(440);
    return o;
  }
  createBufferSource() {
    return new Source();
  }
  createBuffer(_, length, sampleRate) {
    return buffer(length, sampleRate);
  }
  async decodeAudioData() {
    const b = buffer(this.sampleRate * 20, this.sampleRate);
    b.getChannelData().fill(0.5);
    return b;
  }
  resume() {}
  suspend() {}
}

globalThis.AudioContext = FakeContext;
globalThis.fetch = async () => ({ ok: true, arrayBuffer: async () => new ArrayBuffer(8) });
mock.timers.enable({ apis: ['setTimeout'] });
const { unlock, engine } = await import('../App/wwwroot/sound.js');
const { createAmbience, ambienceOf } = await import('../App/wwwroot/ambience.js');
const settle = () => new Promise((r) => setImmediate(r));

const view = ({
  windMph = 20,
  sky = { falling: 'none', fallingPct: 0 },
  terms = [],
  fire = null,
  underway = null,
} = {}) => ({ clock: { windMph, ...sky }, feels: { terms: [{ name: 'Air', deltaF: 10 }, ...terms] }, fire, underway });
const SHELTER = [{ name: 'Shelter', deltaF: 8 }];

// As on the page: the ambience is made with the page, and its beds once the first press unlocks the sound.
const ambience = createAmbience();
ambience.update(ambienceOf(view()));
unlock();
await settle();
await settle();
const E = engine();
const bedOf = (buf) => rec.loops.find((s) => s.buffer === E.buf[buf]);
const windGain = () => bedOf('brown').out[0].out[0].gain.value;
const startedAtUnlock = rec.loops.length;

test('the four beds and the fire on the tile each start once, when the sound unlocks', () => {
  assert.equal(startedAtUnlock, 5);
  assert.ok(
    rec.loops.some((s) => s.buffer.duration === 20),
    'the fire recording plays',
  );
});

test('the beds run on through re-renders, moves, walks, the fire, sleep, rain and the end of the game', () => {
  rec.playing = true;
  const moments = [
    view(),
    view(),
    view(), // re-renders of one moment
    { ...view({ windMph: 30 }), walking: true }, // a walk
    view({ windMph: 30, terms: SHELTER }), // into a shelter on another tile
    view({ fire: { burning: true, temperatureF: 600 } }), // a fire lit
    view({ fire: { burning: false, temperatureF: 60 } }), // and gone out
    view({ underway: { kind: 'sleep', finished: false } }), // asleep
    view({ sky: { falling: 'rain', fallingPct: 0.7 } }), // rain
    null, // the game over
    view(), // a new game
  ];
  for (const v of moments) {
    ambience.update(v && ambienceOf(v, { walking: !!v.walking }));
    mock.timers.tick(900);
  }
  assert.equal(rec.loops.length, startedAtUnlock, 'no bed was started again');
  assert.equal(rec.stopped, 0, 'no bed was stopped');
  assert.deepEqual(rec.jumps, [], 'every level a bed had before moved only by a ramp');
});

test('the wind follows a shelter at once, not at the next gust', () => {
  ambience.update(ambienceOf(view({ windMph: 30 })));
  const open = windGain();
  ambience.update(ambienceOf(view({ windMph: 30, terms: SHELTER })));
  assert.ok(windGain() < open / 2, `${windGain()} under a shelter, ${open} in the open`);
});

test('no bed loops a buffer short enough to be heard starting over', () => {
  for (const name of ['white', 'brown', 'pink'])
    assert.ok(E.buf[name].duration >= 8, `${name}: ${E.buf[name].duration} s`);
});

// ---- the noise the beds loop ----

/** A seeded rng (mulberry32), so a failure replays. */
const seeded = (seed) => () => {
  seed = (seed + 0x6d2b79f5) | 0;
  let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
  t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
};
const N = 20000,
  FADE = 2000,
  RUNS = 100;
const mean = (xs) => xs.reduce((a, b) => a + b, 0) / xs.length;
const power = (d, a, b) => {
  let s = 0;
  for (let i = a; i < b; i++) s += d[i] * d[i];
  return s / (b - a);
};

for (const [name, kind] of Object.entries({ white, brown, pink })) {
  const loops = Array.from({ length: RUNS }, (_, r) => loopable(kind(seeded(r + 1)), N, FADE));

  test(`${name} noise runs from its end into its start as from one sample to the next`, () => {
    const seam = mean(loops.map((d) => Math.abs(d[0] - d[N - 1])));
    const step = mean(
      loops.map((d) => {
        let s = 0;
        for (let i = 1; i < N; i++) s += Math.abs(d[i] - d[i - 1]);
        return s / (N - 1);
      }),
    );
    assert.ok(seam < 1.5 * step, `the seam steps ${seam.toFixed(4)}, a sample ${step.toFixed(4)}`);
  });

  test(`${name} noise keeps its level through the fade`, () => {
    const dB = 10 * Math.log10(mean(loops.map((d) => power(d, 0, FADE))) / mean(loops.map((d) => power(d, FADE, N))));
    assert.ok(Math.abs(dB) < 1, `${dB.toFixed(2)} dB through the fade`);
  });
}
