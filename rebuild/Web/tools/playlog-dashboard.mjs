// The play log's metrics as a local page, built afresh from the collector's data on every reload.
//
//   node tools/playlog-dashboard.mjs --db postgres://…          # serve http://127.0.0.1:8190/
//   node tools/playlog-dashboard.mjs --file dump.json           # the same from a dump
//   node tools/playlog-dashboard.mjs --db postgres://… --dump dump.json   # write a dump, then stop
//   node tools/playlog-dashboard.mjs --file dump.json --out dashboard.html  # write the page, then stop
//
// --now <time> reads the data as of that time, so a session can be judged quit before QUIT_SILENCE_MS passes.
//
// --db reads DATABASE_URL when given no URL. It needs Collector/'s node_modules: `npm ci` there once.
import http from 'node:http';
import fs from 'node:fs';
import { createRequire } from 'node:module';
import { metrics, QUIT_SILENCE_MS } from './playlog-metrics.mjs';

const args = process.argv.slice(2);
const opt = (name) => {
  const i = args.indexOf(`--${name}`);
  if (i < 0) return undefined;
  const v = args[i + 1];
  return v && !v.startsWith('--') ? v : true;
};

async function fromDb(url) {
  const pg = createRequire(new URL('../Collector/package.json', import.meta.url))('pg');
  const client = new pg.Client({
    connectionString: url,
    ssl: /\.render\.com/.test(url) ? { rejectUnauthorized: false } : undefined,
  });
  await client.connect();
  try {
    const sessions = (await client.query('select * from sessions')).rows;
    const chunks = (await client.query('select session, seq, received_at, entries from chunks')).rows;
    return { sessions, chunks };
  } finally {
    await client.end();
  }
}

const asOf = () => (typeof opt('now') === 'string' ? Date.parse(opt('now')) : Date.now());

const load = () => {
  const db = opt('db');
  if (db) return fromDb(db === true ? process.env.DATABASE_URL : db);
  const file = opt('file');
  if (typeof file === 'string') return Promise.resolve(JSON.parse(fs.readFileSync(file, 'utf8')));
  throw new Error('give --db <url> or --file <dump.json>');
};

// ---------------------------------------------------------------- formatting

const esc = (s) =>
  String(s ?? '').replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]);
const pct = (x) => (x == null ? '–' : `${Math.round(x * 100)}%`);
const num = (x, d = 1) => (x == null || Number.isNaN(x) ? '–' : Number(x).toFixed(d).replace(/\.0+$/, ''));
const mins = (x) => (x == null ? '–' : x < 1 ? `${num(x * 60, 0)} s` : x < 120 ? `${num(x)} min` : `${num(x / 60)} h`);
const ms = (x) => (x == null ? '–' : x < 1000 ? `${num(x, 0)} ms` : `${num(x / 1000)} s`);
const secs = (x) => (x == null ? '–' : `${num(x)} s`);
const when = (t) => (Number.isFinite(t) ? new Date(t).toISOString().slice(0, 16).replace('T', ' ') : '–');
const short = (id) => esc(String(id).slice(0, 8));

const tile = (label, value, note = '') =>
  `<div class="tile"><div class="tlabel">${esc(label)}</div><div class="tvalue">${value}</div>${note ? `<div class="tnote">${esc(note)}</div>` : ''}</div>`;
const tiles = (...ts) => `<div class="tiles">${ts.join('')}</div>`;

/** A horizontal bar per row, one series, its value printed at the end; the tip says it in full. */
function bars(rows, { label, value, show, tip = show, max }) {
  if (!rows.length) return '<p class="empty">Nothing yet.</p>';
  const top = max ?? Math.max(...rows.map(value), 1e-9);
  return `<div class="bars">${rows
    .map((r) => {
      const v = value(r);
      return `<div class="bar" data-tip="${esc(`${label(r)}: ${tip(r)}`)}"><span class="blabel">${esc(label(r))}</span><span class="btrack"><i style="width:${Math.max(0, (v / top) * 100)}%"></i></span><span class="bvalue">${show(r)}</span></div>`;
    })
    .join('')}</div>`;
}

