// The playtest log (App/wwwroot/playtest.js) against a stand-in client: run with
//   node --test tools/playtest.test.mjs
import { test, mock } from 'node:test';
import assert from 'node:assert/strict';
import {
  logOptions,
  withLog,
  replay,
  sendLeftovers,
  collectorUrl,
  playerId,
  playLogOff,
  setPlayLogOff,
} from '../App/wwwroot/playtest.js';

/** A game of a few rules: a verb starts an activity, advance runs it, the world is the minute and a counter. */
function fakeGame() {
  let w = null,
    underway = null;
  const view = () => ({
    minute: w.minute,
    place: { name: `tile ${w.x}` },
    outcome: 'surviving',
    underway: underway && {
      label: 'Wait',
      kind: 'wait',
      doneMinutes: underway.done,
      totalMinutes: underway.total,
      finished: underway.done >= underway.total,
    },
    log: w.log.slice(-40),
  });
  const line = (text) => w.log.push({ minute: w.minute, text });
  return {
    // A winter world begins later in the year; a pass of whole hours, an hour a slice, stopped where the signal finds it.
    newGame: async ({ seed, settle, days, season }, onProgress = () => {}, signal = null) => {
      const began = season === 'Winter' ? 100_000 : 0;
      w = { seed, minute: began, x: seed, log: [] };
      underway = null;
      // A stop is heard as the host says it: done, on the last day begun.
      for (let lived = 0; settle; lived += 60) {
        const done = lived >= days * 1440;
        onProgress({ donePct: lived / (days * 1440), days, done, minutes: lived });
        if (done) break;
        if (signal?.aborted) {
          onProgress({ donePct: 1, days: Math.max(1, Math.ceil(lived / 1440)), done: true, minutes: lived });
          break;
        }
        w.minute = began + lived + 60;
      }
      return view();
    },
    act: async (a) => {
      if (a.verb === 'bad') throw new Error('No verb bad');
      if (a.verb) {
        underway = { done: 0, total: a.minutes ?? 30 };
        line('You wait.');
      }
      if (a.advance) {
        const m = Math.min(a.advance, underway.total - underway.done);
        underway.done += m;
        w.minute += m;
        if (underway.done >= underway.total) line('Done waiting.');
      }
      if (a.stop) underway.done = underway.total;
      return view();
    },
    view: async () => view(),
    save: async () => {
      if (underway && underway.done < underway.total) throw new Error('Finish or stop the activity under way');
      return new TextEncoder().encode(JSON.stringify(w));
    },
    load: async (bytes) => {
      w = JSON.parse(new TextDecoder().decode(bytes));
      underway = null;
      return view();
    },
    scenario: async () => view(),
    observe: { marker: true },
  };
}

const clock =
  (t = 1_000_000) =>
  () =>
    (t += 1000);

test('the log is on only with ?log, and posts only to a URL it names', () => {
  assert.equal(logOptions(new URLSearchParams('seed=3')), null);
  assert.deepEqual(logOptions(new URLSearchParams('log')), { endpoint: null });
  assert.deepEqual(logOptions(new URLSearchParams('log=1')), { endpoint: null });
  assert.deepEqual(logOptions(new URLSearchParams('log=/playtest')), { endpoint: '/playtest' });
  assert.deepEqual(logOptions(new URLSearchParams('log=https://x.example/p')), { endpoint: 'https://x.example/p' });
});

test('each call is logged with its time, its minute and place, what is under way, and only the journal lines it brought', async () => {
  const { client, log } = withLog(fakeGame(), { now: clock(), build: 'abc123' });
  await client.newGame({ seed: 7 });
  await client.act({ verb: '1.2', minutes: 20 });
  await client.act({ advance: 20 });
  await Promise.resolve();
  assert.equal(log.session.build, 'abc123');
  const [born, started, done] = log.entries;
  assert.deepEqual([born.op, born.arg, born.minute, born.place], ['newGame', { seed: 7 }, 0, 'tile 7']);
  assert.deepEqual(started.lines, ['You wait.']);
  assert.equal(started.underway.finished, false);
  assert.deepEqual(done.lines, ['Done waiting.']);
  assert.equal(done.underway.finished, true);
  assert.equal(done.minute, 20);
  assert.ok(started.t < done.t);
  assert.equal(client.observe.marker, true, 'the rest of the client passes through');
});

