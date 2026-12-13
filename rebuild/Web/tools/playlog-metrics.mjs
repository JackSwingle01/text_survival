// The play log's metrics, #943's list from 1 to 8, read from what the collector stored: a row per page
// session and a row per chunk. Each session's chunks, in order, are its log as App/wwwroot/playtest.js
// wrote it. The metrics read the log's words alone and replay nothing, so what only a replay would show,
// such as vitals at a quit, is not here.
//
//   metrics({ sessions, chunks }, { now }) → { overview, funnel, quits, friction, hesitation, choices,
//                                             discovery, retention, engagement, performance }

const COMMANDS = new Set(['newGame', 'newSettledGame', 'load', 'scenario', 'mark']);
const RUN_STARTS = new Set(['newGame', 'newSettledGame', 'load', 'scenario']);
/** A session silent this long, that neither died nor won, was quit. */
export const QUIT_SILENCE_MS = 10 * 60_000;
/** A gap between two signs of life longer than this is time away, not play. */
const LIVE_GAP_MS = 45_000;
const RAGE_CLICKS = 3,
  RAGE_WINDOW_MS = 1000;
const MINUTE = 60_000;
const FUNNEL_DAYS = [2, 5, 10];
/** Drawers the page opens on its own when a verb starts: the job under way, not a choice to look. */
const SELF_OPENING = new Set(['job', 'underway']);

export const isCommand = (e) => COMMANDS.has(e.op) || (e.op === 'act' && (e.arg?.verb != null || e.arg?.stop));
const isVerb = (e) => e.op === 'act' && e.arg?.verb != null;
const refused = (e) => e.error != null || e.underway?.outcome === 'refused';
const dayOf = (e) => (e.clock ? Number(e.clock.split(' ')[1]) : null);
const isTick = (e) => e.op === 'act' && e.arg?.wait != null;
const OP_WORDS = { newGame: 'New game', newSettledGame: 'New game', load: 'Load', scenario: 'Scenario' };
const IDLE_KINDS = /^(wait|sleep|rest)$/i;
const verbLabel = (e) => e.underway?.label ?? (e.error ? 'refused at once' : 'unnamed');

export const median = (xs) => quantile(xs, 0.5);
export function quantile(xs, q) {
  if (!xs.length) return null;
  const s = [...xs].sort((a, b) => a - b),
    i = (s.length - 1) * q,
    lo = Math.floor(i);
  return s[lo] + (s[Math.ceil(i)] - s[lo]) * (i - lo);
}
const count = (xs, key = (x) => x) => {
  const m = new Map();
  for (const x of xs) m.set(key(x), (m.get(key(x)) ?? 0) + 1);
  return [...m].map(([k, n]) => ({ key: k, n })).sort((a, b) => b.n - a.n || String(a.key).localeCompare(b.key));
};
const time = (v) => (v instanceof Date ? v.getTime() : typeof v === 'string' ? Date.parse(v) : v);
const words = (label) =>
  new Set(
    label
      .toLowerCase()
      .split(/[^a-z]+/)
      .filter((w) => w.length > 2),
  );

/** Each session with its log: entries in chunk order, the chunks' numbers, and when each chunk landed. */
export function readSessions({ sessions, chunks }) {
  const by = new Map(
    sessions.map((s) => [
      s.id,
      {
        id: s.id,
        player: s.player ?? s.id,
        build: s.build,
        device: /Mobi|Android|iPhone|iPad/.test(s.user_agent ?? s.userAgent ?? '') ? 'phone' : 'desktop',
        startedAt: time(s.started_at ?? s.startedAt ?? s.first_seen),
        chunks: [],
      },
    ]),
  );
  for (const c of chunks) by.get(c.session)?.chunks.push({ seq: c.seq, at: time(c.received_at), entries: c.entries });
  return [...by.values()].map((s) => {
    s.chunks.sort((a, b) => a.seq - b.seq);
    const seqs = s.chunks.map((c) => c.seq);
    const last = seqs.length ? seqs.at(-1) : -1;
    return {
      ...s,
      entries: s.chunks.flatMap((c) => c.entries),
      missing: last + 1 - seqs.length,
      lastAt: Math.max(s.startedAt || 0, ...s.chunks.map((c) => c.at)),
    };
  });
}

