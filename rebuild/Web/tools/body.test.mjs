// The body felt on the map and in the sound (body-feel.js, body-fx.js): run with
//   node --test tools/body.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { feelOf, NOTHING, createNoticing, STEPS, asleepIn, SLEEP_MUFFLE_LEVEL } from '../App/wwwroot/body-feel.js';
import {
  LAYERS,
  drawBody,
  createTwitch,
  createShake,
  createPulse,
  createSleep,
  createBlink,
  bobOf,
  createBob,
} from '../App/wwwroot/body-fx.js';
import { createListener, breathKind } from '../App/wwwroot/body-sound.js';

const view = ({ core = 98.6, blood = 1, effects = [], fireF = 0, withoutFireF = 30 } = {}) => ({
  body: { coreTempF: core, bloodPct: blood, effects: effects.map(([name, severity]) => ({ name, severity })) },
  feels: {
    totalF: withoutFireF + fireF,
    terms: [{ name: 'Air', deltaF: 10 }, ...(fireF ? [{ name: 'Fire', deltaF: fireF }] : [])],
  },
});
const FEELINGS = [
  'frost',
  'warm',
  'severe',
  'shiver',
  'spent',
  'thirst',
  'starve',
  'bleed',
  'muffle',
  'heart',
  'breath',
];

test('a fine body feels nothing: no feeling shows and no body sound is heard', () => {
  const f = feelOf(view(), { walking: true });
  for (const k of FEELINGS) assert.equal(f[k], 0, k);
  assert.deepEqual(NOTHING, feelOf(view()));
});

test('the cold grows at every step down from 98.2°F and is full by 89.5°F', () => {
  let last = -1;
  for (let core = 98.6; core >= 88; core -= 0.2) {
    const f = feelOf(view({ core }));
    assert.ok(f.frost >= last, `${core.toFixed(1)}°F`);
    last = f.frost;
  }
  assert.equal(feelOf(view({ core: 98.4 })).frost, 0);
  assert.equal(feelOf(view({ core: 89.5 })).frost, 1);
});

test("the feelings come from the Sim's own effects and deprivations, at their severity", () => {
  const f = feelOf(
    view({
      effects: [
        ['Shivering', 0.4],
        ['Tired', 0.3],
        ['Thirsty', 0.6],
        ['Hungry', 0.2],
      ],
    }),
  );
  assert.deepEqual([f.shiver, f.spent, f.thirst, f.starve], [0.4, 0.3, 0.6, 0.2]);
  assert.equal(feelOf(view({ effects: [['Hypothermic', 0.5]] })).severe, 1);
});

test('a fire warming the body shows as warmth, and holds back the frost', () => {
  const cold = feelOf(view({ core: 94 })),
    byFire = feelOf(view({ core: 94, fireF: 20 }));
  assert.equal(byFire.warm, 1);
  assert.ok(byFire.frost < cold.frost * 0.5);
});

test('a fire on a mild day gives no glow, and none while sweating or overheated', () => {
  assert.ok(feelOf(view({ fireF: 20, withoutFireF: 60 })).warm < 0.01);
  assert.equal(feelOf(view({ core: 94, fireF: 20, withoutFireF: 30 })).warm, 1);
  assert.equal(feelOf(view({ fireF: 20, effects: [['Sweating', 0.3]] })).warm, 0);
  assert.equal(feelOf(view({ fireF: 20, effects: [['Hyperthermia', 0.3]] })).warm, 0);
});

test('blood lost shows from 2% and is full at half; it quickens the heart', () => {
  assert.equal(feelOf(view({ blood: 0.99 })).bleed, 0);
  assert.equal(feelOf(view({ blood: 0.5 })).bleed, 1);
  assert.ok(feelOf(view({ blood: 0.6 })).heartBpm > 120);
});

test('breathing is about 12 a minute at rest and 16 walking, faster shivering, slower in deep cold', () => {
  assert.equal(feelOf(view()).breathPerMin, 12);
  assert.equal(feelOf(view(), { walking: true }).breathPerMin, 16);
  assert.ok(feelOf(view({ effects: [['Shivering', 1]] })).breathPerMin > 16);
  assert.ok(feelOf(view({ core: 87 })).breathPerMin < 12);
});

test('a body sound comes in when it worsens a step, fades in about 15 s, and comes back only on the next step', () => {
  const n = createNoticing(),
    at = [];
  at.push(n.update(0.4, 0.1));
  for (let s = 0; s < 15; s++) n.update(0.4, 1);
  at.push(n.heard);
  at.push(n.update(0.45, 0.1));
  at.push(n.update(0.65, 0.1));
  assert.ok(at[0] > 0.95, 'in at once');
  assert.ok(at[1] < 0.1, 'faded');
  assert.ok(at[2] < 0.1, 'no new step, no new notice');
  assert.ok(at[3] > 0.95, 'the next step');
});

