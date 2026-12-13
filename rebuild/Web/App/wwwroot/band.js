// The band prototype, a Band in GLOSSARY terms: the leader sets each person a job at dawn, watches the day play out on the
// valley's map, and reads the dusk report. It talks to the game only through client.js's band calls, which BandHost answers;
// every word but the job menu and the controls is the host's. The map is Observer mode's.
import { createClient } from './client.js';
import { clock, esc, img } from './util.js';
import { followBar, pickOf, tileMenuBody, tileMenuChips } from './tile-menu.js';
import { createObserverMap } from './observe-map.js';
import { zoomAt, panBy, cellAt, createPacer, keepInView, glideStep } from './observe-core.js';

const $ = (id) => document.getElementById(id);
const band = createClient().band;
const params = new URLSearchParams(location.search);

/** What a person can be set to: the job kind, a forage focus, and which list the second choice comes from. */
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
  { id: 'explore', label: 'Explore new ground', kind: 'Explore' },
];

/** The fog follows each moment's sight; the valley's map is fetched again when the band has seen new ground, at most this
 * often, and otherwise this rarely, for the ground they watch change under snow and thaw. */
const MAP_NEW_GROUND_MS = 750,
  MAP_EVERY_MS = 15000;
/** Pixels a cell when the day starts: the painted ground, the camp and its people in view. */
const START_SCALE = 40;
/** How far inside the map's edge a followed person is kept, in pixels: the camera moves only to keep them this far in. */
const FOLLOW_MARGIN = 64;