/** A session cut into runs: each starts at a game begun, loaded or prepared, and ends at the next. */
export function runsOf(session) {
  const runs = [];
  for (const e of session.entries) {
    if (RUN_STARTS.has(e.op) && !e.error)
      runs.push({
        session,
        start: e,
        kind: e.op === 'load' ? 'continued' : e.op === 'scenario' ? 'scenario' : 'new',
        seed: e.op === 'newGame' ? e.arg : null,
        entries: [],
      });
    runs.at(-1)?.entries.push(e);
  }
  for (const r of runs) {
    const end = r.entries.findLast((e) => e.outcome);
    r.outcome = end?.outcome ?? null;
    r.death = end?.death ?? null;
    r.endedAt = end?.t ?? r.entries.at(-1).t;
    r.gameMinutes = (r.entries.findLast((e) => e.minute != null)?.minute ?? 0) - (r.start.minute ?? 0);
  }
  return runs;
}

/** The times the player was there: each sign of life, and the gaps between them short enough to be play,
 *  while the page was not hidden. Each counted gap goes to what was under way: a job's kind, a drawer, or idle. */
export function liveTime(session) {
  const marks = [
    ...session.entries.filter((e) => Number.isFinite(e.t)).map((e) => ({ t: e.t, e })),
    ...session.chunks.filter((c) => !c.entries.length).map((c) => ({ t: c.at, beat: true })),
  ].sort((a, b) => a.t - b.t);
  let hidden = false,
    drawer = null,
    job = null,
    ms = 0;
  const doing = new Map();
  for (let i = 0; i < marks.length; i++) {
    const { e } = marks[i];
    if (e?.op === 'ui' && e.arg?.visible != null) hidden = !e.arg.visible;
    if (e?.op === 'ui' && 'drawer' in (e.arg ?? {})) drawer = e.arg.drawer;
    if (e?.underway) job = e.underway.finished ? null : e.underway;
    const next = marks[i + 1];
    if (!next || hidden) continue;
    const gap = next.t - marks[i].t;
    if (gap <= 0 || gap > LIVE_GAP_MS) continue;
    ms += gap;
    const what = job ? job.kind : drawer ? `reading: ${drawer}` : 'idle';
    doing.set(what, (doing.get(what) ?? 0) + gap);
  }
  return { ms, doing };
}

function funnel(runs) {
  const fresh = runs.filter((r) => r.kind === 'new');
  const steps = [
    ['First verb', (r) => r.entries.find(isVerb)],
    ['Verb within 5 min', (r) => r.entries.find((e) => isVerb(e) && e.t - r.start.t <= 5 * MINUTE)],
    ['Fire lit', (r) => r.entries.find((e) => e.fire)],
    [
      'Ate',
      (r) =>
        r.entries.find(
          (e) => /^Eat\b/.test(e.underway?.label ?? '') && e.underway.finished && e.underway.outcome === 'finished',
        ),
    ],
    [
      'Left the start and came back',
      (r) => {
        const home = r.start.place;
        let away = false;
        return r.entries.find((e) => {
          if (e.place && e.place !== home) away = true;
          return away && e.place === home;
        });
      },
    ],
    ...FUNNEL_DAYS.map((d) => [`Day ${d}`, (r) => r.entries.find((e) => dayOf(e) >= d)]),
  ];
  return {
    runs: fresh.length,
    steps: steps.map(([name, find]) => {
      const reached = fresh.map((r) => [r, find(r)]).filter(([, e]) => e);
      return {
        name,
        reached: reached.length,
        share: fresh.length ? reached.length / fresh.length : 0,
        medianMinutes: median(reached.map(([r, e]) => (e.t - r.start.t) / MINUTE)),
      };
    }),
  };
}

/** The job the player had under way at the end, or null: the idle clock's minutes are not one. */
function underWay(entries) {
  const job = entries.findLast((e) => e.underway && !isTick(e))?.underway;
  return job && !job.finished ? job.label : null;
}

