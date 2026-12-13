// The play log's metrics and dashboard page, on sessions built by hand: run with
//   node --test tools/playlog-metrics.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { metrics, readSessions, runsOf, liveTime, histogram, quantile } from './playlog-metrics.mjs';
import { page } from './playlog-dashboard.mjs';

const T0 = Date.parse('2026-12-01T10:00:00Z');
const S = 1000,
  MIN = 60 * S;

/** A session row and its chunks, from entries: one chunk per entry list, numbered in order. */
function session(id, player, entryLists, { device = 'desktop', at = T0 } = {}) {
  return {
    row: {
      id,
      player,
      build: 'b1',
      user_agent: device === 'phone' ? 'Mozilla/5.0 (iPhone) Mobile' : 'Mozilla/5.0 (X11)',
      started_at: new Date(at).toISOString(),
    },
    chunks: entryLists.map((entries, seq) => ({
      session: id,
      seq,
      received_at: new Date(entries.at(-1)?.t ?? at).toISOString(),
      entries,
    })),
  };
}
const data = (...ss) => ({ sessions: ss.map((s) => s.row), chunks: ss.flatMap((s) => s.chunks) });

const born = (t, seed, place = 'Camp') => ({ t, op: 'newGame', arg: seed, minute: 0, clock: 'Day 1 09:00', place });
const verb = (t, label, kind = 'work', extra = {}) => ({
  t,
  ms: 80,
  op: 'act',
  arg: { verb: '1.1' },
  minute: 0,
  place: 'Camp',
  underway: { label, kind, finished: false },
  ...extra,
});
const done = (t, label, minute, kind = 'work', extra = {}) => ({
  t,
  op: 'act',
  arg: { advance: 5 },
  minute,
  clock: `Day ${1 + Math.floor((540 + minute) / 1440)} 09:00`,
  place: 'Camp',
  underway: { label, kind, finished: true, outcome: 'finished' },
  ...extra,
});
const ui = (t, arg) => ({ t, op: 'ui', arg });
const tick = (t, minute) => ({
  t,
  op: 'act',
  arg: { wait: 1 },
  minute,
  place: 'Camp',
  underway: { label: 'Wait', kind: 'wait', finished: true },
});

test('sessions read their chunks in order and count the numbers that never arrived', () => {
  const s = session('a', 'p', [[born(T0, 1)], [ui(T0 + S, { drawer: 'log' })], [ui(T0 + 2 * S, { drawer: null })]]);
  s.chunks.splice(1, 1);
  const [read] = readSessions(data(s));
  assert.deepEqual(
    read.entries.map((e) => e.op),
    ['newGame', 'ui'],
  );
  assert.equal(read.missing, 1);
});

test('a session splits into runs at each game begun or loaded, and a run ends at its death', () => {
  const s = session('a', 'p', [
    [
      born(T0, 3),
      verb(T0 + 10 * S, 'Forage'),
      done(T0 + 20 * S, 'Forage', 600, 'work', { outcome: 'died', death: { cause: 'Cold' } }),
    ],
    [{ t: T0 + MIN, op: 'load', minute: 300, place: 'Camp' }],
  ]);
  const runs = runsOf(readSessions(data(s))[0]);
  assert.deepEqual(
    runs.map((r) => [r.kind, r.seed, r.outcome, r.gameMinutes]),
    [
      ['new', 3, 'died', 600],
      ['continued', null, null, 0],
    ],
  );
  assert.equal(runs[0].death.cause, 'Cold');
});

test('live time counts short gaps while visible, by what was under way, and leaves out time away', () => {
  const s = session('a', 'p', [
    [
      born(T0, 1),
      verb(T0 + 10 * S, 'Forage', 'gather'),
      done(T0 + 40 * S, 'Forage', 30, 'gather'),
      ui(T0 + 50 * S, { drawer: 'body' }),
      ui(T0 + 60 * S, { drawer: null }),
      ui(T0 + 70 * S, { visible: false }),
      ui(T0 + 10 * MIN, { visible: true }),
      tick(T0 + 10 * MIN + 5 * S, 31),
      tick(T0 + 20 * MIN, 32),
    ],
  ]);
  const live = liveTime(readSessions(data(s))[0]);
  assert.equal(live.ms, 75 * S, '70 s before hiding, 5 s after; the 10-minute gap is away');
  assert.equal(live.doing.get('gather'), 30 * S);
  assert.equal(live.doing.get('reading: body'), 10 * S);
});