let view = null;
const pacer = createPacer();
/** What the map draws: get() for createObserverMap. live is the ObserverViewDto of the band's moment. */
const S = { map: null, view: null, cam: null, selected: null, hover: null, followed: null };
let playing = false,
  watching = false,
  night = false,
  /** The rate the day was watched at, back at first light after the night's quicker one. */
  dayRate = '30',
  mapAt = 0,
  mapMinute = null,
  /** The live view's explored count when the map was fetched. */
  mapExplored = null;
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
    ${p.wants.length ? p.wants.map((w) => `<div class="${w.startsWith('needs') ? 'band-need' : 'band-want'}">${esc(w)}</div>`).join('') : '<div class="muted">Well</div>'}
    ${p.knows.length ? `<div class="muted">Knows ${esc(p.knows.join(', '))}</div>` : ''}
    <select data-who="${p.id}" data-part="kind">${options(KINDS, c.kind)}</select>
    ${list.length ? `<select data-who="${p.id}" data-part="target">${options(list, target)}</select>` : ''}
  </div>`;
}

/** A person's line is "Name: job: outcome; fact; fact.": the name heads it and each fact gets a line of its own. */
function reportLine(line, i) {
  if (i === 0) return `<h3 class="label">${esc(line)}</h3>`;
  const text = line.trim();
  const m = /^([^:]+): (.*)\.$/.exec(text);
  if (text.startsWith('In the night')) return `<p class="band-need">${esc(text)}</p>`;
  if (text.startsWith('Camp pile') || !m) return `<p class="muted">${esc(text)}</p>`;
  const [job, ...facts] = m[2].split('; ');
  return `<div class="band-told"><b>${esc(m[1])}</b><div>${esc(job)}</div>${facts.map((f) => `<div class="muted">${esc(f)}</div>`).join('')}</div>`;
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

/** The tile clicked, as its menu, with the band's header; above it, whom the menu follows, or why it stopped. */
const tileMenu = (d) =>
  `${following ? followBar(following) : ''}<div class="side-head">${img('ui/location', 'ico x2')}<h2>${esc(d.place)}</h2>${tileMenuChips(d)}
    <button class="xbtn" id="closeInspect" aria-label="Close">ESC</button></div>
    ${tileMenuBody(d, { now: S.view?.minute ?? 0, picked, unseen: 'None of the band has seen this ground.', lead, pileOpen })}`;

let inspected = null,
  inspectedAt = 0,
  /** The actor selected on the inspected tile, by id: kept while they are there. */
  picked,
  shownTile = null,
  /** Whom the menu follows, by id, from tile to tile: { id, name }, and lost, the host's words, once it can follow them no longer. */
  following = null,
  /** Who heads the menu, above the tile's sheet, by id: the one followed, from the first tile the menu shows them on, kept
   *  there once let go until another tile is opened. */
  lead = null,
  /** Where the camera glides to keep the one followed in view; a drag drops it. */
  glide = null,
  /** Whether the player has opened a pile to its goods: it stays open, on every tile, until they shut it. */
  pileOpen = false;
async function inspect(t, who = null) {
  const fresh = inspected?.x !== t.x || inspected?.y !== t.y || who != null;
  if (fresh) {
    picked = who ?? undefined;
    lead = null;
  }
  inspected = t;
  inspectedAt = performance.now();
  S.selected = t;
  const d = await call(() => band.inspect(t.x, t.y));
  if (inspected !== t || (following && !following.lost)) return;
  picked = pickOf(d.actors, picked);
  shownTile = d;
  showInspect(fresh);
  if (fresh) $('inspect').scrollIntoView({ block: 'start' });
}

/** Locks the menu onto someone: it shows the tile they are on, opened on them, wherever they go, until another tile or person is
 *  clicked, they are unfollowed, or they can be followed no longer. */
function follow(id, name) {
  following = { id, name: name || (S.view?.actors.find((a) => a.id === id)?.name ?? '') };
  picked = id;
  refreshFollow(true);
}

/** A tile or a close lets the one followed go: the menu stays where it is. */
function unfollow() {
  following = null;
  S.followed = null;
  glide = null;
}

async function refreshFollow(fresh = false) {
  const f = following;
  inspectedAt = performance.now();
  const d = await call(() => band.follow(f.id));
  if (following !== f) return;
  if (d.lost) {
    following = { ...f, lost: d.lost };
    S.followed = null;
    glide = null;
    if (shownTile) showInspect();
    return;
  }
  const m = d.menu;
  following = { ...f, name: m.actors.find((a) => a.id === f.id)?.name ?? f.name };
  // On a tile the menu already shows, a row picked keeps its place; they head the menu from the next tile.
  const moved = inspected?.x !== m.x || inspected?.y !== m.y;
  if (moved) {
    inspected = { x: m.x, y: m.y };
    lead = f.id;
  }
  S.selected = S.followed = inspected;
  picked = f.id;
  shownTile = m;
  keepFollowedInView();
  showInspect(moved);
  if (fresh) $('inspect').scrollIntoView({ block: 'start' });
}

/** Each moment watched: the followed person's tile from the live view where they are in it, at once, and their menu again as
 *  they move to another tile or each second. */
function followLive(live) {
  const a = live.actors.find((x) => x.kind === 'npc' && x.id === following.id);
  const moved = a && (a.x !== S.followed?.x || a.y !== S.followed?.y);
  if (moved) {
    S.selected = S.followed = { x: a.x, y: a.y };
    keepFollowedInView();
  }
  if (moved || performance.now() - inspectedAt > 1000) refreshFollow();
}

function keepFollowedInView() {
  if (!S.cam || !S.followed) return;
  const goal = keepInView(glide ?? S.cam, S.followed.x, S.followed.y, viewport(), S.map, FOLLOW_MARGIN);
  if (goal !== (glide ?? S.cam)) glide = goal;
}

/** The menu drawn again, scrolled where it was; fresh, on a tile it did not show, from its top. */
function showInspect(fresh = false) {
  const el = $('inspect'),
    scroll = fresh ? 0 : (el.querySelector('.tile-menu')?.scrollTop ?? 0);
  el.innerHTML = tileMenu(shownTile);
  el.querySelector('.tile-menu').scrollTop = scroll;
  el.hidden = false;
}

function closeInspect() {
  inspected = null;
  picked = undefined;
  shownTile = null;
  S.selected = null;
  following = null;
  lead = null;
  S.followed = null;
  glide = null;
  $('inspect').hidden = true;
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
  const since = performance.now() - mapAt,
    newGround = S.view.explored !== mapExplored;
  if (!force && since < (newGround ? MAP_NEW_GROUND_MS : MAP_EVERY_MS)) return;
  mapAt = performance.now();
  mapMinute = S.view.minute;
  mapExplored = S.view.explored;
  S.map = await band.map();
}

/** A line of the day clicked: the camera on its tile, and the menu following the person it names, or on the tile where it names
 *  no one. */
function centreOn(x, y, who = null, name = '') {
  if (!S.cam) return;
  glide = null;
  S.cam = { ...S.cam, x: x + 0.5, y: y + 0.5, scale: Math.max(S.cam.scale, START_SCALE) };
  if (who != null) return follow(who, name);
  unfollow();
  inspect({ x, y });
}

function showLive(live) {
  S.view = live;
  const c = live.clock;
  $('clock').textContent = `${clock(c.minuteOfDay)}, ${c.sky}, ${Math.round(c.airF)}°F`;
  const people = live.actors.filter((a) => a.kind === 'npc');
  $('doing').innerHTML = people
    .map(
      (a) =>
        `<div class="band-doing${a.id === following?.id && !following.lost ? ' followed' : ''}" data-x="${a.x}" data-y="${a.y}" data-who="${a.id}" data-name="${esc(a.name)}"><b>${esc(a.name)}</b><div class="band-state">${esc(a.state ?? '')}</div><div class="muted">${esc(a.doing)}</div></div>`,
    )
    .join('');
  $('log').innerHTML = [...live.log]
    .reverse()
    .map(
      (l) =>
        `<li data-x="${l.x}" data-y="${l.y}"${l.who != null ? ` data-who="${l.who}"` : ''}><span class="num muted">${clock(c.minuteOfDay - (live.minute - l.line.minute))}</span> ${esc(l.line.text)}</li>`,
    )
    .join('');
}

/** The world on a beat: due minutes at the rate, one call at a time; at dusk the report comes, and at first light the night is over. */
let lastT = performance.now();
function loop(now) {
  requestAnimationFrame(loop);
  const dt = (now - lastT) / 1000;
  if (!playing || inFlight) {
    if (!playing) lastT = now;
    return;
  }
  lastT = now;
  if (glide && S.cam) {
    S.cam = glideStep(S.cam, glide);
    if (S.cam.x === glide.x && S.cam.y === glide.y) glide = null;
  }
  const n = pacer.due(Number($('rate').value), dt);
  if (n > 0) watch(n);
}
requestAnimationFrame(loop);

async function watch(minutes) {
  const t0 = performance.now();
  const w = await call(() => band.watch(minutes));
  pacer.ran(minutes, performance.now() - t0);
  showLive(w.live);
  if (w.firstLight) await firstLight();
  else if (w.dusk && !night) await dusk();
  else refreshMap(false);
  if (following && !following.lost) followLive(w.live);
  else if (inspected && performance.now() - inspectedAt > 1000) inspect(inspected);
}

/** The report at dusk; then the night runs on, watched as the day was, quicker unless slowed. */
async function dusk() {
  night = true;
  view = await band.view();
  if (view.report.length) $('report').innerHTML = view.report.map(reportLine).join('');
  nightLabels();
  dayRate = $('rate').value;
  if (Number(dayRate) < 180) $('rate').value = '180';
  refreshMap(true);
}

/** First light: the night's deaths join the report, and the next dawn's jobs wait. */
async function firstLight() {
  setPlaying(false);
  watching = false;
  night = false;
  nightLabels();
  $('rate').value = dayRate;
  view = await band.view();
  render();
  showLive(view.live);
  refreshMap(true);
}

function nightLabels() {
  $('dayTitle').textContent = night ? 'The night' : 'The day';
  $('skip').textContent = night ? 'To dawn' : 'To dusk';
  $('skip').title = night ? 'Run straight to first light' : 'Run straight to the dusk report';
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

function jobs() {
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
    const w = await call(() => band.dawn(jobs()));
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
  busy(night ? 'Living the rest of the night…' : 'Living the rest of the day…');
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
    if (at)
      centreOn(
        Number(at.dataset.x),
        Number(at.dataset.y),
        at.dataset.who ? Number(at.dataset.who) : null,
        at.dataset.name ?? '',
      );
  });

async function start(seed) {
  busy('Setting up the band…');
  chosen.clear();
  $('report').innerHTML = '<p class="muted">No day lived yet.</p>';
  setPlaying(false);
  watching = false;
  night = false;
  nightLabels();
  try {
    view = await call(() => band.newBand(seed));
    render();
    showLive(view.live);
    mapMinute = null;
    await refreshMap(true);
    const v = viewport();
    S.cam = { x: S.map.campX + 0.5, y: S.map.campY + 0.5, scale: START_SCALE };
    S.cam = zoomAt(S.cam, 1, v.w / 2, v.h / 2, v, S.map);
    closeInspect();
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
  drag = { x: e.clientX, y: e.clientY, moved: 0 };
  glide = null;
  canvas.setPointerCapture(e.pointerId);
});
canvas.addEventListener('pointermove', (e) => {
  if (!drag || !S.cam) return;
  const moved = drag.moved + Math.abs(e.clientX - drag.x) + Math.abs(e.clientY - drag.y);
  if (moved > 4) S.cam = panBy(S.cam, e.clientX - drag.x, e.clientY - drag.y, S.map);
  drag = { x: e.clientX, y: e.clientY, moved };
});
canvas.addEventListener('pointerup', (e) => {
  const click = drag && drag.moved <= 4;
  drag = null;
  if (!click || !S.cam) return;
  const r = canvas.getBoundingClientRect(),
    c = cellAt(S.cam, e.clientX - r.left, e.clientY - r.top, viewport());
  const t = { x: Math.floor(c.x), y: Math.floor(c.y) };
  if (t.x >= 0 && t.y >= 0 && t.x < S.map.width && t.y < S.map.height) {
    unfollow();
    inspect(t);
  }
});
$('inspect').addEventListener('click', (e) => {
  if (e.target.closest('#closeInspect')) return closeInspect();
  if (e.target.closest('#unfollow')) {
    unfollow();
    return showInspect();
  }
  if (e.target.closest('[data-pile]')) {
    pileOpen = !pileOpen;
    return showInspect();
  }
  const actor = e.target.closest('[data-actor]');
  if (!actor || !shownTile) return;
  const id = Number(actor.dataset.actor);
  if (picked === id) {
    picked = null;
    unfollow();
    return showInspect();
  }
  follow(id, shownTile.actors.find((a) => a.id === id)?.name ?? '');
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
  if (e.key === 'Escape') closeInspect();
  if (e.key === ' ' && watching && !e.target.closest('input, select')) {
    e.preventDefault();
    setPlaying(!playing);
  }
});