function quits(sessions, now) {
  const list = [];
  for (const s of sessions) {
    if (!s.entries.length || now - s.lastAt < QUIT_SILENCE_MS) continue;
    const run = runsOf(s).at(-1);
    if (run?.outcome) continue;
    const commands = s.entries.filter((e) => isCommand(e) && e.op !== 'mark');
    const lastRefusal = s.entries.findLast((e) => isVerb(e) && refused(e));
    const lastView = s.entries.findLast((e) => e.clock);
    let drawer = null;
    for (const e of s.entries) if (e.op === 'ui' && 'drawer' in (e.arg ?? {})) drawer = e.arg.drawer;
    const last = s.entries.at(-1);
    list.push({
      session: s.id,
      player: s.player,
      minutesPlayed: liveTime(s).ms / MINUTE,
      clock: lastView?.clock ?? null,
      place: lastView?.place ?? null,
      doing: underWay(s.entries),
      lastCommands: commands
        .slice(-5)
        .map((e) => (e.op === 'act' ? (e.arg.stop ? 'Stop' : verbLabel(e)) : OP_WORDS[e.op])),
      lastRefusal: lastRefusal ? (lastRefusal.underway?.reason ?? lastRefusal.error ?? 'refused') : null,
      refusalSecondsBefore: lastRefusal ? (last.t - lastRefusal.t) / 1000 : null,
      drawer,
    });
  }
  return {
    list: list.sort((a, b) => b.minutesPlayed - a.minutesPlayed),
    byDoing: count(list, (q) => q.doing ?? 'Nothing under way'),
    byRefusal: count(
      list.filter((q) => q.lastRefusal && q.refusalSecondsBefore < 120),
      (q) => q.lastRefusal,
    ),
  };
}

function friction(sessions) {
  const rage = [],
    dead = [],
    drawers = new Map(),
    verbs = new Map();
  for (const s of sessions) {
    const clicks = s.entries.filter((e) => e.op === 'ui' && e.arg?.click);
    for (let i = 0; i < clicks.length; i++) {
      const c = clicks[i].arg.click;
      if (c.startsWith('in:') || c === 'page') dead.push(c);
      let j = i;
      while (j + 1 < clicks.length && clicks[j + 1].arg.click === c && clicks[j + 1].t - clicks[i].t <= RAGE_WINDOW_MS)
        j++;
      if (j - i + 1 >= RAGE_CLICKS) {
        rage.push(c);
        i = j;
      }
    }
    let open = null;
    for (const e of s.entries) {
      if (e.op === 'ui' && 'drawer' in (e.arg ?? {})) {
        if (open) {
          const d = drawers.get(open.kind) ?? { opens: 0, empty: 0 };
          d.opens++;
          if (!open.acted) d.empty++;
          drawers.set(open.kind, d);
        }
        open = e.arg.drawer && !SELF_OPENING.has(e.arg.drawer) ? { kind: e.arg.drawer, acted: false } : null;
      } else if (open && isVerb(e)) open.acted = true;
    }
    const tried = s.entries.filter(isVerb);
    tried.forEach((e, i) => {
      const label = verbLabel(e),
        v = verbs.get(label) ?? { tried: 0, refused: 0, rephrased: 0 };
      v.tried++;
      if (refused(e)) {
        v.refused++;
        const next = tried[i + 1];
        if (next && verbLabel(next) !== label && [...words(verbLabel(next))].some((w) => words(label).has(w)))
          v.rephrased++;
      }
      verbs.set(label, v);
    });
  }
  return {
    rage: count(rage),
    dead: count(dead),
    openThenClose: [...drawers]
      .map(([kind, d]) => ({ kind, ...d, rate: d.empty / d.opens }))
      .sort((a, b) => b.opens - a.opens || a.kind.localeCompare(b.kind)),
    refusals: [...verbs]
      .map(([label, v]) => ({ label, ...v }))
      .filter((v) => v.refused)
      .sort((a, b) => b.refused - a.refused),
  };
}

