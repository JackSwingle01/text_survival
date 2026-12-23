// The dock's buttons, their order and their icons, run with
//   node --test tools/dock.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { dockVerbs } from '../App/wwwroot/dock.js';
import { hereFeature } from '../App/wwwroot/features.js';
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

const verb = (id, kind, label, more = {}) => ({ id, kind, label, minutes: 1, refused: null, ...more });
const menuOf = (kind) => [verb(`${kind}-1`, kind, 'One way'), verb(`${kind}-2`, kind, 'Another')];
const feature = (kind, menu, more = {}) => ({
  kind,
  name: kind,
  conditions: [],
  action: null,
  interact: true,
  menu,
  icon: null,
  unfinished: kind === 'pile' ? [] : null,
  ...more,
});
/** The view of a tile off camp, or the camp's own, as far as the dock and the Here drawer read it. */
const viewOf = (locationFeatures, { camp = false } = {}) => ({
  place: { camp },
  fire: null,
  forage: null,
  locationFeatures,
  tile: [],
  make: [],
});

/** The icon a piece of the page is drawn with: its first glyph. */
const iconIn = (html) => /material-symbols-outlined [^>]*>([a-z0-9_]+)</.exec(html)?.[1];
const buttonWith = (v, attr) =>
  dockVerbs(v)
    .split('</button>')
    .find((b) => b.includes(attr));
/** The dock's button that opens this menu. */
const opens = (v, open) => buttonWith(v, `data-open="${open}"`);

for (const [what, verbs, open] of [
  ['pile', 'take', 'feature:0'],
  ['rack', 'puton', 'camp'],
  ['cache', 'take', 'camp'],
  ['carcass', 'butcher', 'feature:0'],
  ['body', 'searchbody', 'feature:0'],
  ['snare', 'checksnare', 'feature:0'],
])
  test(`a ${what}’s dock button shows the icon its Here row does`, () => {
    const it = feature(what, menuOf(verbs)),
      v = viewOf([it]);
    const row = iconIn(hereFeature(v, it));
    assert.ok(row);
    assert.equal(iconIn(opens(v, open)), row);
  });

test('on the camp’s own tile the button is the camp’s, not its first thing’s', () => {
  const v = viewOf([feature('rack', menuOf('puton'))], { camp: true });
  assert.match(opens(v, 'camp'), />Camp</);
  assert.equal(iconIn(opens(v, 'camp')), 'cabin');
});

test('a picture the host sends is the one both show, a forage ground’s and a den’s among them', () => {
  for (const [icon, glyph] of [
    ['ui/foraging', 'eco'],
    ['ui/target', 'my_location'],
  ]) {
    const pool = feature('pool', menuOf('raidden'), { icon }),
      v = viewOf([pool]);
    assert.equal(iconIn(opens(v, 'feature:0')), glyph);
    assert.equal(iconIn(hereFeature(v, pool)), glyph);
  }
});

test('a pile’s Here row names its unfinished work, which no take in its menu does', () => {
  const pile = feature('pile', [], { unfinished: ['unfinished: stone club'] });
  assert.match(hereFeature(viewOf([pile]), pile), /unfinished: stone club/);
});

test('a one-press button opens no menu, so it shows what the press does', () => {
  const carcass = feature('carcass', [verb('c1', 'butcher', 'Butcher')], { action: 'c1', interact: false });
  assert.equal(iconIn(buttonWith(viewOf([carcass]), 'data-verb="c1"')), 'content_cut');
});

// The host sends a person's, an animal's and a pool's picture; every other kind the Sim declares needs one here.
test('each kind of location feature has an icon', () => {
  const sim = readFileSync(new URL('../../Sim/Land/LocationFeatures.cs', import.meta.url), 'utf8');
  const kinds = /enum LocationFeatureKind \{([^}]*)\}/.exec(sim)[1].split(',');
  for (const kind of kinds.map((k) => k.trim().toLowerCase()).filter((k) => k !== 'agent' && k !== 'pool')) {
    const it = feature(kind, []);
    assert.notEqual(iconIn(hereFeature(viewOf([it]), it)), 'question_mark', kind);
  }
});
