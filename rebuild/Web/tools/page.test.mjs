// The page's own small rules, away from the DOM: run with
//   node --test tools/page.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { followBar, pickOf, tileMenuBody, tileMenuChips } from '../App/wwwroot/tile-menu.js';
import { createClient } from '../App/wwwroot/client.js';
import {
  veilKey,
  paceMs,
  walkerAt,
  walkedSoFar,
  cameraTarget,
  lazyCamera,
  pannedCamera,
  panStep,
  clearOf,
  gridFit,
  oddsWhy,
  cardPlace,
  feltButton,
  feelsShares,
  drawerAfter,
  startsAtOnce,
  idles,
  idleOn,
  IDLE_MS,
  sameVerb,
  WORLD_GEN,
  WORLD_GEN_MAX,
  CAMP_MAX,
  SEASONS,
  worldGenNumber,
  worldGenFrom,
  settleTimeLeft,
  settlingProgress,
  stackIcon,
  sheetHtml,
  sleepForecast,
  placeIcons,
  fireIcon,
  MARK_ICON,
  deathFacts,
  hurtNews,
  isFreshHurt,
  frontSymbol,
  FRONT_SYMBOL,
  clothingTip,
  titleTip,
  SKY_SYMBOL,
  SYMBOL,
  img,
  KIND_ICON,
  pressGate,
  chainsWalk,
  savesAtLanding,
  WALK_SAVE_CAP_MS,
  DOUBLE_MS,
  DOUBLE_PX,
  vitalLevel,
  vitalPctLine,
  injuryClass,
  effectTrend,
  trendValues,
} from '../App/wwwroot/util.js';
import { readFileSync, readdirSync, existsSync, statSync } from 'node:fs';
import {
  ALL_NAMES,
  certainGlyphs,
  FONT,
  FONT_URL,
  FONT_URL_FILES,
  fontHash,
  namedGlyphs,
  pageGlyphs,
  readNames,
  SUBSET,
} from './icon-font.mjs';

test('a seed or a scenario in the URL starts that game at once; otherwise the start screen', () => {
  assert.equal(startsAtOnce(new URLSearchParams('seed=7')), true);
  assert.equal(startsAtOnce(new URLSearchParams('scenario=fight')), true);
  assert.equal(startsAtOnce(new URLSearchParams('log=1')), false);
  assert.equal(startsAtOnce(new URLSearchParams('')), false);
});

test('the clock runs a game minute a real second while nothing is under way (#921)', () => {
  assert.equal(IDLE_MS, 1000);
  const view = { outcome: 'surviving', combat: null, underway: null },
    still = { view, busy: false, loading: false, held: false, drawer: null, hidden: false, on: true };
  assert.equal(idles(still), true);
  // Only the Save drawer stops it; every other drawer, popup and sheet leaves it running.
  assert.equal(idles({ ...still, drawer: { kind: 'save' } }), false);
  for (const kind of ['pack', 'fire', 'make', 'underway', 'forage', 'place', 'here', 'body', 'log', 'time'])
    assert.equal(idles({ ...still, drawer: { kind } }), true, kind);
  // A verb under way, a fight, death, a game loading, an interruption waiting on the player, a hidden tab, ?idle=off.
  assert.equal(idles({ ...still, busy: true }), false);
  assert.equal(idles({ ...still, view: { ...view, underway: { finished: false } } }), false);
  assert.equal(idles({ ...still, view: { ...view, underway: { finished: true } } }), true);
  assert.equal(idles({ ...still, view: { ...view, combat: {} } }), false);
  assert.equal(idles({ ...still, view: { ...view, outcome: 'dead' } }), false);
  assert.equal(idles({ ...still, view: null }), false);
  assert.equal(idles({ ...still, loading: true }), false);
  assert.equal(idles({ ...still, held: true }), false);
  assert.equal(idles({ ...still, hidden: true }), false);
  assert.equal(idles({ ...still, on: false }), false);
  assert.equal(idleOn(new URLSearchParams('seed=1')), true);
  assert.equal(idleOn(new URLSearchParams('seed=1&idle=off')), false);
});

test('a verb pressed in one view is found again in the next, by what it is and its place among its likes', () => {
  const before = [
      { id: '4.0', kind: 'gather', label: 'Forage' },
      { id: '4.1', kind: 'walk', label: 'Walk north', dir: 'north' },
      { id: '4.2', kind: 'fuel', label: 'Add a stick' },
      { id: '4.3', kind: 'fuel', label: 'Add a stick' },
    ],
    after = [
      { id: '5.0', kind: 'take', label: 'Take a stick' }, // something new came ahead of them
      { id: '5.1', kind: 'gather', label: 'Forage' },
      { id: '5.2', kind: 'walk', label: 'Walk north', dir: 'north' },
      { id: '5.3', kind: 'fuel', label: 'Add a stick' },
      { id: '5.4', kind: 'fuel', label: 'Add a stick' },
    ];
  assert.equal(sameVerb(before, before[0], after)?.id, '5.1');
  assert.equal(sameVerb(before, before[1], after)?.id, '5.2');
  assert.equal(sameVerb(before, before[3], after)?.id, '5.4');
  assert.equal(sameVerb(before, before[0], after.slice(2)), null); // gone from the new view
});

test('the settling pass is off unless the Advanced options turn it on, and a typed number falls back when it is no count', () => {
  assert.deepEqual(WORLD_GEN, { settle: false, days: 3, people: 20, camp: 1, season: 'Summer' });
  assert.equal(worldGenNumber('3', 10), 3);
  assert.equal(worldGenNumber('2.7', 10), 2);
  assert.equal(worldGenNumber('5000', 10), WORLD_GEN_MAX);
  for (const bad of ['', '0', '-2', 'ten']) assert.equal(worldGenNumber(bad, 10), 10, bad);
});

test('the people at camp take none to ten, and the season one of the four', () => {
  assert.equal(worldGenNumber('0', 1, 0, CAMP_MAX), 0);
  assert.equal(worldGenNumber('25', 1, 0, CAMP_MAX), 10);
  assert.equal(worldGenNumber('-1', 1, 0, CAMP_MAX), 1);
  assert.deepEqual(SEASONS, ['Winter', 'Spring', 'Summer', 'Fall']);
});

test('a URL that starts a game at once names the people at camp and the season, over the defaults', () => {
  assert.deepEqual(worldGenFrom(new URLSearchParams('seed=7')), WORLD_GEN);
  assert.deepEqual(worldGenFrom(new URLSearchParams('seed=7&camp=10&season=winter')), {
    ...WORLD_GEN,
    camp: 10,
    season: 'Winter',
  });
  assert.deepEqual(worldGenFrom(new URLSearchParams('seed=7&camp=0&season=Fall')), {
    ...WORLD_GEN,
    camp: 0,
    season: 'Fall',
  });
  assert.deepEqual(worldGenFrom(new URLSearchParams('camp=99&season=monsoon')), { ...WORLD_GEN, camp: 10 });
  assert.deepEqual(worldGenFrom(new URLSearchParams('camp=ten')), WORLD_GEN);
});

/** client.js against a stand-in worker: what reaches the game is what was posted. */
function fakeWorker(answer) {
  const posted = [];
  globalThis.Worker = class {
    postMessage({ id, op, arg }) {
      posted.push({ op, arg });
      queueMicrotask(() => this.onmessage({ data: { id, ok: true, value: answer(op, arg) } }));
    }
  };
  return posted;
}

test('client.newGame posts the one record to the game, and with settle runs the pass to its first view', async () => {
  let lived = 0;
  const posted = fakeWorker((op, arg) => {
    if (op === 'newGame' && !arg.settle) return { minute: 0 };
    if (op === 'settle') lived += 0.5;
    if (op === 'newGame' || op === 'settle')
      return { donePct: lived, days: 1, done: lived >= 1, minutes: lived * 1440 };
    return { minute: 1440 };
  });
  const client = createClient('worker.js');
  const options = { seed: 7, ...WORLD_GEN, camp: 10, season: 'Winter' };
  assert.deepEqual(await client.newGame(options), { minute: 0 });
  assert.deepEqual(posted, [{ op: 'newGame', arg: options }]);
  posted.length = 0;
  const heard = [];
  const settled = { ...options, settle: true, days: 1, people: 4 };
  assert.deepEqual(await client.newGame(settled, (p) => heard.push(p.donePct)), { minute: 1440 });
  assert.deepEqual(
    posted.map((p) => p.op),
    ['newGame', 'settle', 'settle', 'view'],
  );
  assert.deepEqual(posted[0].arg, settled);
  assert.deepEqual(heard, [0, 0.5, 1]);
});