test('easing back a step re-arms it, so getting worse again is noticed', () => {
  const n = createNoticing();
  n.update(0.4, 0.1);
  for (let s = 0; s < 20; s++) n.update(0.4, 1);
  n.update(STEPS[1] - 0.1, 0.1);
  assert.ok(n.update(0.4, 0.1) > 0.95);
});

// ---- the map's layers, on a stand-in canvas that counts what is painted ----

const canvas = () => {
  const c = { painted: 0, globalCompositeOperation: 'source-over', fillStyle: '', globalAlpha: 1 };
  for (const m of ['save', 'restore', 'translate', 'scale']) c[m] = () => {};
  c.fillRect = () => {
    c.painted++;
  };
  c.createRadialGradient = () => ({ addColorStop() {} });
  return c;
};

test('every layer has a name and paints nothing for a body that feels nothing', () => {
  assert.ok(LAYERS.length > 0);
  for (const l of LAYERS) assert.equal(typeof l.name, 'string');
  const c = canvas();
  drawBody(c, 800, 600, NOTHING, 0);
  assert.equal(c.painted, 0);
});

test('hunger and thirst at their worst leave the map in full colour: no layer paints for them', () => {
  const c = canvas();
  drawBody(
    c,
    800,
    600,
    feelOf(
      view({
        effects: [
          ['Hungry', 1],
          ['Thirsty', 1],
        ],
      }),
    ),
    0,
  );
  assert.equal(c.painted, 0);
});

test('each layer paints when its feeling is on, and leaves the canvas as it found it', () => {
  for (const l of LAYERS) {
    const c = canvas(),
      f = { ...NOTHING, [l.from]: 0.8 };
    drawBody(c, 800, 600, f, 0);
    assert.ok(c.painted > 0, l.name);
    assert.equal(c.globalCompositeOperation, 'source-over', l.name);
  }
});

test('a shiver twitches the walker a pixel at most, now and then, and never under reduced motion', () => {
  const t = createTwitch(),
    seen = new Set();
  for (let ms = 0; ms < 5000; ms += 16) seen.add(t.at({ ...NOTHING, shiver: 1 }, ms, false));
  assert.deepEqual([...seen].sort(), [-1, 0, 1]);
  const still = createTwitch();
  for (let ms = 0; ms < 2000; ms += 16) assert.equal(still.at({ ...NOTHING, shiver: 1 }, ms, true), 0);
  assert.equal(createTwitch().at(NOTHING, 100, false), 0);
});

test('a blow shakes the map briefly and then it holds still; reduced motion never shakes', () => {
  const s = createShake();
  s.start(1000);
  assert.ok(Array.from({ length: 10 }, (_, i) => s.at(1000 + i * 16, false)).some((o) => o.x !== 0 || o.y !== 0));
  assert.deepEqual(s.at(1000 + 500, false), { x: 0, y: 0 });
  const r = createShake();
  r.start(0);
  assert.deepEqual(r.at(50, true), { x: 0, y: 0 });
});

test("the heart's clock beats at the body's rate", () => {
  const p = createPulse();
  let beats = 0;
  for (let i = 0; i < 600; i++) if (p.step({ ...NOTHING, heartBpm: 120 }, 0.1).beat) beats++;
  assert.ok(beats >= 119 && beats <= 120, `${beats} beats in a minute at 120 bpm`);
});

test('a fine body is not heard, walking or standing', () => {
  const l = createListener();
  for (let i = 0; i < 100; i++) {
    const h = l.step(feelOf(view(), { walking: i < 50 }), false, 0.1);
    assert.equal(h.breath.level, 0);
    assert.equal(h.heart, 0);
    assert.equal(h.muffle, 0);
  }
});

test('the breath of a shivering body comes in, then fades as you get used to it', () => {
  const l = createListener(),
    f = feelOf(view({ core: 95, effects: [['Shivering', 0.6]] }));
  const first = l.step(f, false, 0.1).breath.level;
  let h;
  for (let i = 0; i < 300; i++) h = l.step(f, false, 0.1);
  assert.ok(first > 0.3, `heard at first: ${first}`);
  assert.ok(h.breath.level < first * 0.05, `faded after 30 s: ${h.breath.level}`);
});

test('stopping after a walk under strain brings the breath back, faster, and it settles', () => {
  const l = createListener(),
    walking = feelOf(view({ effects: [['Tired', 0.5]] }), { walking: true });
  for (let i = 0; i < 300; i++) l.step(walking, true, 0.1);
  const stopped = l.step(feelOf(view({ effects: [['Tired', 0.5]] })), false, 0.1);
  assert.ok(stopped.breath.level > 0.3, `winded: ${stopped.breath.level}`);
  assert.ok(stopped.breath.perMin > walking.breathPerMin, 'winded breathing is quicker');
});

test('a bleeding heart is heard and never fades', () => {
  const l = createListener(),
    f = feelOf(view({ blood: 0.6 }));
  let h;
  for (let i = 0; i < 600; i++) h = l.step(f, false, 0.1);
  assert.ok(h.heart > 0.7, `${h.heart}`);
});