function table(head, rows, { empty = 'Nothing yet.' } = {}) {
  if (!rows.length) return `<p class="empty">${empty}</p>`;
  return `<div class="tablewrap"><table><thead><tr>${head.map((h) => `<th>${esc(h)}</th>`).join('')}</tr></thead><tbody>${rows
    .map((r) => `<tr>${r.map((c) => `<td>${c}</td>`).join('')}</tr>`)
    .join('')}</tbody></table></div>`;
}

const section = (n, title, why, body) =>
  `<section id="m${n}"><h2><span class="n">${n}</span>${esc(title)}</h2><p class="why">${esc(why)}</p>${body}</section>`;
const sub = (title, body) => `<div class="sub"><h3>${esc(title)}</h3>${body}</div>`;

// ---------------------------------------------------------------- the page

export function page(m, { now = Date.now() } = {}) {
  const o = m.overview,
    f = m.funnel,
    q = m.quits,
    fr = m.friction,
    h = m.hesitation,
    c = m.choices,
    d = m.discovery,
    r = m.retention,
    e = m.engagement,
    p = m.performance;
  const body = [
    tiles(
      tile('Players', o.players),
      tile('Sessions', o.sessions),
      tile('Runs begun', o.runs),
      tile('Time played', mins(e.totalMinutes)),
      tile('Chunks lost', o.missingChunks, `of ${o.chunks + o.missingChunks}`),
    ),
    `<p class="meta">Data from ${when(o.from)} to ${when(o.to)} UTC · built ${when(now)} · builds: ${o.builds
      .map((b) => `${esc(String(b.key).slice(0, 7))} (${b.n})`)
      .join(', ')}</p>`,

    section(
      1,
      'Funnel and time to value',
      'Of runs begun with a new game, how many reached each step, and the real minutes it took. The design test: a meaningful decision in under 5 minutes.',
      bars(f.steps, {
        label: (s) => s.name,
        value: (s) => s.share,
        max: 1,
        show: (s) => `${pct(s.share)} · ${mins(s.medianMinutes)}`,
        tip: (s) => `${s.reached} of ${f.runs} runs, median ${mins(s.medianMinutes)} in`,
      }),
    ),

    section(
      2,
      'Where players quit',
      `A session silent for ${QUIT_SILENCE_MS / 60_000} minutes that neither died nor won. What was under way, and the refusal just before, if one came in its last two minutes.`,
      tiles(tile('Quits', q.list.length)) +
        `<div class="cols">${sub(
          'Doing when they quit',
          bars(q.byDoing, { label: (x) => x.key, value: (x) => x.n, show: (x) => x.n }),
        )}${sub(
          'Refused just before',
          bars(q.byRefusal, { label: (x) => x.key, value: (x) => x.n, show: (x) => x.n }),
        )}</div>` +
        sub(
          'Each quit',
          table(
            ['Player', 'Played', 'Game clock', 'Place', 'Doing', 'Last commands', 'Last refusal', 'Drawer open'],
            q.list
              .slice(0, 50)
              .map((x) => [
                short(x.player),
                mins(x.minutesPlayed),
                esc(x.clock),
                esc(x.place),
                esc(x.doing ?? '–'),
                esc(x.lastCommands.join(' → ')),
                x.lastRefusal
                  ? `${esc(x.lastRefusal)} <span class="muted">${secs(x.refusalSecondsBefore)} before</span>`
                  : '–',
                esc(x.drawer ?? '–'),
              ]),
          ),
        ),
    ),

    section(
      3,
      'Friction',
      'Rage clicks: three or more presses on the same thing within a second. Dead clicks: presses on what is not a control. Open then close: a drawer opened and shut with no verb run. Refusals, and how often the next verb was the same ask in other words.',
      `<div class="cols">${sub(
        'Rage clicks',
        bars(fr.rage, { label: (x) => x.key, value: (x) => x.n, show: (x) => x.n }),
      )}${sub('Dead clicks', bars(fr.dead.slice(0, 15), { label: (x) => x.key, value: (x) => x.n, show: (x) => x.n }))}</div>` +
        `<div class="cols">${sub(
          'Drawers opened and closed with nothing done',
          bars(fr.openThenClose, {
            label: (x) => x.kind,
            value: (x) => x.rate,
            max: 1,
            show: (x) => `${pct(x.rate)} of ${x.opens}`,
          }),
        )}${sub(
          'Refused verbs',
          table(
            ['Verb', 'Tried', 'Refused', 'Asked again in other words'],
            fr.refusals.slice(0, 20).map((x) => [esc(x.label), x.tried, x.refused, x.rephrased]),
          ),
        )}</div>`,
    ),

    section(
      4,
      'Hesitation and choice spread',
      'The pause from the screen settling to the next verb. "Looked first" means a drawer or a refusal came between. Choice spread: runs on the same seed, what each chose k-th; 0 bits means everyone chose the same.',
      tiles(tile('Median pause', secs(h.medianSeconds)), tile('90th percentile', secs(h.p90Seconds))) +
        `<div class="cols">${sub(
          'Pauses, in seconds',
          bars(h.histogram, { label: (x) => x.label, value: (x) => x.n, show: (x) => x.n }),
        )}${sub(
          'By verb',
          table(
            ['Verb', 'Times', 'Median pause', 'Looked first'],
            h.byVerb.slice(0, 20).map((x) => [esc(x.label), x.n, secs(x.medianSeconds), pct(x.lookedShare)]),
          ),
        )}</div>` +
        sub(
          `Choice spread (${c.seedsShared} seeds played more than once)`,
          table(
            ['Seed', 'Choice', 'Runs', 'Distinct', 'Most chosen', 'Its share', 'Spread'],
            c.rows.map((x) => [x.seed, x.k, x.runs, x.distinct, esc(x.top), pct(x.topShare), `${num(x.bits, 2)} bits`]),
            { empty: 'No seed has been played twice yet. Share a ?seed= link to see this.' },
          ),
        ),
    ),

    section(
      5,
      'Discovery',
      'The share of new runs that ever used each verb, and of sessions that ever opened each drawer, with the real minutes to first use.',
      `<div class="cols">${sub(
        `Verbs, of ${d.runs} runs`,
        bars(d.verbs.slice(0, 30), {
          label: (x) => x.name,
          value: (x) => x.share,
          max: 1,
          show: (x) => `${pct(x.share)} · ${mins(x.medianMinutes)}`,
        }),
      )}${sub(
        `Drawers, of ${d.sessions} sessions`,
        bars(d.drawers, {
          label: (x) => x.name,
          value: (x) => x.share,
          max: 1,
          show: (x) => `${pct(x.share)} · ${mins(x.medianMinutes)}`,
        }),
      )}</div>`,
    ),

    section(
      6,
      'Retention and learning',
      'Whether a death brings a new run, whether runs last longer as a player plays more, and whether the same death comes twice in a row. Returns count only players first seen long enough ago.',
      tiles(
        tile('Deaths', r.deaths),
        tile('New run after a death', pct(r.restartShare), `median ${mins(r.medianRestartMinutes)} later`),
        tile('Same death twice running', r.sameCauseTwice),
        tile('Back after a day', pct(r.back1.share), `of ${r.back1.eligible} players`),
        tile('Back after a week', pct(r.back7.share), `of ${r.back7.eligible} players`),
      ) +
        `<div class="cols">${sub(
          'Game days survived, by run number',
          bars(r.survivalByRun, {
            label: (x) => `Run ${x.run}`,
            value: (x) => x.medianDays ?? 0,
            show: (x) => `${num(x.medianDays)} d · ${x.runs} runs`,
          }),
        )}${sub('Causes of death', bars(r.causes, { label: (x) => x.key, value: (x) => x.n, show: (x) => x.n }))}</div>` +
        sub(
          'Players',
          table(
            ['Player', 'Sessions', 'Runs', 'Deaths', 'Causes, in order', 'First seen'],
            r.byPlayer
              .slice(0, 50)
              .map((x) => [
                short(x.player),
                x.sessions,
                x.runs,
                x.deaths,
                esc(x.causes.join(' → ') || '–'),
                when(x.firstSeen),
              ]),
          ),
        ),
    ),

    section(
      7,
      'Engagement',
      'Time on site: real time with the page visible and the player there, gaps over 45 s left out. Split by what was under way. The 30 to 90 minute band is the principles’ session target.',
      tiles(
        tile('Total', mins(e.totalMinutes)),
        tile('Median session', mins(e.medianSessionMinutes)),
        tile('Median per player', mins(e.medianPlayerMinutes)),
        tile('Sessions in 30–90 min', pct(e.inTargetShare)),
        tile('Commands a minute', num(e.medianCommandsPerMinute)),
        tile('Game minutes a minute', num(e.medianGameMinutesPerMinute)),
        tile('Chosen waiting and sleep', `${num(e.chosenIdleGameHours)} game h`),
      ) +
        `<div class="cols">${sub(
          'Session length, minutes',
          bars(e.sessionHistogram, { label: (x) => x.label, value: (x) => x.n, show: (x) => x.n }),
        )}${sub(
          'Where the time went',
          bars(e.doing.slice(0, 15), {
            label: (x) => x.what,
            value: (x) => x.minutes,
            show: (x) => `${mins(x.minutes)} · ${pct(x.share)}`,
          }),
        )}</div>` +
        sub(
          'Longest sessions',
          table(
            ['Player', 'Visible time', 'Commands a minute', 'Game minutes a minute'],
            e.sessions
              .slice(0, 20)
              .map((x) => [short(x.player), mins(x.minutes), num(x.commandsPerMinute), num(x.gameMinutesPerMinute)]),
          ),
        ),
    ),

    section(
      8,
      'Performance',
      'Ready: from the page being asked for to it taking input. Bounce: sessions that never sent a command. Calls: how long the game took to answer each kind of call.',
      tiles(tile('Bounced', `${p.bounced}`, `${pct(p.bounceShare)} of sessions`)) +
        `<div class="cols">${sub(
          'Ready',
          table(
            ['Device', 'Sessions', 'Median', '95th percentile'],
            p.ready.map((x) => [x.device, x.n, ms(x.median), ms(x.p95)]),
          ),
        )}${sub(
          'Game calls',
          table(
            ['Call', 'Count', 'Median', '95th percentile'],
            p.calls.map((x) => [x.kind, x.n, ms(x.median), ms(x.p95)]),
          ),
        )}</div>` +
        sub(
          'Slowest verbs',
          table(
            ['Verb', 'Times', 'Median', '95th percentile'],
            p.slowestVerbs.map((x) => [esc(x.label), x.n, ms(x.median), ms(x.p95)]),
          ),
        ),
    ),
  ].join('\n');
  return `<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Play log</title><style>${CSS}</style></head><body class="viz-root">
<header><h1>Play log</h1><nav>${[1, 2, 3, 4, 5, 6, 7, 8]
    .map((n) => `<a href="#m${n}">${n}</a>`)
    .join('')}</nav></header><main>${body}</main><div id="tip" hidden></div><script>${TIP}</script></body></html>`;
}

