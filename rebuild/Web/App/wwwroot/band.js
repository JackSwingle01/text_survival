// The band prototype, a Band in GLOSSARY terms: the leader sets each person a duty at dawn, watches the day play out on the
// valley's map, and reads the dusk report. It talks to the game only through client.js's band calls, which BandHost answers;
// every word but the duty menu and the controls is the host's. The map is Observer mode's.
import { createClient } from './client.js';
import { clock, esc } from './util.js';
import { createObserverMap } from './observe-map.js';
import { zoomAt, panBy, createPacer } from './observe-core.js';

const $ = (id) => document.getElementById(id);
const band = createClient().band;
const params = new URLSearchParams(location.search);

/** What a person can be set to: the duty kind, a forage focus, and which list the second choice comes from. */
const KINDS = [
  { id: 'free', label: 'Free for the day' },
  { id: 'forage:Food', label: 'Forage for food', kind: 'Forage', focus: 'Food' },
  { id: 'forage:Fuel', label: 'Forage for fuel', kind: 'Forage', focus: 'Fuel' },
  { id: 'forage:Materials', label: 'Forage for materials', kind: 'Forage', focus: 'Materials' },
  { id: 'trap', label: 'Set snares', kind: 'Trap' },
  { id: 'hunt', label: 'Hunt small game', kind: 'Hunt' },
  { id: 'build', label: 'Build', kind: 'Build', from: 'builds' },
  { id: 'process', label: 'Process food at camp', kind: 'Process' },
  { id: 'research', label: 'Study', kind: 'Research', from: 'technologies' },
  { id: 'water', label: 'Fetch water', kind: 'Water' },
];

/** Fetch the valley's map at most this often while the day runs: prints and routes change as people walk. */
const MAP_EVERY_MS = 2000;
/** Pixels a cell when the day starts: the painted ground, the camp and its people in view. */
const START_SCALE = 40;

let view = null;
const pacer = createPacer();
/** What the map draws: get() for createObserverMap. live is the ObserverViewDto of the band's moment. */
const S = { map: null, view: null, cam: null, selected: null, hover: null };
let playing = false,
  watching = false,
  mapAt = 0,
  mapMinute = null;
/** Each person's last choice, kept from day to day: { kind, target }. */
const chosen = new Map();

function busy(text) {
  $('busyText').textContent = text;
  $('busy').hidden = !text;
  $('go').disabled = !!text;
  $('newBand').disabled = !!text;
  $('skip').disabled = !!text;
}

function targets(kind) {
  if (kind.from === 'builds') return view.builds;
  if (kind.from === 'technologies') return view.technologies;
  return [];
}

function options(list, selected) {
  return list
    .map(
      (o) => `<option value="${esc(o.id)}"${o.id === selected ? ' selected' : ''}>${esc(o.name ?? o.label)}</option>`,
    )
    .join('');
}

function person(p, i) {
  if (!p.alive) return `<div class="band-person dead"><b>${esc(p.name)}</b><div class="muted">Dead</div></div>`;
  const c = chosen.get(p.id) ?? { kind: KINDS[1 + (i % 5)].id };
  const kind = KINDS.find((k) => k.id === c.kind);
  const list = targets(kind);
  const target = list.some((t) => t.id === c.target) ? c.target : list[i % Math.max(1, list.length)]?.id;
  chosen.set(p.id, { kind: c.kind, target });
  return `<div class="band-person">
    <b>${esc(p.name)}</b>
    <div class="${p.needs ? 'band-need' : 'muted'}">${p.needs ? `Needs ${esc(p.needs)}` : 'Well'}</div>
    ${p.knows.length ? `<div class="muted">Knows ${esc(p.knows.join(', '))}</div>` : ''}
    <select data-who="${p.id}" data-part="kind">${options(KINDS, c.kind)}</select>
    ${list.length ? `<select data-who="${p.id}" data-part="target">${options(list, target)}</select>` : ''}
  </div>`;
}