test('the generation screen shows the day, who still marches, has crossed and has died, and a bar', () => {
  assert.deepEqual(settlingProgress({ donePct: 0.254, day: 3, days: 10, inValley: 17, crossed: 2, dead: 1 }), {
    day: 'Day 3 of 10',
    marching: '17 still marching',
    crossed: '2 crossed',
    died: '1 died',
    width: '25%',
  });
  assert.equal(settlingProgress({ donePct: 1, day: 10, days: 10, inValley: 0, crossed: 20, dead: 0 }).width, '100%');
});

test('the time left comes from the rate so far, once an hour of the pass has run', () => {
  assert.equal(settleTimeLeft(0, 10, 0), 'Measuring the time left');
  assert.equal(settleTimeLeft(1 / 300, 10, 5000), 'Measuring the time left'); // under an hour of ten days
  assert.equal(settleTimeLeft(0.25, 10, 60000), 'About 3 minutes left');
  assert.equal(settleTimeLeft(0.5, 10, 60000), 'About a minute left');
  assert.equal(settleTimeLeft(0.9, 10, 60000), 'Under a minute left');
  assert.equal(settleTimeLeft(0.1, 10, 1200000), 'About 3 hours left');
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

test('a walker crosses a chunk of the walk a frame at a time, not a chunk at a time', () => {
  const underway = { kind: 'walk', dir: 'east', fromX: 4, fromY: 7, doneMinutes: 6, totalMinutes: 10, finished: false };
  assert.deepEqual(walkerAt(underway, 0, 2, { x: 4, y: 7 }), { x: 4.2, y: 7 }); // where the last chunk left it
  assert.deepEqual(walkerAt(underway, 0.5, 2, { x: 4, y: 7 }), { x: 4.4, y: 7 });
  assert.deepEqual(walkerAt(underway, 1, 2, { x: 4, y: 7 }), { x: 4.6, y: 7 });
});

test("while the game works out a chunk of a walk, the walker goes on at the walk's pace, but not past the chunk", () => {
  assert.equal(walkedSoFar(2, 6, 0.01, 100), 3); // 2 minutes done, 0.01 game minutes a ms, 100 ms waited
  assert.equal(walkedSoFar(2, 6, 0.01, 1000), 6);
});

test('the last chunk of a walk carries the walker onto the tile it reached, and a fall leaves it where it fell', () => {
  const arrived = { kind: 'walk', dir: 'north', fromX: 4, fromY: 7, doneMinutes: 10, totalMinutes: 10, finished: true };
  assert.deepEqual(walkerAt(arrived, 0.5, 8, { x: 4, y: 6 }), { x: 4, y: 6.1 });
  assert.deepEqual(walkerAt(arrived, 1, 8, { x: 4, y: 6 }), { x: 4, y: 6 });
  const fell = { ...arrived, doneMinutes: 5 };
  assert.equal(walkerAt(fell, 0.5, 4, { x: 4, y: 7 }), null);
});

test('time passes on screen as the old game paced it: longer verbs play longer, a sleep faster, a crossing briefly', () => {
  assert.ok(paceMs(60, 'gather') > paceMs(15, 'gather'));
  assert.equal(paceMs(1000, 'wait'), 30000); // capped
  assert.equal(paceMs(1, 'wait'), 1000); // at least a second
  assert.ok(paceMs(480, 'sleep') < paceMs(480, 'rest'));
  assert.ok(paceMs(3, 'walk') <= 1200 && paceMs(3, 'walk') >= 500);
});

test('the camera centres the player in the part of the map nothing covers', () => {
  // 48 px cells; the player's centre is half a cell past its cell's corner.
  assert.deepEqual(cameraTarget({ x: 10, y: 20 }, { top: 0, right: 0, bottom: 0 }, 48), { x: 10.5, y: 20.5 });
  // A drawer 480 px wide on the right: the camera looks half the drawer's width right of the player, which then
  // sits in the middle of the uncovered left part.
  assert.deepEqual(cameraTarget({ x: 10, y: 20 }, { top: 0, right: 480, bottom: 0 }, 48), { x: 15.5, y: 20.5 });
  // A bottom sheet 384 px tall under a 96 px strip at the top: the middle of the gap between them is
  // 384 less 96, halved: 144 px or 3 cells above the map's middle, so the camera looks 3 cells below the player.
  assert.deepEqual(cameraTarget({ x: 10, y: 20 }, { top: 96, right: 0, bottom: 384 }, 48), { x: 10.5, y: 23.5 });
});

test('given the map size, the camera moves off the player only as far as keeps it clear of the drawer', () => {
  // 1200 x 800 px, a 480 px drawer on the right: the player in the middle is already clear of the drawer and its 96 px margin.
  assert.deepEqual(cameraTarget({ x: 10, y: 20 }, { top: 0, right: 480, bottom: 0 }, 48, { w: 1200, h: 800 }), {
    x: 10.5,
    y: 20.5,
  });
  // 800 px wide: the clear part ends at 800 - 480 - 96 = 224 px, so the camera moves 400 - 224 = 176 px right.
  assert.deepEqual(cameraTarget({ x: 10, y: 20 }, { top: 0, right: 480, bottom: 0 }, 48, { w: 800, h: 800 }), {
    x: 10.5 + 176 / 48,
    y: 20.5,
  });
  // Too little room for the margin: the player is centred in what is uncovered, as without the size.
  assert.deepEqual(cameraTarget({ x: 10, y: 20 }, { top: 0, right: 480, bottom: 0 }, 48, { w: 560, h: 800 }), {
    x: 15.5,
    y: 20.5,
  });
});

// A 400 × 800 px map of 48 px cells.
const MAP = { w: 400, h: 800 },
  NONE = { top: 0, right: 0, bottom: 0 },
  ME = { x: 10, y: 20 };

test('a lazy camera stays where it is while the player is clear of every cover', () => {
  assert.deepEqual(lazyCamera({ x: 11.5, y: 22 }, [ME], NONE, 48, MAP), { x: 11.5, y: 22 });
  // Clear of a 400 px sheet, though nearer it than the margin: drawn at 352 px, its foot 24 px above the sheet.
  assert.deepEqual(lazyCamera({ x: 10.5, y: 21.5 }, [ME], { top: 0, right: 0, bottom: 400 }, 48, MAP), {
    x: 10.5,
    y: 21.5,
  });
});

test('a lazy camera moves only as far as keeps the player clear of a sheet, and stays when it closes', () => {
  // A 400 px sheet: the clear part ends the 96 px margin above it, at 304 px. The player, drawn at 400 px under a camera
  // on it, is 96 px too low: the camera moves 2 cells down, and no further.
  const opened = lazyCamera({ x: 10.5, y: 20.5 }, [ME], { top: 0, right: 0, bottom: 400 }, 48, MAP);
  assert.deepEqual(opened, { x: 10.5, y: 22.5 });
  assert.deepEqual(lazyCamera(opened, [ME], NONE, 48, MAP), opened);
});

test('a lazy camera keeps the picked tile clear too, and the picked tile first when both cannot be', () => {
  const sheet = { top: 0, right: 0, bottom: 400 };
  // The tile picked 3 below the player, at 544 px, under the sheet: the camera moves 5 cells, which brings the tile up to 304 px.
  assert.deepEqual(lazyCamera({ x: 10.5, y: 20.5 }, [{ x: 10, y: 23 }, ME], sheet, 48, MAP), { x: 10.5, y: 25.5 });
  // Picked 6 cells above the player: the 208 px clear can't hold both, and the picked tile is clear already, so the
  // camera stays rather than chase the player under the sheet.
  assert.deepEqual(lazyCamera({ x: 10.5, y: 20.5 }, [{ x: 10, y: 14 }, ME], sheet, 48, MAP), { x: 10.5, y: 20.5 });
});

test('with too little room for the margin, a lazy camera centres the tile in what is clear', () => {
  // 800 tall, a 640 px sheet: 160 px clear, its middle 80 px down; the player there is 320 px above the map's middle.
  assert.deepEqual(lazyCamera({ x: 10.5, y: 20.5 }, [ME], { top: 0, right: 0, bottom: 640 }, 48, MAP), {
    x: 10.5,
    y: 20.5 + 320 / 48,
  });
});

test('a lazy camera stays put while the player is clear of the panel itself, though not in the largest part it leaves', () => {
  // A short menu on the map's right half, 300 px tall: the largest clear part is left of it, but the player, drawn at
  // the map's middle, is below the menu, in view.
  const menu = { top: 0, right: 200, bottom: 0, left: 0, rects: [[200, 0, 400, 300]] };
  assert.deepEqual(lazyCamera({ x: 10.5, y: 20.5 }, [ME], menu, 48, MAP), { x: 10.5, y: 20.5 });
  // Under the menu, it moves into the part left of it.
  const below = { top: 300, right: 0, bottom: 0, left: 0, rects: menu.rects }; // the clear part below the menu is the largest
  assert.deepEqual(lazyCamera({ x: 10.5, y: 20.5 }, [ME], below, 48, MAP), { x: 10.5, y: 20.5 });
  const tall = { ...menu, rects: [[200, 0, 400, 800]] };
  assert.notDeepEqual(lazyCamera({ x: 10.5, y: 20.5 }, [ME], tall, 48, MAP), { x: 10.5, y: 20.5 });
});

test('a lazy camera stays put where what is clear could not show a tile with the map around it', () => {
  // A drawer leaving 100 px of a 400 px map clear: under three cells, so the camera does not chase the player into it.
  assert.deepEqual(lazyCamera({ x: 10.5, y: 20.5 }, [ME], { top: 0, right: 300, bottom: 0 }, 48, MAP), {
    x: 10.5,
    y: 20.5,
  });
});

// A 1400 × 800 px map with a 400 px drawer on the right, panned 20 cells east of where the camera rests: drawn at x 30.5.
const WIDE = { w: 1400, h: 800 },
  DRAWER = { top: 0, right: 400, bottom: 0 },
  REST = { x: 10.5, y: 20.5 },
  PAN = { x: 20, y: 0 };

test('a panned camera stays put when the tile picked is drawn in the clear, though the player is off screen', () => {
  // One cell right of the middle, as drawn: 724 px, well left of the drawer. Judged from REST it would be 960 px off.
  assert.deepEqual(pannedCamera(REST, PAN, { x: 31, y: 20 }, ME, DRAWER, 48, WIDE), REST);
  // The picked tile put away: nothing to keep clear, so it stays too.
  assert.deepEqual(pannedCamera(REST, PAN, null, ME, DRAWER, 48, WIDE), REST);
});

test('a panned camera moves only enough to clear a picked tile from under the drawer', () => {
  // Its middle drawn at 1084 px; two cells short of the drawer at 1000 is 904, so it moves 180 px, 3.75 cells.
  assert.deepEqual(pannedCamera(REST, PAN, { x: 38, y: 20 }, ME, DRAWER, 48, WIDE), { x: 14.25, y: 20.5 });
});

const LAND = { w: 60, h: 40 };
test('a pan goes as far as asked with nothing picked, whatever covers the player', () => {
  assert.deepEqual(panStep(REST, { x: 3, y: -2 }, null, DRAWER, 48, WIDE, LAND), { x: 3, y: -2 });
});

test("a pan stops with the map's edge at the middle of the view, and pulls nothing back that is past it already", () => {
  assert.deepEqual(panStep(REST, { x: -20, y: 30 }, null, NONE, 48, WIDE, LAND), { x: -10.5, y: 19.5 });
  const past = { x: 63, y: 20.5 };
  assert.deepEqual(panStep(past, { x: 1, y: 1 }, null, NONE, 48, WIDE, LAND), { x: 0, y: 1 });
  assert.deepEqual(panStep(past, { x: -1, y: 0 }, null, NONE, 48, WIDE, LAND), { x: -1, y: 0 });
});

test('a pan stops where the picked tile would leave the view, and slides on along the other way', () => {
  // 1400 px wide: the tile picked 14 cells left of the middle is drawn from 28 px in, so the map moves 28 px and no more.
  const picked = { x: -3, y: 20 },
    at = { x: 11, y: 20.5 };
  assert.deepEqual(panStep(at, { x: 0.5, y: 0 }, picked, NONE, 48, WIDE, LAND), { x: 0.5, y: 0 });
  const slid = panStep(at, { x: 1, y: 1 }, picked, NONE, 48, WIDE, LAND);
  assert.ok(Math.abs(slid.x * 48 - 28) < 0.01, `${slid.x * 48} px`);
  assert.equal(slid.y, 1);
});

test('a pan is free where too little of the map is clear for the picked tile to be kept in it', () => {
  const sliver = { top: 0, right: 300, bottom: 0 };
  assert.deepEqual(panStep(REST, { x: 1, y: 0 }, ME, sliver, 48, { w: 400, h: 800 }, LAND), { x: 1, y: 0 });
});

test('with no pan the camera is the lazy camera, keeping the player in view as well', () => {
  const none = { x: 0, y: 0 };
  for (const picked of [null, { x: 11, y: 20 }, { x: 25, y: 20 }])
    assert.deepEqual(
      pannedCamera(REST, none, picked, ME, DRAWER, 48, WIDE),
      lazyCamera(REST, [picked, ME].filter(Boolean), DRAWER, 48, WIDE),
    );
});

test('a cover on the left keeps the player right of it', () => {
  // 200 px covered on the left: the clear part starts at 200 + 96, and the player at 200 px moves 96 px right on screen.
  assert.deepEqual(lazyCamera({ x: 10.5, y: 20.5 }, [ME], { top: 0, right: 0, bottom: 0, left: 200 }, 48, MAP), {
    x: 10.5 - 2,
    y: 20.5,
  });
});

// A 400 × 800 map at the page's top left, a status strip 60 px deep along its top.
const MAP_BOX = { left: 0, top: 0, right: 400, bottom: 800 };
test("a drawer's cover is the largest part of the map it leaves clear, wherever it sits", () => {
  // A sheet from below that runs on past the map, over the dock: the map above it.
  assert.deepEqual(clearOf(MAP_BOX, { left: 0, top: 500, right: 400, bottom: 1000 }, 60), {
    top: 60,
    right: 0,
    bottom: 300,
    left: 0,
  });
  // A panel on the right that runs on past it: the map left of it.
  assert.deepEqual(clearOf(MAP_BOX, { left: 250, top: 8, right: 600, bottom: 792 }, 60), {
    top: 60,
    right: 150,
    bottom: 0,
    left: 0,
  });
  // A panel on the left: the map right of it.
  assert.deepEqual(clearOf(MAP_BOX, { left: 0, top: 8, right: 150, bottom: 792 }, 60), {
    top: 60,
    right: 0,
    bottom: 0,
    left: 150,
  });
  // A modal over the middle: the largest strip around it, the 60 px on its left, though too narrow
  // for lazyCamera to use.
  assert.deepEqual(clearOf(MAP_BOX, { left: 60, top: 80, right: 370, bottom: 760 }, 60), {
    top: 60,
    right: 340,
    bottom: 0,
    left: 0,
  });
  // A sheet from the top, under the strip: the map below it.
  assert.deepEqual(clearOf(MAP_BOX, { left: 0, top: 0, right: 400, bottom: 300 }, 60), {
    top: 300,
    right: 0,
    bottom: 0,
    left: 0,
  });
  // Nothing over the map: only the strip.
  assert.deepEqual(clearOf(MAP_BOX, { left: 500, top: 0, right: 700, bottom: 800 }, 60), {
    top: 60,
    right: 0,
    bottom: 0,
    left: 0,
  });
});

test('an odds line names only what moves it, each as the whole percent shown', () => {
  // A fall on rock at seed 17: ground 2%, light snow +0.9%, bad legs +0.04%.
  const fall = {
    base: 'Ground',
    basePct: 0.02,
    totalPct: 0.029,
    terms: [
      { factor: 'Light snow', deltaPct: 0.009 },
      { factor: 'Bad legs', deltaPct: 0.0004 },
    ],
  };
  assert.deepEqual(oddsWhy(fall), ['ground 2%', 'light snow +1%']);
  // A minute's search at dusk with an axe: no base worth naming beside the whole search, and two factors.
  const search = {
    base: 'Search',
    basePct: 1,
    totalPct: 0.88,
    terms: [
      { factor: 'Eyes', deltaPct: -0.2 },
      { factor: 'Axe', deltaPct: 0.08 },
      { factor: 'Shovel', deltaPct: 0 },
    ],
  };
  assert.deepEqual(oddsWhy(search, { base: false }), ['eyes −20%', 'axe +8%']);
  assert.deepEqual(oddsWhy({ base: 'Search', basePct: 1, totalPct: 1, terms: [] }, { base: false }), []);
});

test('a trip card sits on the side of its tile away from the player, inside the map', () => {
  const area = { w: 402, h: 470, top: 50 }; // the map, and the bottom of the status strip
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
  // A phone on its side, the player's tile in the map's middle.
  const area = { w: 634, h: 346, top: 40 },
    card = { w: 320, h: 112 },
    me = { x: 293, y: 169, size: 48 };
  const north = { x: 293, y: 121, size: 48 };
  const p = cardPlace(north, card, area, 'above', me);
  const over = (t) => p.left < t.x + t.size && p.left + card.w > t.x && p.top < t.y + t.size && p.top + card.h > t.y;
  assert.equal(over(me), false, JSON.stringify(p));
  assert.equal(over(north), false, JSON.stringify(p));
  assert.ok(
    p.left >= 8 && p.left + card.w <= area.w - 8 && p.top >= area.top + 8 && p.top + card.h <= area.h - 8,
    JSON.stringify(p),
  );
  assert.equal(p.side, 'bottom'); // above the tile there is no room, below it the player, so the map's bottom edge
});

const FEELS = {
  totalF: -12,
  terms: [
    { name: 'Air', deltaF: 5 },
    { name: 'Place', deltaF: -6 },
    { name: 'Wind', deltaF: -14.4 },
    { name: 'Sun', deltaF: 3.4 },
  ],
};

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
  const rows = feelsShares(FEELS)
    .split('</div>')
    .filter((r) => r.includes('kv'));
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
  const f = {
    totalF: 5,
    terms: [
      { name: 'Air', deltaF: 10 },
      { name: 'Place', deltaF: -2.5 },
      { name: 'Wind', deltaF: -2.5 },
    ],
  };
  const rows = feelsShares(f)
    .split('</div>')
    .filter((r) => r.includes('kv'));
  const nums = rows.map((r) => Number(/class="v">([^<]*)°/.exec(r)[1].replace('−', '-').replace('+', '')));
  assert.equal(
    nums.reduce((a, b) => a + b, 0),
    5,
  );
});

