// Small shared pieces: icons, time and number formatting, escaping.

import { isArrow, walkDir } from './keys.js';

const images = new Map();
/** The loaded image for an icon path under icons/, without its extension, or null while it loads. A missing file is an error. */
export function icon(name) {
  let e = images.get(name);
  if (!e) {
    const im = new Image();
    e = { im, ok: false };
    im.onload = () => {
      e.ok = true;
    };
    im.onerror = () => console.error('Missing icon', name);
    im.src = `icons/${name}.png`;
    images.set(name, e);
  }
  return e.ok ? e.im : null;
}
export const src = (name) => `icons/${name}.png`;

/** Material Symbols glyphs for the interface's own icons, as the old web game drew them. The map
 *  and what lives on it keep their pixel art, and so do the portraits of people and animals. */
export const SYMBOL = {
  'ui/back': 'arrow_back',
  'ui/backpack': 'backpack',
  'ui/block': 'shield',
  'ui/blocked': 'block',
  'ui/blood': 'bloodtype',
  'ui/bone': 'skeleton',
  'ui/burial': 'deceased',
  'ui/call-help': 'campaign',
  'ui/call-retreat': 'logout',
  'ui/cancel': 'close',
  'ui/capacities': 'accessibility_new',
  'ui/charcoal': 'fireplace',
  'ui/clock': 'schedule',
  'ui/company': 'groups',
  'ui/confirm': 'check_circle',
  'ui/continue': 'arrow_forward',
  'ui/dodge': 'directions_run',
  'ui/drop': 'download',
  'ui/effects': 'error',
  'ui/energy': 'bolt',
  'ui/equip': 'checkroom',
  'ui/fire': 'local_fire_department',
  'ui/flee': 'directions_run',
  'ui/follow': 'arrow_forward',
  'ui/give': 'volunteer_activism',
  'ui/ask': 'front_hand',
  'ui/together': 'group_add',
  'ui/part': 'group_remove',
  'ui/food': 'restaurant',
  'ui/foraging': 'eco',
  'ui/fuel': 'layers',
  'ui/gear': 'handyman',
  'ui/help': 'help',
  'ui/hide': 'texture',
  'ui/inspect': 'search',
  'ui/intimidate': 'record_voice_over',
  'ui/journal': 'menu_book',
  'ui/knife': 'content_cut',
  'ui/location': 'location_on',
  'ui/materials': 'category',
  'ui/meat': 'set_meal',
  'ui/medicine': 'healing',
  'ui/moon': 'bedtime',
  'ui/opinion': 'thumbs_up_down',
  'ui/person': 'person',
  'ui/project': 'construction',
  'ui/shelter': 'cabin',
  'ui/shove': 'pan_tool',
  'ui/spear': 'swords',
  'ui/sticks': 'park',
  'ui/storage': 'inventory_2',
  'ui/sun': 'wb_sunny',
  'ui/target': 'my_location',
  'ui/temperature': 'thermostat',
  'ui/throw': 'sports_handball',
  'ui/tinder': 'grass',
  'ui/torch': 'emoji_objects',
  'ui/tracks': 'footprint',
  'ui/vitality': 'monitor_heart',
  'ui/warning': 'warning',
  'ui/water': 'water_drop',
  'ui/wind': 'air',
  construction: 'construction',
  fire: 'local_fire_department',
  embers: 'fireplace',
  shelter: 'cabin',
  cache: 'inventory_2',
  carcass: 'set_meal',
  danger: 'warning',
  body: 'person_off',
  overlook: 'landscape',
  forest: 'forest',
  bed: 'bed',
  bones: 'skeleton',
  curing: 'kebab_dining',
  ice: 'ac_unit',
  'ui/precipitation': 'weather_snowy',
  'ui/beasts': 'numbers',
  trap: 'phishing',
  'tracks/boot': 'footprint',
  'tracks/paw': 'pets',
  'tracks/hoof': 'pets',
};
/** A verb's icon, by VerbDto.Kind. */
export const KIND_ICON = {
  wait: 'ui/clock',
  rest: 'ui/energy',
  sleep: 'ui/moon',
  fire: 'ui/fire',
  fuel: 'ui/fuel',
  torch: 'ui/torch',
  charcoal: 'ui/charcoal',
  gather: 'ui/foraging',
  butcher: 'ui/knife',
  eat: 'ui/food',
  remedy: 'ui/medicine',
  drink: 'ui/water',
  wash: 'ui/water',
  cook: 'ui/meat',
  melt: 'ui/water',
  putdown: 'ui/storage',
  take: 'ui/storage',
  wear: 'ui/equip',
  takeoff: 'ui/equip',
  walk: 'ui/follow',
  build: 'construction',
  improve: 'ui/shelter',
  pack: 'ui/backpack',
  make: 'ui/project',
  abandon: 'ui/cancel',
  hunt: 'ui/target',
  huntsmallgame: 'ui/target',
  raidden: 'ui/target',
  setsnare: 'trap',
  checksnare: 'ui/inspect',
  walkabout: 'ui/continue',
  puton: 'ui/meat',
  takeback: 'ui/back',
  stopwork: 'ui/cancel',
  repair: 'construction',
  dig: 'construction',
  breakfree: 'construction',
  searchbody: 'ui/inspect',
  give: 'ui/give',
  ask: 'ui/ask',
  together: 'ui/together',
  part: 'ui/part',
  talk: 'ui/together',
  work: 'ui/gear',
  other: 'ui/inspect',
};
export const verbIcon = (vb) =>
  vb.icon ?? (vb.label.startsWith('Chop') ? 'forest' : (KIND_ICON[vb.kind] ?? 'ui/inspect'));