test('a game begun with a settling pass is logged as one call, hears its progress, and replays', async () => {
  const { client, log } = withLog(fakeGame(), { now: clock() });
  const heard = [];
  await client.newGame({ seed: 7, settle: true, days: 10, people: 20 }, (p) => heard.push(p));
  await client.act({ verb: '1.2', minutes: 20 });
  assert.equal(heard.at(-1).done, true);
  assert.deepEqual(
    [log.entries[0].op, log.entries[0].arg, log.entries[0].minute, log.entries[0].lived],
    ['newGame', { seed: 7, settle: true, days: 10, people: 20 }, 14400, 14400],
  );
  const again = await replay(JSON.parse(JSON.stringify(log)), fakeGame());
  assert.equal(again.minute, 14400);
});

test('a settling pass stopped part way replays to the same minute, in a season that begins later in the year', async () => {
  for (const season of ['Summer', 'Winter']) {
    const { client, log } = withLog(fakeGame(), { now: clock() });
    const stop = new AbortController();
    await client.newGame(
      { seed: 7, settle: true, days: 2, people: 5, camp: 10, season },
      (p) => p.donePct >= 0.25 && stop.abort(),
      stop.signal,
    );
    const began = season === 'Winter' ? 100_000 : 0;
    assert.deepEqual([log.entries[0].minute, log.entries[0].lived], [began + 720, 720], season);
    const again = await replay(JSON.parse(JSON.stringify(log)), fakeGame());
    assert.equal(again.minute, began + 720, season);
  }
});

test('a stop pressed during the last slice, which ends the pass on its own, logs and replays the whole pass', async () => {
  const { client, log } = withLog(fakeGame(), { now: clock() });
  const stop = new AbortController();
  await client.newGame(
    { seed: 7, settle: true, days: 1, people: 5 },
    (p) => p.minutes === 1440 && stop.abort(),
    stop.signal,
  );
  assert.deepEqual([log.entries[0].minute, log.entries[0].lived], [1440, 1440]);
  assert.equal((await replay(JSON.parse(JSON.stringify(log)), fakeGame())).minute, 1440);
});

test('a log from before the one record replays: a seed alone, and a settled game under its own op', async () => {
  const record = {
    session: {},
    entries: [
      { op: 'newGame', arg: 4, minute: 0 },
      { op: 'newSettledGame', arg: { seed: 7, days: 2, people: 5 }, minute: 720 },
    ],
  };
  assert.equal((await replay(record, fakeGame())).minute, 720);
});

test('a failed call is logged with its error, and still throws', async () => {
  const { client, log } = withLog(fakeGame(), { now: clock() });
  await client.newGame({ seed: 1 });
  await assert.rejects(client.act({ verb: 'bad' }), /No verb bad/);
  assert.equal(log.entries.at(-1).error, 'No verb bad');
});

test('a save is kept at the start and every six game hours, never while a verb is under way', async () => {
  const { client, log } = withLog(fakeGame(), { now: clock() });
  await client.newGame({ seed: 1 });
  assert.ok(log.entries[0].save, 'the first view');
  for (let h = 0; h < 7; h++) {
    await client.act({ verb: 'w', minutes: 60 });
    await client.act({ advance: 30 });
    await client.act({ advance: 30 });
  }
  const saves = log.entries.filter((e) => e.save);
  assert.deepEqual(
    saves.map((e) => e.minute),
    [0, 360],
  );
  assert.ok(saves.every((e) => !e.underway || e.underway.finished));
});

test('marks and drawers are logged at the minute last seen', async () => {
  const { client, log } = withLog(fakeGame(), { now: clock() });
  await client.newGame({ seed: 1 });
  await client.act({ verb: 'w', minutes: 15 });
  await client.act({ advance: 15 });
  const shown = log.mark();
  log.ui({ drawer: 'fire' });
  assert.match(shown, /^\d\d:\d\d:\d\d$/);
  assert.equal(log.entries.at(-2).shown, shown, 'the mark keeps the time the chip showed');
  assert.deepEqual(
    log.entries.slice(-2).map((e) => [e.op, e.minute]),
    [
      ['mark', 15],
      ['ui', 15],
    ],
  );
  assert.equal(JSON.parse(JSON.stringify(log)).entries.length, log.entries.length, 'the download is the whole log');
});

