// What a key is to the page, away from the DOM: run with
//   node --test tools/keys.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { walkDir, isArrow, isSaveKey, heldArrows, keepsKeys } from '../App/wwwroot/keys.js';

test('W, A, S and D walk north, west, south and east, with Caps Lock on too', () => {
  for (const [key, dir] of [
    ['w', 'north'],
    ['a', 'west'],
    ['s', 'south'],
    ['d', 'east'],
  ]) {
    assert.equal(walkDir(key), dir);
    assert.equal(walkDir(key.toUpperCase()), dir);
  }
  for (const key of ['ArrowUp', 'ArrowLeft', ' ', 'f', 'Shift']) assert.equal(walkDir(key), undefined, key);
});

test('an arrow is an arrow, and no letter is', () => {
  for (const key of ['ArrowUp', 'ArrowRight', 'ArrowDown', 'ArrowLeft']) assert.equal(isArrow(key), true, key);
  for (const key of ['w', 'Enter', 'Up']) assert.equal(isArrow(key), false, key);
});

test('Ctrl+S and Cmd+S save, with Caps Lock on too; S alone and other chords do not', () => {
  const press = (key, held = {}) => ({ key, ctrlKey: false, metaKey: false, altKey: false, shiftKey: false, ...held });
  assert.equal(isSaveKey(press('s', { ctrlKey: true })), true);
  assert.equal(isSaveKey(press('s', { metaKey: true })), true);
  assert.equal(isSaveKey(press('S', { ctrlKey: true })), true);
  assert.equal(isSaveKey(press('s')), false);
  assert.equal(isSaveKey(press('s', { ctrlKey: true, altKey: true })), false, 'AltGr on Windows is Ctrl+Alt');
  assert.equal(isSaveKey(press('S', { ctrlKey: true, shiftKey: true })), false, "the browser's own chord");
  assert.equal(isSaveKey(press('a', { ctrlKey: true })), false);
});

test('a held arrow points until it is released, two point diagonally, and opposites cancel', () => {
  const arrows = heldArrows();
  assert.equal(arrows.dir(), null);
  arrows.press('ArrowRight');
  assert.deepEqual(arrows.dir(), { x: 1, y: 0 });
  arrows.press('ArrowUp');
  const { x, y } = arrows.dir();
  assert.ok(x > 0 && y < 0 && Math.abs(Math.hypot(x, y) - 1) < 1e-9, 'a diagonal is no faster');
  arrows.release('ArrowRight');
  assert.deepEqual(arrows.dir(), { x: 0, y: -1 });
  arrows.press('ArrowDown');
  assert.equal(arrows.dir(), null, 'up and down at once');
  arrows.release('ArrowUp');
  assert.deepEqual(arrows.dir(), { x: 0, y: 1 });
  arrows.clear();
  assert.equal(arrows.dir(), null);
  arrows.release('ArrowDown');
  assert.equal(arrows.dir(), null, 'a release after a clear');
});

/** An element as keepsKeys reads one: whether it is a field, and how its content overflows. */
const element = ({ field = false, content = 100, overflowY = 'visible' } = {}) => ({
  matches: () => field,
  clientHeight: 100,
  scrollHeight: content,
  clientWidth: 100,
  scrollWidth: 100,
  ownerDocument: { defaultView: { getComputedStyle: () => ({ overflowY, overflowX: 'visible' }) } },
});

test('a field keeps every key, and a focused list that scrolls keeps the arrows only', () => {
  const field = element({ field: true }),
    list = element({ content: 400, overflowY: 'auto' });
  for (const key of ['w', 'ArrowUp', ' ', 'g']) assert.equal(keepsKeys(field, key), true, key);
  assert.equal(keepsKeys(list, 'ArrowDown'), true);
  assert.equal(keepsKeys(list, 'w'), false);
  assert.equal(keepsKeys(element({ overflowY: 'auto' }), 'ArrowDown'), false, 'nothing to scroll');
  assert.equal(keepsKeys(element({ content: 400 }), 'ArrowDown'), false, 'a button clipped by nothing');
  assert.equal(keepsKeys({}, 'ArrowDown'), false, 'the document itself');
});