/** A person's line is "Name: duty: outcome; fact; fact.": the name heads it and each fact gets a line of its own. */
function reportLine(line, i) {
  if (i === 0) return `<h3 class="label">${esc(line)}</h3>`;
  const text = line.trim();
  const m = /^([^:]+): (.*)\.$/.exec(text);
  if (text.startsWith('In the night')) return `<p class="band-need">${esc(text)}</p>`;
  if (text.startsWith('Camp pile') || !m) return `<p class="muted">${esc(text)}</p>`;
  const [duty, ...facts] = m[2].split('; ');
  return `<div class="band-told"><b>${esc(m[1])}</b><div>${esc(duty)}</div>${facts.map((f) => `<div class="muted">${esc(f)}</div>`).join('')}</div>`;
}

function render() {
  $('when').textContent = view.when;
  $('pile').textContent = `Camp pile: ${view.foodKcal} kcal food, ${view.fuelKg} kg fuel, ${view.waterL} L water`;
  $('people').innerHTML = view.people.map(person).join('');
  $('dawn').hidden = watching;
  $('day').hidden = !watching;
  if (view.report.length) $('report').innerHTML = view.report.map(reportLine).join('');
  $('go').hidden = view.over;
  if (view.over)
    $('people').insertAdjacentHTML('beforeend', '<p class="band-need">No one is left. Start a new band.</p>');
}

const viewport = () => {
  const r = $('valley').getBoundingClientRect();
  return { w: r.width, h: r.height };
};

/** One call to the world at a time; the loop waits on it rather than queueing behind it. */
let inFlight = null;
function call(fn) {
  inFlight = (inFlight ?? Promise.resolve()).then(fn).finally(() => {
    inFlight = null;
  });
  return inFlight;
}

async function refreshMap(force) {
  if (!S.view || mapMinute === S.view.minute) return;
  if (!force && performance.now() - mapAt < MAP_EVERY_MS) return;
  mapAt = performance.now();
  mapMinute = S.view.minute;
  S.map = await band.map();
}

function centreOn(x, y) {
  if (!S.cam) return;
  S.cam = { ...S.cam, x: x + 0.5, y: y + 0.5, scale: Math.max(S.cam.scale, START_SCALE) };
  S.selected = { x, y };
}

function showLive(live) {
  S.view = live;
  const c = live.clock;
  $('clock').textContent = `${clock(c.minuteOfDay)}, ${c.sky}, ${Math.round(c.airF)}°F`;
  const people = live.actors.filter((a) => a.kind === 'npc');
  $('doing').innerHTML = people
    .map(
      (a) =>
        `<div class="band-doing" data-x="${a.x}" data-y="${a.y}"><b>${esc(a.name)}</b><div>${esc(a.state ?? '')}</div><div class="muted">${esc(a.doing)}</div></div>`,
    )
    .join('');
  $('log').innerHTML = [...live.log]
    .reverse()
    .map(
      (l) =>
        `<li data-x="${l.x}" data-y="${l.y}"><span class="num muted">${clock(c.minuteOfDay - (live.minute - l.line.minute))}</span> ${esc(l.line.text)}</li>`,
    )
    .join('');
}

/** The world on a beat: due minutes at the rate, one call at a time; at dusk the report comes and the day is over. */
let lastT = performance.now();
function loop(now) {
  requestAnimationFrame(loop);
  const dt = (now - lastT) / 1000;
  if (!playing || inFlight) {
    if (!playing) lastT = now;
    return;
  }
  lastT = now;
  const n = pacer.due(Number($('rate').value), dt);
  if (n > 0) watch(n);
}
requestAnimationFrame(loop);

async function watch(minutes) {
  const t0 = performance.now();
  const w = await call(() => band.watch(minutes));
  pacer.ran(minutes, performance.now() - t0);
  showLive(w.live);
  if (w.dusk) await dusk();
  else refreshMap(false);
}

