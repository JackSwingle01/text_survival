import { test } from 'node:test';
import assert from 'node:assert/strict';
import { isArrow, walkDir } from '../App/wwwroot/keys.js';
import { keyName, layoutShiftScore, measure, unpressed, reportHtml, twiceDiff } from './steady.mjs';

const shift = (t, value, step = 's', recent = false) => ({ t, value, recent, step, sources: ['#x moved 0,10 px'] });
const BOXES = {
  top: [0, 0, 390, 44],
  map: [0, 44, 390, 479],
  panels: null,
  dock: [0, 544, 390, 120],
  narrative: [0, 523, 390, 21],
};
/** A frame as RECORDER writes it: the player's tile at the map's middle, nothing covering the map. */
const frame = (step, over = {}) => ({
  t: 0,
  step,
  boxes: BOXES,
  centre: [195, 283],
  world: [-1000, -1000],
  player: [171, 259, 48],
  picked: null,
  at: '10,10',
  walking: false,
  covers: [],
  ...over,
});

test("a shift within 500 ms of input is the user's own and does not count", () => {
  assert.equal(layoutShiftScore([shift(0, 0.3, 's', true)]).score, 0);
});

test("the score is the worst window: a second's quiet ends one, and none runs past five seconds", () => {
  assert.equal(layoutShiftScore([shift(0, 0.05), shift(500, 0.05), shift(2000, 0.08)]).score, 0.1);
  const steady = Array.from({ length: 12 }, (_, i) => shift(i * 900, 0.01));
  assert.ok(layoutShiftScore(steady).score < 0.07); // twelve shifts, but no window holds more than six
});

test('a step in the worst window over 0.1 is red; the rest of the page is not', () => {
  const r = measure({ frames: [frame('load'), frame('a'), frame('b')], shifts: [shift(0, 0.2, 'a')] });
  assert.match(r.steps.find((s) => s.step === 'a').problems[0], /^layout shift/);
  assert.deepEqual(r.steps.find((s) => s.step === 'b').problems, []);
});

test('a panel that hides the dock and grows the map is red, with what changed', () => {
  const opened = { ...BOXES, map: [0, 44, 390, 591], dock: null, narrative: [0, 635, 390, 21] };
  const r = measure({ frames: [frame('load'), frame('open', { boxes: opened })], shifts: [] });
  assert.deepEqual(r.steps[1].problems, [
    'box: map resized 390×479 → 390×591',
    'box: dock hidden (390×120 at 0,544 → hidden)',
    'box: narrative moved 0,112 px',
  ]);
});

test('the page assembling as it loads is left to the layout shift score', () => {
  const r = measure({
    frames: [frame('load'), frame('load', { boxes: { ...BOXES, top: [0, 0, 390, 0] } })],
    shifts: [],
  });
  assert.deepEqual(r.steps[0].problems, []);
});

test('a camera that moves while the player stays clear of every cover is red', () => {
  const r = measure({
    frames: [frame('load'), frame('look', { world: [-1000, -1080], player: [171, 179, 48] })],
    shifts: [],
  });
  assert.match(r.steps[1].problems[0], /^camera: moved 80 px though the player stayed in view/);
});

test('a camera that moves to keep the player out from under a sheet is not', () => {
  const sheet = [0, 283, 390, 240];
  const r = measure({
    frames: [frame('load'), frame('look', { world: [-1000, -1080], player: [171, 179, 48], covers: [sheet] })],
    shifts: [],
  });
  assert.deepEqual(r.steps[1].problems, []);
  assert.equal(r.steps[1].camera, 'moved 80 px (to keep the player in view)');
});

