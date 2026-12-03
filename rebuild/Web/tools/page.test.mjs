// The page's own small rules, away from the DOM: run with
//   node --test tools/page.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { veilKey, paceMs, cameraTarget, gridFit, oddsWhy, cardPlace, feltButton, feelsShares, drawerAfter, startsAtOnce, stackIcon, deathFacts } from '../App/wwwroot/util.js';

test('a seed or a scenario in the URL starts that game at once; otherwise the start screen', () => {
  assert.equal(startsAtOnce(new URLSearchParams('seed=7')), true);
  assert.equal(startsAtOnce(new URLSearchParams('scenario=fight')), true);
  assert.equal(startsAtOnce(new URLSearchParams('log=1')), false);
  assert.equal(startsAtOnce(new URLSearchParams('')), false);
});

test('a receipt closes on Escape, Space or Enter, and any other key closes it and acts', () => {
  for (const k of ['Escape', ' ', 'Enter']) assert.equal(veilKey('receipt', k), 'close', k);
  for (const k of ['g', 'f', 'm', 'ArrowUp']) assert.equal(veilKey('receipt', k), 'pass', k);
  for (const k of ['Shift', 'Tab', 'CapsLock']) assert.equal(veilKey('receipt', k), 'keep', k);
});

test('the end of the run is not dismissed by a key', () => {
  for (const k of ['Escape', ' ', 'g']) assert.equal(veilKey('end', k), 'keep', k);
});

test('the question before a new game closes on Escape alone, and no key starts the new game', () => {
  assert.equal(veilKey('confirm', 'Escape'), 'close');
  for (const k of [' ', 'Enter', 'g', 'ArrowUp', 'Shift']) assert.equal(veilKey('confirm', k), 'keep', k);
});

test('time passes on screen as the old game paced it: longer jobs play longer, a sleep faster, a crossing briefly', () => {
  assert.ok(paceMs(60, 'gather') > paceMs(15, 'gather'));
  assert.equal(paceMs(1000, 'wait'), 30000); // capped
  assert.equal(paceMs(1, 'wait'), 1000);     // at least a second
  assert.ok(paceMs(480, 'sleep') < paceMs(480, 'rest'));
  assert.ok(paceMs(3, 'walk') <= 1200 && paceMs(3, 'walk') >= 500);
});

test('the camera centres the player in the part of the map nothing covers', () => {
  // 48 px cells; the player stands at cell (10, 20), so its centre is (10.5, 20.5).
  assert.deepEqual(cameraTarget({ x: 10, y: 20 }, { top: 0, right: 0, bottom: 0 }, 48), { x: 10.5, y: 20.5 });
  // A drawer 480 px wide on the right: the camera looks 240 px (5 cells) right of the player, which then
  // sits in the middle of the uncovered left part.
  assert.deepEqual(cameraTarget({ x: 10, y: 20 }, { top: 0, right: 480, bottom: 0 }, 48), { x: 15.5, y: 20.5 });
  // A bottom sheet 384 px tall under a 96 px strip at the top: the middle of the gap between them is
  // (384 - 96) / 2 = 144 px (3 cells) above the map's middle, so the camera looks 3 cells below the player.
  assert.deepEqual(cameraTarget({ x: 10, y: 20 }, { top: 96, right: 0, bottom: 384 }, 48), { x: 10.5, y: 23.5 });
});

test('given the map size, the camera moves off the player only as far as keeps it clear of the drawer', () => {
  // 1200 x 800 px, a 480 px drawer on the right: the player in the middle (600) is already clear of it (720 - 96).
  assert.deepEqual(cameraTarget({ x: 10, y: 20 }, { top: 0, right: 480, bottom: 0 }, 48, { w: 1200, h: 800 }), { x: 10.5, y: 20.5 });
  // 800 px wide: the clear part ends at 800 - 480 - 96 = 224 px, so the camera moves 400 - 224 = 176 px right.
  assert.deepEqual(cameraTarget({ x: 10, y: 20 }, { top: 0, right: 480, bottom: 0 }, 48, { w: 800, h: 800 }), { x: 10.5 + 176 / 48, y: 20.5 });
  // Too little room for the margin: the player is centred in what is uncovered, as without the size.
  assert.deepEqual(cameraTarget({ x: 10, y: 20 }, { top: 0, right: 480, bottom: 0 }, 48, { w: 560, h: 800 }), { x: 15.5, y: 20.5 });
});