/** The pause before each verb: from when the screen last settled to the press, and whether the player
 *  looked about first, by opening a drawer or meeting a refusal, or went straight to it. */
function hesitation(sessions) {
  const by = new Map(),
    all = [];
  for (const s of sessions) {
    let settled = null,
      looked = false,
      running = false;
    for (const e of s.entries) {
      const ended = running && e.underway?.finished && !isTick(e);
      if (e.underway && !isTick(e)) running = !e.underway.finished;
      if (isVerb(e) && settled != null) {
        const pause = (e.t - settled) / 1000,
          label = verbLabel(e),
          v = by.get(label) ?? { pauses: [], looked: 0 };
        v.pauses.push(pause);
        if (looked) v.looked++;
        by.set(label, v);
        all.push(pause);
      }
      if (isCommand(e) || ended) {
        settled = e.t + (e.ms ?? 0);
        looked = refused(e);
      } else if (e.op === 'ui' && e.arg?.drawer) looked = true;
    }
  }
  return {
    medianSeconds: median(all),
    p90Seconds: quantile(all, 0.9),
    histogram: histogram(all, [2, 5, 10, 20, 40, 80]),
    byVerb: [...by]
      .map(([label, v]) => ({
        label,
        n: v.pauses.length,
        medianSeconds: median(v.pauses),
        lookedShare: v.looked / v.pauses.length,
      }))
      .sort((a, b) => b.n - a.n || a.label.localeCompare(b.label)),
  };
}

/** Runs of the same seed reach the same first choices: what each chose k-th, and how spread the choices
 *  are, in bits. A choice nearly every player makes is no decision. */
function choices(runs, depth = 5) {
  const bySeed = new Map();
  for (const r of runs.filter((r) => r.kind === 'new' && r.seed != null))
    bySeed.set(r.seed, [...(bySeed.get(r.seed) ?? []), r]);
  const rows = [];
  for (const [seed, rs] of bySeed) {
    if (rs.length < 2) continue;
    for (let k = 0; k < depth; k++) {
      const picks = rs
        .map((r) => r.entries.filter(isVerb)[k])
        .filter(Boolean)
        .map(verbLabel);
      if (picks.length < 2) break;
      const c = count(picks),
        bits = c.reduce((h, { n }) => h - (n / picks.length) * Math.log2(n / picks.length), 0);
      rows.push({
        seed,
        k: k + 1,
        runs: picks.length,
        distinct: c.length,
        top: c[0].key,
        topShare: c[0].n / picks.length,
        bits,
      });
    }
  }
  return { seedsShared: [...bySeed.values()].filter((rs) => rs.length > 1).length, rows };
}

function discovery(sessions, runs) {
  const fresh = runs.filter((r) => r.kind === 'new'),
    verbs = new Map(),
    drawers = new Map();
  for (const r of fresh) {
    const firsts = new Map();
    for (const e of r.entries.filter(isVerb)) if (!firsts.has(verbLabel(e))) firsts.set(verbLabel(e), e.t - r.start.t);
    for (const [label, ms] of firsts) verbs.set(label, [...(verbs.get(label) ?? []), ms]);
  }
  for (const s of sessions) {
    const firsts = new Map();
    for (const e of s.entries)
      if (e.op === 'ui' && e.arg?.drawer && !SELF_OPENING.has(e.arg.drawer) && !firsts.has(e.arg.drawer))
        firsts.set(e.arg.drawer, e.t - s.startedAt);
    for (const [kind, ms] of firsts) drawers.set(kind, [...(drawers.get(kind) ?? []), ms]);
  }
  const rows = (m, of) =>
    [...m]
      .map(([name, ms]) => ({ name, share: ms.length / of, medianMinutes: median(ms) / MINUTE }))
      .sort((a, b) => b.share - a.share || a.name.localeCompare(b.name));
  return {
    runs: fresh.length,
    sessions: sessions.length,
    verbs: rows(verbs, fresh.length),
    drawers: rows(drawers, sessions.length),
  };
}