test('the breath turns hard and calm again with a margin, never flickering between', () => {
  assert.equal(breathKind('calm', 0.5), 'calm');
  assert.equal(breathKind('calm', 0.7), 'hard');
  assert.equal(breathKind('hard', 0.5), 'hard');
  assert.equal(breathKind('hard', 0.3), 'calm');
});

test('asleep, the world is muffled to its sleep level, through a chosen sleep or one the body fell into; awake, not', () => {
  const sleeping = { ...view(), underway: { kind: 'sleep', label: 'Asleep', finished: false } };
  assert.ok(asleepIn(sleeping));
  assert.equal(feelOf(sleeping).muffle, SLEEP_MUFFLE_LEVEL);
  assert.equal(createListener().step(feelOf(sleeping), false, 0.016).muffle, SLEEP_MUFFLE_LEVEL);
  for (const awake of [
    { ...sleeping, underway: { ...sleeping.underway, finished: true } },
    { ...view(), underway: { kind: 'wait', finished: false } },
    view(),
  ]) {
    assert.ok(!asleepIn(awake));
    assert.equal(feelOf(awake).muffle, 0);
  }
  // a body worse off than sleep's muffle is heard as it is
  assert.equal(feelOf({ ...view({ core: 86 }), underway: sleeping.underway }).muffle, 1);
});

test('the sleep darkens the map nearly to black in a second or so, and waking clears it within a second or two', () => {
  const sleep = createSleep(),
    play = (asleep, s) => {
      let k = 0;
      for (let t = 0; t < s; t += 1 / 60) k = sleep.step(asleep, 1 / 60, false);
      return k;
    };
  assert.equal(sleep.step(false, 1 / 60, false), 0);
  const dozing = sleep.step(true, 1 / 60, false);
  assert.ok(dozing > 0 && dozing < 0.1, 'it eases in, not at once');
  assert.ok(play(true, 1.5) > 0.95);
  assert.ok(play(false, 1.5) < 0.05);
  assert.equal(sleep.step(true, 1 / 60, true), 1, 'reduced motion: at once');
  assert.equal(sleep.step(false, 1 / 60, true), 0);
});

test("the walker's bob slows and dips deeper as the pack fills, and an empty pack bobs as it always did", () => {
  assert.deepEqual(bobOf(0), { msPerRad: 80, px: 2 });
  const fills = [0, 0.25, 0.5, 0.75, 1];
  for (let i = 1; i < fills.length; i++) {
    assert.ok(bobOf(fills[i]).msPerRad > bobOf(fills[i - 1]).msPerRad, `slower at ${fills[i]}`);
    assert.ok(bobOf(fills[i]).px > bobOf(fills[i - 1]).px, `deeper at ${fills[i]}`);
  }
  assert.deepEqual(bobOf(1.4), bobOf(1), 'overloaded is no slower than full');
  assert.deepEqual(bobOf(-1), bobOf(0));
});

test('the bob never jumps when the pack changes, stands still when not walking, and never moves under reduced motion', () => {
  const b = createBob();
  let last = 0;
  for (let i = 0; i < 200; i++) {
    const fill = i < 100 ? 0 : 1,
      y = b.at(fill, true, 16, false);
    assert.ok(Math.abs(y - last) <= bobOf(1).px * 0.5, `frame ${i}: ${last} -> ${y}`);
    assert.ok(y >= 0 && y <= bobOf(fill).px + 1e-9);
    last = y;
  }
  assert.equal(b.at(1, false, 16, false), 0);
  const r = createBob();
  for (let i = 0; i < 100; i++) assert.equal(r.at(i < 50 ? 0 : 1, true, 16, true), 0);
});

test('a harder blow shakes further and longer, and only nearly dying adds the shock', () => {
  const reach = (sev) => {
    const s = createShake();
    s.start(0, sev);
    let far = 0,
      last = 0;
    for (let ms = 0; ms < 1000; ms += 4) {
      const o = s.at(ms, false);
      far = Math.max(far, Math.abs(o.x), Math.abs(o.y));
      if (o.x || o.y) last = ms;
    }
    return { far, last };
  };
  const graze = reach(0.2),
    heavy = reach(0.65);
  assert.ok(graze.far <= 5 && heavy.far >= 7, `graze ${graze.far} px, heavy ${heavy.far} px`);
  assert.ok(heavy.last > graze.last, 'a heavy blow shakes longer');
  const g = createShake();
  g.start(0, 0.65);
  assert.equal(g.shock(50), null);
  const d = createShake();
  d.start(0, 1);
  assert.match(d.shock(50), /^rgba\(255/);
  assert.match(d.shock(600), /^rgba\(4/);
  assert.equal(d.shock(2000), null);
});

test("a spent body's blink dims the world rather than shutting it", () => {
  const b = createBlink();
  let darkest = 0;
  for (let ms = 0; ms < 20000; ms += 10) darkest = Math.max(darkest, b.at({ ...NOTHING, spent: 1 }, ms, false));
  assert.ok(darkest > 0.3 && darkest <= 0.35, `${darkest}`);
});
