// The play log's collector: takes the chunks App/wwwroot/playtest.js posts and hands them to a store.
// It answers only the game's own pages, refuses a body over MAX_BYTES and an address past its rate, and
// checks each post's shape before the store sees it. It keeps no address.
//
// A post is { session: { id, player?, startedAt?, build?, userAgent? }, chunks: [{ seq, entries }] }, sent
// as text/plain so the browser posts it without a preflight. A chunk already stored is stored again as
// nothing: the page resends what it never saw confirmed.

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/;
export const MAX_BYTES = 1_000_000;
export const POSTS_PER_MINUTE = 120;
const MAX_CHUNKS = 500;

const text = (v, max) => (v == null ? null : typeof v === 'string' && v.length <= max ? v : undefined);

/** The post as the store takes it, or the reason it is refused. */
export function readPost(body) {
  let p;
  try {
    p = JSON.parse(body);
  } catch {
    return { refused: 'not JSON' };
  }
  const s = p?.session;
  if (!s || !UUID.test(s.id ?? '')) return { refused: 'session.id is not a UUID' };
  if (s.player != null && !UUID.test(s.player)) return { refused: 'session.player is not a UUID' };
  const session = {
    id: s.id,
    player: s.player ?? null,
    build: text(s.build, 100),
    userAgent: text(s.userAgent, 500),
    startedAt: text(s.startedAt, 40),
  };
  for (const [k, v] of Object.entries(session)) if (v === undefined) return { refused: `session.${k} is too long` };
  if (session.startedAt != null && Number.isNaN(Date.parse(session.startedAt)))
    return { refused: 'session.startedAt is not a time' };
  const chunks = p.chunks;
  if (!Array.isArray(chunks) || chunks.length > MAX_CHUNKS)
    return { refused: `chunks is not a list of ${MAX_CHUNKS} or fewer` };
  for (const c of chunks)
    if (!Number.isInteger(c?.seq) || c.seq < 0 || !Array.isArray(c.entries))
      return { refused: 'a chunk is not { seq, entries }' };
  return { session, chunks: chunks.map((c) => ({ seq: c.seq, entries: c.entries })) };
}

/** Counts posts per address over a sliding minute. */
export function rateLimit({ perMinute = POSTS_PER_MINUTE, now = Date.now } = {}) {
  const seen = new Map();
  return (address) => {
    const t = now(),
      recent = (seen.get(address) ?? []).filter((at) => t - at < 60_000);
    if (recent.length >= perMinute) {
      seen.set(address, recent);
      return false;
    }
    recent.push(t);
    seen.set(address, recent);
    if (seen.size > 10_000) for (const [a, ts] of seen) if (!ts.some((at) => t - at < 60_000)) seen.delete(a);
    return true;
  };
}

/** The address a post came from: Render's proxy appends the client's last in X-Forwarded-For. The entries
 *  before it are whatever the client sent, so a rate kept on them could be dodged at will. */
const addressOf = (req) => (req.headers['x-forwarded-for'] ?? '').split(',').at(-1).trim() || req.socket?.remoteAddress;

function readBody(req, max) {
  return new Promise((resolve, reject) => {
    const parts = [];
    let size = 0;
    const take = (b) => {
      size += b.length;
      if (size <= max) return parts.push(b);
      req.off('data', take).resume(); // the rest is read and dropped, so the answer still reaches the page
      reject(Object.assign(new Error('too large'), { status: 413 }));
    };
    req.on('data', take);
    req.on('end', () => resolve(Buffer.concat(parts).toString('utf8')));
    req.on('error', reject);
  });
}

/** The request handler. store.save(session, chunks) resolves to how many chunks were new. */
export function createCollector({ store, origins, allow = rateLimit(), maxBytes = MAX_BYTES, log = console }) {
  const allowed = new Set(origins);
  return async (req, res) => {
    const origin = req.headers.origin;
    const cors = allowed.has(origin) ? { 'Access-Control-Allow-Origin': origin, Vary: 'Origin' } : {};
    const answer = (status, body) => {
      res.writeHead(status, { 'Content-Type': 'application/json', ...cors });
      res.end(JSON.stringify(body));
    };
    const path = new URL(req.url, 'http://x').pathname;
    if (req.method === 'GET' && path === '/health') return answer(200, { ok: true });
    if (path !== '/chunks') return answer(404, { refused: 'no such path' });
    if (req.method === 'OPTIONS') {
      res.writeHead(204, {
        ...cors,
        'Access-Control-Allow-Methods': 'POST',
        'Access-Control-Allow-Headers': 'Content-Type',
      });
      return res.end();
    }
    if (req.method !== 'POST') return answer(405, { refused: 'POST only' });
    if (!allowed.has(origin)) return answer(403, { refused: 'not from the game' });
    if (!allow(addressOf(req))) return answer(429, { refused: 'too many posts' });
    let body;
    try {
      body = await readBody(req, maxBytes);
    } catch (e) {
      return answer(e.status ?? 400, { refused: e.message });
    }
    const post = readPost(body);
    if (post.refused) return answer(400, post);
    try {
      const stored = await store.save(post.session, post.chunks);
      return answer(200, { stored });
    } catch (e) {
      log.error(`storing ${post.chunks.length} chunks of ${post.session.id}: ${e.message}`);
      return answer(500, { refused: 'could not store' });
    }
  };
}