test('the funnel counts the new runs that reached each step, with the real minutes it took', () => {
  const quick = session('a', 'p1', [
    [
      born(T0, 1),
      verb(T0 + 30 * S, 'Start a fire', 'fire'),
      done(T0 + 2 * MIN, 'Start a fire', 10, 'fire', { fire: true }),
    ],
  ]);
  const slow = session('b', 'p2', [[born(T0, 1), verb(T0 + 6 * MIN, 'Wait', 'wait')]]);
  const f = metrics(data(quick, slow), { now: T0 }).funnel;
  const step = (name) => f.steps.find((s) => s.name === name);
  assert.equal(f.runs, 2);
  assert.deepEqual([step('First verb').reached, step('First verb').medianMinutes], [2, 3.25]);
  assert.equal(step('Verb within 5 min').reached, 1);
  assert.deepEqual([step('Fire lit').reached, step('Fire lit').medianMinutes], [1, 2]);
  assert.equal(step('Day 2').reached, 0);
});

test('a quit is a session silent ten minutes that neither died nor won, with what led up to it', () => {
  const quitter = session('a', 'p1', [
    [
      born(T0, 1),
      verb(T0 + 10 * S, 'Forage', 'gather'),
      verb(T0 + 20 * S, 'Cut cattails', 'gather', {
        underway: { label: 'Cut cattails', outcome: 'refused', reason: 'No knife', finished: true },
      }),
      ui(T0 + 25 * S, { drawer: 'pack' }),
      tick(T0 + 30 * S, 5),
    ],
  ]);
  const dead = session('b', 'p2', [
    [born(T0, 1), done(T0 + 5 * S, 'Walk', 9, 'walk', { outcome: 'died', death: { cause: 'Cold' } })],
  ]);
  const recent = session('c', 'p3', [[born(T0 + 25 * MIN, 1)]], { at: T0 + 25 * MIN });
  const q = metrics(data(quitter, dead, recent), { now: T0 + 30 * MIN }).quits;
  assert.equal(q.list.length, 1);
  const [x] = q.list;
  assert.deepEqual(x.lastCommands, ['New game', 'Forage', 'Cut cattails']);
  assert.equal(x.lastRefusal, 'No knife');
  assert.equal(x.refusalSecondsBefore, 10);
  assert.equal(x.drawer, 'pack');
  assert.equal(x.doing, null, 'the idle minute is not something under way');
  assert.deepEqual(q.byRefusal, [{ key: 'No knife', n: 1 }]);
});

test('friction: rage and dead clicks, drawers shut with nothing done, a refusal asked again in other words', () => {
  const s = session('a', 'p', [
    [
      born(T0, 1),
      ...[0, 200, 400, 600].map((d) => ui(T0 + S + d, { click: 'act:stop' })),
      ui(T0 + 5 * S, { click: 'in:top' }),
      ui(T0 + 6 * S, { click: 'page' }),
      ui(T0 + 7 * S, { click: 'map' }),
      ui(T0 + 8 * S, { drawer: 'log' }),
      ui(T0 + 9 * S, { drawer: null }),
      ui(T0 + 10 * S, { drawer: 'fire' }),
      verb(T0 + 11 * S, 'Feed the fire', 'fire'),
      ui(T0 + 12 * S, { drawer: null }),
      ui(T0 + 13 * S, { drawer: 'job' }),
      ui(T0 + 14 * S, { drawer: null }),
      verb(T0 + 15 * S, 'Hunt small game', 'hunt', {
        underway: { label: 'Hunt small game', outcome: 'refused', finished: true },
      }),
      verb(T0 + 16 * S, 'Set a small game snare', 'make'),
    ],
  ]);
  const fr = metrics(data(s), { now: T0 }).friction;
  assert.deepEqual(fr.rage, [{ key: 'act:stop', n: 1 }]);
  assert.deepEqual(fr.dead, [
    { key: 'in:top', n: 1 },
    { key: 'page', n: 1 },
  ]);
  assert.deepEqual(
    fr.openThenClose.map((d) => [d.kind, d.opens, d.empty]),
    [
      ['fire', 1, 0],
      ['log', 1, 1],
    ],
    'the job drawer opens on its own, and is no choice',
  );
  assert.deepEqual(fr.refusals, [{ label: 'Hunt small game', tried: 1, refused: 1, rephrased: 1 }]);
});

