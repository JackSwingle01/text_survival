// The band prototype, a Band in GLOSSARY terms: the leader sets each person a duty at dawn and reads the dusk report. It
// talks to the game only through client.js's band calls, which BandHost answers; every word but the duty menu is the host's.
import { createClient } from './client.js';
import { esc } from './util.js';
import { FLAT } from './observe-core.js';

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
];

let view = null;
/** Each person's last choice, kept from day to day: { kind, target }. */
const chosen = new Map();

function busy(text) {
  $('busyText').textContent = text;
  $('busy').hidden = !text;
  $('go').disabled = !!text;
  $('newBand').disabled = !!text;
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

/** The terrain names of MapView's codes, for FLAT's colours. */
const CODES = {
  F: 'forest',
  C: 'clearing',
  P: 'plain',
  H: 'hills',
  W: 'water',
  M: 'marsh',
  R: 'rock',
  X: 'mountain',
  D: 'deepwater',
  c: 'cavefloor',
  e: 'caveentrance',
};

/** What the band knows of the valley, cropped to it: the camp, and where each person's duty took them. */
function drawMap() {
  const canvas = $('map');
  const { width: w, known, campX, campY } = view.map;
  let [x0, y0, x1, y1] = [Infinity, Infinity, -Infinity, -Infinity];
  for (let i = 0; i < known.length; i++)
    if (known[i] !== '.') {
      const x = i % w,
        y = Math.floor(i / w);
      [x0, y0, x1, y1] = [Math.min(x0, x), Math.min(y0, y), Math.max(x1, x), Math.max(y1, y)];
    }
  const cols = x1 - x0 + 1,
    rows = y1 - y0 + 1;
  const cssW = canvas.clientWidth,
    cell = Math.max(4, Math.floor(Math.min(cssW / cols, 420 / rows)));
  const dpr = window.devicePixelRatio || 1;
  canvas.style.height = `${rows * cell}px`;
  canvas.width = cssW * dpr;
  canvas.height = rows * cell * dpr;
  const ctx = canvas.getContext('2d');
  ctx.scale(dpr, dpr);
  const left = Math.floor((cssW - cols * cell) / 2);
  const at = (x, y) => [left + (x - x0) * cell, (y - y0) * cell];
  for (let y = y0; y <= y1; y++)
    for (let x = x0; x <= x1; x++) {
      const code = known[y * w + x];
      if (code === '.') continue;
      const [r, g, b] = FLAT[CODES[code]] ?? [40, 40, 40];
      ctx.fillStyle = `rgb(${r},${g},${b})`;
      ctx.fillRect(...at(x, y), cell, cell);
    }
  const [cx, cy] = at(campX, campY);
  ctx.strokeStyle = '#e08830';
  ctx.lineWidth = 2;
  ctx.strokeRect(cx + 1, cy + 1, cell - 2, cell - 2);
  const shared = new Map();
  ctx.font = `600 ${Math.max(9, cell * 0.6)}px JetBrains Mono, monospace`;
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  for (const p of view.people) {
    if (!p.alive || p.wentX == null) continue;
    const key = `${p.wentX},${p.wentY}`,
      n = shared.get(key) ?? 0;
    shared.set(key, n + 1);
    const [px, py] = at(p.wentX, p.wentY);
    const ox = px + cell / 2 + n * cell * 0.7,
      oy = py + cell / 2;
    ctx.fillStyle = 'rgba(8,10,14,0.85)';
    ctx.beginPath();
    ctx.arc(ox, oy, cell * 0.55, 0, Math.PI * 2);
    ctx.fill();
    ctx.fillStyle = '#e0a050';
    ctx.fillText(p.name[0], ox, oy + 1);
  }
}

function render() {
  $('when').textContent = view.when;
  $('pile').textContent = `Camp pile: ${view.foodKcal} kcal food, ${view.fuelKg} kg fuel`;
  $('people').innerHTML = view.people.map(person).join('');
  drawMap();
  if (view.report.length) $('report').innerHTML = view.report.map(reportLine).join('');
  $('go').hidden = view.over;
  if (view.over)
    $('people').insertAdjacentHTML('beforeend', '<p class="band-need">No one is left. Start a new band.</p>');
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
  busy('Living the day…');
  try {
    view = await band.day(duties());
    render();
  } catch (e) {
    $('report').innerHTML = `<p class="band-need">${esc(e.message)}</p>`;
  } finally {
    busy('');
  }
});

async function start(seed) {
  busy('Setting up the band…');
  chosen.clear();
  $('report').innerHTML = '<p class="muted">No day lived yet.</p>';
  try {
    view = await band.newBand(seed);
    render();
  } finally {
    busy('');
  }
}

$('newBand').addEventListener('click', () => start(Number($('seed').value) || 1));
if (params.has('seed')) $('seed').value = params.get('seed');
start(Number($('seed').value) || 1);
addEventListener('resize', () => view && drawMap());
