// The steadiness checks (documentation/ui-rules.md: things stay where they were, nothing moves on its own, a lazy
// camera, one action, one motion). The world inside the map may live, so they measure the page and the camera, never
// what the canvas draws. Measured on one scripted run: shots.mjs --steady installs RECORDER in the page, plays the
// scenes by real input and hands what it recorded to measure(); everything here but RECORDER is plain data in,
// verdicts out (tools/steady.test.mjs).

/** The page's main boxes: opening, closing or switching a panel moves none of them. */
export const REGIONS = { top: '#top', map: '#mapArea', panels: '#panels', dock: '#dock', narrative: '#narrative' };

/** Installed before the page loads. Each animation frame that differs from the last: the step running, the main boxes,
 *  the map canvas's centre, where the world's origin is drawn (page px), the player's and the picked tile, what
 *  covers the map, and whether a walk is drawn. Also every layout shift, and every press: the drawer or act a click
 *  reached, and each verb sent to the game. */
/** A key press as the coverage names it: the walk letters as one, the arrows as one, the digits as one, and a chord by
 *  its letter. It runs in the page too, so it calls nothing of this file's. */
export const keyName = ({ key, ctrlKey, metaKey }) =>
  ctrlKey || metaKey
    ? `ctrl+${key.toLowerCase()}`
    : /^Arrow/.test(key)
      ? 'arrow'
      : /^[wasd]$/i.test(key)
        ? 'walk'
        : /^[1-9]$/.test(key)
          ? 'digit'
          : key === ' '
            ? 'space'
            : key.toLowerCase();

export const RECORDER = `(() => {
  const keyName = ${keyName};
  const REGIONS = ${JSON.stringify(REGIONS)};
  const rec = window.__steady = { step: 'load', frames: [], shifts: [], presses: [] };
  new PerformanceObserver(l => { for (const e of l.getEntries()) rec.shifts.push({ t: e.startTime, value: e.value, recent: e.hadRecentInput, step: rec.step,
    sources: (e.sources ?? []).map(s => { const n = s.node; const name = !n ? 'a removed node' : n.id ? '#' + n.id : n.nodeName.toLowerCase() + (n.classList?.[0] ? '.' + n.classList[0] : '');
      return name + ' moved ' + Math.round(s.currentRect.x - s.previousRect.x) + ',' + Math.round(s.currentRect.y - s.previousRect.y) + ' px'; }) }); }).observe({ type: 'layout-shift', buffered: true });
  const box = sel => { const e = document.querySelector(sel); if (!e || !e.getClientRects().length) return null; const r = e.getBoundingClientRect(); return [r.left, r.top, r.width, r.height].map(Math.round); };
  const shown = id => { const e = document.getElementById(id); return e && !e.hidden && e.getClientRects().length ? box('#' + id) : null; };
  // What a press pressed, as a kind (as OFFERED names them): a verb's kind, a drawer it opens, the act it does, a choice
  // in a drawer, a tap on the map, a key, a gesture on the map, a tip shown.
  const pressed = what => rec.presses.push({ step: rec.step, what });
  const once = what => { if (!rec.presses.some(p => p.step === rec.step && p.what === what)) pressed(what); };
  addEventListener('click', e => {
    if (!window.ui?.S?.view) return;
    if (e.target.id === 'world') return pressed('map:tap');
    const b = e.target.closest?.('[data-verb],[data-open],[data-act],[data-mins],[data-focus],[data-sheet]'); if (!b) return;
    const v = b.dataset.verb && (window.ui.allVerbs().find(x => x.id === b.dataset.verb) ?? window.ui.S.view.combat?.actions.find(x => x.id === b.dataset.verb));
    pressed(v ? 'verb:' + v.kind : b.dataset.open ? 'open:' + b.dataset.open.replace(/:.*/, '') : b.dataset.act ? 'act:' + b.dataset.act
      : b.dataset.mins ? 'pick:minutes' : b.dataset.focus ? 'pick:focus' : 'act:vitals');
  }, true);
  addEventListener('keydown', e => { if (window.ui?.S?.view) pressed('key:' + keyName(e)); }, true);
  // A drag, a zoom or a held arrow on the map moves the camera because the player asked: the step's frames say so (measure).
  const asked = what => { rec.asked = rec.step; once(what); };
  addEventListener('wheel', e => { if (e.target.id === 'world') asked('gesture:zoom'); }, true);
  addEventListener('pointermove', e => { if (e.target.id === 'world' && e.buttons) asked('gesture:drag'); }, true);
  addEventListener('touchmove', e => { if (e.target.id === 'world') asked(e.touches.length > 1 ? 'gesture:zoom' : 'gesture:drag'); }, true);
  let last = '';
  (function tick(t) {
    requestAnimationFrame(tick);
    const S = window.ui?.S, map = window.ui?.map; if (!S?.view || !map) return;
    if (map.panning()) rec.asked = rec.step;
    const tipEl = document.getElementById('ftip'); if (tipEl && !tipEl.hidden) once('tip');
    // Every verb the page sends the game, however it was pressed (a key, the fight grid), as a press of its kind.
    const c = window.ui.client;
    if (c && !c.__steady) { c.__steady = true; const act = c.act.bind(c); c.act = a => {
      const v = a?.verb && (window.ui.allVerbs().find(x => x.id === a.verb) ?? window.ui.S.view.combat?.actions.find(x => x.id === a.verb));
      if (v) rec.presses.push({ step: rec.step, what: 'verb:' + v.kind, sent: true }); return act(a); }; }
    const w = box('#world'), o = map.screenOf(0, 0), p = S.view.place;
    const tile = at => { if (!at || !w) return null; const s = map.screenOf(at.x, at.y); return s && [Math.round(w[0] + s.x), Math.round(w[1] + s.y), Math.round(s.size)]; };
    const f = { step: rec.step,
      boxes: Object.fromEntries(Object.entries(REGIONS).map(([k, sel]) => [k, box(sel)])),
      centre: w && [w[0] + w[2] / 2, w[1] + w[3] / 2], world: o && w && [Math.round(w[0] + o.x), Math.round(w[1] + o.y)],
      player: tile(p), picked: tile(S.selected), panned: map.panned(), at: p.x + ',' + p.y, walking: !!S.walking, asked: rec.asked === rec.step,
      covers: ['drawer', 'tcard', 'status', 'combatside'].map(shown).filter(Boolean) };
    const key = JSON.stringify(f);
    if (key !== last) { last = key; rec.frames.push({ t, ...f }); }
  })(performance.now());
})();`;