test('the air row shows its own rounded value and the other shares make up the rest', () => {
  const f = {
    totalF: 4,
    terms: [
      { name: 'Air', deltaF: 9.6 },
      { name: 'Place', deltaF: -2.8 },
      { name: 'Wind', deltaF: -2.8 },
    ],
  };
  const rows = feelsShares(f)
    .split('</div>')
    .filter((r) => r.includes('kv'));
  assert.match(rows[0], /10°F/);
  const nums = rows.slice(1).map((r) => Number(/class="v">([^<]*)°/.exec(r)[1].replace('−', '-')));
  assert.equal(10 + nums[0] + nums[1], 4);
});

// The tile sheet: groups in the host's order, closed ones as expanders; an entry a band of its own with its
// facts beneath it; one fact to a line; "As you last saw it" only out of sight.
const fact = (label, value = null, minute = null, icon = 'ui/inspect') => ({ icon, label, value, minute });
const SHEET = {
  x: 3,
  y: 4,
  title: 'Forest',
  seenMinute: null,
  groups: [
    {
      title: 'The place',
      open: true,
      entries: [
        { fact: fact('Terrain', 'Forest'), lines: [] },
        { fact: fact('To cross', '12 min'), lines: [] },
      ],
    },
    {
      title: 'Here',
      open: true,
      entries: [
        { fact: fact('Fire pit', 'Cold', null, 'embers'), lines: [fact('Fuel', '3 h', 500)] },
        { fact: fact('Shelter', 'Lean-to'), lines: [] },
      ],
    },
    { title: 'Animals', open: true, entries: [] },
    { title: 'Forage', open: true, entries: [] },
    {
      title: 'Ground',
      open: false,
      entries: [
        { fact: fact('Snow', '31 cm'), lines: [] },
        { fact: fact('Footing', 'Heavy'), lines: [] },
      ],
    },
    { title: 'Shelter from the weather', open: false, entries: [{ fact: fact('Wind cut', '70%'), lines: [] }] },
  ],
};