test('a replay on a fresh game reaches the same world, loads included', async () => {
  const game = fakeGame(),
    { client, log } = withLog(game, { now: clock() });
  await client.newGame({ seed: 4 });
  await client.act({ verb: 'w', minutes: 30 });
  await client.act({ advance: 30 });
  const bytes = await client.save();
  await client.act({ verb: 'w', minutes: 90 });
  await client.act({ advance: 90 });
  await client.load(bytes);
  await client.act({ verb: 'w', minutes: 10 });
  await client.act({ advance: 10 });
  log.mark();
  await assert.rejects(client.act({ verb: 'bad' }));
  const fresh = fakeGame(),
    record = JSON.parse(JSON.stringify(log));
  const last = await replay(record, fresh);
  assert.equal(last.minute, 40);
  assert.deepEqual(await fresh.save(), await game.save());
});

test('a replay says where the game has changed under the log', async () => {
  const { client, log } = withLog(fakeGame(), { now: clock() });
  await client.newGame({ seed: 4 });
  await client.act({ verb: 'w', minutes: 30 });
  await client.act({ advance: 30 });
  const record = JSON.parse(JSON.stringify(log));
  record.entries[2].minute = 25;
  await assert.rejects(replay(record, fakeGame()), /entry 2 \(act\): minute 30 now, 25 then/);
});

/** A post that records what it was sent, and fails while `up` is false. */
function collector() {
  const c = {
    up: true,
    posts: [],
    post: async (url, init) => {
      if (!c.up) throw new Error('offline');
      c.posts.push({ url, ...JSON.parse(init.body) });
      return { ok: true };
    },
    seqs: () => c.posts.flatMap((p) => p.chunks.map((k) => k.seq)),
    ops: () => c.posts.flatMap((p) => p.chunks.flatMap((k) => k.entries.map((e) => e.op))),
  };
  return c;
}

/** localStorage, in memory. */
function memoryStore(init = {}) {
  const m = new Map(Object.entries(init));
  return {
    m,
    get: (k) => m.get(k) ?? null,
    set: (k, v) => m.set(k, String(v)),
    remove: (k) => m.delete(k),
    keys: () => [...m.keys()],
  };
}

const quietly = async (f) => {
  const warn = console.warn;
  console.warn = () => {};
  try {
    return await f();
  } finally {
    console.warn = warn;
  }
};
const settle = () => new Promise((r) => setImmediate(r));

test('a command posts at once, with the session; the clock minutes wait for the next flush', async () => {
  const c = collector();
  const { client, log } = withLog(fakeGame(), {
    endpoint: '/p',
    post: c.post,
    now: clock(),
    build: 'b1',
    player: 'pl',
  });
  await settle();
  await client.newGame(1);
  await settle();
  assert.deepEqual(c.ops(), ['newGame']);
  assert.equal(c.posts[0].session.build, 'b1');
  assert.equal(c.posts[0].session.player, 'pl');
  await client.act({ verb: 'w', minutes: 5 });
  await settle();
  await client.act({ advance: 5 });
  log.ui({ drawer: 'fire' });
  await settle();
  assert.deepEqual(c.ops(), ['newGame', 'act'], 'advance and a drawer wait');
  await log.flush();
  assert.deepEqual(c.ops(), ['newGame', 'act', 'act', 'ui']);
  assert.deepEqual(c.seqs(), [0, 1, 2]);
  assert.ok(
    c.posts.every((p) => p.session.id === log.session.id),
    'every post carries the session',
  );
  assert.equal(log.sink.sent, 4);
});

test('the queue flushes on its own within ten seconds, and an empty chunk beats every 30 s while visible', async () => {
  mock.timers.enable({ apis: ['setTimeout', 'setInterval'] });
  let t = 0,
    shown = true;
  /** Runs the timers a second at a time, the log's clock with them. */
  const pass = async (ms) => {
    for (let i = 0; i < ms / 1000; i++) {
      t += 1000;
      mock.timers.tick(1000);
      await settle();
    }
  };
  try {
    const c = collector();
    const { client } = withLog(fakeGame(), { endpoint: '/p', post: c.post, now: () => t, visible: () => shown });
    await settle();
    await client.newGame(1);
    await settle();
    await client.view();
    await pass(9_000);
    assert.equal(c.posts.length, 1);
    await pass(1_000);
    assert.deepEqual(c.ops(), ['newGame', 'view']);
    await pass(29_000);
    assert.equal(c.posts.length, 2);
    await pass(1_000);
    assert.equal(c.posts.length, 3);
    assert.deepEqual(c.posts[2].chunks, [{ seq: 2, entries: [] }], 'the heartbeat');
    shown = false;
    await pass(60_000);
    assert.equal(c.posts.length, 3, 'no heartbeat while hidden');
  } finally {
    mock.timers.reset();
  }
});