/** The standard's score (web.dev/articles/cls): shifts within 500 ms of input are the user's own and do not count;
 *  the rest fall into windows a gap of 1 s or a span of 5 s ends; the score is the worst window's sum. */
export function layoutShiftScore(shifts) {
  let worst = { score: 0, shifts: [] },
    cur = null;
  for (const s of shifts.filter((s) => !s.recent)) {
    if (!cur || s.t - cur.last > 1000 || s.t - cur.first > 5000) cur = { first: s.t, last: s.t, score: 0, shifts: [] };
    cur.last = s.t;
    cur.score += s.value;
    cur.shifts.push(s);
    if (cur.score > worst.score) worst = { score: cur.score, shifts: [...cur.shifts] };
  }
  return worst;
}

const LIMIT = 0.1; // the standard's "good"
const near = (a, b) => (a === null) === (b === null) && (a === null || a.every((x, i) => Math.abs(x - b[i]) <= 1));
const overlaps = (a, b) => a[0] < b[0] + b[2] && a[0] + a[2] > b[0] && a[1] < b[1] + b[3] && a[1] + a[3] > b[1];
const inside = (a, b) => a[0] >= b[0] && a[1] >= b[1] && a[0] + a[2] <= b[0] + b[2] && a[1] + a[3] <= b[1] + b[3];
const words = (b) => (b ? `${b[2]}×${b[3]} at ${b[0]},${b[1]}` : 'hidden');

/** How a region's box changed between two frames, in words. */
function boxChange(name, a, b) {
  if (!a || !b) return `${name} ${a ? 'hidden' : 'shown'} (${words(a)} → ${words(b)})`;
  const parts = [];
  if (a[2] !== b[2] || a[3] !== b[3]) parts.push(`resized ${a[2]}×${a[3]} → ${b[2]}×${b[3]}`);
  if (Math.abs(a[0] - b[0]) > 1 || Math.abs(a[1] - b[1]) > 1) parts.push(`moved ${b[0] - a[0]},${b[1] - a[1]} px`);
  return `${name} ${parts.join(', ')}`;
}