test('on a panned map a camera that moves while the picked tile stays clear is red, wherever the player is', () => {
  const sheet = [0, 283, 390, 240];
  const panned = { panned: true, world: [-1000, -1080], player: [171, 179, 48], covers: [sheet] };
  const picked = measure({ frames: [frame('load'), frame('pick', { ...panned, picked: [219, 99, 48] })], shifts: [] });
  assert.match(picked.steps[1].problems[0], /^camera: moved 80 px though the picked tile stayed in view/);
  const closed = measure({ frames: [frame('load'), frame('close', panned)], shifts: [] });
  assert.match(closed.steps[1].problems[0], /^camera: moved 80 px on a panned map with nothing picked/);
});

test("the world moving with a canvas that moved is the box check's, not the camera's", () => {
  const r = measure({
    frames: [frame('load'), frame('grow', { centre: [195, 339], world: [-1000, -944] })],
    shifts: [],
  });
  assert.equal(r.steps[1].camera, 'still');
});

test('a walk may move the camera, and says how far it went in one frame', () => {
  const r = measure({
    frames: [
      frame('load'),
      frame('walk', { walking: true, world: [-1010, -1000] }),
      frame('walk', { walking: true, world: [-1030, -1000] }),
      frame('walk', { at: '11,10', world: [-1048, -1000] }),
    ],
    shifts: [],
  });
  assert.deepEqual(r.steps[1].problems, []);
  assert.equal(r.steps[1].camera, 'moved 48 px (a walk; biggest step in one frame 20 px)');
});

test('a walk that leaves a tile picked is red', () => {
  const r = measure({
    frames: [
      frame('load', { picked: [267, 259, 48] }),
      frame('walk', { walking: true, world: [-1048, -1000], picked: [219, 259, 48] }),
      frame('walk', { at: '11,10', world: [-1048, -1000], picked: [219, 259, 48] }),
    ],
    shifts: [],
  });
  assert.deepEqual(r.steps[1].problems, ['camera: a walk left a tile picked']);
});

test('a camera that turns back once the walker lands is red', () => {
  const r = measure({
    frames: [
      frame('load'),
      frame('walk', { walking: true, world: [-1024, -1000] }),
      frame('walk', { walking: true, world: [-1048, -1000] }),
      frame('walk', { at: '11,10', world: [-1018, -1000] }),
    ],
    shifts: [],
  });
  assert.deepEqual(r.steps[1].problems, ['camera: turned back 30 px once the walk landed']);
});

test('a walk on a panned map that brings the camera past the player and back again is red', () => {
  const walk = (worlds) =>
    measure({
      frames: [
        frame('pan', { panned: true, world: [-1200, -1000] }),
        ...worlds.map((x) => frame('walk', { walking: true, world: [x, -1000] })),
        frame('walk', { at: '9,10', world: [-952, -1000] }),
      ],
      shifts: [],
    }).steps[1].problems;
  assert.deepEqual(walk([-1100, -1000, -960]), []);
  assert.deepEqual(walk([-1100, -920, -940]), ['camera: went back 32 px on its way to the player']);
});

test('a key press is named by what it does: the walk letters as one, the arrows as one, a chord by its letter', () => {
  const name = (key, held = {}) => keyName({ key, ...held });
  assert.deepEqual(
    ['w', 'A', 's', 'D'].map((k) => name(k)),
    ['walk', 'walk', 'walk', 'walk'],
  );
  // It runs in the page, so it can't ask keys.js what the page's keys are: it must agree with it instead.
  for (const k of [...'abcdefghijklmnopqrstuvwxyz ', 'ArrowUp', 'ArrowLeft', 'Enter', 'Escape']) {
    assert.equal(name(k) === 'walk', !!walkDir(k), k);
    assert.equal(name(k) === 'arrow', isArrow(k), k);
  }
  assert.deepEqual([name('ArrowUp'), name('7'), name(' '), name('B')], ['arrow', 'digit', 'space', 'b']);
  assert.deepEqual([name('s', { ctrlKey: true }), name('S', { metaKey: true })], ['ctrl+s', 'ctrl+s']);
});