function retention(sessions, runs, now) {
  const players = new Map();
  for (const s of sessions) players.set(s.player, [...(players.get(s.player) ?? []), s]);
  const byPlayer = [];
  let deaths = 0,
    restarted = 0,
    repeats = 0;
  const restartGaps = [],
    survivalByIndex = new Map();
  for (const [player, ss] of players) {
    const rs = runs
      .filter((r) => r.session.player === player && r.kind === 'new')
      .sort((a, b) => a.start.t - b.start.t);
    rs.forEach((r, i) => {
      if (r.outcome) survivalByIndex.set(i + 1, [...(survivalByIndex.get(i + 1) ?? []), r.gameMinutes / 1440]);
      if (r.outcome === 'died') {
        deaths++;
        const next = rs[i + 1];
        if (next) {
          restarted++;
          restartGaps.push((next.start.t - r.endedAt) / MINUTE);
        }
        if (rs[i - 1]?.outcome === 'died' && rs[i - 1].death?.cause && rs[i - 1].death.cause === r.death?.cause)
          repeats++;
      }
    });
    const first = Math.min(...ss.map((s) => s.startedAt)),
      days = ss.map((s) => (s.startedAt - first) / (24 * 60 * MINUTE));
    byPlayer.push({
      player,
      sessions: ss.length,
      runs: rs.length,
      deaths: rs.filter((r) => r.outcome === 'died').length,
      causes: rs.filter((r) => r.death).map((r) => r.death.cause),
      firstSeen: first,
      back1: days.some((d) => d >= 1),
      back7: days.some((d) => d >= 7),
      old: now - first,
    });
  }
  const eligible = (days) => byPlayer.filter((p) => p.old >= days * 24 * 60 * MINUTE);
  const share = (ps, key) => (ps.length ? ps.filter((p) => p[key]).length / ps.length : null);
  return {
    players: byPlayer.length,
    deaths,
    restarted,
    restartShare: deaths ? restarted / deaths : null,
    medianRestartMinutes: median(restartGaps),
    sameCauseTwice: repeats,
    causes: count(runs.filter((r) => r.death).map((r) => r.death.cause)),
    survivalByRun: [...survivalByIndex]
      .sort((a, b) => a[0] - b[0])
      .map(([run, days]) => ({ run, runs: days.length, medianDays: median(days) })),
    back1: { eligible: eligible(1).length, share: share(eligible(1), 'back1') },
    back7: { eligible: eligible(7).length, share: share(eligible(7), 'back7') },
    byPlayer: byPlayer.sort((a, b) => b.sessions - a.sessions),
  };
}

/** Game minutes spent in a wait, rest or sleep the player chose: the idle clock's own minutes are not chosen. */
function chosenIdleMinutes(entries) {
  let minutes = 0,
    job = null,
    at = null;
  for (const e of entries) {
    if (e.minute != null && at != null && job && !job.finished && IDLE_KINDS.test(job.kind)) minutes += e.minute - at;
    if (e.minute != null) at = e.minute;
    if (e.underway && !isTick(e)) job = e.underway;
  }
  return minutes;
}

function engagement(sessions) {
  const per = sessions.map((s) => {
    const live = liveTime(s),
      commands = s.entries.filter(isCommand).length,
      game = s.entries.filter((e) => e.minute != null);
    return {
      session: s.id,
      player: s.player,
      minutes: live.ms / MINUTE,
      doing: live.doing,
      commandsPerMinute: live.ms ? commands / (live.ms / MINUTE) : 0,
      gameMinutesPerMinute: live.ms && game.length ? (game.at(-1).minute - game[0].minute) / (live.ms / MINUTE) : 0,
      chosenIdle: chosenIdleMinutes(s.entries),
    };
  });
  const doing = new Map(),
    players = new Map();
  for (const p of per) {
    for (const [k, ms] of p.doing) doing.set(k, (doing.get(k) ?? 0) + ms);
    players.set(p.player, (players.get(p.player) ?? 0) + p.minutes);
  }
  const total = per.reduce((n, p) => n + p.minutes, 0);
  return {
    totalMinutes: total,
    medianSessionMinutes: median(per.map((p) => p.minutes)),
    medianPlayerMinutes: median([...players.values()]),
    sessionHistogram: histogram(
      per.map((p) => p.minutes),
      [5, 15, 30, 60, 90, 120],
    ),
    inTargetShare: per.length ? per.filter((p) => p.minutes >= 30 && p.minutes <= 90).length / per.length : 0,
    doing: [...doing]
      .map(([what, ms]) => ({ what, minutes: ms / MINUTE, share: ms / MINUTE / total }))
      .sort((a, b) => b.minutes - a.minutes),
    medianCommandsPerMinute: median(per.filter((p) => p.minutes > 1).map((p) => p.commandsPerMinute)),
    medianGameMinutesPerMinute: median(per.filter((p) => p.minutes > 1).map((p) => p.gameMinutesPerMinute)),
    chosenIdleGameHours: per.reduce((n, p) => n + p.chosenIdle, 0) / 60,
    sessions: per.sort((a, b) => b.minutes - a.minutes),
  };
}

