// The play log. With ?log in the URL it is the playtest log: a chip counts it, marks it and downloads it.
// Without ?log it still runs whenever the build names a collector in playlog.txt and the player has not
// turned it off, and then it only posts. It records every call the page makes to the game through
// client.js, with the wall-clock time it was made and what came back in words: the minute, the place, the
// end of what was under way, the new journal lines. It records the player's marks too, and what the page showed that the
// calls do not say. Sim is deterministic from its seed, so the calls are the whole game: replay() runs
// them again on a fresh client and reaches the same world. The playtest log keeps a save every few game
// hours as well, so it is still readable after Sim has changed and the calls no longer replay.
//
// Posting. No browser event reliably marks a page closing, so the log goes out as it is made and a quit
// is read later from silence. Entries queue, and the queue is cut into numbered chunks: a command, which
// is what the player chose, sends at once, anything else within FLUSH_MS, and the page being hidden sends
// what is queued with sendBeacon, which outlives the page. While the page is visible and nothing has gone
// out for HEARTBEAT_MS, an empty chunk goes, so the silence after the last one is a quit. Every
// unconfirmed chunk and the queue are kept in localStorage, so a crash loses nothing that the next load in
// this browser does not send. The collector stores a chunk once by its session and number.
//
// An entry: { t, ms, op, arg?, minute, clock?, place?, underway?, lines?, fire?, outcome?, death?, save?, error? },
// where t is Date.now() at the call, ms how long the game took to answer, and clock is the game's ("Day 1 09:16"). A mark is { t, op: 'mark', minute, shown }, shown
// being the wall-clock time the chip displayed ("22:31:05", the player's own clock), to read into a
// voice memo; tools/playtest-align.mjs finds it again in the transcript. What the page showed is
// { t, op: 'ui', minute, arg }: arg is { drawer }, { click }, { visible } or { ready }.

const SNAPSHOT_MINUTES = 6 * 60;
const FLUSH_MS = 10_000;
const HEARTBEAT_MS = 30_000;
/** Chunks left behind by a page younger than this may belong to a tab still open, which sends its own. */
const LEFTOVER_AGE_MS = 2 * 60_000;
const STORE_PREFIX = 'playlog:';
/** The most chunks one post carries: well under what the collector takes, so a backlog goes out in turns. */
const CHUNKS_PER_POST = 100;
/** Answers that say a post will never be taken however often it is sent: its chunks are dropped. */
const REFUSED_FOR_GOOD = new Set([400, 413]);
const OFF_KEY = 'playlog-off';
const COMMANDS = new Set(['newGame', 'load', 'scenario', 'mark']);
const REPLAYED = new Set(['newGame', 'newSettledGame', 'act', 'view', 'save', 'load', 'scenario']);
const two = (n) => String(n).padStart(2, '0');

/** A wall-clock time as the chip shows it and a player reads it out: 24-hour, local, "22:31:05". */
export const wallClock = (t) => {
  const d = new Date(t);
  return `${two(d.getHours())}:${two(d.getMinutes())}:${two(d.getSeconds())}`;
};