const CSS = `
.viz-root { color-scheme: light; --surface-1: #ffffff; --surface-2: #f6f6f4; --text-primary: #191919; --text-secondary: #666666;
  --grid: #e4e4e0; --series-1: #257de0; }
@media (prefers-color-scheme: dark) { .viz-root { color-scheme: dark; --surface-1: #191919; --surface-2: #222222;
  --text-primary: #efefef; --text-secondary: #9c9c9c; --grid: #333333; --series-1: #338ced; } }
* { box-sizing: border-box; }
body { margin: 0; background: var(--surface-2); color: var(--text-primary); font: 14px/1.45 system-ui, sans-serif; }
header { position: sticky; top: 0; display: flex; gap: 16px; align-items: center; padding: 10px 24px;
  background: var(--surface-1); border-bottom: 1px solid var(--grid); z-index: 2; }
h1 { font-size: 18px; margin: 0; }
nav a { color: var(--text-secondary); margin-right: 10px; text-decoration: none; font-variant-numeric: tabular-nums; }
main { max-width: 1200px; margin: 0 auto; padding: 16px 24px 64px; }
section { background: var(--surface-1); border: 1px solid var(--grid); border-radius: 8px; padding: 16px 20px; margin: 16px 0; }
h2 { font-size: 17px; margin: 0 0 4px; } h3 { font-size: 13px; margin: 12px 0 6px; color: var(--text-secondary); font-weight: 600; }
.n { display: inline-block; min-width: 22px; color: var(--text-secondary); }
.why, .meta, .empty, .tnote, .muted { color: var(--text-secondary); } .why { margin: 0 0 12px; max-width: 80ch; }
.tiles { display: flex; flex-wrap: wrap; gap: 12px; margin: 8px 0; }
.tile { background: var(--surface-2); border-radius: 6px; padding: 8px 14px; min-width: 130px; }
.tlabel { font-size: 12px; color: var(--text-secondary); } .tvalue { font-size: 22px; font-weight: 600; font-variant-numeric: tabular-nums; }
.tnote { font-size: 12px; }
.cols { display: grid; grid-template-columns: repeat(auto-fit, minmax(380px, 1fr)); gap: 0 32px; }
.bars { display: grid; gap: 4px; }
.bar { display: grid; grid-template-columns: minmax(120px, 34%) 1fr auto; gap: 10px; align-items: center; padding: 2px 0; }
.bar:hover { background: var(--surface-2); }
.blabel { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.btrack { height: 10px; } .btrack i { display: block; height: 100%; background: var(--series-1); border-radius: 0 4px 4px 0; min-width: 2px; }
.bvalue { font-variant-numeric: tabular-nums; color: var(--text-primary); white-space: nowrap; }
.tablewrap { overflow-x: auto; }
table { border-collapse: collapse; width: 100%; font-variant-numeric: tabular-nums; }
th { text-align: left; font-weight: 600; color: var(--text-secondary); border-bottom: 1px solid var(--grid); padding: 4px 8px; }
td { border-bottom: 1px solid var(--grid); padding: 4px 8px; vertical-align: top; }
#tip { position: fixed; pointer-events: none; background: var(--text-primary); color: var(--surface-1); padding: 4px 8px;
  border-radius: 4px; font-size: 12px; z-index: 3; max-width: 360px; }
`;
const TIP = `
const tip = document.getElementById('tip');
document.addEventListener('pointermove', (e) => {
  const t = e.target.closest('[data-tip]');
  tip.hidden = !t;
  if (!t) return;
  tip.textContent = t.dataset.tip;
  tip.style.left = Math.min(e.clientX + 12, innerWidth - tip.offsetWidth - 8) + 'px';
  tip.style.top = e.clientY + 14 + 'px';
});
`;

// ---------------------------------------------------------------- run

if (import.meta.url === `file://${process.argv[1]}`) {
  const dump = opt('dump'),
    out = opt('out');
  if (typeof dump === 'string') {
    fs.writeFileSync(dump, JSON.stringify(await load()));
    console.log(`wrote ${dump}`);
  } else if (typeof out === 'string') {
    fs.writeFileSync(out, page(metrics(await load(), { now: asOf() }), { now: asOf() }));
    console.log(`wrote ${out}`);
  } else {
    const port = Number(opt('port') ?? 8190);
    http
      .createServer(async (req, res) => {
        if (req.url !== '/') {
          res.writeHead(404).end();
          return;
        }
        try {
          const html = page(metrics(await load(), { now: asOf() }), { now: asOf() });
          res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' }).end(html);
        } catch (e) {
          res.writeHead(500, { 'Content-Type': 'text/plain' }).end(String(e.stack ?? e));
        }
      })
      .listen(port, '127.0.0.1', () => console.log(`http://127.0.0.1:${port}/`));
  }
}