function performance(sessions) {
  const ready = { phone: [], desktop: [] },
    calls = new Map();
  let bounced = 0;
  for (const s of sessions) {
    const r = s.entries.find((e) => e.op === 'ui' && e.arg?.ready != null);
    if (r) ready[s.device].push(r.arg.ready);
    if (!s.entries.some(isCommand)) bounced++;
    for (const e of s.entries.filter((e) => e.op === 'act' && e.ms != null)) {
      const kind = isVerb(e)
        ? 'verb'
        : e.arg?.advance
          ? 'advance'
          : e.arg?.wait
            ? 'idle minute'
            : e.arg?.stop
              ? 'stop'
              : 'other';
      calls.set(kind, [...(calls.get(kind) ?? []), e.ms]);
    }
  }
  const slow = sessions
    .flatMap((s) => s.entries.filter((e) => isVerb(e) && e.ms != null))
    .reduce((m, e) => m.set(verbLabel(e), [...(m.get(verbLabel(e)) ?? []), e.ms]), new Map());
  return {
    ready: Object.entries(ready).map(([device, ms]) => ({
      device,
      n: ms.length,
      median: median(ms),
      p95: quantile(ms, 0.95),
    })),
    bounced,
    bounceShare: sessions.length ? bounced / sessions.length : 0,
    calls: [...calls].map(([kind, ms]) => ({ kind, n: ms.length, median: median(ms), p95: quantile(ms, 0.95) })),
    slowestVerbs: [...slow]
      .map(([label, ms]) => ({ label, n: ms.length, median: median(ms), p95: quantile(ms, 0.95) }))
      .sort((a, b) => b.p95 - a.p95)
      .slice(0, 10),
  };
}

/** Counts of xs between the edges: [<e0, e0-e1, ..., >=last]. */
export function histogram(xs, edges) {
  const bins = [`< ${edges[0]}`, ...edges.slice(1).map((e, i) => `${edges[i]}–${e}`), `≥ ${edges.at(-1)}`].map(
    (label) => ({
      label,
      n: 0,
    }),
  );
  for (const x of xs) {
    const i = edges.findIndex((e) => x < e);
    bins[i < 0 ? bins.length - 1 : i].n++;
  }
  return bins;
}

export function metrics(data, { now = Date.now() } = {}) {
  const sessions = readSessions(data);
  const runs = sessions.flatMap(runsOf);
  return {
    overview: {
      sessions: sessions.length,
      players: new Set(sessions.map((s) => s.player)).size,
      runs: runs.filter((r) => r.kind === 'new').length,
      chunks: data.chunks.length,
      missingChunks: sessions.reduce((n, s) => n + s.missing, 0),
      builds: count(sessions, (s) => s.build ?? 'unknown'),
      from: Math.min(...sessions.map((s) => s.startedAt)),
      to: Math.max(...sessions.map((s) => s.lastAt)),
    },
    funnel: funnel(runs),
    quits: quits(sessions, now),
    friction: friction(sessions),
    hesitation: hesitation(sessions),
    choices: choices(runs),
    discovery: discovery(sessions, runs),
    retention: retention(sessions, runs, now),
    engagement: engagement(sessions),
    performance: performance(sessions),
  };
}