/** null when the URL asks for no log; otherwise where else it goes (null: memory only). */
export function logOptions(params) {
  if (!params.has('log')) return null;
  const to = params.get('log');
  return { endpoint: /^https?:\/\//.test(to) || to.startsWith('/') ? to : null };
}

/** localStorage as the log keeps it, or null where there is none. */
export function browserStore() {
  try {
    const ls = globalThis.localStorage;
    if (!ls) return null;
    return {
      get: (k) => ls.getItem(k),
      set: (k, v) => ls.setItem(k, v),
      remove: (k) => ls.removeItem(k),
      keys: () => Array.from({ length: ls.length }, (_, i) => ls.key(i)),
    };
  } catch {
    return null;
  }
}

/** The player's id in this browser: random, made once, the same across runs. Null with no store. */
export function playerId(store) {
  if (!store) return null;
  let id = store.get('playlog-player');
  if (!id) {
    id = crypto.randomUUID();
    store.set('playlog-player', id);
  }
  return id;
}

/** Whether the player has turned the play log off in this browser. */
export const playLogOff = (store) => store?.get(OFF_KEY) === '1';
export function setPlayLogOff(store, off) {
  if (off) store?.set(OFF_KEY, '1');
  else store?.remove(OFF_KEY);
}

/** The collector this build posts to, from playlog.txt, which is empty when it has none; or null. */
export const collectorUrl = (get = (...a) => fetch(...a)) =>
  get('playlog.txt', { cache: 'no-store' })
    .then((r) => (r.ok ? r.text() : ''))
    .then((s) => (/^https?:\/\//.test(s.trim()) ? s.trim() : null));

/** A command: what the player chose, sent at once. The minutes the page runs the clock on are not. */
const isCommand = (e) => COMMANDS.has(e.op) || (e.op === 'act' && (e.arg?.verb != null || e.arg?.stop));

const postJson = (post, endpoint, body, keepalive = false) =>
  post(endpoint, { method: 'POST', headers: { 'Content-Type': 'text/plain' }, keepalive, body });

/** Posts one batch: resolves 'sent', or 'refused' when the collector will never take it; throws when it
 *  may take it later. */
async function postBatch(post, endpoint, session, chunks, keepalive = false) {
  const r = await postJson(post, endpoint, JSON.stringify({ session, chunks }), keepalive);
  if (r.ok) return 'sent';
  if (REFUSED_FOR_GOOD.has(r.status)) return 'refused';
  throw new Error(`${endpoint} answered ${r.status}`);
}

/** Sends the chunks earlier pages in this browser left unconfirmed, and forgets each page's once it lands. */
export async function sendLeftovers({ store, endpoint, post = (...a) => fetch(...a), now = Date.now, except = null }) {
  if (!store || !endpoint) return 0;
  let sent = 0;
  for (const key of store.keys().filter((k) => k?.startsWith(STORE_PREFIX) && k !== STORE_PREFIX + except)) {
    let kept;
    try {
      kept = JSON.parse(store.get(key));
    } catch {
      console.warn(`play log: ${key} is not JSON; dropped`);
      store.remove(key);
      continue;
    }
    if (now() - kept.at < LEFTOVER_AGE_MS) continue;
    let chunks = kept.queue.length ? [...kept.pending, { seq: kept.nextSeq, entries: kept.queue }] : kept.pending;
    try {
      while (chunks.length) {
        const batch = chunks.slice(0, CHUNKS_PER_POST);
        if ((await postBatch(post, endpoint, kept.session, batch)) === 'sent') sent += batch.length;
        else console.warn(`play log: the collector refused ${batch.length} leftover chunks of ${key}; dropped`);
        chunks = chunks.slice(batch.length);
      }
      store.remove(key);
    } catch (e) {
      store.set(
        key,
        JSON.stringify({ ...kept, nextSeq: kept.nextSeq + (kept.queue.length ? 1 : 0), pending: chunks, queue: [] }),
      );
      console.warn(`play log: leftovers of ${key} not sent: ${e?.message ?? e}`);
    }
  }
  return sent;
}

/** The client with every call logged, and the log. build: the commit the page was built from (a string, or
 *  a promise of one). endpoint: where to post (a URL, null, or a promise of either). snapshots: keep a save
 *  now and then (the playtest log). store: browserStore() or a stand-in. post, beacon, visible, now: the
 *  browser's, or stand-ins. */
export function withLog(
  inner,
  {
    endpoint = null,
    build = 'unknown',
    player = null,
    snapshots = true,
    store = null,
    now = Date.now,
    post = (...a) => fetch(...a),
    beacon = (url, body) => navigator.sendBeacon(url, new Blob([body], { type: 'text/plain' })),
    visible = () => globalThis.document?.visibilityState !== 'hidden',
  } = {},
) {
  const session = {
    id: crypto.randomUUID(),
    player,
    startedAt: new Date(now()).toISOString(),
    build: null,
    userAgent: globalThis.navigator?.userAgent ?? null,
  };
  Promise.resolve(build).then(
    (b) => {
      session.build = b;
    },
    () => {
      session.build = 'unknown';
    },
  );
  const entries = [];
  const sink = { sent: 0, failures: 0, lastError: null };
  // target: undefined until the endpoint is known, then the URL, or null when nothing is posted.
  let target,
    queue = [],
    pending = [],
    nextSeq = 0,
    lastSentAt = now(),
    inFlight = null,
    timer = null,
    heartbeat = null;
  let shown = new Set(),
    minute = null,
    lastSnapshot = null;
  const key = STORE_PREFIX + session.id;

  const fail = (e) => {
    sink.failures++;
    sink.lastError = String(e?.message ?? e);
    console.warn(`play log: ${sink.lastError}`);
  };
  function persist() {
    if (!store || !target) return;
    try {
      if (pending.length || queue.length)
        store.set(key, JSON.stringify({ at: now(), session, nextSeq, pending, queue }));
      else store.remove(key);
    } catch (e) {
      fail(new Error(`could not keep the unsent log: ${e?.message ?? e}`));
    }
  }
  const later = (ms) => {
    timer ??= setTimeout(() => {
      timer = null;
      flush();
    }, ms);
    timer.unref?.(); // Node only: a pending post does not hold a test run open
  };
  /** Cuts the queue into the next chunk; an empty one only when asked, as a heartbeat. */
  function cut(empty = false) {
    if (!queue.length && !empty) return;
    pending.push({ seq: nextSeq++, entries: queue });
    queue = [];
  }

  const push = (e) => {
    entries.push(e);
    if (target === null) return;
    queue.push(e);
    if (target === undefined) return; // posted once the endpoint is known
    persist();
    if (isCommand(e)) flush();
    else later(FLUSH_MS);
  };

  /** Posts every chunk not yet confirmed, the queue cut into one more. Resolves once the post is answered. */
  async function flush({ beat = false } = {}) {
    if (!target) return;
    while (inFlight) await inFlight; // one post at a time, so a chunk is never counted sent twice
    cut(beat);
    if (!pending.length) return;
    const batch = pending.slice(0, CHUNKS_PER_POST);
    let more = false;
    inFlight = (async () => {
      try {
        const answer = await postBatch(post, target, session, batch);
        pending = pending.filter((c) => !batch.includes(c));
        if (answer === 'sent') {
          sink.sent += batch.reduce((n, c) => n + c.entries.length, 0);
          lastSentAt = now();
        } else fail(new Error(`the collector refused ${batch.length} chunks; dropped`));
        more = pending.length > 0;
      } catch (e) {
        fail(new Error(`could not post ${batch.length} chunks: ${e?.message ?? e}`));
        later(FLUSH_MS * 2);
      } finally {
        persist();
        inFlight = null;
      }
      if (more) flush(); // the rest of a backlog, a batch at a time
    })();
    return inFlight;
  }

  /** The page is going: what is queued goes by beacon, which outlives it. The chunks stay kept until a
   *  post confirms them, as a beacon never says whether it landed. */
  function sendOnHide() {
    if (!target) return;
    cut();
    persist();
    if (pending.length && beacon(target, JSON.stringify({ session, chunks: pending.slice(-CHUNKS_PER_POST) })))
      lastSentAt = now();
  }

  function begin(url) {
    target = url || null;
    if (!target) {
      queue = [];
      return;
    }
    persist();
    sendLeftovers({ store, endpoint: target, post, now, except: session.id });
    if (queue.length) flush();
    heartbeat = setInterval(() => {
      // with chunks waiting, the next post is sign enough: a beat now would only lengthen the backlog
      if (visible() && !pending.length && now() - lastSentAt >= HEARTBEAT_MS) flush({ beat: true });
    }, HEARTBEAT_MS / 3);
    heartbeat.unref?.();
  }
  Promise.resolve(endpoint).then(begin, (e) => {
    fail(e);
    begin(null);
  });

  /** What a view says happened, in words: its minute, place, the end of what was under way and the journal lines not seen before. */
  function summary(v) {
    const lines = v.log.filter((l) => !shown.has(`${l.minute}|${l.text}`)).map((l) => l.text);
    shown = new Set(v.log.map((l) => `${l.minute}|${l.text}`));
    minute = v.minute;
    const underway = v.underway && {
      label: v.underway.label,
      kind: v.underway.kind,
      done: v.underway.doneMinutes,
      finished: v.underway.finished,
      ...(v.underway.outcome && { outcome: v.underway.outcome }),
      ...(v.underway.reason && { reason: v.underway.reason }),
    };
    return {
      minute: v.minute,
      ...(v.clock && {
        clock: `Day ${v.clock.day} ${two(Math.floor(v.clock.minuteOfDay / 60))}:${two(v.clock.minuteOfDay % 60)}`,
      }),
      place: v.place.name,
      ...(underway && { underway }),
      ...(lines.length && { lines }),
      ...(v.fire?.burning && { fire: true }),
      ...(v.outcome !== 'surviving' && { outcome: v.outcome }),
      ...(v.death && { death: { cause: v.death.cause, by: v.death.by } }),
    }; // the end of the run: died or won
  }

  /** A save now and then, while nothing is under way (the host refuses to save during one). */
  async function snapshot(v, entry) {
    if (!snapshots) return;
    if (v.underway && !v.underway.finished) return;
    if (lastSnapshot != null && v.minute - lastSnapshot < SNAPSHOT_MINUTES) return;
    lastSnapshot = v.minute;
    entry.save = new TextDecoder().decode(await inner.save());
  }

  const logged =
    (op, call, more = () => null) =>
    async (arg) => {
      const t = now();
      const entry = { t, op, ...(arg !== undefined && { arg: op === 'load' ? new TextDecoder().decode(arg) : arg }) };
      try {
        const value = await call(arg);
        if (op === 'load' || op === 'newGame' || op === 'scenario') {
          shown = new Set();
          lastSnapshot = null;
        }
        if (value && typeof value === 'object' && 'minute' in value) {
          Object.assign(entry, summary(value));
          await snapshot(value, entry);
        } else entry.minute = minute;
        return value;
      } catch (e) {
        entry.error = String(e?.message ?? e);
        entry.minute = minute;
        throw e;
      } finally {
        entry.ms = now() - t;
        Object.assign(entry, more());
        push(entry);
      }
    };

  const client = {
    ...inner,
    newGame: (options, onProgress = () => {}, signal = null) => {
      let lived = null; // the minutes of a settling pass lived when the game began, which replay stops it at
      const heard = (p) => {
        lived = p.minutes;
        onProgress(p);
      };
      return logged(
        'newGame',
        (a) => inner.newGame(a, heard, signal),
        () => lived != null && { lived },
      )(options);
    },
    act: logged('act', (action) => inner.act(action)),
    view: logged('view', () => inner.view()),
    save: logged('save', () => inner.save()),
    load: logged('load', (bytes) => inner.load(bytes)),
    scenario: logged('scenario', (name) => inner.scenario(name)),
  };

  const log = {
    session,
    entries,
    sink,
    /** The player's mark: a moment to find again in the voice memo. Returns the time to show and read out. */
    mark() {
      const t = now(),
        shown = wallClock(t);
      push({ t, op: 'mark', minute, shown });
      return shown;
    },
    /** What the page showed that the game calls do not say: a drawer opened, a click, the page hidden. */
    ui(arg) {
      push({ t: now(), op: 'ui', minute, arg });
    },
    toJSON: () => ({ session, entries }),
    fileName: () => `playtest-${session.startedAt.replace(/[:.]/g, '-')}.json`,
    flush,
    /** Whether entries are being posted: not once the endpoint is known to be none, or posting stopped. */
    posting: () => Boolean(target),
    /** The page is hidden or going: what the visibilitychange and pagehide listeners call. */
    pageHidden: sendOnHide,
    /** Stops posting now, and forgets what was not sent: the player turned the log off. */
    stopPosting() {
      clearTimeout(timer);
      clearInterval(heartbeat);
      target = null;
      queue = [];
      pending = [];
      store?.remove(key);
    },
  };
  if (typeof addEventListener === 'function') {
    globalThis.document?.addEventListener('visibilitychange', () => {
      const shown = visible();
      log.ui({ visible: shown });
      if (!shown) log.pageHidden();
    });
    addEventListener('pagehide', log.pageHidden);
  }
  return { client, log };
}

/** A new game's record as the log has it: a log from before the record holds a seed alone, or a settled game's
 *  { seed, days, people } under its own op. */
export const newGameOptions = (e) =>
  e.op === 'newSettledGame' ? { ...e.arg, settle: true } : typeof e.arg === 'number' ? { seed: e.arg } : e.arg;

/** A new game as the log had it; a settling pass stopped at the minute its first view began, if that came before its end. */
function newGameAgain(client, e) {
  const options = newGameOptions(e);
  if (!options.settle) return client.newGame(options);
  const stop = new AbortController(),
    lived = e.lived ?? e.minute; // a log from before `lived` began its pass at minute 0
  return client.newGame(
    options,
    (p) => {
      if (p.minutes >= lived) stop.abort();
    },
    stop.signal,
  );
}

/** Runs a log's calls again, in order, on a fresh client; resolves to the last view. Throws where a call
 *  that worked then fails now, or one that failed then works now: the game has changed under the log. */
export async function replay(record, client) {
  let view = null;
  for (const [i, e] of record.entries.entries()) {
    if (!REPLAYED.has(e.op)) continue;
    const arg = e.op === 'load' ? new TextEncoder().encode(e.arg) : e.arg;
    let value,
      error = null;
    try {
      value = e.op === 'newGame' || e.op === 'newSettledGame' ? await newGameAgain(client, e) : await client[e.op](arg);
    } catch (err) {
      error = String(err?.message ?? err);
    }
    if ((error != null) !== (e.error != null))
      throw new Error(
        `entry ${i} (${e.op}): ${e.error ? `failed then (${e.error}) but not now` : `failed now: ${error}`}`,
      );
    if (value && typeof value === 'object' && 'minute' in value) {
      if (value.minute !== e.minute)
        throw new Error(`entry ${i} (${e.op}): minute ${value.minute} now, ${e.minute} then`);
      view = value;
    }
  }
  return view;
}
