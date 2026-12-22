// darkness.js, the night over the map: run with
//   node --test tools/darkness.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { nightRGB, flamesSeen, NIGHT_RGB } from '../App/wwwroot/darkness.js';

test('the night multiplies by nothing in full light, and by a deeper blue the darker it is', () => {
  assert.deepEqual(nightRGB(0), [255, 255, 255]);
  assert.deepEqual(nightRGB(1), NIGHT_RGB);
  for (let i = 1; i <= 10; i++) {
    const [r, g, b] = nightRGB(i / 10),
      before = nightRGB((i - 1) / 10);
    assert.ok(r < before[0] && g < before[1] && b < before[2], `darker at ${i / 10}`);
    assert.ok(b > g && g > r, `blue at ${i / 10}`);
  }
});

const place = (x, y, fire) => ({ x, y, fire });
const sighting = (x, y, holdsLitTorch, minute = 100) => ({ x, y, minute, holdsLitTorch });
const seen = ({ places = [], sightings = [], holdsLitTorch = false }) =>
  flamesSeen({ minute: 100, holdsLitTorch, map: { places, sightings } }, { x: 5.5, y: 5 }, (x) => x < 10);

test('each burning fire in sight lights its tile; a cold one, embers and a remembered fire light nothing', () => {
  const places = [place(1, 1, 'Roaring'), place(2, 1, 'Igniting'), place(3, 1, 'Embers'), place(4, 1, 'Cold')];
  assert.deepEqual(seen({ places: [...places, place(5, 1, null), place(12, 1, 'Roaring')] }), [
    { x: 1, y: 1 },
    { x: 2, y: 1 },
  ]);
});

test('a lit torch lights where its carrier is: the player as drawn mid-step, another where they are seen now', () => {
  assert.deepEqual(seen({}), []);
  assert.deepEqual(seen({ holdsLitTorch: true }), [{ x: 5.5, y: 5 }]);
  const sightings = [sighting(3, 3, true), sighting(4, 4, false), sighting(12, 3, true), sighting(2, 2, true, 90)];
  assert.deepEqual(seen({ sightings }), [{ x: 3, y: 3 }]);
});