/** The sky's word as the old weather strip drew it. */
export const SKY_SYMBOL = {
  clear: 'wb_sunny',
  cloudy: 'cloud',
  misty: 'foggy',
  'light snow': 'weather_snowy',
  'heavy snow': 'ac_unit',
  rainy: 'rainy',
  'freezing rain': 'weather_mix',
  blizzard: 'ac_unit',
  whiteout: 'ac_unit',
  stormy: 'thunderstorm',
};
export const skySymbol = (sky) => SKY_SYMBOL[String(sky).toLowerCase()] ?? 'partly_cloudy_day';
/** The front's word, as Names words it, by what it brings. */
export const FRONT_SYMBOL = {
  'clear spell': 'clear_day',
  'storm system': 'thunderstorm',
  'cold snap': 'severe_cold',
  warming: 'heat',
  'unsettled period': 'partly_cloudy_day',
  'prolonged blizzard': 'weather_snowy',
  'ice storm': 'weather_mix',
};
export const frontSymbol = (front) => FRONT_SYMBOL[String(front).toLowerCase()] ?? 'partly_cloudy_day';
/** A glyph by its Material Symbols name. */
export const sym = (glyph, cls = 'ico') =>
  `<span class="ms material-symbols-outlined ${cls}" aria-hidden="true">${glyph}</span>`;
/** A person's or animal's portrait, which the page draws as pixel art wherever it names one. */
const PORTRAIT = /^(animals|npc)\//;
/** An icon by its name: a portrait is pixel art, everything else a Material Symbols glyph from SYMBOL. A name with
 *  neither is a missing mapping: it says so in the console, which fails the page checks, and shows a "?", never a file. */
export function img(name, cls = 'ico') {
  if (SYMBOL[name]) return sym(SYMBOL[name], cls);
  if (PORTRAIT.test(name)) return `<img class="${cls}" src="${src(name)}" alt="">`;
  console.error('No Material icon for', name);
  return sym('question_mark', cls);
}

/** 12-hour clock: "1:05 PM". */
export function clock(minuteOfDay) {
  const m = ((Math.round(minuteOfDay) % 1440) + 1440) % 1440,
    h = Math.floor(m / 60);
  return `${h % 12 || 12}:${String(m % 60).padStart(2, '0')} ${h < 12 ? 'AM' : 'PM'}`;
}
export const dur = (m) =>
  m >= 60 ? `${Math.floor(m / 60)}h ${String(Math.round(m % 60)).padStart(2, '0')}m` : `${Math.round(m)} min`;
const shortDur = (m) => (m < 60 ? `${m}m` : `${Math.floor(m / 60)}h${m % 60 ? ` ${m % 60}m` : ''}`);
/** A verb's choice of lengths, shortest to longest, as briefly as a dock tile needs: "15m–1h", "1h–8h 30m". */
export const durRange = (mins) => `${shortDur(Math.min(...mins))}–${shortDur(Math.max(...mins))}`;
/** What a verb costs in time, in words. */
export const verbTime = (vb) =>
  vb.trip ? `${vb.trip.totalMinutes} min` : vb.minutes == null ? 'until done' : dur(vb.minutes);
export const ago = (m) =>
  m < 2
    ? 'just now'
    : m < 60
      ? `${Math.round(m)}m ago`
      : m < 2880
        ? `${Math.round(m / 60)}h ago`
        : `${Math.round(m / 1440)}d ago`;
export const pct = (v) => `${Math.round(v * 100)}%`;
/** A vital bar's level, as the UI design's Vitals section sets it: 'crit' under 15%, 'low' under 35%; or, for a stat whose VitalDto carries
 *  its own lines, under its Need and its Want. */
export const vitalLevel = (x) => {
  const [crit, low] = x.needPct != null ? [x.needPct, x.wantPct] : [0.15, 0.35];
  return x.pct < crit ? 'crit' : x.pct < low ? 'low' : '';
};
/** A vital's tooltip line: its plain percentage, green, amber or red by vitalLevel, as the old survival panel's numbers. */
export const vitalPctLine = (x) => `${{ crit: 'b', low: 'w' }[vitalLevel(x)] ?? 'g'}:${pct(x.pct)}`;

/** An injury's class by its severity: the old panel's lines on what was left of the part, turned to damage. */
export const injuryClass = (severity) =>
  severity >= 0.8 ? 'critical' : severity >= 0.5 ? 'severe' : severity >= 0.3 ? 'moderate' : 'minor';

/** Under this change an hour an effect reads stable: above what the view's rounding of severity makes of main.js's shortest sample. */
const EFFECT_STEADY_PER_HOUR = 0.05;
/** An effect's way by its sampled change an hour, as the old panel's rows; '' before there is a sample. */
export const effectTrend = (perHour) =>
  perHour == null
    ? ''
    : Math.abs(perHour) < EFFECT_STEADY_PER_HOUR
      ? 'stable'
      : perHour > 0
        ? 'worsening'
        : 'improving';
/** What the trend sample holds: each vital, the four with amounts in them, the rest as percentages, and each effect's
 *  severity under `fx:` and its name. */
export const trendValues = (v) => {
  const b = v.body;
  return {
    ...Object.fromEntries(v.vitals.map((x) => [x.stat, x.pct * 100])),
    warmth: b.coreTempF,
    food: b.caloriesKcal,
    water: b.hydrationMl / 1000,
    rest: b.restedPct * 100,
    ...Object.fromEntries(b.effects.map((e) => [`fx:${e.name}`, e.severity])),
  };
};
export const deg = (f) => `${Math.round(f)}°F`;
export const signed = (n, unit = '') => `${n > 0 ? '+' : n < 0 ? '−' : ''}${Math.abs(n)}${unit}`;
export const cap = (s) => (s ? s[0].toUpperCase() + s.slice(1) : s);