/** The verdicts for one scene (one page load): per step, its layout shifts, the boxes that changed and how the camera
 *  moved, with the problems each check found; and the scene's layout shift score. A step that walks may move the
 *  camera (the one exception to the lazy camera) after the walker only, and leaves no tile picked; one begun on a panned
 *  map brings it back to the player without going back on itself. Its smoothness is reported, not judged. */
export function measure({ frames, shifts }) {
  const steps = [];
  for (const f of frames) {
    if (steps.at(-1)?.step !== f.step) steps.push({ step: f.step, frames: [] });
    steps.at(-1).frames.push(f);
  }
  const score = layoutShiftScore(shifts),
    worst = new Set(score.score > LIMIT ? score.shifts.map((s) => s.step) : []);
  const out = steps.map(({ step, frames: fs }, i) => {
    const prev = steps[i - 1]?.frames.at(-1),
      first = prev ?? fs[0],
      end = fs.at(-1),
      problems = [];
    // Layout shift: the standard is the page's worst window; a step in it is red.
    const mine = shifts.filter((s) => s.step === step);
    const counted = mine.filter((s) => !s.recent).reduce((n, s) => n + s.value, 0),
      exempt = mine.filter((s) => s.recent).reduce((n, s) => n + s.value, 0);
    if (worst.has(step))
      problems.push(`layout shift: in the page's worst window, ${score.score.toFixed(3)} > ${LIMIT}`);
    // Boxes: none of the main regions changes, from the frame before the step to any frame in it.
    const boxes = [];
    for (const k of Object.keys(REGIONS)) {
      const changed = [first, ...fs].find((f) => !near(f.boxes[k], first.boxes[k]));
      if (changed) boxes.push(boxChange(k, first.boxes[k], changed.boxes[k]));
    }
    if (step !== 'load') for (const b of boxes) problems.push(`box: ${b}`);
    // Camera: how far the world moved on screen that the canvas's own move does not explain.
    const own = (a, b) =>
      a.world && b.world && a.centre && b.centre
        ? [b.world[0] - a.world[0] - (b.centre[0] - a.centre[0]), b.world[1] - a.world[1] - (b.centre[1] - a.centre[1])]
        : [0, 0];
    const net = own(first, end),
      travel = Math.hypot(...net);
    let jump = 0;
    for (let j = 1; j < fs.length; j++) jump = Math.max(jump, Math.hypot(...own(fs[j - 1], fs[j])));
    const walked = fs.some((f) => f.walking) || first.at !== end.at,
      asked = fs.some((f) => f.asked);
    let camera = travel < 2 ? 'still' : `moved ${Math.round(travel)} px`;
    if (walked) {
      camera += ` (a walk; biggest step in one frame ${Math.round(jump)} px)`;
      // Once landed, the camera only finishes its glide after the walker: any way back is a second motion.
      // Its heading is its last move while walking: before that it may have come round to centre the walker.
      const landed = fs.findLast((f) => f.walking),
        before = landed && fs.findLast((f) => f.walking && Math.hypot(...own(f, landed)) >= 1);
      if (before) {
        const heading = own(before, landed),
          after = own(landed, end),
          back = -(heading[0] * after[0] + heading[1] * after[1]) / Math.hypot(...heading);
        if (back >= 2) problems.push(`camera: turned back ${Math.round(back)} px once the walk landed`);
      }
      if (first.panned && travel >= 2) {
        let farthest = 0,
          back = 0;
        for (const f of fs) {
          const [x, y] = own(first, f),
            along = (x * net[0] + y * net[1]) / travel;
          farthest = Math.max(farthest, along);
          back = Math.max(back, farthest - along);
        }
        if (back > 2) problems.push(`camera: went back ${Math.round(back)} px on its way to the player`);
      }
      if (end.picked) problems.push('camera: a walk left a tile picked');
    } else if (asked) {
      if (travel >= 2) camera += ' (the player moved it)';
    } else if (travel >= 2 && step !== 'load') {
      // Where the player's and the picked tile would be had the camera stayed: in the map and uncovered, it need not have moved.
      // A map panned off the player keeps only the picked tile in view.
      const map = end.boxes.map,
        back = (t) => t && [t[0] - net[0], t[1] - net[1], t[2], t[2]];
      const clear = [end.panned ? null : end.player, end.picked]
        .filter(Boolean)
        .map(back)
        .every((t) => map && inside(t, map) && !end.covers.some((c) => overlaps(t, c)));
      const kept = end.panned ? 'the picked tile' : end.picked ? 'the player and the picked tile' : 'the player';
      if (clear)
        problems.push(
          end.panned && !end.picked
            ? `camera: moved ${Math.round(travel)} px on a panned map with nothing picked to keep in view`
            : `camera: moved ${Math.round(travel)} px though ${kept} stayed in view without it`,
        );
      else camera += ` (to keep ${end.panned ? 'the picked tile' : 'the player'} in view)`;
    }
    return { step, counted, exempt, shifts: mine, boxes, camera, problems };
  });
  return { score: score.score, steps: out };
}