test('the sheet shows its groups in order, Ground and Shelter as closed expanders', () => {
  const html = sheetHtml(SHEET, 600);
  const titles = [...html.matchAll(/<span class="label">([^<]*)<\/span>/g)].map((m) => m[1]);
  assert.deepEqual(titles, ['The place', 'Here', 'Animals', 'Forage', 'Ground', 'Shelter from the weather']);
  const closed = [
    ...html.matchAll(/<details class="sec sheet-g"( open)?><summary class="sec-h"><span class="label">([^<]*)/g),
  ];
  assert.deepEqual(
    closed.map((m) => [m[2], !!m[1]]),
    [
      ['Ground', false],
      ['Shelter from the weather', false],
    ],
  );
});

test('each fact is a line of its own, a sub-line inside its entry, with no separator', () => {
  const html = sheetHtml(SHEET, 600);
  assert.equal((html.match(/class="se"/g) ?? []).length, 7);
  assert.equal((html.match(/class="sf( sub)?"/g) ?? []).length, 8);
  assert.match(
    html,
    /<div class="se"><div class="sf">[\s\S]*?Fire pit[\s\S]*?<div class="sf sub">[\s\S]*?Fuel[\s\S]*?2h ago[\s\S]*?<\/div><\/div>/,
  );
  assert.doesNotMatch(html, /·/);
});

test('out of sight the sheet says it is as last seen, and when; in sight it does not', () => {
  assert.doesNotMatch(sheetHtml(SHEET, 600), /As you last saw it/);
  const old = sheetHtml({ ...SHEET, seenMinute: 120 }, 600);
  assert.match(old, /As you last saw it/);
  assert.match(old, /Seen 8h ago/);
});

// A person's opinion of you on their entry: the number, a bar from the middle, then what moved it, the latest first.
const withPerson = (opinion) => ({
  ...SHEET,
  groups: SHEET.groups.map((g) =>
    g.title !== 'Animals'
      ? g
      : {
          ...g,
          entries: [{ fact: fact('Aki', null, null, 'animals/human'), lines: [fact('Seen', null, 600)], opinion }],
        },
  ),
});

test('a person on your tile shows their opinion of you as a number, a bar right of the middle, and its causes newest first', () => {
  const html = sheetHtml(
    withPerson({
      value: 0.42,
      causes: [
        fact('You took from her pile', null, 590, 'ui/storage'),
        fact('You fed the fire at her camp', null, 420, 'ui/fuel'),
      ],
    }),
    600,
  );
  assert.match(html, /Opinion of you<\/span><span class="v">\+0\.42</);
  assert.match(html, /<div class="opbar plus"><i style="left:50%;width:21%"><\/i><\/div>/);
  const order = [
    'Aki',
    'Seen',
    'Opinion of you',
    'opbar',
    'You took from her pile',
    'You fed the fire at her camp',
  ].map((s) => html.indexOf(s));
  assert.ok(
    order.every((at, i) => at >= 0 && (i === 0 || at > order[i - 1])),
    order.join(),
  );
  assert.match(html, /You took from her pile<\/span><span class="v"><span class="when">10m ago/);
  assert.match(html, /You fed the fire at her camp<\/span><span class="v"><span class="when">3h ago/);
  assert.equal((html.match(/<div class="se">/g) ?? []).length, 8, "the opinion and its causes share the person's band");
});

test('a bad opinion reads negative with its bar left of the middle; with no causes only the number and the bar show', () => {
  const html = sheetHtml(withPerson({ value: -0.3, causes: [] }), 600);
  assert.match(html, /Opinion of you<\/span><span class="v">−0\.30</);
  assert.match(html, /<div class="opbar minus"><i style="left:35%;width:15%"><\/i><\/div>/);
  assert.match(
    html,
    /<div class="opbar minus"><i style="[^"]*"><\/i><\/div><\/div>/,
    'the bar ends the entry: no cause lines',
  );
});

test('an entry with no opinion (a herd, a person elsewhere) has no bar', () => {
  assert.doesNotMatch(sheetHtml(withPerson(undefined), 600), /opbar|Opinion of you/);
});

// A pile, #1043: its weight and four totals, shut until the player opens it to its goods.
const PILE = {
  fact: fact('Pile', '9.2 kg', null, 'cache'),
  lines: [],
  parts: [
    { fact: fact('Food', '0 kcal', null, 'ui/food'), lines: [] },
    {
      fact: fact('Fuel', '9.2 kg', null, 'ui/fuel'),
      lines: [fact('Pine firewood', '5 kg', null, 'ui/fuel'), fact('Birch firewood', '4.2 kg', null, 'ui/fuel')],
    },
    { fact: fact('Water', '0 L', null, 'ui/water'), lines: [] },
    { fact: fact('Other', '0 kg', null, 'ui/materials'), lines: [] },
  ],
};
const withPile = {
  ...SHEET,
  groups: SHEET.groups.map((g) => (g.title === 'Here' ? { ...g, entries: [...g.entries, PILE] } : g)),
};
const totals = (html) =>
  [...html.matchAll(/<div class="sf sub">[\s\S]*?<span class="k">([^<]*)<\/span><span class="v">([^<]*)/g)].map(
    (m) => `${m[1]} ${m[2]}`,
  );

test('a pile shows shut: its row a disclosure with its weight, then its food, fuel, water and other, and none of its goods', () => {
  const html = sheetHtml(withPile, 600);
  assert.match(
    html,
    /<div class="se pile"><button class="pile-h" data-pile aria-expanded="false"><div class="sf">[\s\S]*?Pile<\/span><span class="v">9\.2 kg/,
  );
  assert.match(html, /aria-expanded="false">[\s\S]*?chevron_right/);
  const pile = html.slice(html.indexOf('class="se pile"'));
  assert.deepEqual(totals(pile).slice(0, 4), ['Food 0 kcal', 'Fuel 9.2 kg', 'Water 0 L', 'Other 0 kg']);
  assert.doesNotMatch(html, /Pine firewood|Birch firewood/);
});