/** The latest minute an injury landed on the body, or -1 when none did. */
export const lastHurt = (body) => Math.max(-1, ...body.injuries.map((i) => i.dealt ?? -1));
/** An injury dealt since the body was last looked at: marked until the Body tab is opened. */
export const isFreshHurt = (injury, seen) => injury.dealt != null && injury.dealt > seen;
/** What a view brings of new injuries: the flash it asks for, how hard the blow was from 0 to 1, and the marks after it. The flash is
 *  null, 'red' for a blow, or 'cold' when all that landed is frostbite: a blow beside it is the news. Marks are null on a run's
 *  first view, whose injuries are old news; otherwise { seen, flashed }: the latest injury the Body
 *  tab has shown, and the latest flashed. A death screen does not flash. */
export function hurtNews(marks, v) {
  const last = lastHurt(v.body);
  if (!marks) return { flash: null, severity: 0, marks: { seen: last, flashed: last } };
  const landed = v.outcome === 'surviving' ? v.body.injuries.filter((i) => isFreshHurt(i, marks.flashed)) : [];
  const flash = landed.length === 0 ? null : landed.every((i) => i.kind === 'frostbite') ? 'cold' : 'red';
  return {
    flash,
    severity: flash ? hitSeverity(marks.flashed, v) : 0,
    marks: { ...marks, flashed: Math.max(marks.flashed, last) },
  };
}
/** Below this share of vitality, a blow has left the body at the brink: it lands as hard as a blow can. */
const BRINK_VITALITY_PCT = 0.2;
/** How hard the new blows landed, 0 to 1: the worst new injury's severity, or 1 at the brink. */
function hitSeverity(flashed, v) {
  const worst = Math.max(0, ...v.body.injuries.filter((i) => (i.dealt ?? -1) > flashed).map((i) => i.severity ?? 0));
  const vitality = v.vitals?.find((x) => x.stat === 'vitality')?.pct ?? 1;
  return vitality < BRINK_VITALITY_PCT ? 1 : worst;
}

/** The death plate's rows, one fact each, grouped under headings as ui-rules.md says: [heading, [[label, value], ...]], the
 *  first group unheaded. A group with nothing in it is left out. */
export function deathFacts(d) {
  return [
    [
      null,
      [
        ['Cause', d.cause],
        ...(d.by ? [['By', cap(d.by)]] : []),
        ['Where', d.place],
        ['When', `Day ${d.day}, ${clock(d.minuteOfDay)}`],
      ],
    ],
    ['Injuries', d.injuries.map((i) => [cap(i), ''])],
    ['Effects', d.effects.map((e) => [e.name, pct(e.severity)])],
    ['Needs', d.needs.map((n) => [n.label, n.value])],
  ].filter(([, rows]) => rows.length);
}

const ESC = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' };
export const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ESC[c]);
/** Text for the pixel face: it draws "fi" and "fl" as one glyph, so a zero-width non-joiner keeps them apart. */
export const px = (s) => esc(s).replace(/f(?=[il])/g, 'f‌');
/** Lines under a label, a <small> each. */
export const smalls = (lines) => lines.map((l) => `<small>${esc(l)}</small>`).join('');

/** The clothing bar's tip, wherever the bar shows: its stats, from ClothingDto, each named with a muted line saying what
 *  it is. [title, lines], for tip on the game page or titleTip where there is no hover tip. */
export const clothingTip = (c) => [
  'Clothing',
  [
    `Warmth held: ${(c.pct * c.capacityF).toFixed(1)}°F of ${c.capacityF.toFixed(1)}°F`,
    'm:Heat the clothes have stored, from a fire or work, spent before the body cools.',
    `Insulation: ${c.clo} clo`,
    "m:How much the clothes slow the body's heat loss.",
  ],
];

/** A hover tip: title, then lines; a line may start g: for good, b: for bad or m: for muted. */
export const tip = (title, lines = []) => `data-tip="${esc([title, ...lines].join('|'))}"`;
/** The same tip as a native title, for a page without the hover tip: a line each, the marks dropped. */
export const titleTip = (title, lines = []) =>
  `title="${esc([title, ...lines.map((l) => l.replace(/^[gbm]:/, ''))].join('\n'))}"`;

/** A URL that names a seed or a scenario starts that game at once; any other opens
 *  the start screen. */
export const startsAtOnce = (params) => params.has('seed') || params.has('scenario');

/** The idle clock: with nothing under way, a game minute passes every IDLE_MS of real time. */
export const IDLE_MS = 1000;

/** ?idle=off keeps the clock still between presses, for the headless checks that compare minutes across runs. */
export const idleOn = (params) => params.get('idle') !== 'off';

/** Whether the clock runs on its own now: a living game with nothing under way, no fight, and the Save drawer shut.
 *  `held` is an interruption waiting on the player, who must act first, as after a Wait it stopped; `hidden` the tab. */
export const idles = ({ view, busy, loading, held, drawer, hidden, on }) =>
  on &&
  !!view &&
  view.outcome === 'surviving' &&
  !view.combat &&
  (!view.underway || view.underway.finished) &&
  !busy &&
  !loading &&
  !held &&
  !hidden &&
  drawer?.kind !== 'save';

/** A verb from one view in the next, where each view gives its verbs new ids: the one of the same kind, label and direction,
 *  in the same place among those alike; null once it is gone. */
export function sameVerb(before, verb, after) {
  const alike = (x) => x.kind === verb.kind && x.label === verb.label && x.dir === verb.dir;
  return after.filter(alike)[before.filter(alike).indexOf(verb)] ?? null;
}

/** The new-game screen's Advanced options, the world-generation choices: whether a settling pass runs first, for how
 *  many days and with how big a band. Off by default, since the pass takes minutes. */
export const WORLD_GEN = { settle: false, days: 3, people: 20, camp: 1, season: 'Summer' };

/** The most an Advanced number takes: days or people past it would only stall the page. */
export const WORLD_GEN_MAX = 999;