/** The game's actions the run never pressed: every verb kind and drawer the page offered (`offered`: { what, where, step },
 *  `what` as 'verb:kind' or 'open:drawer', `where` the scene, `step` the step after which it was), less those a press
 *  reached; each with the scenes that offered it and the first step in each. */
export function unpressed(offered, presses) {
  const done = new Set(presses.map((p) => p.what)),
    where = new Map();
  for (const o of offered) {
    if (done.has(o.what)) continue;
    const at = where.get(o.what) ?? new Map();
    if (!at.has(o.where)) at.set(o.where, o.step); // the first step of each scene that offered it
    where.set(o.what, at);
  }
  return [...where]
    .sort(([a], [b]) => (a < b ? -1 : 1))
    .map(([what, at]) => `${what} (${[...at].map(([sc, st]) => (st ? `${sc} from "${st}"` : sc)).join(', ')})`);
}

/** What a step left the page in, as twiceDiff compares it: read in the page after the step settles. */
export const SNAPSHOT = `(() => { const S = window.ui.S, veil = document.getElementById('veil');
  return { drawer: S.drawer?.kind ?? null, trip: S.trip ?? null, veil: veil.hidden ? null : veil.dataset.kind || 'open',
    row: S.openItem ?? (S.drawer?.kind === 'feature' ? 'feature ' + S.drawer.of : null),
    minute: S.view.minute, at: S.view.place.x + ',' + S.view.place.y, sent: window.__steady.presses.filter(p => p.sent).map(p => p.what) }; })()`;

/** How a step played with each press doubled left the page otherwise than played once: [] when pressing twice did what
 *  pressing once did. `from` is the minute each began at: the clock is compared by the minutes the step took, since a
 *  step stopped by a press (a hunt, Escape) ends where the wall clock had got to, and those after it start from there.
 *  Null for such a step: its minutes are not compared. */
export function twiceDiff(once, twice, from = { once: 0, twice: 0 }) {
  const out = [],
    name = (k, v) => v ?? `no ${k}`;
  for (const k of ['drawer', 'trip', 'veil', 'row'])
    if (once[k] !== twice[k]) out.push(`left ${name(k, twice[k])} where once left ${name(k, once[k])}`);
  const extra = twice.sent.slice(once.sent.length),
    lost = once.sent.length > twice.sent.length;
  if (extra.length || lost || twice.sent.some((v, i) => i < once.sent.length && v !== once.sent[i]))
    out.push(
      extra.length && !lost
        ? `sent ${extra.join(', ')} again`
        : `sent ${twice.sent.slice(-3).join(', ') || 'nothing'} where once sent ${once.sent.slice(-3).join(', ') || 'nothing'}`,
    );
  if (once.at !== twice.at) out.push(`stood at ${twice.at} where once stood at ${once.at}`);
  else if (from && once.minute - from.once !== twice.minute - from.twice)
    out.push(`took ${twice.minute - from.twice} minutes where once took ${once.minute - from.once}`);
  return out;
}

const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]);

/** The report page: a table per viewport, a row per step, its screenshot beside each check's verdict, red where a
 *  check failed. `runs` is [{ viewport, scenes: [{ scene, score, steps: [{ ...measure's step, shot }] }] }]. */
