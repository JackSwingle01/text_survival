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

const place = (x, y, fireLightTiles) => ({ x, y, fireLightTiles });
const sighting = (x, y, torchLightTiles) => ({ x, y, torchLightTiles });
const seen = ({ places = [], sightings = [], torchLightTiles = 0 }) =>
  flamesSeen({ torchLightTiles, map: { places, sightings } }, { x: 5.5, y: 5 });

test('each burning fire lights as far as the Sim says; one that gives no light, or is only remembered, lights nothing', () => {
  assert.deepEqual(seen({ places: [place(1, 1, 3.5), place(2, 1, 0), place(3, 1, 6)] }), [
    { x: 1, y: 1, tiles: 3.5 },
    { x: 3, y: 1, tiles: 6 },
  ]);
});

test('a lit torch lights where its carrier is: the player as drawn mid-step, another where they are seen', () => {
  assert.deepEqual(seen({}), []);
  assert.deepEqual(seen({ torchLightTiles: 2 }), [{ x: 5.5, y: 5, tiles: 2 }]);
  // A sighting with no torch leaves the field out.
  assert.deepEqual(seen({ sightings: [sighting(3, 3, 2), sighting(4, 4, undefined)] }), [{ x: 3, y: 3, tiles: 2 }]);
});