/** The most people who start at the player's camp: the Sim's GameStart.MostAtCamp. */
export const CAMP_MAX = 10;

/** The seasons a game opens in, Weather's Season by name, in the year's order. */
export const SEASONS = ['Winter', 'Spring', 'Summer', 'Fall'];

/** A number typed into an Advanced option: a whole number from min to max, or the fallback. */
export function worldGenNumber(raw, fallback, min = 1, max = WORLD_GEN_MAX) {
  const n = Math.floor(Number(raw));
  return Number.isFinite(n) && n >= min ? Math.min(n, max) : fallback;
}

/** The world-generation choices a URL names, ?camp=N and ?season=NAME, over the defaults: what ?seed= starts at once. */
export function worldGenFrom(params) {
  const gen = { ...WORLD_GEN };
  if (params.has('camp')) gen.camp = worldGenNumber(params.get('camp'), gen.camp, 0, CAMP_MAX);
  const season = SEASONS.find((s) => s.toLowerCase() === params.get('season')?.toLowerCase());
  if (season) gen.season = season;
  return gen;
}

/** The generation screen's lines for a settling pass's progress, and its bar's width. */
export const settlingProgress = (p) => ({
  day: `Day ${p.day} of ${p.days}`,
  marching: `${p.inValley} still marching`,
  crossed: `${p.crossed} crossed`,
  died: `${p.dead} died`,
  width: `${Math.round(Math.min(1, p.donePct) * 100)}%`,
});

/** The time a settling pass has left, from the rate measured over the share of it run since `ranMs` began counting.
 *  Nothing until an hour of the pass has run: the first slices say little of the rest. */
export function settleTimeLeft(donePct, days, ranMs) {
  if (donePct < 1 / (days * 24) || ranMs <= 0) return 'Measuring the time left';
  const left = (ranMs * (1 - donePct)) / donePct,
    minutes = Math.round(left / 60000),
    hours = Math.round(left / 3600000);
  if (left < 60000) return 'Under a minute left';
  if (minutes < 90) return `About ${minutes === 1 ? 'a minute' : `${minutes} minutes`} left`;
  return `About ${hours} hours left`;
}

/** What a key does while a popup covers the page. A receipt is news to read and go on from: Escape,
 * Space or Enter close it; a letter or an arrow closes it and goes on to do
 * what it does. Other keys and the end of the run leave it be. The question
 * before a new game closes only on Escape, as Keep playing: no key answers it the other way. */
export const veilKey = (kind, key) =>
  kind === 'confirm'
    ? key === 'Escape'
      ? 'close'
      : 'keep'
    : kind !== 'receipt'
      ? 'keep'
      : key === 'Escape' || key === ' ' || key === 'Enter'
        ? 'close'
        : key.length === 1 || isArrow(key)
          ? 'pass'
          : 'keep';

/** How long the player stands still after a walk before it is autosaved: steps in a row save once, after the last. */
export const WALK_SAVE_MS = 1500;

/** The longest walking goes unsaved while the player never stands still. */
export const WALK_SAVE_CAP_MS = 10_000;

/** Whether a walk that lands is saved now, not once the player stands still: the page may not come back from a hidden
 *  tab, and walking without a pause would put the save off for good. */
export const savesAtLanding = (hidden, unsavedMs) => hidden || unsavedMs >= WALK_SAVE_CAP_MS;

/** Whether the walk key pressed during a walk starts when this view lands it: only after a step that arrived, with the
 *  player alive, out of a fight and with nothing to read. An interrupted, refused or stopped walk is news, and drops it. */
export const chainsWalk = (v) =>
  v.outcome === 'surviving' &&
  !v.combat &&
  !v.receipt &&
  v.underway?.finished === true &&
  v.underway.kind === 'walk' &&
  v.underway.outcome === 'finished';

/** How long a verb's minutes play on screen, in ms, as the old game's Pacing paced them. */
export function paceMs(minutes, kind) {
  if (kind === 'walk') return Math.min(1200, Math.max(500, 500 + minutes * 30));
  return Math.min(30000, Math.max(1000, minutes * 300)) / (kind === 'sleep' ? 4 : 1);
}

const STEP = { north: [0, -1], east: [1, 0], south: [0, 1], west: [-1, 0] };
/** Where the walker is drawn, in cells, `k` of the way through playing one chunk of a walk on screen: from
 *  `doneFrom` minutes, where the chunk before left it, to the activity's `doneMinutes`, so it glides a frame at a time and
 *  the camera follows a steady target. The last chunk carries it onto `place`, the tile it reached; null leaves it
 *  where it is. */
export function walkerAt(underway, k, doneFrom, place) {
  if (underway?.kind !== 'walk' || !underway.dir || !underway.totalMinutes) return null;
  const [dx, dy] = STEP[underway.dir],
    from = doneFrom / underway.totalMinutes;
  let f;
  if (underway.finished) {
    if (place.x === underway.fromX && place.y === underway.fromY) return null;
    f = from + (1 - from) * k;
  } else f = Math.min(1, (doneFrom + (underway.doneMinutes - doneFrom) * k) / underway.totalMinutes);
  return { x: underway.fromX + dx * f, y: underway.fromY + dy * f };
}

/** How many minutes of a walk to show done `ms` after asking the game for the next chunk, before it answers: on from
 *  `doneFrom` at `rate` game minutes a ms, never past `upTo`, where the chunk asked for ends, so the walker keeps moving
 *  while the game works instead of standing still and then jumping. */
export const walkedSoFar = (doneFrom, upTo, rate, ms) => Math.min(upTo, doneFrom + rate * ms);

/** Where the map's camera looks, in cells. With no `view` it centres the player at `pos`; with the map's size
 *  in CSS px it moves off the player only as far as keeps the player's tile and `marginCells` around it clear of
 *  what covers the map, so opening a drawer leaves the map where it is unless the drawer would hide you.
 *  `coverPx` is how far in from the map's top, right and bottom edges the drawer and the status strip reach;
 *  `cellPx` is a cell's width. Where the uncovered part is too small for the margin, the player is centred in it. */