test('an odds line names only what moves it, each as the whole percent shown', () => {
  // A fall on rock at seed 17: ground 2%, light snow +0.9%, bad legs +0.04%.
  const fall = { base: 'Ground', basePct: 0.02, totalPct: 0.029,
    terms: [{ factor: 'Light snow', deltaPct: 0.009 }, { factor: 'Bad legs', deltaPct: 0.0004 }] };
  assert.deepEqual(oddsWhy(fall), ['ground 2%', 'light snow +1%']);
  // A minute's search at dusk with an axe: no base worth naming (it is the whole search), two factors.
  const search = { base: 'Search', basePct: 1, totalPct: 0.88,
    terms: [{ factor: 'Eyes', deltaPct: -0.2 }, { factor: 'Axe', deltaPct: 0.08 }, { factor: 'Shovel', deltaPct: 0 }] };
  assert.deepEqual(oddsWhy(search, { base: false }), ['eyes −20%', 'axe +8%']);
  assert.deepEqual(oddsWhy({ base: 'Search', basePct: 1, totalPct: 1, terms: [] }, { base: false }), []);
});

test('a trip card sits on the side of its tile away from the player, inside the map', () => {
  const area = { w: 402, h: 470, top: 50 };          // the map, and the bottom of the status strip
  const card = { w: 320, h: 120 };
  // South of the player: below the tile, centred on it.
  assert.deepEqual(cardPlace({ x: 177, y: 200, size: 48 }, card, area, 'below'), { left: 41, top: 256, side: 'below' });
  // North of the player: above the tile.
  assert.deepEqual(cardPlace({ x: 177, y: 200, size: 48 }, card, area, 'above'), { left: 41, top: 72, side: 'above' });
  // Too near the bottom to go below: it goes above instead.
  assert.equal(cardPlace({ x: 177, y: 330, size: 48 }, card, area, 'below').side, 'above');
  // At the left edge: kept 8 px in.
  assert.deepEqual(cardPlace({ x: 0, y: 200, size: 48 }, card, area, 'below'), { left: 8, top: 256, side: 'below' });
});

test('on a short map a trip card goes to an edge, over neither the player nor its tile', () => {
  // A phone on its side: the map is 634 x 346, the strip ends at 40, the player's tile at (293, 169).
  const area = { w: 634, h: 346, top: 40 }, card = { w: 320, h: 112 }, me = { x: 293, y: 169, size: 48 };
  const north = { x: 293, y: 121, size: 48 };
  const p = cardPlace(north, card, area, 'above', me);
  const over = t => p.left < t.x + t.size && p.left + card.w > t.x && p.top < t.y + t.size && p.top + card.h > t.y;
  assert.equal(over(me), false, JSON.stringify(p));
  assert.equal(over(north), false, JSON.stringify(p));
  assert.ok(p.left >= 8 && p.left + card.w <= area.w - 8 && p.top >= area.top + 8 && p.top + card.h <= area.h - 8, JSON.stringify(p));
  assert.equal(p.side, 'bottom'); // above the tile there is no room, below it the player, so the map's bottom edge
});

const FEELS = { totalF: -12, terms: [{ name: 'Air', deltaF: 5 }, { name: 'Place', deltaF: -6 }, { name: 'Wind', deltaF: -14.4 }, { name: 'Sun', deltaF: 3.4 }] };

test('a tap on the felt-air number opens its shares in a popup, and a second tap closes it', () => {
  const button = feltButton(FEELS);
  assert.match(button, /−12°F|-12°F/);
  assert.doesNotMatch(button, /data-tip/, 'no hover tip');
  const open = /data-open="([^"]+)"/.exec(button)[1];
  const drawer = drawerAfter(null, open);
  assert.deepEqual(drawer, { kind: 'feels' });
  assert.deepEqual(drawerAfter({ kind: 'body' }, open), { kind: 'feels' });
  assert.equal(drawerAfter(drawer, open), null);
});

test('the popup lists the air, then each share signed and coloured by which way it moves the felt air', () => {
  const rows = feelsShares(FEELS).split('</div>').filter(r => r.includes('kv'));
  assert.equal(rows.length, 4);
  assert.match(rows[0], /Air[\s\S]*5°F/);
  assert.match(rows[1], /class="kv minus"[\s\S]*Place[\s\S]*−6°/);
  assert.match(rows[2], /class="kv minus"[\s\S]*Wind[\s\S]*−14°/);
  assert.match(rows[3], /class="kv plus"[\s\S]*Sun[\s\S]*\+3°/);
});

