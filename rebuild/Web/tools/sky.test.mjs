// sky.js, the map's light while time passes: run with
//   node --test tools/sky.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { lightOf, createSky } from '../App/wwwroot/sky.js';

// A night as the Sim's clock gives it, a minute at a time from 18:00: dusk, last light, night, dawn, day.
const DUSK_FROM = 19 * 60,
  DARK_AT = 21 * 60,
  LIGHT_AT = 29 * 60,
  DAY_AT = 31 * 60;
// The Sim's clock turns to night before the dim reaches 1.
const dimAt = (m) =>
  m < DUSK_FROM
    ? 0
    : m < DARK_AT
      ? (m - DUSK_FROM) / (DARK_AT - DUSK_FROM)
      : m < LIGHT_AT
        ? 1
        : m < DAY_AT
          ? (DAY_AT - m) / (DAY_AT - LIGHT_AT)
          : 0;
const phaseAt = (m) => {
  const dim = dimAt(m);
  if (dim > 0.9) return 'night';
  if (dim <= 0) return 'day';
  if (m >= LIGHT_AT) return 'dawn';
  return dim < 0.5 ? 'dusk' : 'lastlight';
};
const clockAt = (m) => ({ dimLevel: dimAt(m), light: phaseAt(m) });
const KEYS = ['night', 'dusk', 'dawn'];
const biggestStep = (a, b) => Math.max(...KEYS.map((k) => Math.abs(a[k] - b[k])));

test("the light is the clock's: night with the dim, warm at dusk and at dawn, warmest between day and dark", () => {
  assert.deepEqual(lightOf({ dimLevel: 0, light: 'day' }), { night: 0, dusk: 0, dawn: 0 });
  assert.deepEqual(lightOf({ dimLevel: 1, light: 'night' }), { night: 0.6, dusk: 0, dawn: 0 });
  assert.ok(lightOf({ dimLevel: 0.3, light: 'dusk' }).dusk > 0);
  assert.ok(lightOf({ dimLevel: 0.7, light: 'lastlight' }).dusk > 0);
  assert.equal(lightOf({ dimLevel: 0.5, light: 'dusk' }).dawn, 0);
  for (const [phase, k] of [
    ['dawn', 'dawn'],
    ['dusk', 'dusk'],
  ]) {
    const warm = (d) => lightOf({ dimLevel: d, light: phase })[k];
    assert.ok(warm(0.5) > warm(0.9) && warm(0.5) > warm(0.1), phase);
    assert.ok(
      warm(0.9) < 1e-9 && warm(0.01) < 0.01,
      `${phase} warms from nothing at full sight and fades to nothing at night`,
    );
  }
});

// The page's run: the first act's view lands with no minute played, then each chunk lands with
// the minute played held where the last chunk ended, and the minutes play out a frame at a time.
function playNight(chunk, { framesPerChunk = chunk, twoViewsAFrame = false } = {}) {
  const sky = createSky(),
    drawn = [];
  let minute = 18 * 60;
  const draw = (view, played) => drawn.push({ at: played ?? view, light: sky.at(clockAt(view), view, played) });
  draw(minute, null); // before the verb
  minute += 1;
  draw(minute, null); // the first act
  while (minute < 32 * 60) {
    const before = minute;
    if (twoViewsAFrame) sky.at(clockAt(minute + chunk), minute + chunk, before); // a view drawn by no frame
    minute += chunk;
    for (let f = 0; f <= framesPerChunk; f++) draw(minute, before + ((minute - before) * f) / framesPerChunk);
  }
  draw(minute, null); // the verb over, nothing played
  draw(minute, null); // the same view again, as a stop that adds no minutes draws it
  return drawn;
}

test("across a night's chunks the light eases, with no jump where one chunk meets the next", () => {
  for (const chunk of [10, 70, 280]) {
    const drawn = playNight(chunk);
    for (let i = 2; i < drawn.length; i++) {
      const step = biggestStep(drawn[i - 1].light, drawn[i].light);
      // a frame moves the light no more than a minute of the clock does: the ramps here are 120 minutes long
      assert.ok(step <= 0.006, `chunk ${chunk}, frame ${i} at minute ${drawn[i].at}: ${step.toFixed(4)}`);
    }
    // and it gets there: dark at midnight, and day again after dawn
    assert.ok(
      drawn.some((d) => d.light.night === 0.6),
      `chunk ${chunk} reaches the dark`,
    );
    assert.deepEqual(drawn.at(-1).light, { night: 0, dusk: 0, dawn: 0 });
  }
});

test('a chunk no frame drew still eases from what was last drawn', () => {
  const drawn = playNight(70, { twoViewsAFrame: true });
  for (let i = 2; i < drawn.length; i++)
    assert.ok(biggestStep(drawn[i - 1].light, drawn[i].light) < 0.01, `frame ${i}`);
});

test("with no minute played the view's own light is drawn at once: a game loaded, a look", () => {
  const sky = createSky();
  sky.at(clockAt(12 * 60), 12 * 60, null);
  assert.deepEqual(sky.at(clockAt(24 * 60), 24 * 60, null), lightOf(clockAt(24 * 60)));
});