async function dusk() {
  setPlaying(false);
  watching = false;
  view = await band.view();
  render();
  showLive(view.live);
  refreshMap(true);
}

function setPlaying(on) {
  playing = on;
  pacer.reset();
  lastT = performance.now();
  $('play').textContent = on ? 'Pause' : 'Play';
}

$('people').addEventListener('change', (e) => {
  const who = Number(e.target.dataset.who);
  const c = chosen.get(who);
  if (e.target.dataset.part === 'kind') chosen.set(who, { kind: e.target.value });
  else chosen.set(who, { ...c, target: e.target.value });
  render();
});

function duties() {
  return view.people
    .filter((p) => p.alive)
    .flatMap((p) => {
      const c = chosen.get(p.id);
      const kind = KINDS.find((k) => k.id === c.kind);
      if (!kind.kind) return [];
      const d = { who: p.id, kind: kind.kind };
      if (kind.focus) d.focus = kind.focus;
      if (kind.from === 'builds') d.recipe = c.target;
      if (kind.from === 'technologies') d.technology = c.target;
      return [d];
    });
}

$('go').addEventListener('click', async () => {
  try {
    const w = await call(() => band.dawn(duties()));
    watching = true;
    $('report').innerHTML = '<p class="muted">At dusk.</p>';
    render();
    showLive(w.live);
    setPlaying(true);
  } catch (e) {
    $('report').innerHTML = `<p class="band-need">${esc(e.message)}</p>`;
  }
});

$('play').addEventListener('click', () => setPlaying(!playing));
$('skip').addEventListener('click', async () => {
  setPlaying(false);
  busy('Living the rest of the day…');
  try {
    await inFlight;
    if (watching) await watch(24 * 60);
  } finally {
    busy('');
  }
});
for (const id of ['doing', 'log'])
  $(id).addEventListener('click', (e) => {
    const at = e.target.closest('[data-x]');
    if (at) centreOn(Number(at.dataset.x), Number(at.dataset.y));
  });

async function start(seed) {
  busy('Setting up the band…');
  chosen.clear();
  $('report').innerHTML = '<p class="muted">No day lived yet.</p>';
  setPlaying(false);
  watching = false;
  try {
    view = await call(() => band.newBand(seed));
    render();
    showLive(view.live);
    mapMinute = null;
    await refreshMap(true);
    const v = viewport();
    S.cam = { x: S.map.campX + 0.5, y: S.map.campY + 0.5, scale: START_SCALE };
    S.cam = zoomAt(S.cam, 1, v.w / 2, v.h / 2, v, S.map);
    S.selected = null;
  } finally {
    busy('');
  }
}

$('newBand').addEventListener('click', () => start(Number($('seed').value) || 1));
if (params.has('seed')) $('seed').value = params.get('seed');
start(Number($('seed').value) || 1);

createObserverMap($('valley'), () => S);
const canvas = $('valley');
let drag = null;
canvas.addEventListener('pointerdown', (e) => {
  drag = { x: e.clientX, y: e.clientY };
  canvas.setPointerCapture(e.pointerId);
});
canvas.addEventListener('pointermove', (e) => {
  if (!drag || !S.cam) return;
  S.cam = panBy(S.cam, e.clientX - drag.x, e.clientY - drag.y, S.map);
  drag = { x: e.clientX, y: e.clientY };
});
canvas.addEventListener('pointerup', () => {
  drag = null;
});
canvas.addEventListener(
  'wheel',
  (e) => {
    if (!S.cam) return;
    e.preventDefault();
    const r = canvas.getBoundingClientRect();
    S.cam = zoomAt(S.cam, Math.exp(-e.deltaY * 0.0015), e.clientX - r.left, e.clientY - r.top, viewport(), S.map);
  },
  { passive: false },
);
addEventListener('keydown', (e) => {
  if (e.key === ' ' && watching && !e.target.closest('input, select')) {
    e.preventDefault();
    setPlaying(!playing);
  }
});
