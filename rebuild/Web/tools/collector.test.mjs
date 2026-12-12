// Collector/collector.mjs, the play log's collector, over HTTP with a stand-in store: run with
//   node --test tools/collector.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { createCollector, readPost, rateLimit } from '../Collector/collector.mjs';

const GAME = 'https://game.example';
const ID = '11111111-2222-4333-8444-555555555555';
const PLAYER = '66666666-7777-4888-8999-aaaaaaaaaaaa';

/** A store that keeps chunks by session and number, as the table's key does. */
function memoryStore() {
  const rows = new Map();
  return {
    rows,
    sessions: [],
    save: async (session, chunks) => {
      let stored = 0;
      for (const c of chunks) {
        const k = `${session.id}/${c.seq}`;
        if (!rows.has(k)) {
          rows.set(k, c.entries);
          stored++;
        }
      }
      return stored;
    },
  };
}

async function serve(opts) {
  const server = http.createServer(createCollector({ origins: [GAME], log: { error: () => {} }, ...opts }));
  await new Promise((r) => server.listen(0, '127.0.0.1', r));
  const url = `http://127.0.0.1:${server.address().port}`;
  const send = (body, { origin = GAME, path = '/chunks', method = 'POST', forwarded = null } = {}) =>
    fetch(url + path, {
      method,
      headers: {
        'Content-Type': 'text/plain',
        ...(origin && { Origin: origin }),
        ...(forwarded && { 'X-Forwarded-For': forwarded }),
      },
      body: method === 'POST' ? (typeof body === 'string' ? body : JSON.stringify(body)) : undefined,
    });
  return { send, close: () => new Promise((r) => server.close(r)) };
}

const post = (chunks, session = { id: ID, player: PLAYER, build: 'abc', startedAt: '2026-12-11T10:00:00.000Z' }) => ({
  session,
  chunks,
});

test('chunks are stored once each, and the answer says how many were new', async () => {
  const store = memoryStore(),
    c = await serve({ store });
  try {
    const first = await c.send(post([{ seq: 0, entries: [{ op: 'newGame' }] }]));
    assert.equal(first.status, 200);
    assert.equal(first.headers.get('access-control-allow-origin'), GAME);
    assert.deepEqual(await first.json(), { stored: 1 });
    const again = await c.send(
      post([
        { seq: 0, entries: [{ op: 'newGame' }] },
        { seq: 1, entries: [] },
      ]),
    );
    assert.deepEqual(await again.json(), { stored: 1 }, 'the resent chunk is not stored twice');
    assert.deepEqual([...store.rows.keys()], [`${ID}/0`, `${ID}/1`]);
  } finally {
    await c.close();
  }
});

test('only the game may post, and only to /chunks', async () => {
  const c = await serve({ store: memoryStore() });
  try {
    assert.equal((await c.send(post([]), { origin: 'https://elsewhere.example' })).status, 403);
    assert.equal((await c.send(post([]), { origin: null })).status, 403);
    assert.equal((await c.send(post([]), { path: '/other' })).status, 404);
    assert.equal((await c.send(null, { method: 'GET' })).status, 405);
    assert.equal((await c.send(null, { method: 'GET', path: '/health' })).status, 200);
  } finally {
    await c.close();
  }
});

test('a post too large, too frequent or of the wrong shape is refused', async () => {
  let t = 0;
  const c = await serve({
    store: memoryStore(),
    maxBytes: 200,
    allow: rateLimit({ perMinute: 3, now: () => t }),
  });
  try {
    assert.equal((await c.send(post([{ seq: 0, entries: ['x'.repeat(300)] }]))).status, 413);
    assert.equal((await c.send('{nope')).status, 400);
    assert.equal((await c.send(post([]))).status, 200);
    assert.equal((await c.send(post([]))).status, 429, 'four posts in a minute');
    t = 61_000;
    assert.equal((await c.send(post([]))).status, 200, 'a minute later');
  } finally {
    await c.close();
  }
});

test('a store that fails answers 500, so the page keeps the chunks', async () => {
  const c = await serve({
    store: {
      save: async () => {
        throw new Error('down');
      },
    },
  });
  try {
    assert.equal((await c.send(post([{ seq: 0, entries: [] }]))).status, 500);
  } finally {
    await c.close();
  }
});

test('the post is read strictly: ids are UUIDs, chunks are numbered lists', () => {
  assert.equal(readPost(JSON.stringify(post([{ seq: 2, entries: [] }]))).session.id, ID);
  const refused = (p) => readPost(JSON.stringify(p)).refused;
  assert.match(refused({ session: { id: 'x' }, chunks: [] }), /session.id/);
  assert.match(refused({ session: { id: ID, player: 'me' }, chunks: [] }), /session.player/);
  assert.match(refused({ session: { id: ID, build: 'b'.repeat(101) }, chunks: [] }), /too long/);
  assert.match(refused({ session: { id: ID, startedAt: 'soon' }, chunks: [] }), /not a time/);
  assert.match(refused({ session: { id: ID }, chunks: {} }), /chunks/);
  assert.match(refused({ session: { id: ID }, chunks: [{ seq: -1, entries: [] }] }), /seq, entries/);
  assert.match(refused({ session: { id: ID }, chunks: [{ seq: 1.5, entries: [] }] }), /seq, entries/);
  assert.deepEqual(readPost(JSON.stringify({ session: { id: ID }, chunks: [] })).session, {
    id: ID,
    player: null,
    build: null,
    userAgent: null,
    startedAt: null,
  });
});

test('the rate is kept on the address the proxy added, not on what the client wrote before it', async () => {
  const c = await serve({ store: memoryStore(), allow: rateLimit({ perMinute: 2, now: () => 0 }) });
  try {
    const from = (fake) => c.send(post([]), { forwarded: `${fake}, 203.0.113.7` });
    assert.equal((await from('10.0.0.1')).status, 200);
    assert.equal((await from('10.0.0.2')).status, 200);
    assert.equal((await from('10.0.0.3')).status, 429, 'a new made-up address each time changes nothing');
  } finally {
    await c.close();
  }
});