export function cameraTarget(pos, coverPx, cellPx, view = null, marginCells = 2) {
  const cx = pos.x + 0.5,
    cy = pos.y + 0.5,
    { top = 0, right = 0, bottom = 0, left = 0 } = coverPx;
  if (!view) return { x: cx + (right - left) / 2 / cellPx, y: cy + (bottom - top) / 2 / cellPx };
  const m = marginCells * cellPx;
  // How far in px the camera moves so the player, drawn at the middle less that, lies in [lo, hi].
  const shift = (mid, lo, hi) => (lo > hi ? mid - (lo + hi) / 2 : mid - Math.min(hi, Math.max(lo, mid)));
  const dx = shift(view.w / 2, left + m, view.w - right - m);
  const dy = shift(view.h / 2, top + m, view.h - bottom - m);
  return { x: cx + dx / cellPx, y: cy + dy / cellPx };
}

/** Where the camera means to look next, in cells, before `pan`, the player's own move of the map, is added: `lazyCamera` judged from where the
 *  map is drawn, `rest + pan`, so a tile clicked in the clear moves nothing. While the map is panned the player is let
 *  go and only the picked tile is kept clear, since a pan that put the player off screen was asked for. */
export function pannedCamera(rest, pan, picked, pos, coverPx, cellPx, view) {
  const panned = pan.x || pan.y,
    aim = { x: rest.x + pan.x, y: rest.y + pan.y };
  const next = lazyCamera(aim, [picked, panned ? null : pos].filter(Boolean), coverPx, cellPx, view);
  return next === aim ? rest : { x: next.x - pan.x, y: next.y - pan.y };
}

/** How much of a pan by `delta` cells the map takes, from `aim`, the cell in the middle of the view: up to the edge of the
 *  `land`, its size in cells, and not past where `lazyCamera` would bring the `picked` tile back. Each way is judged on its
 *  own, so a diagonal slides along a limit. */
export function panStep(aim, delta, picked, coverPx, cellPx, view, land) {
  const within = (at, by, size) => Math.min(Math.max(0, size - at), Math.max(Math.min(0, -at), by));
  const keepsPicked = (x, y) => {
    const to = { x: aim.x + x, y: aim.y + y },
      next = lazyCamera(to, picked ? [picked] : [], coverPx, cellPx, view);
    return Math.hypot(next.x - to.x, next.y - to.y) < 1e-6;
  };
  /** The most of `by` that `keeps` allows, to a fraction of a px. */
  const most = (by, keeps) => {
    if (keeps(by)) return by;
    let kept = 0,
      lost = by;
    for (let i = 0; i < 16; i++) {
      const middle = (kept + lost) / 2;
      if (keeps(middle)) kept = middle;
      else lost = middle;
    }
    return kept;
  };
  const x = most(within(aim.x, delta.x, land.w), (by) => keepsPicked(by, 0));
  return { x, y: most(within(aim.y, delta.y, land.h), (by) => keepsPicked(x, by)) };
}

/** Where the camera looks next, in cells: from `at`, where it looks now, moving only when one of `cells`, the picked tile
 *  then the player's, is partly off a `view` of CSS px or under one of `coverPx.rects`, the [left, top, right, bottom] px
 *  rects that cover the map, status strip included, and then into the clear part `coverPx`'s insets mark as far
 *  as leaves `marginCells` around each, so it settles in one move rather than nudging. It never moves back when a cover
 *  goes, so closing a drawer leaves the map where it is. Where the cells can't all be kept clear the first is; where
 *  there is too little room for the margin, the tile is centred in what is clear; and where what is clear could not
 *  show a tile with a cell of map either side, the camera stays put rather than push the player into a sliver.
 *  Where nothing needs moving it returns `at` itself. */
export function lazyCamera(at, cells, coverPx, cellPx, view, marginCells = 2) {
  // The camera positions on one axis that draw the cell centred at `p` at least `margin` px inside `lo`..`hi`.
  const span = (p, lo, hi, size, margin) => {
    const m = Math.min(margin, (hi - lo) / 2),
      mid = size / 2;
    return [p - (hi - m - mid) / cellPx, p - (lo + m - mid) / cellPx];
  };
  const both = (spans) => spans.reduce(([a, b], [c, d]) => [Math.max(a, c), Math.min(b, d)]);
  const { top = 0, right = 0, bottom = 0, left = 0, rects } = coverPx;
  // Each tile whole in view and under nothing, or inside the insets when no rects are given: the camera stays.
  const drawn = (t) => {
    const x = view.w / 2 + (t.x - at.x) * cellPx,
      y = view.h / 2 + (t.y - at.y) * cellPx;
    return [x, y, x + cellPx, y + cellPx];
  };
  const seen = ([l, t, r, b]) =>
    rects
      ? l >= 0 &&
        t >= 0 &&
        r <= view.w &&
        b <= view.h &&
        !rects.some(([L, T, R, B]) => l < R && r > L && t < B && b > T)
      : l >= left && t >= top && r <= view.w - right && b <= view.h - bottom;
  if (cells.every((c) => seen(drawn(c)))) return at;
  const axis = (c, key, lo, hi, size) => {
    if (hi - lo < 3 * cellPx) return c;
    const spans = cells.map((t) => span(t[key] + 0.5, lo, hi, size, marginCells * cellPx));
    let [a, b] = both(spans);
    if (a > b) [a, b] = spans[0];
    return Math.min(b, Math.max(a, c));
  };
  return { x: axis(at.x, 'x', left, view.w - right, view.w), y: axis(at.y, 'y', top, view.h - bottom, view.h) };
}