test('a failed post keeps its chunks, in the store too, and the next post sends them with the new ones', async () => {
  await quietly(async () => {
    const c = collector(),
      store = memoryStore();
    c.up = false;
    const { client, log } = withLog(fakeGame(), { endpoint: '/p', post: c.post, now: clock(), store });
    await settle();
    await client.newGame(1);
    await settle();
    assert.equal(log.sink.failures, 1);
    const kept = JSON.parse(store.get(`playlog:${log.session.id}`));
    assert.deepEqual(
      kept.pending.map((k) => k.seq),
      [0],
    );
    c.up = true;
    await client.act({ verb: 'w', minutes: 5 });
    await settle();
    assert.deepEqual(c.seqs(), [0, 1]);
    assert.deepEqual(c.ops(), ['newGame', 'act']);
    assert.equal(store.get(`playlog:${log.session.id}`), null, 'forgotten once confirmed');
  });
});

test('the page hidden sends what is queued by beacon, and keeps it until a post confirms it', async () => {
  const c = collector(),
    store = memoryStore(),
    beacons = [];
  const { client, log } = withLog(fakeGame(), {
    endpoint: '/p',
    post: c.post,
    now: clock(),
    store,
    beacon: (url, body) => beacons.push({ url, ...JSON.parse(body) }) > 0,
  });
  await settle();
  await client.newGame(1);
  await settle();
  await client.view();
  log.pageHidden();
  assert.equal(beacons.length, 1);
  assert.deepEqual(
    beacons[0].chunks.map((k) => [k.seq, k.entries.map((e) => e.op)]),
    [[1, ['view']]],
  );
  assert.equal(beacons[0].session.id, log.session.id);
  assert.ok(store.get(`playlog:${log.session.id}`), 'kept: a beacon never says it landed');
  await log.flush();
  assert.deepEqual(c.seqs(), [0, 1], 'the next post sends it again, and the collector keeps it once');
  assert.equal(store.get(`playlog:${log.session.id}`), null);
  log.pageHidden();
  assert.equal(beacons.length, 1, 'nothing queued, no beacon');
});

test('chunks an earlier page left behind are sent on the next load, and forgotten once they land', async () => {
  const c = collector();
  const old = {
    at: 0,
    session: { id: 'old' },
    nextSeq: 3,
    pending: [{ seq: 2, entries: [{ op: 'act' }] }],
    queue: [{ op: 'ui' }],
  };
  const young = { ...old, at: 9e12, session: { id: 'young' } };
  const store = memoryStore({ 'playlog:old': JSON.stringify(old), 'playlog:young': JSON.stringify(young), other: 'x' });
  const sent = await sendLeftovers({ store, endpoint: '/p', post: c.post, now: () => 9e12 + 1000 });
  assert.equal(sent, 2);
  assert.deepEqual(c.posts[0].session, { id: 'old' });
  assert.deepEqual(c.seqs(), [2, 3], 'the queue goes as the next chunk');
  assert.equal(store.get('playlog:old'), null);
  assert.ok(store.get('playlog:young'), 'a page that may still be open sends its own');
  assert.equal(store.get('other'), 'x');
});

test('with no collector nothing is queued or kept; turned off, posting stops and the unsent is forgotten', async () => {
  const c = collector(),
    store = memoryStore();
  const none = withLog(fakeGame(), { endpoint: Promise.resolve(null), post: c.post, now: clock(), store });
  await settle();
  await none.client.newGame(1);
  await settle();
  assert.equal(none.log.posting(), false);
  assert.equal(none.log.entries.length, 1, 'the memory copy still holds it');
  assert.equal(c.posts.length, 0);
  assert.equal(store.m.size, 0);

  c.up = false;
  const { client, log } = withLog(fakeGame(), { endpoint: '/p', post: c.post, now: clock(), store });
  await settle();
  await quietly(() => client.newGame(1));
  await settle();
  assert.equal(store.m.size, 1);
  log.stopPosting();
  c.up = true;
  await client.act({ verb: 'w', minutes: 5 });
  await log.flush();
  assert.equal(c.posts.length, 0);
  assert.equal(store.m.size, 0);
  assert.equal(log.posting(), false);
});

test('without snapshots no save is taken', async () => {
  const { client, log } = withLog(fakeGame(), { now: clock(), snapshots: false });
  await client.newGame(1);
  assert.equal(log.entries[0].save, undefined);
});