test('a pile opened shows each part with its goods beneath it, and the menu keeps it open as the page asks', () => {
  const html = sheetHtml(withPile, 600, { pileOpen: true });
  assert.match(html, /data-pile aria-expanded="true"/);
  const order = ['Food', 'Fuel', 'Pine firewood', 'Birch firewood', 'Water', 'Other'].map((s) =>
    html.indexOf(`<span class="k">${s}<`, html.indexOf('class="se pile"')),
  );
  assert.ok(
    order.every((at, i) => at >= 0 && (i === 0 || at > order[i - 1])),
    order.join(),
  );
  assert.match(html, /<div class="sf sub part">[\s\S]*?Pine firewood<\/span><span class="v">5 kg/);
  const menu = { ...MENU, sheet: withPile };
  assert.match(tileMenuBody(menu, { now: 600, unseen: '' }), /data-pile aria-expanded="false"/);
  assert.match(tileMenuBody(menu, { now: 600, unseen: '', pileOpen: true }), /data-pile aria-expanded="true"/);
});

test('a death reads as facts, one to a row, under headings, and nothing more (#603)', () => {
  const death = {
    cause: 'Blood loss',
    by: 'a wolf',
    place: 'Pine forest',
    day: 3,
    minuteOfDay: 1085,
    injuries: ['a deep cut on the left thigh, bleeding'],
    effects: [
      { name: 'Bleeding', severity: 0.8 },
      { name: 'Pain', severity: 0.42 },
    ],
    needs: [{ label: 'Blood', value: '50%' }],
  };
  assert.deepEqual(deathFacts(death), [
    [
      null,
      [
        ['Cause', 'Blood loss'],
        ['By', 'A wolf'],
        ['Where', 'Pine forest'],
        ['When', 'Day 3, 6:05 PM'],
      ],
    ],
    ['Injuries', [['A deep cut on the left thigh, bleeding', '']]],
    [
      'Effects',
      [
        ['Bleeding', '80%'],
        ['Pain', '42%'],
      ],
    ],
    ['Needs', [['Blood', '50%']]],
  ]);
});

test('a death with no attacker, injury, effect or need in a bad state gives no row or heading for them', () => {
  const death = {
    cause: 'The cold',
    by: null,
    place: 'Lake shore',
    day: 1,
    minuteOfDay: 0,
    injuries: [],
    effects: [],
    needs: [{ label: 'Core temperature', value: '81.9°F' }],
  };
  assert.deepEqual(deathFacts(death), [
    [
      null,
      [
        ['Cause', 'The cold'],
        ['Where', 'Lake shore'],
        ['When', 'Day 1, 12:00 AM'],
      ],
    ],
    ['Needs', [['Core temperature', '81.9°F']]],
  ]);
});

test('a place on the map gets one icon for each thing remembered there, each its own', () => {
  const names = (p) => placeIcons(p).map((i) => i.name);
  assert.deepEqual(names({ fire: 'Cold' }), ['fire_pit_cold']);
  assert.deepEqual(names({ fire: 'Embers' }), ['embers']);
  assert.deepEqual(names({ fire: 'Roaring' }), ['fire']);
  assert.deepEqual(names({ bones: true }), ['bones']);
  assert.deepEqual(names({ carcass: true }), ['carcass']);
  assert.deepEqual(names({ body: true }), ['body']);
  assert.deepEqual(names({ grave: true }), ['ui/burial']);
  assert.deepEqual(names({ rack: true }), ['curing']);
  assert.deepEqual(names({ cache: true }), ['cache']);
  assert.deepEqual(names({ pile: true }), ['loot']);
  assert.deepEqual(names({ discovery: true }), ['ui/inspect']);
  assert.deepEqual(names({ shelter: 'Lean-to', den: true }), ['shelter', 'danger']);
  assert.deepEqual(names({}), []);
  assert.equal(fireIcon('Cold'), 'fire_pit_cold');
});

test('a place out of sight is drawn dimmed, as last seen; a station is bright only when something is ready', () => {
  const all = {
    fire: 'Cold',
    bones: true,
    grave: true,
    carcass: true,
    body: true,
    rack: true,
    cache: true,
    pile: true,
    discovery: true,
    shelter: 'Lean-to',
    den: true,
  };
  for (const i of placeIcons(all, { vis: true })) assert.equal(i.alpha, 1, i.name);
  for (const i of placeIcons(all, { vis: false })) assert.ok(i.alpha < 1, i.name);
  assert.equal(placeIcons({ station: 'ready', stationIcon: 'ui/water' }, { vis: false })[0].alpha, 1);
  assert.ok(placeIcons({ station: 'working', stationIcon: 'ui/meat' }, { vis: true })[0].alpha < 1);
});

test('a station is drawn with the icon of what waits there', () => {
  assert.deepEqual(
    placeIcons({ station: 'ready', stationIcon: 'ui/water' }).map((i) => i.name),
    ['ui/water'],
  );
  assert.deepEqual(
    placeIcons({ station: 'working', stationIcon: 'ui/meat' }).map((i) => i.name),
    ['ui/meat'],
  );
});

test('each icon keeps to its corner and inside the cell, however many share a corner', () => {
  const cell = 48,
    all = {
      fire: 'Steady',
      bones: true,
      grave: true,
      carcass: true,
      body: true,
      rack: true,
      cache: true,
      pile: true,
      discovery: true,
      shelter: 'Lean-to',
      den: true,
      station: 'ready',
      stationIcon: 'ui/meat',
    };
  const icons = placeIcons(all, { cell, sp: 32 });
  for (const i of icons) {
    assert.ok(
      i.x >= 0 && i.y >= 0 && i.x + i.size <= cell && i.y + i.size <= cell,
      `${i.name} at ${i.x},${i.y} size ${i.size}`,
    );
  }
  const at = (name) => icons.find((i) => i.name === name);
  const top = (i) => i.y + i.size / 2 < cell / 2,
    left = (i) => i.x + i.size / 2 < cell / 2;
  for (const n of ['shelter', 'curing']) assert.ok(top(at(n)) && left(at(n)), n);
  for (const n of ['danger', 'ui/inspect']) assert.ok(top(at(n)) && !left(at(n)), n);
  for (const n of ['loot', 'cache']) assert.ok(!top(at(n)) && left(at(n)), n);
  for (const n of ['fire', 'body', 'bones', 'ui/burial', 'carcass']) assert.ok(!top(at(n)), n);
  assert.ok(!left(at('fire')), 'the fire keeps the bottom right');
  // however full, no two icons on a row lie one on the other
  for (const p of [
    all,
    { fire: 'Steady', carcass: true, pile: true },
    { pile: true, cache: true },
    { fire: 'Cold', bones: true, carcass: true, cache: true, pile: true },
  ]) {
    const drawn = placeIcons(p, { cell, sp: 32 });
    for (const a of drawn)
      for (const b of drawn) {
        if (a === b || a.y < cell / 2 !== b.y < cell / 2) continue;
        assert.ok(
          a.x + a.size <= b.x + 1 || b.x + b.size <= a.x + 1,
          `${a.name} and ${b.name} overlap in ${JSON.stringify(p)}`,
        );
      }
  }
});

test('the place lines name each mark with the icon the map draws it with', () => {
  for (const [mark, name] of Object.entries(MARK_ICON))
    assert.deepEqual(
      placeIcons({ [mark]: true }).map((i) => i.name),
      [name],
      mark,
    );
  assert.equal(new Set(Object.values(MARK_ICON)).size, Object.keys(MARK_ICON).length, 'every mark its own icon');
});

test('the sleep picker forecasts the core after the length chosen, and a verb with no forecast has no line', () => {
  const sleep = { durations: [60, 480], coreAfterDurationsF: [98.4, 94.1] };
  assert.equal(sleepForecast(98.6, sleep, 480), 'Core 98.6 → 94.1°F (est.)');
  assert.equal(sleepForecast(98.6, { durations: [15, 30] }, 30), null);
});

test('a failed strike dies past the first fifth of the bar, and mostly late', async () => {
  const { failPoint } = await import('../App/wwwroot/fire-fx.js');
  assert.equal(failPoint(0), 0.2);
  assert.ok(failPoint(0.999999) <= 0.95);
  const pts = Array.from({ length: 1000 }, (_, i) => failPoint(i / 1000));
  assert.ok(pts.filter((p) => p > 0.7).length > pts.length / 2, 'more than half land past 70%');
});

test('the fire is deep red cold and warm yellow at its hottest, and redder for less heat', async () => {
  const { fireRGB, heatK, HOTTEST_F } = await import('../App/wwwroot/fire-fx.js');
  assert.deepEqual(fireRGB(0), [110, 20, 10]);
  assert.deepEqual(fireRGB(1), [255, 218, 120]);
  assert.equal(heatK(HOTTEST_F * 2), 1);
  assert.equal(heatK(-5), 0);
  for (let t = 0.1; t <= 1; t += 0.1) assert.ok(fireRGB(t)[1] >= fireRGB(t - 0.1)[1], `green rises with heat at ${t}`);
});