test('hesitation runs from the screen settling to the next verb, and notes a look in between', () => {
  const s = session('a', 'p', [
    [
      born(T0, 1),
      verb(T0 + 4 * S, 'Forage', 'gather'),
      tick(T0 + 5 * S, 1),
      done(T0 + 10 * S, 'Forage', 30, 'gather'),
      tick(T0 + 11 * S, 31),
      ui(T0 + 12 * S, { drawer: 'pack' }),
      verb(T0 + 20 * S, 'Eat berries', 'eat'),
    ],
  ]);
  const h = metrics(data(s), { now: T0 }).hesitation;
  assert.deepEqual(
    h.byVerb.map((v) => [v.label, v.medianSeconds, v.lookedShare]),
    [
      ['Eat berries', 10, 1],
      ['Forage', 4, 0],
    ],
  );
});

test('choice spread: runs of one seed, what each chose k-th, in bits', () => {
  const run = (id, labels) => session(id, id, [[born(T0, 7), ...labels.map((l, i) => verb(T0 + (i + 1) * S, l))]]);
  const c = metrics(data(run('a', ['Fire', 'Wait']), run('b', ['Fire', 'Walk']), run('c', ['Fire'])), {
    now: T0,
  }).choices;
  assert.equal(c.seedsShared, 1);
  assert.deepEqual(
    c.rows.map((r) => [r.k, r.runs, r.distinct, r.top, r.bits]),
    [
      [1, 3, 1, 'Fire', 0],
      [2, 2, 2, 'Wait', 1],
    ],
  );
});

test('retention: a new run after a death, the same death twice, survival by run, players back later', () => {
  const died = (t, cause, minute) => done(t, 'Walk', minute, 'walk', { outcome: 'died', death: { cause } });
  const a = session('a', 'p1', [
    [born(T0, 1), died(T0 + MIN, 'Cold', 1440), born(T0 + 3 * MIN, 2), died(T0 + 4 * MIN, 'Cold', 2880)],
  ]);
  const back = session('b', 'p1', [[born(T0 + 2 * 24 * 60 * MIN, 3)]], { at: T0 + 2 * 24 * 60 * MIN });
  const once = session('c', 'p2', [[born(T0, 1)]]);
  const r = metrics(data(a, back, once), { now: T0 + 3 * 24 * 60 * MIN }).retention;
  // the second death's next run is two days later, in another session
  assert.deepEqual([r.deaths, r.restarted, r.medianRestartMinutes, r.sameCauseTwice], [2, 2, (2 + 2876) / 2, 1]);
  assert.deepEqual(
    r.survivalByRun.map((x) => [x.run, x.medianDays]),
    [
      [1, 1],
      [2, 2],
    ],
  );
  assert.deepEqual(r.back1, { eligible: 2, share: 0.5 });
  assert.deepEqual(r.back7, { eligible: 0, share: null });
});

test('performance: time to ready by device, sessions that never sent a command, how long calls took', () => {
  const played = session('a', 'p1', [[ui(T0, { ready: 900 }), born(T0 + S, 1), verb(T0 + 2 * S, 'Forage')]]);
  const left = session('b', 'p2', [[ui(T0, { ready: 4000 })]], { device: 'phone' });
  const p = metrics(data(played, left), { now: T0 }).performance;
  assert.deepEqual(
    p.ready.map((x) => [x.device, x.n, x.median]),
    [
      ['phone', 1, 4000],
      ['desktop', 1, 900],
    ],
  );
  assert.deepEqual([p.bounced, p.bounceShare], [1, 0.5]);
  assert.deepEqual(
    p.calls.map((x) => [x.kind, x.n, x.median]),
    [['verb', 1, 80]],
  );
});

test('histograms and quantiles', () => {
  assert.deepEqual(
    histogram([0, 1, 5, 9, 100], [1, 10]).map((b) => b.n),
    [1, 3, 1],
  );
  assert.equal(quantile([1, 2, 3, 4], 0.5), 2.5);
  assert.equal(quantile([], 0.5), null);
});

test('the page shows all eight metrics, escapes what players typed, and survives no data', () => {
  const s = session('a', 'p', [[born(T0, 1, '<script>x</script>'), verb(T0 + S, 'Forage')]]);
  const html = page(metrics(data(s), { now: T0 + 30 * MIN }), { now: T0 });
  for (let n = 1; n <= 8; n++) assert.match(html, new RegExp(`id="m${n}"`));
  assert.doesNotMatch(html, /<script>x/);
  assert.match(page(metrics({ sessions: [], chunks: [] }, { now: T0 })), /Nothing yet/);
});
