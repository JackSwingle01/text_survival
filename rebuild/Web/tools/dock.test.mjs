// The order of the dock's buttons, run with
//   node --test tools/dock.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { dockOrder, featureSlot } from '../App/wwwroot/util.js';

const slots = (...names) => dockOrder(names.map((slot) => ({ slot }))).map((e) => e.slot);

test('fire, camp, wait, sleep, the tile’s work in its own order, make, then people', () => {
  assert.deepEqual(slots('person', 'fire', 'person', 'carcass', 'forage', 'camp', 'sleep', 'wait', 'make'), [
    'fire',
    'camp',
    'wait',
    'sleep',
    'carcass',
    'forage',
    'make',
    'person',
    'person',
  ]);
});

test('a slot the order does not name is this tile’s work', () => {
  assert.deepEqual(slots('person', 'make', 'something new', 'drink', 'sleep'), [
    'sleep',
    'something new',
    'drink',
    'make',
    'person',
  ]);
});

test('two of one slot keep the order they came in', () => {
  const two = [
    { slot: 'person', name: 'Ash' },
    { slot: 'person', name: 'Reed' },
  ];
  assert.deepEqual(dockOrder(two), two);
});

test('a person goes with people, an animal with this tile’s work', () => {
  assert.equal(featureSlot({ kind: 'agent', menu: [{ kind: 'talk' }] }), 'person');
  assert.equal(featureSlot({ kind: 'agent', menu: [{ kind: 'hunt' }] }), 'agent');
  assert.equal(featureSlot({ kind: 'carcass', menu: [{ kind: 'butcher' }] }), 'carcass');
});