/** What covers a map at `map`, a getBoundingClientRect in CSS px, when a panel is at `panel`, with a strip
 *  `top` px deep along the map's top, as insets from each edge: the largest part of the map
 *  the panel leaves clear, above, left of, right of or below it, wherever the layout put it. */
export function clearOf(map, panel, top = 0) {
  const t = map.top + top,
    h = map.bottom - t,
    w = map.right - map.left;
  const none = { top, right: 0, bottom: 0, left: 0 };
  if (panel.right <= map.left || panel.left >= map.right || panel.bottom <= t || panel.top >= map.bottom) return none;
  const parts = [
    [w * (panel.top - t), { ...none, bottom: map.bottom - panel.top }],
    [h * (panel.left - map.left), { ...none, right: map.right - panel.left }],
    [h * (map.right - panel.right), { ...none, left: panel.right - map.left }],
    [w * (map.bottom - panel.bottom), { ...none, top: panel.bottom - map.top }],
  ];
  return parts.reduce((best, p) => (p[0] > best[0] ? p : best), [0, none])[1];
}

/** The fight grid's cell size and top-left corner in a `w` by `h` px canvas for a `size` m square: the largest whole-px
 *  cell that fits clear of `coverPx`'s insets with 16 px around, centred in what is left. */
export function gridFit(w, h, size, coverPx) {
  const { top = 0, right = 0, bottom = 0, left = 0 } = coverPx;
  const aw = w - right - left,
    ah = h - top - bottom;
  const cell = Math.max(6, Math.floor(Math.min((aw - 32) / size, (ah - 32) / size)));
  return { cell, ox: Math.round(left + (aw - cell * size) / 2), oy: Math.round(top + (ah - cell * size) / 2) };
}

/** The words of an Odds as one line under its buttons: the base, unless `base` is false,
 *  then each factor that moves it by a whole percent or more as shown, in lower case. */
export function oddsWhy(o, { base = true } = {}) {
  const terms = o.terms
    .filter((t) => Math.round(t.deltaPct * 100) !== 0)
    .map((t) => `${t.factor.toLowerCase()} ${signed(Math.round(t.deltaPct * 100), '%')}`);
  return base ? [`${o.base.toLowerCase()} ${Math.round(o.basePct * 100)}%`, ...terms] : terms;
}

/** A sleep's forecast for the length chosen, as one line; null for a verb that has none. */
export function sleepForecast(coreF, vb, mins) {
  const i = vb.coreAfterDurationsF ? vb.durations.indexOf(mins) : -1;
  return i < 0 ? null : `Core ${coreF.toFixed(1)} → ${vb.coreAfterDurationsF[i].toFixed(1)}°F (est.)`;
}

/** Where a trip card goes in CSS px in the map, kept 8 px inside it, as { left, top, side }: next to its
 *  tile on the `prefer`red side, away from the player, or else the other, centred on
 *  the tile; failing those, along the map's top or bottom edge; failing those, beside the tile. The first
 *  that fits and covers neither `me`, the player's tile, nor its own wins; if none, the first that fits.
 *  `area.top` is the status strip's bottom, where the map stops being covered. */
export function cardPlace(tile, card, area, prefer, me = null) {
  const lo = area.top + 8,
    hi = area.h - 8 - card.h,
    clampX = (x) => Math.max(8, Math.min(area.w - card.w - 8, x)),
    clampY = (y) => Math.max(lo, Math.min(hi, y));
  const cx = clampX(tile.x + tile.size / 2 - card.w / 2),
    cy = clampY(tile.y + tile.size / 2 - card.h / 2);
  const vertical = { below: [cx, tile.y + tile.size + 8], above: [cx, tile.y - 8 - card.h] };
  const order = prefer === 'above' ? ['above', 'below'] : ['below', 'above'];
  const spots = [
    ...order.map((s) => [s, ...vertical[s]]),
    ['top', cx, lo],
    ['bottom', cx, hi],
    ['right', tile.x + tile.size + 8, cy],
    ['left', tile.x - 8 - card.w, cy],
  ];
  const fits = ([, x, y]) => x >= 8 && x + card.w <= area.w - 8 && y >= lo && y <= hi;
  const over = ([, x, y], t) => t && x < t.x + t.size && x + card.w > t.x && y < t.y + t.size && y + card.h > t.y;
  const [side, left, top] =
    spots.find((s) => fits(s) && !over(s, me) && !over(s, tile)) ?? spots.find(fits) ?? spots[0];
  return { left: Math.round(left), top: Math.round(top), side };
}

/** Sets an element's contents to `html`, keeping every node that is already as wanted. A paced verb re-renders
 *  the panels many times a second; rebuilding them with innerHTML made new <img>s each time, which some browsers
 *  show blank until decoded again, so the icons flickered. An unchanged string costs nothing. Returns whether it changed. */
export function setHtml(el, html) {
  if (el.__html === html) return false;
  el.__html = html;
  const t = document.createElement('template');
  t.innerHTML = html;
  morphChildren(el, t.content);
  return true;
}

function morphChildren(to, from) {
  const want = [...from.childNodes];
  for (let i = 0; i < want.length; i++) {
    const have = to.childNodes[i],
      w = want[i];
    if (!have) to.appendChild(w);
    else if (have.nodeType !== w.nodeType || have.nodeName !== w.nodeName) to.replaceChild(w, have);
    else if (have.nodeType === Node.ELEMENT_NODE) morphElement(have, w);
    else if (have.nodeValue !== w.nodeValue) have.nodeValue = w.nodeValue;
  }
  while (to.childNodes.length > want.length) to.lastChild.remove();
}

function morphElement(have, w) {
  for (const a of [...have.attributes]) if (!w.hasAttribute(a.name)) have.removeAttribute(a.name);
  for (const a of w.attributes) if (have.getAttribute(a.name) !== a.value) have.setAttribute(a.name, a.value);
  morphChildren(have, w);
}

