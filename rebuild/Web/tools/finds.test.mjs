// A forage's finds heard as they land, on a stand-in for the browser's audio. Run with
//   node --test tools/finds.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';

// ---- a stand-in AudioContext: records when each oscillator starts (a find's cue has one) ----

const started = [];
class Param {
  constructor(v = 0) {
    this.value = v;
  }
  setValueAtTime(v) {
    this.value = v;
    return this;
  }
  setTargetAtTime(v) {
    this.value = v;
    return this;
  }
  linearRampToValueAtTime(v) {
    this.value = v;
    return this;
  }
  exponentialRampToValueAtTime(v) {
    this.value = v;
    return this;
  }
}
class Node {
  constructor(params = []) {
    for (const p of params) this[p] = new Param(1);
  }
  connect(n) {
    return n;
  }
}
class Source extends Node {
  constructor(kind) {
    super(['playbackRate']);
    this.kind = kind;
    this.buffer = { duration: 10 };
  }
  start(t) {
    if (this.kind === 'osc') started.push(t);
  }
  stop() {}
}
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
    const o = new Source('osc');
    o.frequency = new Param(440);
    return o;
  }
  createBufferSource() {
    return new Source('buf');
  }
  createBuffer(_, length, sampleRate) {
    const d = new Float32Array(length);
    return { length, sampleRate, duration: length / sampleRate, getChannelData: () => d };
  }
  resume() {}
  suspend() {}
}

globalThis.AudioContext = FakeContext;
globalThis.performance ??= { now: () => 0 };
const { unlock, engine } = await import('../App/wwwroot/sound.js');
const { hearFinds, findsAdded } = await import('../App/wwwroot/cues.js');
unlock();
const ctx = engine().ctx;

const find = (resource, count) => ({
  resource,
  name: resource,
  category: 'food',
  count,
  kg: count,
  quantity: `×${count}`,
});
const underway = (...finds) => ({ kind: 'gather', finds });

/** Plays a chunk's finds as the page does when the chunk shows, at the context's time now; returns the starts it made. */
function chunk(before, after, now) {
  ctx.currentTime = now;
  started.length = 0;
  hearFinds(before, after);
  return [...started];
}

test('a find counts once, whether a new resource or one more of a resource already found', () => {
  assert.equal(findsAdded(underway(), underway(find('berries', 1))), 1);
  assert.equal(findsAdded(underway(find('berries', 1)), underway(find('berries', 3), find('sticks', 1))), 3);
  assert.equal(findsAdded(null, underway(find('berries', 2))), 2);
  assert.equal(findsAdded(underway(find('berries', 2)), underway(find('berries', 2))), 0);
  assert.equal(findsAdded({ kind: 'gather', finds: null }, { kind: 'gather', finds: null }), 0);
});

test('one find sounds one cue, the moment its chunk shows', () => {
  const starts = chunk(underway(), underway(find('berries', 1)), 5);
  assert.equal(starts.length, 1);
  assert.equal(starts[0], 5);
});

test('each find in a chunk sounds its own cue, the first at once and the rest just after', () => {
  const starts = chunk(underway(find('berries', 1)), underway(find('berries', 2), find('sticks', 2)), 9);
  assert.equal(starts.length, 3);
  assert.equal(starts[0], 9);
  for (let i = 1; i < starts.length; i++) assert.ok(starts[i] > starts[i - 1] && starts[i] < 10, `${starts}`);
});

test('a chunk that finds nothing plays nothing', () => {
  assert.deepEqual(chunk(underway(find('berries', 2)), underway(find('berries', 2)), 12), []);
  assert.deepEqual(chunk(underway(), underway(), 13), []);
});

test("only a forage's finds are heard", () => {
  assert.deepEqual(chunk({ kind: 'make' }, { kind: 'make', finds: [find('berries', 1)] }, 14), []);
});