export function reportHtml(runs, { unpressed: missing = [], title = 'Steadiness' } = {}) {
  const cell = (bad, html) => `<td class="${bad ? 'bad' : ''}">${html}</td>`;
  const red = runs.flatMap((r) =>
    r.scenes.flatMap((s) =>
      s.steps.filter((x) => x.problems.length).map((x) => `${r.viewport} · ${s.scene} · ${x.step}`),
    ),
  );
  const rows = (s) =>
    s.steps
      .map(
        (x) => `<tr>
    <th>${esc(x.step)}</th><td>${x.shot ? `<a href="${esc(x.shot)}"><img src="${esc(x.shot)}" loading="lazy" alt=""></a>` : ''}</td>
    ${cell(
      x.problems.some((p) => p.startsWith('layout')),
      `${x.counted.toFixed(3)} counted<br><small>${x.exempt.toFixed(3)} exempt</small>${x.shifts.map((s) => `<br><small>${s.recent ? 'exempt' : 'counts'}: ${esc(s.sources.join('; '))}</small>`).join('')}`,
    )}
    ${cell(
      x.problems.some((p) => p.startsWith('box')),
      x.boxes.map(esc).join('<br>') || 'still',
    )}
    ${cell(
      x.problems.some((p) => p.startsWith('camera')),
      esc(x.camera),
    )}
    ${cell(
      x.problems.some((p) => p.startsWith('pressed twice')),
      x.problems
        .filter((p) => p.startsWith('pressed twice'))
        .map((p) => esc(p.slice(15)))
        .join('<br>') || (x.twice ? 'as once' : ''),
    )}</tr>`,
      )
      .join('');
  return `<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>${esc(title)}</title>
<style>
  :root { color-scheme: dark; --bg: #121417; --ink: #e8e2d6; --dim: #9a958b; --line: #2a2e33; --bad: #5a1f1f; --badline: #c0504d; }
  body { margin: 0; padding: 24px; background: var(--bg); color: var(--ink); font: 14px/1.45 system-ui, sans-serif; }
  h1 { font-size: 22px; margin: 0 0 4px; } h2 { font-size: 18px; margin: 32px 0 8px; } h3 { font-size: 15px; margin: 20px 0 6px; color: var(--dim); }
  p, li { color: var(--dim); max-width: 70ch; }
  table { border-collapse: collapse; width: 100%; } th, td { border-top: 1px solid var(--line); padding: 8px; text-align: left; vertical-align: top; }
  th { width: 14em; font-weight: 600; } td.bad { background: var(--bad); box-shadow: inset 3px 0 var(--badline); }
  img { max-width: 220px; max-height: 260px; display: block; border: 1px solid var(--line); }
  small { color: var(--dim); } .sum { font-variant-numeric: tabular-nums; }
</style></head><body>
<h1>${esc(title)}</h1>
<p>Each step of the scripted run, on each viewport: its screenshot once settled, Chrome's layout shift (counted, and exempt within 500 ms of input), the boxes of the top strip, map, side panels, dock and narrative line that changed, the camera, and (with --twice) what each press did when pressed twice. Red is a check that failed.</p>
${red.length ? `<h2>Red (${red.length})</h2><ul>${red.map((r) => `<li>${esc(r)}</li>`).join('')}</ul>` : '<h2>All green</h2>'}
${missing.length ? `<h2>Never pressed (${missing.length})</h2><p>Offered by the page during the run, but no step pressed it.</p><ul>${missing.map((m) => `<li>${esc(m)}</li>`).join('')}</ul>` : ''}
${runs
  .map(
    (r) =>
      `<h2>${esc(r.viewport)}</h2>${r.scenes
        .map(
          (s) => `<h3>${esc(s.scene)} <span class="sum">· layout shift ${s.score.toFixed(3)}</span></h3>
<table><thead><tr><th>Step</th><th>Screen</th><th>Layout shift</th><th>Boxes</th><th>Camera</th><th>Pressed twice</th></tr></thead><tbody>${rows(s)}</tbody></table>`,
        )
        .join('')}`,
  )
  .join('')}
</body></html>`;
}