test("a fire's glow on the map grows with its heat and the night, and a cold fire has none (#874)", async () => {
  const { fireGlow, GLOW_REACH, phaseHeatK } = await import('../App/wwwroot/fire-fx.js');
  for (const dim of [0, 0.5, 1]) assert.deepEqual(fireGlow(0, dim), { radius: 0, alpha: 0 }, `cold at dim ${dim}`);
  const steps = [0, 0.1, 0.25, 0.5, 0.75, 1];
  for (const dim of steps)
    for (let i = 1; i < steps.length; i++) {
      const a = fireGlow(steps[i - 1], dim),
        b = fireGlow(steps[i], dim);
      assert.ok(
        b.radius > a.radius && b.alpha > a.alpha,
        `hotter glows wider and stronger at dim ${dim}, heat ${steps[i]}`,
      );
    }
  for (const k of steps.slice(1))
    for (let i = 1; i < steps.length; i++) {
      const a = fireGlow(k, steps[i - 1]),
        b = fireGlow(k, steps[i]);
      assert.ok(b.alpha > a.alpha && b.radius >= a.radius, `darker glows stronger at heat ${k}, dim ${steps[i]}`);
    }
  assert.equal(GLOW_REACH, 1, "the fire's tile and a half-tile around it");
  assert.ok(fireGlow(1, 1).radius <= GLOW_REACH, 'never past the light');
  assert.ok(
    fireGlow(1, 1, 3).radius <= 3 && fireGlow(1, 1, 3).radius > GLOW_REACH,
    'a lit radius, once the Sim gives one, is the reach',
  );
  assert.ok(fireGlow(1, 1).alpha <= 1);
  assert.equal(phaseHeatK('Cold'), 0);
  assert.ok(phaseHeatK('Embers') > 0 && phaseHeatK('Embers') < phaseHeatK('Low'), 'embers glow, least');
  assert.ok(phaseHeatK('Low') < phaseHeatK('Steady') && phaseHeatK('Steady') < phaseHeatK('Roaring'));
});

test('a fuel flares by its size: tinder least, oak most', async () => {
  const { fuelSize } = await import('../App/wwwroot/fire-fx.js');
  assert.ok(fuelSize('Tinder') < fuelSize('Stick'));
  assert.ok(fuelSize('Stick') < fuelSize('BirchBranch'));
  assert.ok(fuelSize('BirchBranch') < fuelSize('OakFirewood'));
});

test('each front the Sim words has its own glyph, and a clear spell is no storm (#769)', () => {
  const names = JSON.parse(
    readFileSync(new URL('../../Sim/Content/names.json', import.meta.url), 'utf8').replace(/^\s*\/\/.*$/gm, ''),
  );
  for (const word of Object.values(names.FrontType)) assert.ok(FRONT_SYMBOL[word], `no glyph for "${word}"`);
  assert.equal(frontSymbol('Clear Spell'), 'clear_day');
  assert.notEqual(frontSymbol('Clear Spell'), 'storm');
});