/** The felt-air number in the top strip: a button, no hover tip, whose tap opens feelsShares. */
export const feltButton = (
  f,
) => `<button class="feels-btn" data-open="feels" aria-label="Feels like ${deg(f.totalF)}: why">
  ${img('ui/temperature')}<span class="num" style="color:${f.totalF < 20 ? 'var(--frost)' : 'var(--bone)'}">${deg(f.totalF)}</span><span class="muted">feels like</span></button>`;

const SHARE_ICON = {
  Air: 'ui/temperature',
  Place: 'ui/location',
  Wind: 'ui/wind',
  Sun: 'ui/sun',
  Rain: 'ui/water',
  Snow: 'ui/water',
  Shelter: 'ui/shelter',
  Fire: 'ui/fire',
  Torch: 'ui/torch',
  Bedding: 'ui/energy',
};
/** The shares in whole degrees: the air as it reads, then the rest rounded by largest remainder to make up the
 *  shown felt temperature. */
const roundShares = (f) => {
  const [air, ...rest] = f.terms;
  const floors = rest.map((t) => Math.floor(t.deltaF));
  let extra = Math.round(f.totalF) - Math.round(air.deltaF) - floors.reduce((x, y) => x + y, 0);
  const byRemainder = rest
    .map((_t, i) => i)
    .sort((x, y) => rest[y].deltaF - floors[y] - (rest[x].deltaF - floors[x]) || x - y);
  for (const i of byRemainder) if (extra-- > 0) floors[i]++;
  return [Math.round(air.deltaF), ...floors];
};
/** The felt air's shares as rows: the sky's air as it is, then each share signed, green where it warms and
 *  red where it cools, as the old hover tip coloured them. */
export const feelsShares = (f) =>
  roundShares(f)
    .map((n, i) => [f.terms[i], n])
    .map(
      (
        [t, n],
        i,
      ) => `<div class="kv ${i === 0 ? '' : t.deltaF > 0 ? 'plus' : 'minus'}">${img(SHARE_ICON[t.name])}<span>${esc(t.name)}</span>
  <span class="v">${i === 0 ? `${n}°F` : signed(n, '°')}</span></div>`,
    )
    .join('');

/** A second press this soon after the first, at the same point or of the same key, is the same press doubled: a double
 *  click, a double tap, a bounced key. */
export const DOUBLE_MS = 400,
  DOUBLE_PX = 24;
/** Whether each press counts, in the order they come: `{ at, x, y }` for a click or tap, `{ at, key }` for a key, `at`
 *  in ms. A press that doubles the last one that counted does not count, so pressing twice does what pressing once
 *  does: the second never undoes the first, nor presses what the first brought up under the same point. A walk key
 *  always counts: each tap of one is a step, and two quick taps walk two. So does an arrow, which pans only while it is held. */
export function pressGate() {
  let last = null;
  return (p) => {
    if (p.key != null && (walkDir(p.key) || isArrow(p.key))) return true;
    const doubled =
      last &&
      p.at - last.at < DOUBLE_MS &&
      (p.key != null ? p.key === last.key : last.key == null && Math.hypot(p.x - last.x, p.y - last.y) <= DOUBLE_PX);
    if (!doubled) last = p;
    return !doubled;
  };
}

/** The drawer a tap on a plain data-open leaves open: that one, or none when it was already open. */
export const drawerAfter = (drawer, open) => (drawer?.kind === open ? null : { kind: open });

/** A location feature's slot in the dock. A person and an animal are both `agent`: the animal is the one to hunt. */
export const featureSlot = (t) => (t.kind === 'agent' && !t.menu.some((x) => x.kind === 'hunt') ? 'person' : t.kind);

/** The dock's order by slot. `tile` is this tile's work: every slot not named here. */
const DOCK_ORDER = ['fire', 'camp', 'wait', 'sleep', 'tile', 'make', 'person'];
const dockRank = ({ slot }) => DOCK_ORDER.indexOf(DOCK_ORDER.includes(slot) ? slot : 'tile');
export const dockOrder = (entries) => entries.toSorted((a, b) => dockRank(a) - dockRank(b));

/** A stack's icon: its own when the view's `resource` has one, else that of its category, the view's `kind`. */
const OWN_ICON = {
  Hide: 'ui/hide',
  ScrapedHide: 'ui/hide',
  CuredHide: 'ui/hide',
  MammothHide: 'ui/hide',
  Bone: 'ui/bone',
  Charcoal: 'ui/charcoal',
};
export const stackIcon = (category, resource) =>
  OWN_ICON[resource] ??
  { fuel: 'ui/sticks', tinder: 'ui/tinder', food: 'ui/food', water: 'ui/water', medicine: 'ui/medicine' }[category] ??
  'ui/materials';

/** A TileSheetDto as the drawer shows it, following documentation/ui-rules.md: each group under its heading, a
 *  closed group as an expander; each entry a row on a band striped in turn, its own facts beneath it on the same band;
 *  one fact to a line with its icon. now: the view's minute, for how long ago a fact was so; pileOpen: whether the player has
 *  opened a pile to its goods, as sheetEntryHtml shows it. */
export function sheetHtml(sheet, now, { pileOpen = false } = {}) {
  const body = (g) =>
    g.entries.length
      ? `<div class="ses">${g.entries.map((e) => sheetEntryHtml(e, now, pileOpen)).join('')}</div>`
      : '<p class="note">Nothing noted.</p>';
  const head = (g) => `<span class="label">${esc(g.title)}</span>`;
  const group = (g) =>
    g.open
      ? `<div class="sec sheet-g"><div class="sec-h">${head(g)}</div>${body(g)}</div>`
      : `<details class="sec sheet-g"><summary class="sec-h">${head(g)}</summary>${body(g)}</details>`;
  const stale =
    sheet.seenMinute != null
      ? `<p class="stale">As you last saw it</p><p class="note">Seen ${ago(now - sheet.seenMinute)}</p>`
      : '';
  return `${stale}<div class="sheet">${sheet.groups.map(group).join('')}</div>`;
}