test('the collector comes from playlog.txt, and is none when that is empty or missing', async () => {
  const answer = (ok, text) => async () => ({ ok, text: async () => text });
  assert.equal(await collectorUrl(answer(true, 'https://c.example/chunks\n')), 'https://c.example/chunks');
  assert.equal(await collectorUrl(answer(true, '\n')), null);
  assert.equal(await collectorUrl(answer(false, 'Not found')), null);
});

test('the player id is made once per browser; turning the log off is kept', () => {
  const store = memoryStore();
  const id = playerId(store);
  assert.match(id, /^[0-9a-f-]{36}$/);
  assert.equal(playerId(store), id);
  assert.equal(playerId(null), null);
  assert.equal(playLogOff(store), false);
  setPlayLogOff(store, true);
  assert.equal(playLogOff(store), true);
  setPlayLogOff(store, false);
  assert.equal(playLogOff(store), false);
});

test('while posts fail, no heartbeat lengthens the backlog', async () => {
  mock.timers.enable({ apis: ['setTimeout', 'setInterval'] });
  let t = 0;
  try {
    await quietly(async () => {
      const c = collector();
      c.up = false;
      const store = memoryStore();
      const { client, log } = withLog(fakeGame(), { endpoint: '/p', post: c.post, now: () => t, store });
      await settle();
      await client.newGame(1);
      for (let i = 0; i < 30; i++) {
        t += 10_000;
        mock.timers.tick(10_000);
        await settle();
      }
      const kept = JSON.parse(store.get(`playlog:${log.session.id}`));
      assert.equal(kept.pending.length, 1, 'five minutes offline: still the one chunk, no beats');
    });
  } finally {
    mock.timers.reset();
  }
});

test('a backlog goes out in batches of at most 100 chunks, and a batch the collector refuses is dropped', async () => {
  const sizes = [];
  let refuse = true;
  const post = async (_url, init) => {
    const n = JSON.parse(init.body).chunks.length;
    sizes.push(n);
    if (refuse && sizes.length === 2) return { ok: false, status: 400 };
    return { ok: true };
  };
  const pending = Array.from({ length: 250 }, (_, seq) => ({ seq, entries: [] }));
  const store = memoryStore({
    'playlog:old': JSON.stringify({ at: 0, session: { id: 'old' }, nextSeq: 250, pending, queue: [] }),
  });
  await quietly(() => sendLeftovers({ store, endpoint: '/p', post, now: () => 1e12 }));
  assert.deepEqual(sizes, [100, 100, 50]);
  assert.equal(store.get('playlog:old'), null, 'the refused batch is dropped, not kept to fail again');

  refuse = false;
  sizes.length = 0;
  const failing = memoryStore({
    'playlog:old': JSON.stringify({ at: 0, session: { id: 'old' }, nextSeq: 250, pending, queue: [] }),
  });
  let calls = 0;
  const flaky = async (url, init) => {
    if (++calls === 2) throw new Error('offline');
    return post(url, init);
  };
  await quietly(() => sendLeftovers({ store: failing, endpoint: '/p', post: flaky, now: () => 1e12 }));
  assert.equal(JSON.parse(failing.get('playlog:old')).pending.length, 150, 'what landed is forgotten, the rest kept');
});

test('a live page posts its backlog a batch at a time, and drops a batch refused for good', async () => {
  const bodies = [];
  let mode = 'down';
  const post = async (_url, init) => {
    if (mode === 'down') throw new Error('offline');
    const b = JSON.parse(init.body);
    bodies.push(b.chunks.length);
    return mode === 'refuse' ? { ok: false, status: 413 } : { ok: true };
  };
  await quietly(async () => {
    const { client, log } = withLog(fakeGame(), { endpoint: '/p', post, now: clock() });
    await settle();
    await client.newGame(1);
    for (let i = 0; i < 150; i++) await client.act({ verb: 'w', minutes: 1 });
    await settle();
    mode = 'up';
    await log.flush();
    for (let i = 0; i < 5; i++) await settle();
    assert.deepEqual(bodies.slice(0, 2), [100, 51]);
    mode = 'refuse';
    await client.act({ verb: 'w', minutes: 1 });
    await settle();
    assert.equal(log.sink.failures > 0, true);
    mode = 'up';
    bodies.length = 0;
    await client.act({ verb: 'w', minutes: 1 });
    await settle();
    assert.deepEqual(bodies, [1], 'the refused chunk is gone; only the new one goes');
  });
});