// App.csproj ships no pixel file for the page's interface, so a `ui/` or `tracks/` name
// the page or the host writes with no Material glyph in SYMBOL would be a broken image. No list of exceptions: a new name needs its glyph.
test('every ui/ and tracks/ icon name written in the page or the host has a Material glyph', () => {
  const read = (f) => readFileSync(new URL(f, import.meta.url), 'utf8');
  const dirs = ['../App/wwwroot', '../Host'];
  const files = dirs.flatMap((d) =>
    readdirSync(new URL(`${d}/`, import.meta.url))
      .filter((f) => /\.(js|cs)$/.test(f))
      .map((f) => `${d}/${f}`),
  );
  const missing = new Set();
  for (const f of files)
    for (const [, name] of read(f).matchAll(/["'`]((?:ui|tracks)\/[a-z-]+)["'`]/g))
      if (!SYMBOL[name]) missing.add(`${name} (${f})`);
  assert.deepEqual([...missing], []);
});

// The page's icon font is a subset of Material Symbols: a glyph the code names that the subset lacks would show as its
// name. tools/icon-font.mjs cuts a new subset.
test('every glyph the page names is in its icon font, which stays small and is fetched by its own hash (#1055)', () => {
  const subset = new Set(readNames(SUBSET));
  const missing = [...namedGlyphs()].filter((n) => !subset.has(n)).sort();
  assert.deepEqual(missing, [], 'run node rebuild/Web/tools/icon-font.mjs to cut a subset with them');
  const all = new Set(readNames(ALL_NAMES));
  assert.deepEqual(
    [...subset].filter((n) => !all.has(n)),
    [],
    'a subset name Material Symbols does not know',
  );
  assert.ok(statSync(FONT).size < 50_000, `the icon font is ${statSync(FONT).size} bytes`);
  for (const f of FONT_URL_FILES) {
    const vs = [...readFileSync(f, 'utf8').matchAll(FONT_URL)].map((m) => m[1]);
    assert.deepEqual(vs, [fontHash()], `${f.pathname} names the font once, at its hash`);
  }
});

test('the glyph names the code means are found through a helper, a ternary and an icon span', () => {
  const certain = certainGlyphs(),
    page = pageGlyphs();
  for (const n of ['volume_off', 'volume_up', 'chevron_right', 'arrow_forward', 'question_mark', SKY_SYMBOL.clear])
    assert.ok(certain.has(n), n);
  for (const n of ['monitor_heart', 'layers', 'device_thermostat', 'apparel']) assert.ok(page.has(n), n);
});

// A verb's kind is its ActivityDef's Page in the Sim: each one declared plainly has its own icon,
// so a new verb does not fall back to the inspect glass. A fight move's icon comes from the host's Words.FightIcon.
test('each page kind the Sim declares has its own verb icon, with a glyph', () => {
  const sim = new URL('../../Sim/', import.meta.url);
  const files = readdirSync(sim, { recursive: true }).filter((f) => f.endsWith('.cs') && !/(^|\/)(obj|bin)\//.test(f));
  const kinds = new Set();
  for (const f of files)
    for (const [, k1, k2] of readFileSync(new URL(f, sim), 'utf8').matchAll(
      /\w+<\w+>\("[a-z]+", "([a-z]+)"|Page = \w+ => "([a-z]+)"/g,
    ))
      kinds.add(k1 ?? k2);
  kinds.delete('fight');
  for (const k of ['give', 'ask', 'together', 'part']) assert.ok(kinds.has(k), `the Sim declares no "${k}"`);
  const missing = [...kinds].filter((k) => !KIND_ICON[k] || (/^ui\//.test(KIND_ICON[k]) && !SYMBOL[KIND_ICON[k]]));
  assert.deepEqual(missing, []);
  assert.equal(
    new Set(['give', 'ask', 'together', 'part'].map((k) => KIND_ICON[k])).size,
    4,
    'each proposal has an icon of its own',
  );
});

test('an icon with no glyph is reported, not drawn as a file; a portrait is pixel art', () => {
  const errors = [],
    was = console.error;
  console.error = (...a) => errors.push(a.join(' '));
  try {
    assert.match(img('ui/nothing-here'), /question_mark/);
  } finally {
    console.error = was;
  }
  assert.equal(errors.length, 1);
  assert.match(img('animals/wolf'), /<img[^>]*icons\/animals\/wolf\.png/);
  assert.match(img('tracks/hoof'), />pets</);
});

test('every icon the map draws as pixel art is shipped, and no ui/ file is shipped for the interface', () => {
  const csproj = readFileSync(new URL('../App/App.csproj', import.meta.url), 'utf8');
  const shipped = (name) =>
    existsSync(new URL(`../../../assets/icons/${name}.png`, import.meta.url)) &&
    (!/^(ui|tracks)\//.test(name) || csproj.includes(`assets/icons/${name}.png`));
  // A station's icon is Words.ResourceIcon's: each name it returns.
  const stations = ['ui/water', 'ui/meat', 'ui/medicine', 'ui/sticks', 'ui/hide', 'ui/materials'];
  const marks = Object.values(MARK_ICON).concat(stations, ['player', 'shelter', 'fire', 'embers', 'fire_pit_cold']);
  assert.deepEqual(
    marks.filter((n) => !shipped(n)),
    [],
  );
});

test('a press that doubles the last one, at the same point or of the same key, does not count; another press does', () => {
  const counts = pressGate();
  assert.equal(counts({ at: 0, x: 100, y: 100 }), true);
  assert.equal(counts({ at: 120, x: 104, y: 98 }), false, 'a double click');
  assert.equal(counts({ at: 240, x: 100, y: 100 }), false, "a third press, still within the first one's window");
  assert.equal(counts({ at: DOUBLE_MS, x: 100, y: 100 }), true, 'a press after the window');
  assert.equal(counts({ at: DOUBLE_MS + 50, x: 100 + DOUBLE_PX + 1, y: 100 }), true, 'a quick press elsewhere');
  assert.equal(counts({ at: DOUBLE_MS + 100, key: 'Escape' }), true, 'a key after a click');
  assert.equal(counts({ at: DOUBLE_MS + 200, key: 'Escape' }), false, 'the same key again');
  assert.equal(counts({ at: DOUBLE_MS + 250, key: 'x' }), true, 'another key');
  assert.equal(
    counts({ at: DOUBLE_MS + 300, x: 100 + DOUBLE_PX + 1, y: 100 }),
    true,
    "a click after a key, at the last click's point",
  );
});

test('a walk key always counts, so two quick taps walk two steps, and it does not stand in for the last press (#1131)', () => {
  const counts = pressGate();
  assert.equal(counts({ at: 0, key: 'd' }), true);
  assert.equal(counts({ at: 150, key: 'd' }), true, 'a tap, release and tap within DOUBLE_MS');
  assert.equal(counts({ at: 200, key: 'x' }), true);
  assert.equal(counts({ at: 250, key: 'A' }), true);
  assert.equal(counts({ at: 300, key: 'x' }), false, 'the letter between does not let a doubled key through');
});

test('an arrow always counts: it pans while it is held, so a tap then a hold pans on (#1159)', () => {
  const counts = pressGate();
  assert.equal(counts({ at: 0, key: 'ArrowRight' }), true);
  assert.equal(counts({ at: 150, key: 'ArrowRight' }), true);
});

test('a walk hands on the letter pressed during it only when it arrived, alive, out of a fight, with nothing to read (#1131)', () => {
  const landed = {
    outcome: 'surviving',
    combat: null,
    receipt: null,
    underway: { kind: 'walk', finished: true, outcome: 'finished' },
  };
  assert.equal(chainsWalk(landed), true);
  for (const outcome of ['interrupted', 'refused', 'stopped'])
    assert.equal(chainsWalk({ ...landed, underway: { ...landed.underway, outcome } }), false, outcome);
  assert.equal(chainsWalk({ ...landed, combat: { actions: [] } }), false, 'a fight');
  assert.equal(chainsWalk({ ...landed, outcome: 'died' }), false, 'a death');
  assert.equal(chainsWalk({ ...landed, receipt: { lines: [] } }), false, 'a receipt to read');
  assert.equal(
    chainsWalk({ ...landed, underway: { ...landed.underway, kind: 'sleep' } }),
    false,
    'the host handed over a sleep',
  );
  assert.equal(chainsWalk({ ...landed, underway: { ...landed.underway, finished: false } }), false, 'still under way');
});

test('a walk is saved as it lands in a hidden tab, or once walking has gone unsaved for the cap (#1131)', () => {
  assert.equal(savesAtLanding(false, 0), false);
  assert.equal(savesAtLanding(false, WALK_SAVE_CAP_MS - 1), false);
  assert.equal(savesAtLanding(false, WALK_SAVE_CAP_MS), true, 'walking without a pause');
  assert.equal(savesAtLanding(true, 0), true, 'a tab put away');
});

test('an injury flashes once when it lands, stays marked until the body is seen, and a run starts with old news (#773)', () => {
  const view = (dealts, outcome = 'surviving') => ({
    outcome,
    body: { injuries: dealts.map((d) => ({ text: 'a bruise', cause: 'a fall on rock', dealt: d })) },
  });
  // a run's first view: its injuries are old, nothing flashes
  let { flash, marks } = hurtNews(null, view([40, null]));
  assert.deepEqual([flash, marks], [null, { seen: 40, flashed: 40 }]);
  ({ flash, marks } = hurtNews(marks, view([40, null])));
  assert.equal(flash, null);
  ({ flash, marks } = hurtNews(marks, view([40, 90])));
  assert.equal(flash, 'red');
  assert.deepEqual(
    [
      isFreshHurt({ dealt: 90 }, marks.seen),
      isFreshHurt({ dealt: 40 }, marks.seen),
      isFreshHurt({ dealt: null }, marks.seen),
    ],
    [true, false, false],
  );
  ({ flash, marks } = hurtNews(marks, view([40, 90])));
  assert.equal(flash, null, 'once, not on every view after');
  // a blow that kills shows the death screen, not a flash
  assert.equal(hurtNews(marks, view([40, 90, 120], 'dead')).flash, null);
  // after a new game the marks start again, so an older run's late minutes hide nothing
  ({ flash, marks } = hurtNews(null, view([])));
  assert.equal(hurtNews(marks, view([5])).flash, 'red');
});

test('frostbite landing asks for the cold flash, a cut for the red, and a blow beside it wins (#878)', () => {
  const view = (injuries) => ({ outcome: 'surviving', body: { injuries } });
  const bite = (dealt) => ({
    text: 'frostbitten fingers on the left hand',
    kind: 'frostbite',
    cause: 'the cold',
    dealt,
  });
  const cut = (dealt) => ({ text: 'a cut on the left forearm', kind: 'cut', cause: 'a wolf', dealt });
  const { marks } = hurtNews(null, view([]));
  assert.equal(hurtNews(marks, view([bite(30)])).flash, 'cold');
  assert.equal(hurtNews(marks, view([cut(30)])).flash, 'red');
  assert.equal(hurtNews(marks, view([bite(30), cut(30)])).flash, 'red');
  // an old cut under a fresh bite: the bite is the news
  const after = hurtNews(marks, view([cut(10)])).marks;
  assert.equal(hurtNews(after, view([cut(10), bite(30)])).flash, 'cold');
});

test('a blow lands as hard as its worst new injury, and as hard as a blow can at the brink', () => {
  const view = (injuries, vitality = 1) => ({
    outcome: 'surviving',
    vitals: [{ stat: 'vitality', pct: vitality }],
    body: { injuries: injuries.map(([dealt, severity]) => ({ text: 'a cut', dealt, severity })) },
  });
  const { marks } = hurtNews(null, view([[40, 0.9]]));
  assert.equal(
    hurtNews(
      marks,
      view([
        [40, 0.9],
        [90, 0.1],
        [90, 0.3],
      ]),
    ).severity,
    0.3,
    'the old wound does not count',
  );
  assert.equal(
    hurtNews(
      marks,
      view(
        [
          [40, 0.9],
          [90, 0.1],
        ],
        0.1,
      ),
    ).severity,
    1,
  );
  assert.equal(hurtNews(marks, view([[40, 0.9]])).severity, 0, 'no new blow');
});

// The clicked tile's menu: the sheet less its empty groups, then who is there, the one picked opened beneath its row.
const body = {
  coreTempF: 98,
  caloriesKcal: 900,
  hydrationMl: 2000,
  clothing: { pct: 0.25, capacityF: 6.4, clo: 1.2 },
  effects: [],
  injuries: [],
  impaired: [],
};
const actor = (id, name, extra = {}) => ({
  id,
  icon: 'animals/caribou',
  name,
  doing: 'Grazing',
  panel: {
    id,
    name,
    vitals: [{ stat: 'food', pct: 0.5, details: [] }],
    alerts: [],
    body,
    mind: [
      { fact: fact('Fear', '20%', null, 'ui/warning'), lines: [] },
      {
        fact: fact('Plan', 'For food', null, 'ui/food'),
        lines: [fact('Began', null, 590, 'ui/clock'), fact('Walking', 'Here', null, 'ui/follow')],
      },
    ],
  },
  ...extra,
});
const MENU = {
  x: 3,
  y: 4,
  place: 'Forest',
  terrain: 'Forest',
  sheet: SHEET,
  actors: [actor(1, 'Caribou 1'), actor(2, 'Caribou 2')],
};

test("the menu leaves off the sheet's empty groups and lists who is here, only the picked one opened", () => {
  const html = tileMenuBody(MENU, { now: 600, picked: 2, unseen: 'Never seen.' });
  assert.doesNotMatch(html, /Animals|Nothing noted/);
  assert.match(html, /Who is here/);
  assert.equal((html.match(/class="mi tile-actor"/g) ?? []).length, 2);
  assert.match(html, /data-actor="1" aria-expanded="false"/);
  assert.match(html, /data-actor="2" aria-expanded="true"/);
  assert.equal((html.match(/class="tile-detail"/g) ?? []).length, 1);
  assert.doesNotMatch(html, /Opinion of you/);
});

test('the lead heads the menu, above the sheet, so a tile that differs never moves them', () => {
  const html = tileMenuBody(MENU, { now: 600, picked: 2, unseen: '', lead: 2 });
  const who = html.indexOf('Who is here'),
    sheet = html.indexOf('class="sheet"');
  assert.ok(who >= 0 && sheet > who, 'who is here comes before the sheet');
  assert.ok(html.indexOf('data-actor="2"') < html.indexOf('data-actor="1"'), 'the lead first among them');
  assert.ok(html.indexOf('class="tile-detail"') < html.indexOf('data-actor="1"'), 'their panel beneath their own row');
  const unled = tileMenuBody(MENU, { now: 600, picked: 2, unseen: '' });
  assert.ok(unled.indexOf('class="sheet"') < unled.indexOf('Who is here'), 'with no lead, the sheet first');
  const gone = tileMenuBody(MENU, { now: 600, picked: null, unseen: '', lead: 9 });
  assert.ok(gone.indexOf('class="sheet"') < gone.indexOf('Who is here'), 'one not on the tile heads nothing');
});

test('ground never seen says so, and a person standing with you opens on their opinion', () => {
  assert.match(tileMenuBody({ ...MENU, sheet: null, actors: [] }, { now: 0, unseen: 'Never seen.' }), /Never seen\./);
  const her = actor(5, 'Sura', { opinion: { value: 0.42, causes: [fact('You fed the fire at her camp', null, 570)] } });
  const html = tileMenuBody({ ...MENU, actors: [her] }, { now: 600, picked: 5, unseen: '' });
  assert.match(html, /Opinion of you[\s\S]*\+0\.42[\s\S]*class="opbar plus"[\s\S]*You fed the fire/);
});

test("a mind is the sheet's lines, one fact to a line, with the plan's steps beneath it and the opinion of you inside it", () => {
  const her = actor(5, 'Sura', { opinion: { value: 0.42, causes: [] } });
  const html = tileMenuBody({ ...MENU, actors: [her] }, { now: 600, picked: 5, unseen: '' });
  const mind = html.slice(html.indexOf('>Mind<'), html.indexOf('>Survival<'));
  assert.match(mind, /<div class="ses"><div class="se"><div class="sf">[\s\S]*?Fear<\/span><span class="v">20%/);
  assert.match(
    mind,
    /Plan<\/span><span class="v">For food[\s\S]*?<div class="sf sub">[\s\S]*?Began[\s\S]*?10m ago[\s\S]*?Walking<\/span><span class="v">Here/,
  );
  assert.match(mind, /Opinion of you/);
  assert.doesNotMatch(mind.replace(/<[^>]*>/g, ' '), /·|;/, 'no facts joined on a line');
});

// The clothing is one bar: filled by the heat it holds, its tip naming that and its insulation as two stats, each said what it is.
test("the clothing bar's tip names warmth held and insulation, each with its value and what it is", () => {
  const [title, lines] = clothingTip({ pct: 0.25, capacityF: 6.4, clo: 1.2 });
  assert.equal(title, 'Clothing');
  assert.deepEqual(lines, [
    'Warmth held: 1.6°F of 6.4°F',
    'm:Heat the clothes have stored, from a fire or work, spent before the body cools.',
    'Insulation: 1.2 clo',
    "m:How much the clothes slow the body's heat loss.",
  ]);
  assert.equal(titleTip('T', ['a', 'm:b', 'g:c']), 'title="T\na\nb\nc"', 'a native title drops the marks');
});

test("a person's panel in the menu has one orange clothing bar, its tip both stats, and no second Clothing row", () => {
  const html = tileMenuBody(MENU, { now: 600, picked: 2, unseen: '' });
  assert.match(
    html,
    /title="Clothing\nWarmth held: 1\.6°F of 6\.4°F\n[^"]*\nInsulation: 1\.2 clo\n[^"]*"[\s\S]*>apparel<[\s\S]*class="bar bar--warmth"><div class="bar__fill" style="width:25%"/,
  );
  assert.equal(html.match(/bar--warmth/g).length, 1);
  assert.doesNotMatch(html, /stat-row__label">Clothing/, 'no Clothing row beside the bar');
  assert.doesNotMatch(html, /\d clo<\/span>/, 'the clo shows in the tip, not a row');
});

test('one alone on the tile opens by itself; a closed list stays closed; one who leaves is let go', () => {
  const one = [actor(1, 'Caribou')];
  assert.equal(pickOf(one, undefined), 1);
  assert.equal(pickOf(one, null), null);
  assert.equal(pickOf(MENU.actors, undefined), null);
  assert.equal(pickOf(MENU.actors, 2), 2);
  assert.equal(pickOf(one, 2), 1);
  assert.equal(pickOf(MENU.actors, 9), null);
});

test('a followed person is named with a way to stop; one lost says why and that the menu stopped', () => {
  const on = followBar({ name: 'Sura' });
  assert.match(on, /Following <b>Sura<\/b>/);
  assert.match(on, /id="unfollow"/);
  const lost = followBar({ name: 'Sura', lost: 'Dead.' });
  assert.match(lost, /<b>Sura<\/b><div>Dead\.<\/div><div class="muted">No longer following\.<\/div>/);
  assert.doesNotMatch(lost, /id="unfollow"/);
});

test('company turns low and critical at its own Want and Need lines; the other vitals at the shared ones', () => {
  const company = (pct) => vitalLevel({ stat: 'company', pct, wantPct: 0.5, needPct: 0.25 });
  assert.deepEqual([company(0.6), company(0.4), company(0.2)], ['', 'low', 'crit']);
  const food = (pct) => vitalLevel({ stat: 'food', pct });
  assert.deepEqual([food(0.4), food(0.3), food(0.1)], ['', 'low', 'crit']);
});

test('rest turns low past its Want line and critical past its Need line, which its VitalDto carries (#1133)', () => {
  const rest = (pct) => vitalLevel({ stat: 'rest', pct, wantPct: 0.5, needPct: 0.35 });
  assert.deepEqual([rest(0.5), rest(0.35), rest(0.28), rest(0.15)], ['', 'low', 'crit', 'crit']);
});

test("a person's panel in the menu has a Company bar beside the others, coloured as it stands", () => {
  const lonely = actor(7, 'Sura');
  lonely.panel = {
    ...lonely.panel,
    vitals: [
      { stat: 'food', pct: 0.9, details: [] },
      { stat: 'company', pct: 0.2, details: ['20%'], wantPct: 0.5, needPct: 0.25 },
    ],
  };
  const html = tileMenuBody({ ...MENU, actors: [lonely] }, { now: 600, picked: 7, unseen: '' });
  assert.match(html, /tile-vital">Company<\/span><div class="bar bar--company"><div class="bar__fill danger"/);
  assert.match(html, /tile-vital">Food<\/span><div class="bar bar--food"><div class="bar__fill "/);
});

test("a vital's tooltip opens on its plain percentage, coloured by how low it stands (#1054)", () => {
  assert.equal(vitalPctLine({ stat: 'food', pct: 0.8 }), 'g:80%');
  assert.equal(vitalPctLine({ stat: 'food', pct: 0.3 }), 'w:30%');
  assert.equal(vitalPctLine({ stat: 'food', pct: 0.1 }), 'b:10%');
  assert.equal(vitalPctLine({ stat: 'company', pct: 0.4, wantPct: 0.5, needPct: 0.25 }), 'w:40%');
});

test("an injury's class is the old panel's, minor to critical, read off its severity (#1054)", () => {
  assert.deepEqual([0.1, 0.3, 0.5, 0.79, 0.8, 1].map(injuryClass), [
    'minor',
    'moderate',
    'severe',
    'severe',
    'critical',
    'critical',
  ]);
});

test('an effect worsens or improves by its sampled change an hour, and rounding is no trend (#1054)', () => {
  assert.equal(effectTrend(undefined), '');
  assert.equal(effectTrend(0.2), 'worsening');
  assert.equal(effectTrend(-0.2), 'improving');
  assert.equal(effectTrend(0.04), 'stable');
});

test("the trend sample holds the vitals and each effect's severity by name (#1054)", () => {
  const v = {
    vitals: [
      { stat: 'warmth', pct: 0.9 },
      { stat: 'vitality', pct: 0.8 },
    ],
    body: {
      coreTempF: 97,
      caloriesKcal: 900,
      hydrationMl: 1500,
      restedPct: 0.5,
      effects: [{ name: 'Shivering', severity: 0.3 }],
    },
  };
  assert.deepEqual(trendValues(v), {
    vitality: 80,
    warmth: 97,
    food: 900,
    water: 1.5,
    rest: 50,
    'fx:Shivering': 0.3,
  });
});

test('the place header names its terrain and never its coordinates', () => {
  const html = tileMenuChips({ place: 'Old Camp', terrain: 'Forest', x: 6, y: 40 });
  assert.match(html, /Forest/);
  assert.doesNotMatch(html, /6,40/);
  assert.equal(tileMenuChips({ place: 'Forest', terrain: 'Forest', x: 6, y: 40 }), '');
});