test('a camera that centres the walker first and then glides on after it has not turned back', () => {
  const r = measure({
    frames: [
      frame('load'),
      frame('walk', { walking: true, world: [-850, -1000] }),
      frame('walk', { walking: true, world: [-870, -1000] }),
      frame('walk', { at: '11,10', world: [-880, -1000] }),
    ],
    shifts: [],
  });
  assert.deepEqual(r.steps[1].problems, []);
});

test('the actions offered that no step pressed are listed once, in order, with where they were offered', () => {
  const offered = [
    { what: 'verb:wait', where: 'start' },
    { what: 'open:body', where: 'start' },
    { what: 'verb:eat', where: 'fed' },
    { what: 'verb:wait', where: 'fed' },
  ];
  assert.deepEqual(unpressed(offered, [{ what: 'open:body' }]), ['verb:eat (fed)', 'verb:wait (start, fed)']);
  // With the step, the first in each scene after which it was offered.
  const stepped = [
    { what: 'verb:build', where: 'start', step: 'forage' },
    { what: 'verb:build', where: 'start', step: 'wait' },
  ];
  assert.deepEqual(unpressed(stepped, []), ['verb:build (start from "forage")']);
});

test('the report puts red first and escapes what the page wrote', () => {
  const step = {
    step: 'tap <b>',
    counted: 0,
    exempt: 0,
    shifts: [],
    boxes: ['dock hidden'],
    camera: 'still',
    problems: ['box: dock hidden'],
  };
  const html = reportHtml([{ viewport: '390×664', scenes: [{ scene: 'start', score: 0, steps: [step] }] }], {
    unpressed: ['verb:eat'],
  });
  assert.match(html, /<h2>Red \(1\)<\/h2><ul><li>390×664 · start · tap &lt;b&gt;<\/li>/);
  assert.match(html, /Never pressed \(1\)/);
  assert.match(html, /<td class="bad">dock hidden<\/td>/);
});

const snap = (over = {}) => ({
  drawer: null,
  trip: null,
  veil: null,
  row: null,
  minute: 540,
  at: '10,10',
  sent: ['verb:walk'],
  ...over,
});

test('pressing twice that did what pressing once did is no difference', () => {
  assert.deepEqual(twiceDiff(snap({ drawer: 'body' }), snap({ drawer: 'body' })), []);
});

test('a second press that undid the first, or pressed what the first brought up, is named', () => {
  assert.deepEqual(twiceDiff(snap({ drawer: 'body' }), snap()), ['left no drawer where once left body']);
  assert.deepEqual(twiceDiff(snap({ drawer: 'pack', row: 'g:5:boots' }), snap({ drawer: 'pack' })), [
    'left no row where once left g:5:boots',
  ]);
  assert.deepEqual(
    twiceDiff(snap({ trip: 'east' }), snap({ trip: 'east', sent: ['verb:walk', 'verb:walk'], at: '11,10' })),
    ['sent verb:walk again', 'stood at 11,10 where once stood at 10,10'],
  );
  assert.deepEqual(
    twiceDiff(snap(), snap({ sent: ['verb:walk', 'verb:wait'], minute: 550 }), { once: 530, twice: 530 }),
    ['sent verb:wait again', 'took 20 minutes where once took 10'],
  );
});

test('the clock is compared by the minutes a step took, from wherever a stop timed by the wall clock left it', () => {
  assert.deepEqual(twiceDiff(snap({ minute: 60 }), snap({ minute: 32 }), { once: 30, twice: 2 }), []);
  assert.deepEqual(twiceDiff(snap({ minute: 60 }), snap({ minute: 62 }), { once: 30, twice: 2 }), [
    'took 60 minutes where once took 30',
  ]);
  assert.deepEqual(
    twiceDiff(snap({ minute: 60 }), snap({ minute: 61 }), null),
    [],
    'a step ended by a stop the wall clock timed',
  );
});