test('a stack, in the pack or found, takes its icon from its category', () => {
  assert.equal(stackIcon('fuel'), 'ui/sticks');
  assert.equal(stackIcon('tinder'), 'ui/tinder');
  assert.equal(stackIcon('food'), 'ui/food');
  assert.equal(stackIcon('water'), 'ui/water');
  assert.equal(stackIcon('medicine'), 'ui/medicine');
  assert.equal(stackIcon('material'), 'ui/materials');
  assert.equal(stackIcon('material', 'Flint'), 'ui/materials'); // an unknown material
  assert.equal(stackIcon('material', 'Hide'), 'ui/hide');
  assert.equal(stackIcon('material', 'CuredHide'), 'ui/hide');
  assert.equal(stackIcon('fuel', 'Bone'), 'ui/bone');
  assert.equal(stackIcon('material', 'Charcoal'), 'ui/charcoal');
});

test('gridFit keeps the fight grid clear of what covers the canvas', () => {
  const none = { top: 0, right: 0, bottom: 0 };
  assert.deepEqual(gridFit(1000, 600, 30, none), { cell: 18, ox: 230, oy: 30 });
  // a side panel 350 px wide, as on a wide screen
  const side = gridFit(1200, 600, 30, { top: 0, right: 350, bottom: 0 });
  assert.ok(side.ox + side.cell * 30 <= 1200 - 350);
  // a portrait phone: a sheet over the bottom 300 px and a strip over the top 40
  const phone = gridFit(390, 800, 30, { top: 40, right: 0, bottom: 300 });
  assert.ok(phone.oy >= 40 && phone.oy + phone.cell * 30 <= 800 - 300);
  assert.ok(phone.ox >= 0 && phone.ox + phone.cell * 30 <= 390);
});

test('the popup rows sum to the shown felt temperature, rounded by largest remainder', () => {
  const f = { totalF: 5, terms: [{ name: 'Air', deltaF: 10 }, { name: 'Place', deltaF: -2.5 }, { name: 'Wind', deltaF: -2.5 }] };
  const rows = feelsShares(f).split('</div>').filter(r => r.includes('kv'));
  const nums = rows.map(r => Number(/class="v">([^<]*)°/.exec(r)[1].replace('−', '-').replace('+', '')));
  assert.equal(nums.reduce((a, b) => a + b, 0), 5);
});

test('the air row shows its own rounded value and the other shares make up the rest', () => {
  const f = { totalF: 4, terms: [{ name: 'Air', deltaF: 9.6 }, { name: 'Place', deltaF: -2.8 }, { name: 'Wind', deltaF: -2.8 }] };
  const rows = feelsShares(f).split('</div>').filter(r => r.includes('kv'));
  assert.match(rows[0], /10°F/);
  const nums = rows.slice(1).map(r => Number(/class="v">([^<]*)°/.exec(r)[1].replace('−', '-')));
  assert.equal(10 + nums[0] + nums[1], 4);
});

test('a death reads as facts, one to a row, under headings, and nothing more (#603)', () => {
  const death = {
    cause: 'Blood loss', by: 'a wolf', place: 'Pine forest', day: 3, minuteOfDay: 1085,
    injuries: ['a deep cut on the left thigh, bleeding'], effects: [{ name: 'Bleeding', severity: 0.8 }, { name: 'Pain', severity: 0.42 }],
    needs: [{ label: 'Blood', value: '50%' }],
  };
  assert.deepEqual(deathFacts(death), [
    [null, [['Cause', 'Blood loss'], ['By', 'A wolf'], ['Where', 'Pine forest'], ['When', 'Day 3, 6:05 PM']]],
    ['Injuries', [['A deep cut on the left thigh, bleeding', '']]],
    ['Effects', [['Bleeding', '80%'], ['Pain', '42%']]],
    ['Needs', [['Blood', '50%']]],
  ]);
});

test('a death with no attacker, injury, effect or need in a bad state gives no row or heading for them', () => {
  const death = { cause: 'The cold', by: null, place: 'Lake shore', day: 1, minuteOfDay: 0, injuries: [], effects: [], needs: [{ label: 'Core temperature', value: '81.9°F' }] };
  assert.deepEqual(deathFacts(death), [
    [null, [['Cause', 'The cold'], ['Where', 'Lake shore'], ['When', 'Day 1, 12:00 AM']]],
    ['Needs', [['Core temperature', '81.9°F']]],
  ]);
});