/** A SheetEntryDto on its band: its fact, its lines beneath, a person's opinion of the player. A pile, an entry with parts, is a
 *  disclosure: its row opens it; shut, it shows each part's total; open, each part with its goods beneath it. */
export function sheetEntryHtml(e, now, open = false) {
  const line = (f, cls) => factLine(f, cls, now);
  if (e.parts)
    return `<div class="se pile"><button class="pile-h" data-pile aria-expanded="${open}">${line(e.fact, 'sf')}${sym('chevron_right', 'tile-chev')}</button>${e.parts
      .map((p) => line(p.fact, 'sf sub') + (open ? p.lines.map((l) => line(l, 'sf sub part')).join('') : ''))
      .join('')}</div>`;
  return `<div class="se">${line(e.fact, 'sf')}${e.lines.map((l) => line(l, 'sf sub')).join('')}${e.opinion ? opinionHtml(e.opinion, now) : ''}</div>`;
}

/** A sheet's fact as a line: its icon, label, and value, then how long ago it was so. */
const factLine = (f, cls, now) =>
  `<div class="${cls}">${img(f.icon)}<span class="k">${esc(f.label)}</span><span class="v">${esc(f.value ?? '')}${f.minute != null ? `<span class="when">${ago(now - f.minute)}</span>` : ''}</span></div>`;

/** A person's OpinionDto as the sheet's lines: the number, a bar from the middle, then what moved it, the latest first. */
export const opinionHtml = (o, now) =>
  `${factLine({ icon: 'ui/opinion', label: 'Opinion of you', value: opinionWord(o.value) }, 'sf sub', now)}${opinionBar(o.value)}${o.causes.map((c) => factLine(c, 'sf sub', now)).join('')}`;

/** OpinionDto.value as a signed number to two places: "+0.42", "−0.30", "0.00". */
export const opinionWord = (v) => `${v > 0 ? '+' : v < 0 ? '−' : ''}${Math.abs(v).toFixed(2)}`;
/** The opinion as a bar from its middle: right and green for a good one, left and red for a bad one. */
export const opinionBar = (v) => {
  const w = Math.abs(v) * 50;
  return `<div class="opbar ${v < 0 ? 'minus' : 'plus'}"><i style="left:${v < 0 ? 50 - w : 50}%;width:${w}%"></i></div>`;
};

/** A remembered fire as the map draws it: lit, embers, or a cold pit. */
export const fireIcon = (phase) => (phase === 'Cold' ? 'fire_pit_cold' : phase === 'Embers' ? 'embers' : 'fire');
/** Each view.map.places flag and its icon, on the map and in the place's lines. A station is drawn with its own
 *  stationIcon, what waits or is worked there. */
export const MARK_ICON = {
  shelter: 'shelter',
  rack: 'curing',
  den: 'danger',
  discovery: 'ui/inspect',
  pile: 'loot',
  cache: 'cache',
  bedding: 'bed',
  snare: 'trap',
  body: 'body',
  bones: 'bones',
  grave: 'ui/burial',
  carcass: 'carcass',
};

/** The icons a view.map.places entry is drawn with, in the map's corner scheme: shelter, rack and
 *  station top left; den and discovery top right; pile, cache, bedding and snare bottom left; fire, body, bones, grave and carcass bottom right.
 *  Those sharing a corner step in toward the middle; a corner with more than its room shrinks, never reaching the
 *  other corner of its row. Out of sight, when `vis` is false, they are dimmed, as last seen. Each: { name, x, y, size, alpha },
 *  x and y within the cell. */
export function placeIcons(p, { cell = 48, sp = 32, vis = true } = {}) {
  const dim = (a) => (vis ? 1 : a),
    pad = 4;
  const mark = (key, k, alpha) => p[key] && [key === 'station' ? p.stationIcon : MARK_ICON[key], k, alpha];
  const rows = [
    [
      [
        mark('shelter', 0.8, dim(0.6)),
        mark('rack', 0.5, dim(0.6)),
        mark('station', 0.5, p.station === 'ready' ? 1 : 0.4),
      ],
      [mark('den', 0.5, dim(0.7)), mark('discovery', 0.5, dim(0.6))],
    ],
    [
      [
        mark('pile', 0.5, dim(0.6)),
        mark('cache', 0.5, dim(0.6)),
        mark('bedding', 0.5, dim(0.6)),
        mark('snare', 0.5, dim(0.6)),
      ],
      [
        p.fire && [fireIcon(p.fire), 0.75, dim(0.55)],
        mark('body', 0.5, dim(0.6)),
        mark('bones', 0.5, dim(0.6)),
        mark('grave', 0.5, dim(0.6)),
        mark('carcass', 0.6, dim(0.6)),
      ],
    ],
  ];
  const out = [];
  rows.forEach(([left, right], bottom) => {
    const l = left.filter(Boolean),
      r = right.filter(Boolean),
      across = cell - 2 * pad;
    const lay = (icons, fromRight, room) => {
      const fit = Math.min(1, room / icons.reduce((a, [, k]) => a + k * sp, 0));
      let x = fromRight ? cell - pad : pad;
      for (const [name, k, alpha] of icons) {
        const size = k * sp * fit;
        if (fromRight) x -= size;
        out.push({ name, x: Math.round(x), y: Math.round(bottom ? cell - pad - size : pad), size, alpha });
        if (!fromRight) x += size;
      }
    };
    if (l.length) lay(l, false, r.length ? across / 2 : across);
    if (r.length) lay(r, true, l.length ? across / 2 : across);
  });
  return out;
}
