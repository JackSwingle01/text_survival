// The page. It knows client.js's host calls and the plain-data view they return; every action
// it offers is a verb id from that view, posted back as is. It decides nothing about the game.
//
// Information hierarchy as documentation/rebuild/2026-11-20-ui-design.md sets it: always on are the clock, daylight,
// feels-like, the vitals and the place; alerts only past a line; everything else is in the drawer, at the
// decision it affects or one key away.
import { createClient } from './client.js';
import { createMap } from './map.js';
import { createGrid } from './combat.js';
import { putSave, getSave, putAutosave, clearAutosave, savesNewestFirst, download, upload } from './saves.js';
import { logOptions, withLog, browserStore, playerId, playLogOff, setPlayLogOff, collectorUrl } from './playtest.js';
import { createFireFx, heatK, fireRGB, FIRE_GRADIENT, fuelSize } from './fire-fx.js';
import { isMuted, setMuted, unlock, fadeWorld } from './sound.js';
import { cue, play, cueForVerb, drawerCue, pressCue, isWeighed, kgMoved, hearFinds } from './cues.js';
import { createAmbience, ambienceOf } from './ambience.js';
import { createBodySound, createListener, SILENCE } from './body-sound.js';
import { deathAt, deathEndsMs } from './death.js';
import { drawScrolled, pickOf, tileMenuBody, tileMenuChips } from './tile-menu.js';
import { heldArrows, isArrow, isSaveKey, keepsKeys, walkDir } from './keys.js';
import {
  walkerAt,
  walkedSoFar,
  startsAtOnce,
  idles,
  idleOn,
  IDLE_MS,
  sameVerb,
  featureSlot,
  dockOrder,
  WORLD_GEN_MAX,
  CAMP_MAX,
  SEASONS,
  worldGenNumber,
  worldGenFrom,
  settlingProgress,
  settleTimeLeft,
  img,
  sym,
  skySymbol,
  frontSymbol,
  src,
  clock,
  dur,
  ago,
  pct,
  deg,
  signed,
  cap,
  esc,
  px,
  tip,
  clothingTip,
  veilKey,
  deathFacts,
  lastHurt,
  isFreshHurt,
  hurtNews,
  paceMs,
  oddsWhy,
  cardPlace,
  setHtml,
  feltButton,
  feelsShares,
  drawerAfter,
  clearOf,
  stackIcon,
  sleepForecast,
  KIND_ICON,
  pressGate,
  WALK_SAVE_MS,
  savesAtLanding,
  chainsWalk,
  vitalLevel,
  vitalPctLine,
  injuryClass,
  effectTrend,
  trendValues,
} from './util.js';

const $ = (id) => document.getElementById(id);
const params = new URLSearchParams(location.search);
// playtest.js's play log wraps the client, so every call is recorded: with ?log as the playtest log, its
// chip on the map; otherwise posting to the build's collector, unless the player has turned it off.
const logging = logOptions(params);
const store = browserStore();
const build = () =>
  fetch('build.txt', { cache: 'no-store' })
    .then((r) => (r.ok ? r.text() : 'unknown'))
    .then((s) => s.trim());
const collector = logging || playLogOff(store) ? Promise.resolve(null) : collectorUrl().catch(() => null);
const { client, log } =
  logging || !playLogOff(store)
    ? withLog(createClient(), {
        endpoint: logging ? logging.endpoint : collector,
        build: build(),
        player: playerId(store),
        snapshots: Boolean(logging),
        store,
      })
    : { client: createClient(), log: null };
/** The log as the playtest chip shows it, with ?log only. */
const playtest = logging ? log : null;

const S = {
  view: null,
  drawer: null, // { kind: 'here'|'feature'|'fire'|'camp'|'place'|'make'|'body'|'pack'|'log'|'save'|'underway'|'forage'|'time', ... }; fire is the fire popup, feature a dock button's menu
  trip: null, // the direction of the trip card open on the map, or null
  forage: { focus: 'anything', mins: 30 }, // the forage screen's choices: the focus, where anything is General, and how long
  mins: {}, // by verb kind, how long the 'time' drawer has chosen
  sample: null, // the vitals as last read, and when: what the trends are measured from
  trend: {}, // by vital, its change an hour over the last stretch of time that passed
  busy: false,
  stop: false,
  drawPos: { x: 0, y: 0 },
  walking: false,
  displayMinute: null, // the clock as shown while time is being played out
  selected: null,
  pileOpen: false, // whether the player has opened a pile in a tile's menu to its goods: open on every tile until they shut it
  dockStop: 0, // which place the phone's verb grid is scrolled to
  makeSel: null, // the entry selected in the make drawer: a recipe, or a repair's recipe:target
  openItem: null, // the pack row opened: its facts and its verbs
  improveWith: 0, // the material the camp drawer's improve buttons use, by its place in their choices
  strikes: [], // this fire's strikes: true caught, false failed
  strikeMs: 20000, // how long a strike's bar takes to fill on the page; the sim's strike is one minute either way
  held: null, // while a strike's bar runs, the view that answers it: shown only when the bar ends, so nothing tells first
  lastLog: 0,
  run: null, // what is under way, which Esc stops: { label, startMinute, total }
  pressed: null, // the verb under way, { kind, label }
  notes: [], // what the page said in its own words, newest last, for the narrative pane
  hurt: null, // hurtNews's marks: the latest injury the Body tab has shown and the latest flashed; null until a run's first view
  dying: null, // { from, timers }: a death being played, from the performance.now() the page first saw it
  idle: null, // the idle clock's minute in flight, idleTick's, which a press waits out before it starts
  pressing: false, // a press is waiting out that minute: another press meanwhile is the same press
  idleHeld: false, // an interruption came while idling: the clock waits for the player's next action, as a Wait does
  loading: true, // a game is being started or loaded: the clock waits for it
  starting: false, // New game was pressed and its world is being made: another New game meanwhile is dropped
  savedMinute: null, // the minute of the last autosave: idling saves once an hour of game time, not each minute
  nextWalk: null, // the direction of the walk key last pressed during a walk, which starts when the walk lands; any other action clears it
};
// Every layout behaves alike, as ui-rules.md's "A panel holds the page" says: a menu, sheet or what is under way is the drawer, which dims the
// page and takes all input until it is put away; only where it sits depends on the room, in style.css.
window.ui = { S, ready: null, client, log }; // for tools/shots.mjs's headless checks

// Audio starts on the first press; every button press ticks unless cues.js gives the press a sound of its own.
const ambience = createAmbience();
/** The world as heard: while a death plays, it goes on under the fade until the facts show. */
const dyingMsNow = () => (S.dying ? performance.now() - S.dying.from : null);
const hear = () => {
  const dyingMs = dyingMsNow(),
    heard = S.view?.outcome === 'surviving' || (dyingMs != null && !deathAt(dyingMs).facts);
  ambience.update(
    heard ? ambienceOf(S.view, { walking: S.walking && dyingMs == null, firePopup: S.drawer?.kind === 'fire' }) : null,
  );
};
// A press that doubles the last goes no further, ahead of every other listener: a click's second half, a
// tap's, a bounced key. A held key's repeats pass as they come, and so does what is typed in a field.
const counts = pressGate();
const drop = (e) => {
  e.stopImmediatePropagation();
  e.preventDefault();
};
window.addEventListener(
  'click',
  (e) => {
    if (!counts({ at: e.timeStamp, x: e.clientX, y: e.clientY })) drop(e);
  },
  { capture: true },
);
window.addEventListener(
  'keydown',
  (e) => {
    if (!e.repeat && !keepsKeys(e.target, e.key) && !counts({ at: e.timeStamp, key: e.key })) drop(e);
  },
  { capture: true },
);
for (const type of ['pointerdown', 'keydown']) document.addEventListener(type, unlock, { capture: true });
document.addEventListener(
  'pointerdown',
  () => {
    S.nextWalk = null;
  },
  { capture: true },
);
document.addEventListener(
  'click',
  (e) => {
    if (e.target.closest('button,[data-verb],[data-open],[data-act]')) cue('tick');
  },
  { capture: true },
);

// ---------------------------------------------------------------- verbs, read off the view

const allVerbs = (v) => [...v.locationFeatures.flatMap((t) => t.menu), ...v.walk, ...v.tile, ...v.packVerbs, ...v.make];
const byId = (id) => allVerbs(S.view).find((x) => x.id === id) ?? S.view.combat?.actions.find((x) => x.id === id);
const fireFeature = (v) => v.locationFeatures.find((t) => t.kind === 'fire');
const CAMP_KINDS = new Set(['shelter', 'rack', 'cache']),
  BODY_KINDS = new Set(['wash']);
/** The camp's location features beside the fire, each a section of the camp drawer. */
/** A location feature as a menu drawer holds on to it: its place in the list shifts as things come and go. */
const featureKey = (t) => `${t.kind}|${t.name}`;
const campFeatures = (v) => v.locationFeatures.filter((t) => CAMP_KINDS.has(t.kind) && t.menu.length);
/** The verb that lights a fire here: the tile's "Start a fire", or the cold pit's own "Light the fire". */
/** A fire that is burning or has embers to feed: it is tended, not started. */
const fireLit = (v) => !!v.fire?.burning || v.fire?.phase === 'Embers';
const lightVerb = (v) => v.tile.find((x) => x.kind === 'fire') ?? fireFeature(v)?.menu.find((x) => x.kind === 'fire');
/** The fire's fuel verbs, in the popup's order: what its keys 1 to 9 put on. */
const fuelVerbs = (v) => fireFeature(v)?.menu.filter((x) => x.kind === 'fuel') ?? [];
const walkVerb = (v, dir) => v.walk.find((w) => w.dir === dir);
const DIRS = { north: [0, -1], east: [1, 0], south: [0, 1], west: [-1, 0] };
const dirTo = (from, to) => Object.keys(DIRS).find((d) => from.x + DIRS[d][0] === to.x && from.y + DIRS[d][1] === to.y);

/** A location feature's icon, by its LocationFeatureKind. */
const FEATURE_ICON = {
  agent: 'ui/person',
  body: 'body',
  carcass: 'carcass',
  pool: 'ui/water',
  pile: 'ui/materials',
  fire: 'fire',
  shelter: 'shelter',
  track: 'ui/tracks',
  trodden: 'ui/tracks',
  rack: 'curing',
  cache: 'cache',
  bedding: 'bed',
  snare: 'ui/target',
};
/** A thing on the tile's own picture: a person's or animal's portrait where the host sends one, else its kind's. */
const featureIcon = (t) => t.icon ?? FEATURE_ICON[t.kind] ?? 'ui/inspect';
const verbIcon = (vb) => vb.icon ?? (vb.label.startsWith('Chop') ? 'forest' : (KIND_ICON[vb.kind] ?? 'ui/inspect'));
/** What a verb costs in time, in words. */
/** A verb's choice of lengths, shortest to longest, as briefly as a dock tile needs: "15m–1h", "1h–8h 30m". */
const shortDur = (m) => (m < 60 ? `${m}m` : `${Math.floor(m / 60)}h${m % 60 ? ` ${m % 60}m` : ''}`);
const durRange = (mins) => `${shortDur(Math.min(...mins))}–${shortDur(Math.max(...mins))}`;
const verbTime = (vb) =>
  vb.trip ? `${vb.trip.totalMinutes} min` : vb.minutes == null ? 'until done' : dur(vb.minutes);

// ---------------------------------------------------------------- running a verb: paced chunks

const logKey = (l) => `${l.minute}|${l.text}`;
const frameP = () =>
  new Promise((r) => {
    const done = () => {
      cancelAnimationFrame(frame);
      document.removeEventListener('visibilitychange', put);
      r();
    };
    // A hidden tab draws no frames: a walk goes on by the clock, so that it lands and is saved. Anything else waits for the tab.
    const put = () => {
      if (document.hidden && S.walking) setTimeout(done);
    };
    const frame = requestAnimationFrame(done);
    document.addEventListener('visibilitychange', put);
    put();
  });

/** Plays the clock from one minute to another over ms, a frame at a time, and the map's light and the top strip follow it. */
async function playClock(from, to, ms, underway, doneFrom) {
  const t0 = performance.now();
  for (;;) {
    const k = ms <= 0 ? 1 : Math.min(1, (performance.now() - t0) / ms);
    S.displayMinute = from + (to - from) * k;
    const at = underway && walkerAt(underway, k, doneFrom, S.view.place);
    if (at) S.drawPos = at;
    renderTop();
    if (S.drawer?.kind === 'underway') {
      renderDrawer();
      markPressed();
    } // the bar moves with the clock, even for a verb one chunk long
    if (k >= 1) break;
    await frameP();
  }
}

/** Starts a verb and runs it to its end in paced chunks, so the clock is seen to move. `taken` is a view whose activity under way the
 *  host handed over with no press, the body's own sleep come while idling: it runs as the verb would. */
async function run(id, extra = {}, taken = null) {
  if (S.busy || (S.pressing && !taken) || !S.view || S.loading) return;
  let verb = taken ? { id: null, kind: taken.underway.kind, label: taken.underway.label } : byId(id);
  if (!verb) throw new Error(`No verb ${id} in this view`);
  if (S.idle) {
    // The idle clock's minute is in flight, for milliseconds: the press waits it out, then finds its verb in the view it left.
    const was = S.view,
      label = verb.label;
    S.pressing = true; // a second press meanwhile is the same press
    try {
      await S.idle;
    } finally {
      S.pressing = false;
    }
    // Gone with that minute, to a fight, a death or the body's sleep, which the idle clock now runs: nothing to start.
    if (S.busy || S.view.outcome !== 'surviving' || S.view.underway?.finished === false) return render();
    if (S.view !== was) verb = sameVerb(allVerbs(was), verb, allVerbs(S.view));
    if (!verb) {
      toast('ui/blocked', `${label}: no longer here`);
      return render();
    }
    id = verb.id;
  }
  S.idleHeld = false; // the player has acted: the clock runs again once this ends
  S.nextWalk = null; // this press is under way: a walk key pressed before it does not follow it
  // A take or put ticks at the press and thuds by its weight when it lands.
  const own = cueForVerb(verb, { firePopup: S.drawer?.kind === 'fire' }),
    packBefore = S.view.pack;
  if (!taken) cue(pressCue(own));
  if (verb.refused) {
    toast('ui/blocked', cap(verb.refused));
    shake(id);
    if (S.drawer?.kind === 'fire') fireFx().refuse();
    return;
  }
  S.trip = null;
  if (verb.kind === 'walk') {
    // a tile still picked would draw the camera back off the walker once the walk lands
    S.selected = null;
    if (S.drawer?.kind === 'place') S.drawer = null;
    arrows.clear(); // the camera is the walker's now: one held on would pull it away between steps
  }
  // A strike from the fire popup plays its bar from the click: the sim's minute answers at once, and the
  // bar runs on to where that answer lands it.
  const strikeShow = verb.kind === 'fire' && S.drawer?.kind === 'fire' && S.strikeMs > 0;
  const shown = strikeShow ? fireFx().strike(S.strikeMs) : null;
  if (strikeShow) {
    S.drawer.striking = true;
    S.drawer.result = null;
    S.held = S.view;
  }
  S.busy = true;
  S.stop = false;
  S.pressed = { kind: verb.kind, label: verb.label };
  if (S.drawer?.kind === 'underway') S.drawer = null; // the last activity's result gives way to this one
  if (S.drawer?.kind === 'forage')
    Object.assign(S.drawer, { done: null, startMinute: S.view.minute, logFrom: new Set(S.view.log.map(logKey)) });
  const logFrom = new Set(S.view.log.map(logKey)); // the lines already shown: the rest are this activity's
  const startMinute = S.view.minute;
  let over = false, // the activity has ended and been shown: the page may already be running the next by the time this one's save is written
    next = null; // the walk that the key pressed during this one starts, once it has landed
  try {
    let v = taken ?? (await client.act({ verb: id, ...extra }));
    if (!taken) apply(v);
    if (!v.underway.finished) {
      const total = v.underway.totalMinutes ?? verb.trip?.totalMinutes ?? verb.minutes ?? 60; // a crossing has no total of its own until it starts
      const quiet = v.underway.kind === 'walk' || v.underway.kind === 'fight' || total <= 2;
      if (!quiet) S.run = { label: v.underway.label ?? verb.label, startMinute, total };
      // What is under way is a drawer of its own, with Stop and then what came of it, in place of the menu it came from. The forage
      // drawer and the fire popup show their own work.
      if (!quiet && S.drawer?.kind !== 'forage' && S.drawer?.kind !== 'fire')
        openDrawer({ kind: 'underway', verbId: id, verbKind: verb.kind, label: verb.label, startMinute, logFrom });
      const rateOf = (minutes, kind) => minutes / paceMs(minutes, kind);
      let rate = rateOf(total, v.underway.kind),
        pacing = v.underway.label;
      S.walking = v.underway.kind === 'walk';
      hear();
      let walked = 0; // the walk's minutes the walker has been drawn through: it sets off from its tile, wherever the game has got to
      while (!v.underway.finished) {
        // The host may hand over an activity the player did not choose: it is paced as its own,
        // and only the host says when nothing is under way, so a stop it does not end runs on.
        if (v.underway.label !== pacing) {
          rate = rateOf(v.underway.totalMinutes ?? 60, v.underway.kind);
          pacing = v.underway.label;
          S.walking = v.underway.kind === 'walk';
          S.pressed = null;
          hear();
          if (S.run)
            S.run = {
              label: v.underway.label,
              startMinute: S.displayMinute ?? v.minute,
              total: v.underway.totalMinutes ?? 60,
            };
        }
        if (S.stop) {
          S.stop = false;
          v = await client.act({ stop: true });
          apply(v);
          continue;
        }
        const before = S.displayMinute ?? v.minute,
          chunk = Math.max(1, Math.round(rate * 70)),
          doneFrom = v.underway.doneMinutes;
        const t0 = performance.now(),
          asked = client.act({ advance: chunk });
        if (v.underway.kind !== 'walk') walked = doneFrom;
        else {
          // the walker goes on while the game works out the chunk, then eases onto where it got to
          let answered = false;
          asked.then(
            () => {
              answered = true;
            },
            () => {
              answered = true;
            },
          );
          const underway = v.underway,
            from = walked,
            upTo = Math.min(doneFrom + chunk, underway.totalMinutes ?? doneFrom);
          while (!answered) {
            walked = walkedSoFar(from, upTo, rate, performance.now() - t0);
            S.drawPos = walkerAt({ ...underway, doneMinutes: walked }, 1, walked, S.view.place) ?? S.drawPos;
            await frameP();
          }
        }
        const underwayBefore = v.underway;
        v = await asked;
        // The chunk shows as it comes, each thing heard as it lands; its minutes then play out as its animation.
        S.displayMinute = before;
        apply(v);
        hearFinds(underwayBefore, v.underway);
        if (
          verb.kind === 'fuel' &&
          v.underway.finished &&
          v.underway.outcome !== 'refused' &&
          S.drawer?.kind === 'fire'
        )
          fireFx().feed(fuelSize(verb.resource));
        const left = (v.minute - before) / rate - (performance.now() - t0);
        await playClock(before, v.minute, S.walking ? Math.max(left, 80) : left, v.underway, walked); // a walker behind the game catches up over a few frames
        walked = v.underway.doneMinutes;
      }
    }
    S.walking = false;
    S.displayMinute = null;
    if (strikeShow) {
      fireFx().resolve(!!v.fire?.burning);
      await shown;
      S.held = null;
      apply(v);
    }
    if (S.drawer?.kind === 'fire') S.drawer.striking = false;
    jobOver();
    over = true;
    if (isWeighed(own)) {
      const kg = kgMoved(packBefore, v);
      if (kg != null) play(own, kg);
    }
    finishUnderway(verb, v, startMinute, logFrom);
    if (verb.kind === 'walk') {
      // Steps in a row save once, when the player stands still: a save each step held up the next behind it in the worker.
      const dir = S.nextWalk;
      S.nextWalk = null;
      next = dir && !document.hidden && chainsWalk(v) && $('veil').hidden ? walkVerb(v, dir) : null;
      walkUnsavedAt ??= performance.now();
      if (savesAtLanding(document.hidden, performance.now() - walkUnsavedAt)) autosave(v, true);
      else saveWhenStill();
    } else await autosave(v);
  } catch (e) {
    console.error(e);
    toast('ui/warning', String(e.message ?? e));
  } finally {
    // Only an activity cut short by an error is still to end here: the rest rendered their end in finishUnderway.
    if (!over) {
      if (strikeShow && fireFx().striking) {
        fireFx().resolve(false);
        fireFx().skip();
      }
      if (strikeShow && S.held) {
        const last = S.held;
        S.held = null;
        apply(last);
      }
      if (S.drawer?.kind === 'fire') S.drawer.striking = false;
      jobOver();
      if (S.view) render();
    }
  }
  if (next) run(next.id); // as if pressed now: a refused walk toasts its reason
}

// ---------------------------------------------------------------- the idle clock

const IDLE_ON = idleOn(params);
let idleT = 0;
/** Every real second the clock may run by idles, the world waits a game minute: one {wait:1}, which leaves nothing under
 *  way, so a press, a save or a load never has to stop it first. A hidden tab's timers slow, and the clock waits for the
 *  tab to show again, idles' `hidden`: nothing happens to a player who is not looking. */
async function idleTick() {
  const t0 = performance.now();
  const now = {
    view: S.view,
    busy: S.busy,
    loading: S.loading,
    held: S.idleHeld,
    drawer: S.drawer,
    hidden: document.hidden,
    on: IDLE_ON,
  };
  if (idles(now)) {
    S.idle = idleMinute();
    const taken = await S.idle;
    S.idle = null;
    if (taken) await run(null, {}, taken);
  }
  clearTimeout(idleT);
  idleT = setTimeout(idleTick, Math.max(0, IDLE_MS - (performance.now() - t0))); // a second from this one's start
}

/** One idle minute. Nothing is said of the waiting itself, only of what happened in it; an interruption is told as a
 *  quiet one's is, and holds the clock until the player acts. Returns the view when the body's sleep took over. */
async function idleMinute() {
  try {
    const v = await client.act({ wait: 1 });
    apply(v, { tick: true });
    if (!v.underway.finished) return v;
    if (v.underway.outcome === 'interrupted') {
      S.idleHeld = true;
      toast(verbIcon({ kind: 'wait', label: 'Wait' }), cap(v.underway.reason));
    }
    if (v.receipt) showReceipt(v.receipt);
    S.savedMinute ??= v.minute;
    if (v.minute - S.savedMinute >= 60) autosave(v); // its save is asked for now, ahead of any press that waits on this minute
  } catch (e) {
    console.error(e);
    toast('ui/warning', String(e.message ?? e));
    S.idleHeld = true; // one error a second would bury the page
  }
  return null;
}

/** Nothing under way: the page takes presses again, and the walker stands on the player's tile. */
function jobOver() {
  S.busy = false;
  S.walking = false;
  S.displayMinute = null;
  S.run = null;
  S.pressed = null;
  if (S.view) S.drawPos = { x: S.view.place.x, y: S.view.place.y };
}

/** The buttons of the verb under way show its press until it ends. They are found by kind and label, since each view
 *  gives its verbs new ids; setHtml drops the mark from a button it rewrites, and the next render puts it back. */
function markPressed() {
  const p = S.pressed,
    ids = new Set(
      p && S.view
        ? allVerbs(S.view)
            .filter((x) => x.kind === p.kind && x.label === p.label)
            .map((x) => x.id)
        : [],
    );
  for (const b of document.querySelectorAll('[data-verb]')) {
    const on = ids.has(b.dataset.verb);
    if (on !== b.hasAttribute('aria-busy')) on ? b.setAttribute('aria-busy', 'true') : b.removeAttribute('aria-busy');
  }
}

function finishUnderway(verb, v, startMinute, logFrom) {
  const underway = v.underway,
    fresh = v.log.filter((l) => !logFrom.has(logKey(l)));
  if (verb.kind === 'fire') {
    const lit = v.fire?.burning;
    S.strikes.push(!!lit);
    if (S.drawer?.kind !== 'fire') openDrawer({ kind: 'fire' });
    // the popup shows the odds already, so the line under the bar drops the log's "(65% chance)"
    S.drawer.result = lit
      ? null
      : {
          good: false,
          text: (fresh.find((l) => l.icon === 'ui/fire')?.text ?? cap(underway.reason ?? 'It did not catch.')).replace(
            /\s*\(\d+% chance\)/,
            '',
          ),
        };
  } else if (S.drawer?.kind === 'forage') {
    S.drawer.done = { underway, lines: fresh, walked: verb.kind === 'walkabout' };
  } else if (S.drawer?.kind === 'underway' && S.drawer.verbId === verb.id) {
    S.drawer.done = {
      outcome: underway.outcome,
      reason: underway.reason,
      minutes: v.minute - startMinute,
      total: underway.totalMinutes,
      lines: fresh,
    };
  } else if (
    underway.outcome === 'interrupted' ||
    underway.outcome === 'refused' ||
    (underway.kind === 'fight' && !v.combat)
  ) {
    // Sim says whether it finished or was cut short: an arrival or a meal eaten is not news. A fight's
    // end is: its grid is gone, and the round's reason is how it ended.
    toast(underway.kind === 'walk' ? 'ui/warning' : verbIcon(verb), cap(underway.reason));
  }
  if (underway.kind === 'gather' && underway.outcome !== 'refused' && !underway.finds?.length) play('forageNothing'); // the finds were heard as they landed
  if (verb.kind === 'make' && S.drawer?.kind === 'underway') S.drawer.back = 'make';
  render();
  if (v.receipt) showReceipt(v.receipt);
}

/** Each vital's change an hour since the last sample, at least TREND_MINUTES earlier, as old SurvivorPanel's arrows: the
 *  idle clock's single minutes would turn rounding into arrows. A loaded save starts afresh. */
const TREND_MINUTES = 15;
function sampleTrend(v) {
  const now = trendValues(v);
  const last = S.sample;
  if (last && v.minute >= last.minute && v.minute - last.minute < TREND_MINUTES) return;
  S.trend =
    last && v.minute > last.minute
      ? Object.fromEntries(
          // An effect that was not there at the last sample rose from nothing.
          Object.keys(now).map((k) => [k, ((now[k] - (last.values[k] ?? 0)) * 60) / (v.minute - last.minute)]),
        )
      : {};
  S.sample = { minute: v.minute, values: now };
}
// Under these an hour, a vital reads as steady.
const TREND = {
  warmth: [0.2, '°F'],
  food: [10, ' kcal'],
  water: [0.02, ' L'],
  rest: [1, '%'],
  vitality: [1, '%'],
  company: [1, '%'],
};
const trendDir = (stat) => {
  const r = S.trend[stat];
  return r == null || !TREND[stat] || Math.abs(r) < TREND[stat][0] ? '' : r > 0 ? 'up' : 'down';
};
const trendRate = (stat) => {
  const r = S.trend[stat],
    dp = stat === 'warmth' ? 1 : stat === 'water' ? 2 : 0;
  return `${r > 0 ? '+' : '−'}${Math.abs(r).toFixed(dp)}${TREND[stat][1]} an hour`;
};
const trendMark = (stat) => {
  const d = trendDir(stat);
  return d ? `<span class="trend ${d}">${d === 'up' ? '▲' : '▼'}</span>` : '';
};
/** A vital's tip: its percentage coloured by its level, its lines, then its change an hour, or Stable once a sample shows none. */
const vitalTip = (x) =>
  tip(VITAL[x.stat][0], [
    vitalPctLine(x),
    ...x.details,
    ...(trendDir(x.stat) ? [trendRate(x.stat)] : TREND[x.stat] && S.trend[x.stat] != null ? ['m:Stable'] : []),
  ]);

/** Shows a view. `tick`: the idle clock's minute, which leaves a pinned tip where it is, or each second would close it. */
function apply(v, { tick = false } = {}) {
  if (S.held) {
    S.held = v;
    return;
  } // a strike's bar is running: its answer waits for it
  if (S.view && (S.view.place.x !== v.place.x || S.view.place.y !== v.place.y) && S.drawer?.kind === 'feature')
    S.drawer = null; // a menu index is the tile's own
  S.view = v;
  sampleTrend(v);
  const hurt = hurtNews(S.hurt, v);
  S.hurt = hurt.marks;
  if (hurt.flash) hurtFlash(hurt.flash, hurt.severity);
  if (pinned && !tick) hideTip();
  if (!S.busy || !S.walking) S.drawPos = { x: v.place.x, y: v.place.y };
  render();
}

// ---------------------------------------------------------------- the always-on strip

function renderTop() {
  const v = S.view;
  if (!v) return;
  const c = v.clock,
    shownMinute = S.displayMinute ?? v.minute;
  const mod = c.minuteOfDay + (shownMinute - v.minute);
  const [hm, ap] = clock(mod).split(' ');
  // The light chip is read at the view's minute, as its phase and dimness are: projected back to the clock's, the light left would count up through the night.
  const left = c.daylightLeftMinutes;
  const dim = c.dimLevel; // Weather.DimLevel: the light eyes and hands work by
  const f = v.feels;
  const weather = [
    `Air ${deg(c.airF)}`,
    `Wind ${Math.round(c.windMph)} mph${c.windDirection !== 'calm' ? ` from the ${c.windDirection}` : ''}`,
    c.sky,
    c.front,
    `m:Light at ${clock(c.lightAtMinute)}`,
    `m:Dark at ${clock(c.darkAtMinute)}`,
  ];
  setHtml(
    $('top'),
    `
    <div class="t-clock" ${tip(`Day ${dayOf(shownMinute)}`, [c.season, ...weather])}>
      ${sym('schedule')}<span class="clock-time">${hm}<span class="clock-ampm">${ap}</span></span><span class="clock-day">Day ${dayOf(shownMinute)}</span></div>
    <div class="t-light ${left && (left <= 60 || dim > 0) ? 'warn' : ''}" ${tip(LIGHT_WORD[c.light] ?? 'Daylight', [
      ...(dim > 0 && left ? ['b:Dim light: you see less and your hands fumble without a flame'] : []),
      ...(left
        ? [`Dusk from ${clock(c.duskFromMinute)}`, `Dark at ${clock(c.darkAtMinute)}`]
        : [`Light at ${clock(c.lightAtMinute)}`]),
    ])}>
      ${img(left ? 'ui/sun' : 'ui/moon')}<span class="lbar"><i style="width:${Math.min(1, c.daylightLevel) * 100}%"></i></span>
      ${!left ? '<span class="num">Night</span>' : dim > 0 ? `<span class="num">${LIGHT_WORD[c.light]}</span><span class="num">${dur(left)}</span>` : `<span class="num">${dur(left)} light</span>`}</div>
    <div class="t-feels">${feltButton(f)}</div>
    <div class="t-weather" ${tip(c.sky, [c.front, ...weather.slice(0, 2)])}><span class="weather-item weather-condition-primary">${sym(skySymbol(c.sky))}${esc(c.sky)}</span>
      <span class="weather-item">${sym(frontSymbol(c.front))}${esc(c.front)}</span>
      <span class="weather-item">${sym('air')}${c.windDirection === 'calm' || Math.round(c.windMph) === 0 ? 'Calm' : `${Math.round(c.windMph)} mph from the ${esc(c.windDirection)}`}</span>
      <span class="weather-item">${sym('device_thermostat')}Air ${deg(c.airF)}</span></div>
    <button class="t-sound" data-act="sound" aria-label="${isMuted() ? 'Sound off' : 'Sound on'}" ${tip(isMuted() ? 'Sound off' : 'Sound on')}>${sym(isMuted() ? 'volume_off' : 'volume_up', '')}</button>`,
  );
}

/** Weather.LightPhaseAt, as the light chip says it. */
const LIGHT_WORD = { dawn: 'Dawn', dusk: 'Dusk', lastlight: 'Dusk', night: 'Night' };
/** A bar's class by how low it is, as the UI design's Vitals section sets it. */
const LOW = (pct) => (pct < 0.15 ? 'crit' : pct < 0.35 ? 'low' : '');
/** A vital with nothing to say steps back, dimmed and greyed, so the one that is falling stands out, as ui-rules.md asks. The
 *  warmth bar idles near full, so only near full is it fine. */
const FINE = (stat, pct) => (pct >= (stat === 'warmth' ? 0.9 : 0.75) ? 'fine' : '');
const VITAL = {
  warmth: ['Warmth', 'ui/temperature'],
  food: ['Food', 'ui/food'],
  water: ['Water', 'ui/water'],
  rest: ['Rest', 'ui/energy'],
  company: ['Company', 'ui/company'],
  vitality: ['Vitality', 'ui/vitality'],
};
function renderStatus() {
  const v = S.view;
  const warming = v.feels.terms.some((t) => t.name === 'Fire');
  // The old survival bars' colours: warmth orange by a fire, else the old body-temperature red.
  const color = {
    warmth: warming ? 'var(--fire-orange)' : 'var(--vital-red)',
    food: 'var(--fire-orange)',
    water: 'var(--water-blue)',
    rest: 'var(--energy-yellow)',
    vitality: 'var(--health-green)',
  };
  // Company hardly bears on survival: it is the Body drawer's, and the Lonely chip says when it costs.
  const bars = v.vitals
    .filter((x) => x.stat !== 'company')
    .map(
      (x) => `<div class="vbar ${vitalLevel(x)} ${FINE(x.stat, x.pct)}" ${vitalTip(x)}>
      ${img(VITAL[x.stat][1])}<span class="vtrack" style="--c:${color[x.stat]}"><i style="width:${Math.round(x.pct * 100)}%"></i></span>${trendMark(x.stat)}</div>`,
    )
    .join('');
  const al = v.alerts,
    shown = al.slice(0, 3),
    rest = al.slice(3);
  setHtml(
    $('status'),
    `<div class="plate vitals" aria-label="Vitals">${bars}</div>
    <div class="alerts">${shown.map((a) => `<button class="alert ${a.kind}" data-sheet="body" ${tip(a.text, a.lines)}>${img(a.icon)}${esc(a.text)}</button>`).join('')}
    ${
      rest.length
        ? `<button class="alert more" data-sheet="body" ${tip(
            'More',
            rest.map((a) => a.text),
          )}>+${rest.length} more</button>`
        : ''
    }</div>`,
  );
}

// ---------------------------------------------------------------- the old web game's left panels, kept off a phone

const VITAL_BAR = {
  vitality: ['health', 'monitor_heart'],
  food: ['food', 'restaurant'],
  water: ['water', 'water_drop'],
  rest: ['energy', 'bolt'],
};
const panel = (glyph, title, body, cls = '') =>
  `<div class="panel ${cls}"><div class="panel__header">${sym(glyph)}${esc(title)}</div>${body}</div>`;
const statRow = (glyph, label, value, cls = '') =>
  `<div class="stat-row"><span class="stat-row__label">${sym(glyph)}${esc(label)}</span><span class="stat-row__value ${cls}">${value}</span></div>`;
/** A bar's class by how full it is: a load warns only as it nears full, as LOW does as a store nears empty. */
const FULL = (pct) => LOW(1 - pct);
/** A panel bar. `mark`: a trend arrow, given a slot of its own that stays when the arrow goes, so the bar never moves; null for
 *  a bar with no trend. */
const statBar = (
  kind,
  glyph,
  pct,
  tipText,
  level = LOW(pct),
  quiet = '',
  mark = null,
) => `<div class="survival-stat ${quiet}" data-stat="${kind}" ${tipText}><span class="stat-icon">${sym(glyph, '')}</span>
  <div class="bar bar--${kind}"><div class="bar__fill ${({ crit: 'danger', low: 'warning' })[level] ?? ''}" style="width:${Math.round(Math.min(1, Math.max(0, pct)) * 100)}%"></div></div>${mark == null ? '' : `<span class="trend-slot">${mark}</span>`}</div>`;
/** An effect's row as the old panel's: its severity's bar, coloured and arrowed by which way it is going, and what it does. */
const EFFECT_ARROW = { worsening: '→', improving: '←', stable: '-' };
const EFFECT_WORD = { worsening: 'b:Worsening', improving: 'g:Improving', stable: 'm:Stable' };
const effectRow = (e) => {
  const way = effectTrend(S.trend[`fx:${e.name}`]);
  return `<div class="effect-item ${way}" ${tip(e.name, [pct(e.severity), ...e.lines, ...(way ? [EFFECT_WORD[way]] : [])])}><span class="effect-name">${esc(e.name)}</span>
    <div class="effect-bar-container"><div class="effect-bar" style="width:${Math.max(1, Math.ceil(e.severity * 100))}%"></div></div><span class="effect-trend">${EFFECT_ARROW[way] ?? ''}</span></div>`;
};
/** An injury's row as the old panel's: minor to critical by its severity, with a bar of it. */
const injuryRow = (i) =>
  `<div class="injury-item ${injuryClass(i.severity)}${freshCls(i, S.hurt?.seen ?? -1)}"><span class="injury-name">${injuryText(i)}</span>
    <div class="injury-bar-container"><div class="injury-bar" style="width:${Math.round(i.severity * 100)}%"></div></div></div>`;

function renderPanels() {
  const v = S.view,
    b = v.body,
    p = v.pack,
    c = v.clock;
  const vit = Object.fromEntries(v.vitals.map((x) => [x.stat, x]));
  const heat = v.feels.terms.find((t) => t.name === 'Fire');
  const warm = vit.warmth;
  const fuelKg = p.stacks.filter((s) => s.kind === 'fuel' || s.kind === 'tinder').reduce((a, s) => a + s.kg, 0);
  const list = (items, none, cls) => (items.length ? items.join('') : `<div class="${cls}">${none}</div>`);
  setHtml(
    $('panels'),
    `
    ${panel(
      'thermostat',
      'Temperature',
      `${statBar('temp', 'thermostat', warm.pct, vitalTip(warm), LOW(warm.pct), FINE('warmth', warm.pct), trendMark('warmth'))}
      ${statBar('warmth', 'apparel', b.clothing.pct, tip(...clothingTip(b.clothing)), '')}
      ${statRow('air', 'Air', deg(c.airF))}
      ${statRow('heat', 'Heat', heat ? signed(Math.round(heat.deltaF), '°F') : '–', heat ? 'stat-row__value--good' : '')}
      ${statRow('device_thermostat', 'Feels like', `<button class="link" data-open="feels">${deg(v.feels.totalF)}</button>`, v.feels.totalF < 20 ? 'stat-row__value--cold' : '')}`,
    )}
    ${panel(
      'favorite',
      'Survival',
      `${['vitality', 'food', 'water', 'rest'].map((k) => statBar(VITAL_BAR[k][0], VITAL_BAR[k][1], vit[k].pct, vitalTip(vit[k]), vitalLevel(vit[k]), FINE(k, vit[k].pct), trendMark(k))).join('')}
      ${v.alerts.map((a) => `<button class="effect-item alert-line ${a.kind === 'danger' ? 'danger' : 'warning'}" data-open="body" ${tip(a.text, a.lines)}>${img(a.icon)}<span>${esc(a.text)}</span></button>`).join('')}`,
      'survival-section',
    )}
    ${panel(
      'error',
      'Effects',
      `<div class="effects-list">${list(b.effects.map(effectRow), 'None', 'effect-item')}</div>`,
    )}
    ${panel(
      'healing',
      'Injuries',
      `<div class="injuries-list">${list(b.injuries.map(injuryRow), 'None', 'injury-item')}</div>`,
    )}
    ${panel(
      'backpack',
      'Gear',
      `${statBar('carry', 'weight', p.packKg / p.capacityKg, tip('Carry', [`${p.packKg.toFixed(1)} / ${p.capacityKg} kg`]), FULL(p.packKg / p.capacityKg))}
      ${statRow('local_fire_department', 'Fuel', `${fuelKg.toFixed(1)} kg`)}
      <div class="quick-actions"><button class="btn btn--sm" data-open="pack" aria-pressed="${S.drawer?.kind === 'pack'}" ${tip('Inventory', ['m:Press I'])}>${sym('backpack', '')}Inventory</button>
        <button class="btn btn--sm" data-open="make" aria-pressed="${S.drawer?.kind === 'make'}" ${tip('Craft', ['m:Press M'])}>${sym('construction', '')}Craft</button></div>
      <div class="quick-actions"><button class="btn btn--sm${bodyFresh()}" data-open="body" aria-pressed="${S.drawer?.kind === 'body'}" ${tip('Body', ['m:Press B'])}>${sym('person', '')}Body</button>
        <button class="btn btn--sm" data-open="log" aria-pressed="${S.drawer?.kind === 'log'}" ${tip('Journal', ['m:Press J'])}>${sym('menu_book', '')}Log</button>
        <button class="btn btn--sm" data-open="save" aria-pressed="${S.drawer?.kind === 'save'}" ${tip('Save', [`m:Press ${SAVE_KEY}`])}>${sym('save', '')}Save</button></div>`,
    )}
    ${panel(
      'accessibility_new',
      'Capacities',
      `<div class="injuries-list">${list(
        b.impaired.map(
          (x) =>
            `<div class="injury-item ${x.pct < 0.7 ? 'moderate' : ''}"><span>${esc(x.name)}</span><span>${pct(x.pct)}</span></div>`,
        ),
        'All systems normal',
        'injury-item',
      )}</div>`,
    )}`,
  );
}

// ---------------------------------------------------------------- the narrative pane

/** What happened lately, newest first, in a fixed pane below the actions: the log's lines and the page's own notes,
 *  so nothing is said over the map. A phone shows the newest line. */
function renderNarrative() {
  const v = S.view;
  const lines = [...v.log.slice(-12).map((l) => ({ ...l, seq: -1 })), ...S.notes.map((n) => ({ ...n, kind: 'bad' }))]
    .sort((a, b) => b.minute - a.minute || b.seq - a.seq)
    .slice(0, 12);
  setHtml(
    $('narrative'),
    `<div class="panel__header">${sym('menu_book')}Narrative</div>
    <div class="narrative-log">${
      lines.length
        ? lines
            .map(
              (
                l,
              ) => `<div class="narrative-line ${l.kind === 'bad' ? 'bad' : l.kind === 'rare' ? 'rare' : ''} ${l.seq > 0 && performance.now() - l.at < NOTE_MS ? 'fresh' : ''}">
      <span class="t">${clock(minuteOfDay(l.minute))}</span>${img(l.icon)}<span>${esc(l.text)}</span></div>`,
            )
            .join('')
        : '<div class="narrative-line muted">Nothing yet.</div>'
    }</div>`,
  );
}
$('status').addEventListener('click', (e) => {
  if (e.target.closest('[data-sheet]')) openDrawer({ kind: 'body' });
});

// ---------------------------------------------------------------- the dock

const SAVE_KEY = /Mac/.test(navigator.platform) ? 'Cmd+S' : 'Ctrl+S';
const SHEETS = [
  ['body', 'ui/person', 'B', 'Body'],
  ['pack', 'ui/backpack', 'I', 'Pack'],
  ['log', 'ui/journal', 'J', 'Journal'],
  ['save', 'ui/storage', SAVE_KEY, 'Save'],
];

function verbButton(vb, { name = vb.label, sub = verbTime(vb), key = '', open = null, small = false } = {}) {
  const refused = vb?.refused;
  return `<button class="verb${small ? ' small' : ''}" ${open ? `data-open="${open}"` : `data-verb="${vb.id}"`} ${refused && !open ? 'aria-disabled="true"' : ''}
      ${refused ? tip(name, [`b:${cap(refused)}`]) : key ? tip(name, [sub, `m:Press ${key}`]) : ''}>
    ${img(verbIcon(vb), 'vi')}<span class="vn">${px(name)}${key ? ` <span class="key">${key}</span>` : ''}</span>
    <span class="vt ${refused ? 'no' : ''}">${esc(refused ? cap(refused) : sub)}</span></button>`;
}

/** The recipe that makes a camp: off camp it is the one make a player looks for first, so the dock holds it. */
const MAKE_CAMP = 'make_camp';

function dockVerbs(v) {
  const out = [];
  const put = (slot, button) => out.push({ slot, html: button });
  const fire = fireFeature(v),
    light = lightVerb(v),
    camp = campFeatures(v),
    makeCamp = v.make.find((x) => x.make?.recipe === MAKE_CAMP);
  if (fire || light)
    put(
      'fire',
      verbButton(
        { id: 'fire', kind: 'fire', label: 'Fire' },
        {
          name: fireLit(v) ? 'Fire' : 'Start fire',
          sub: fireLit(v)
            ? v.fire.fuelHours > 0
              ? `${dur(v.fire.fuelHours * 60)} fuel`
              : v.fire.phase.toLowerCase()
            : light?.odds
              ? `${pct(light.odds.totalPct)} chance`
              : v.fire
                ? v.fire.phase.toLowerCase()
                : verbTime(light),
          key: 'F',
          open: 'fire',
        },
      ),
    );
  if (camp.length)
    put(
      'camp',
      verbButton(
        { id: 'camp', kind: 'improve', label: 'Camp' },
        {
          name: v.place.camp ? 'Camp' : cap(camp[0].name),
          sub: `${camp.reduce((n, t) => n + t.menu.length, 0)} things to do`,
          open: 'camp',
        },
      ),
    );
  else if (makeCamp && !v.place.camp) put('camp', verbButton(makeCamp, { sub: dur(makeCamp.make.workMinutes) }));
  for (const t of v.locationFeatures) {
    if (t.kind === 'fire' || CAMP_KINDS.has(t.kind) || t.menu.length === 0) continue;
    const slot = featureSlot(t);
    if (isForage(v, t)) {
      put(
        slot,
        verbButton(t.menu[0], {
          name: 'Forage',
          sub: v.forage.quality ? `${v.forage.quality} ground` : 'unsearched',
          key: 'G',
          open: 'forage',
        }),
      );
      continue;
    }
    if (t.action) {
      const a = t.menu.find((x) => x.id === t.action);
      put(
        slot,
        verbButton(a, {
          sub: a.refused ? '' : verbTime(a),
          key: a.kind === 'gather' && a.label === 'Forage' ? 'G' : '',
        }),
      );
    } else if (t.interact) {
      // A feature with a menu opens a drawer of its own; the pile's is its Items. A person shows as themself, not as the first thing to do with them.
      const can = t.menu.filter((x) => !x.refused).length,
        pile = t.kind === 'pile',
        name = pile ? 'Items' : cap(t.name);
      put(
        slot,
        verbButton(
          {
            ...t.menu[0],
            kind: pile ? 'take' : t.menu[0].kind,
            label: name,
            refused: can ? null : t.menu[0].refused,
            ...(t.kind === 'agent' && { icon: featureIcon(t) }),
          },
          {
            name,
            sub: pile ? `${can} to take` : `${can} things to do`,
            open: `feature:${v.locationFeatures.indexOf(t)}`,
          },
        ),
      );
    }
  }
  for (const vb of v.tile) {
    if (vb.kind === 'fire' || BODY_KINDS.has(vb.kind)) continue; // the Body drawer's
    put(
      vb.kind,
      verbButton(vb, {
        key: vb.kind === 'sleep' ? 'Z' : vb.kind === 'wait' ? 'Space' : '',
        small: vb.kind === 'wait' || vb.kind === 'rest',
        open: vb.durations && !vb.refused ? `time:${vb.kind}` : null,
        sub: vb.durations ? durRange(vb.durations) : verbTime(vb),
      }),
    );
  }
  const makeable = v.make.filter((x) => x.kind === 'make' && !x.refused).length;
  put(
    'make',
    verbButton(
      { id: 'make', kind: 'make', label: 'Make' },
      { name: 'Make', sub: makeable ? `${makeable} ready` : 'nothing yet', key: 'M', open: 'make' },
    ),
  );
  return dockOrder(out)
    .map((e) => e.html)
    .join('');
}

/** Where the phone's verb grid is scrolled to: a dot for each place it stops, the current one lit. Off a phone they are hidden. */
function dockDots(count) {
  const stops = Math.ceil(count / 2) - 1; // two columns show at once, so the grid stops at every column but the last
  return stops > 1
    ? `<div class="dock-dots" aria-hidden="true">${Array.from({ length: stops }, (_, i) => `<i class="${i === S.dockStop ? 'on' : ''}"></i>`).join('')}</div>`
    : '';
}
$('dock').addEventListener(
  'scroll',
  (e) => {
    if (!e.target.matches('.verbs')) return;
    const col = e.target.querySelector('.verb')?.offsetWidth ?? 1;
    const stop = Math.round(e.target.scrollLeft / (col + 6));
    if (stop !== S.dockStop) {
      S.dockStop = stop;
      renderDock();
    }
  },
  true,
);
/** A phone's dock label too long for its one line gets a smaller font, and two lines when one still won't hold it, in
 * the button's own height: the dock never changes size for what its verbs say. */
function fitDockLabels() {
  for (const vn of $('dock').querySelectorAll('.verb .vn')) {
    vn.classList.remove('two', 'one');
    vn.style.fontSize = '';
    if (getComputedStyle(vn).whiteSpace !== 'nowrap') continue; // off a phone the label wraps as it likes
    const text = document.createRange();
    text.selectNodeContents(vn);
    if (text.getBoundingClientRect().width <= vn.clientWidth + 0.5) continue;
    const button = vn.closest('.verb'),
      height = button.offsetHeight;
    vn.classList.add('two');
    for (
      let size = parseFloat(getComputedStyle(vn).fontSize);
      size > 8 && (button.offsetHeight > height || lines(text) > 2);
      size -= 0.5
    )
      vn.style.fontSize = `${size - 0.5}px`;
    if (lines(text) === 1) vn.classList.replace('two', 'one'); // shrunk onto one line: the button's own spacing
  }
}

/** How many lines a text runs to, those its clamp hides included. */
const lines = (text) => new Set([...text.getClientRects()].map((r) => Math.round(r.top))).size;
new ResizeObserver(() => S.view && fitDockLabels()).observe($('dock')); // fitting never changes the dock's size, so this settles
document.fonts?.ready.then(() => S.view && fitDockLabels());

function renderDock() {
  const v = S.view;
  if (v.combat) {
    // What can be done this round, in full; what cannot, small, with its reason on hover.
    const acts = v.combat.actions.filter((a) => a.kind === 'fight');
    if (
      setHtml(
        $('dock'),
        `<div class="panel__header dock-h">${sym('swords')}Fight</div><div class="group">${acts
          .filter((a) => !a.refused)
          .map((a) => verbButton(a, { sub: 'one round' }).replace('class="verb"', 'class="verb fight"'))
          .join('')}</div>
      <div class="group refused">${acts
        .filter((a) => a.refused)
        .map((a) => verbButton(a, { small: true, sub: '' }))
        .join('')}</div>`,
      )
    )
      fitDockLabels();
    return;
  }
  const verbs = dockVerbs(v);
  const changed = setHtml(
    $('dock'),
    `<div class="panel__header dock-h">${sym('explore')}Actions</div><div class="verbs">${verbs}</div>${dockDots(verbs.split('<button class="verb').length - 1)}
    <button class="where-btn" data-open="here" ${tip('Where you are', ['Press X'])}><b>${px(v.place.name)}</b><small>${esc(v.place.terrain)}</small>${v.fire ? `<small>Fire ${esc(v.fire.phase.toLowerCase())}</small>` : ''}</button>
    <div class="sheets">${SHEETS.map(([id, ic, k, name]) => `<button class="sbtn${id === 'body' ? bodyFresh() : ''}" data-open="${id}" aria-pressed="${S.drawer?.kind === id}" ${tip(name, [`Press ${k}`])}>${img(ic, 'si')}<span class="key">${k}</span></button>`).join('')}</div>`,
  );
  if (changed) fitDockLabels();
}

document.addEventListener('click', (e) => {
  if (e.target.id === 'app' && S.drawer) {
    if (!S.busy) closeDrawer();
    return;
  } // the backdrop beside the drawer
  if (e.target.id === 'firepop') {
    if (S.drawer?.striking) fireFx().skip();
    else if (!S.busy) closeDrawer();
    return;
  } // a click beside the popup
  if (e.target.closest('[data-pile]') && S.drawer?.kind === 'place') {
    S.pileOpen = !S.pileOpen;
    return render();
  }
  const actor = e.target.closest('[data-actor]');
  if (actor && S.drawer?.kind === 'place') {
    const id = Number(actor.dataset.actor);
    S.drawer.picked = S.drawer.picked === id ? null : id;
    return render();
  }
  const b = e.target.closest('[data-verb],[data-open],[data-act]');
  if (b?.dataset.act === 'sound') {
    setMuted(!isMuted());
    return render();
  }
  if (b?.dataset.act === 'close' && S.drawer?.striking) return fireFx().skip();
  if (!b || (S.busy && !['stop', 'mark', 'logfile'].includes(b.dataset.act))) return; // while time runs, only Stop and the playtest log's buttons
  if (b.dataset.verb)
    return run(
      b.dataset.verb,
      b.dataset.forage
        ? { minutes: S.forage.mins }
        : b.dataset.runMins
          ? { minutes: +b.dataset.runMins }
          : b.dataset.choice != null
            ? { choice: +b.dataset.choice }
            : {},
    );
  if (b.dataset.open) {
    const o = b.dataset.open;
    if (o.startsWith('feature:')) {
      const of = featureKey(S.view.locationFeatures[+o.slice(8)]);
      return S.drawer?.kind === 'feature' && S.drawer.of === of ? closeDrawer() : openDrawer({ kind: 'feature', of });
    }
    if (o.startsWith('time:'))
      return S.drawer?.kind === 'time' && S.drawer.verbKind === o.slice(5)
        ? closeDrawer()
        : openDrawer({ kind: 'time', verbKind: o.slice(5) });
    if (o.startsWith('recipe:')) {
      S.makeSel = o.slice(7);
      return renderDrawer();
    }
    const next = drawerAfter(S.drawer, o);
    return next ? openDrawer(next) : closeDrawer();
  }
  const act = b.dataset.act;
  if (act === 'close') closeDrawer();
  else if (act === 'stop') S.stop = true;
  else if (act === 'foragedone') forageDone();
  else if (act === 'improvewith') {
    S.improveWith = +b.dataset.i;
    renderDrawer();
  } else if (act === 'item') {
    S.openItem = S.openItem === b.dataset.key ? null : b.dataset.key;
    renderDrawer();
  } else if (act === 'back') openDrawer({ kind: b.dataset.to });
  else if (act === 'continue') closeVeil();
  else if (act === 'save') doSave();
  else if (act === 'load') doLoad();
  else if (act === 'download') doDownload();
  else if (act === 'downloadsave') savesNewestFirst().then(([s]) => s && download(s.bytes, saveName(s.meta.day)));
  else if (act === 'upload') doUpload();
  else if (act === 'advanced') openAdvanced(b);
  else if (S.starting && (act === 'new' || act === 'newsure'))
    return; // one world generates at a time
  else if (act === 'new') S.view?.outcome === 'surviving' ? confirmNew() : newGame(Math.floor(Math.random() * 1e6));
  else if (act === 'newsure') newGame(Math.floor(Math.random() * 1e6));
  else if (act === 'resume') resume();
  else if (act === 'mark') markLog();
  else if (act === 'logfile') download(JSON.stringify(playtest.toJSON()), playtest.fileName());
  else if (act === 'playlog') togglePlayLog();
});

// ---------------------------------------------------------------- the drawer

function openDrawer(d) {
  if (d.kind === 'body' && S.hurt) {
    d.seen = S.hurt.seen;
    S.hurt.seen = lastHurt(S.view.body);
  } // this opening marks what was new to it
  cue(drawerCue(S.drawer, d));
  S.drawer = d;
  log?.ui({ drawer: d.kind });
  render();
}
/** Whether the drawer open is one that shows the activity under way, with its Stop. */
const showsWork = () => S.drawer?.kind === 'underway' || S.drawer?.kind === 'forage';
function closeDrawer() {
  if (S.busy && showsWork()) return;
  cue(drawerCue(S.drawer, null));
  if (S.drawer) log?.ui({ drawer: null });
  S.drawer = null;
  S.selected = null;
  render();
}
function head(ic, title, extra = '') {
  setHtml(
    $('sideHead'),
    `${img(ic, 'ico x2')}<h2>${px(title)}</h2>${extra}<button class="xbtn" data-act="close" aria-label="Close">ESC</button>`,
  );
}
const section = (label, body, aside = '', icon = '') =>
  `<div class="sec"><div class="sec-h"><span class="label">${icon ? img(icon) : ''}${esc(label)}</span>${aside ? `<span class="aside">${aside}</span>` : ''}</div>${body}</div>`;
const costChip = (c) => `<span class="cost">${img('ui/clock')}${esc(c)}</span>`;

/** How a piece at a station is going, a line each: its forecast finish, and why it is slow. */
const progressLines = (p) =>
  [p.finishMinute != null ? `done about ${finishClock(p.finishMinute)}` : 'no finish', p.why].filter(Boolean);
const finishClock = (m) => `${dayOf(m) !== S.view.clock.day ? `day ${dayOf(m)}, ` : ''}${clock(minuteOfDay(m))}`;

/** Lines under a label, a <small> each. */
const smalls = (lines) => lines.map((l) => `<small>${esc(l)}</small>`).join('');
/** A row for a verb in a list: its label, its time or its refusal, and any lines under the label. */
function menuItem(vb, { name = vb.label, sub = verbTime(vb), lines = [], pressed = false, open = null } = {}) {
  const button = menuButton(vb, { name, sub, lines, pressed, open });
  return vb.variants && !open ? `<div class="mi-wrap">${button}${variantChips(vb)}</div>` : button;
}
/** A verb's variants as chips; the button itself does the verb's own. */
const variantChips = (vb) => {
  const timed = new Set(vb.variants.map((w) => w.minutes)).size > 1; // a time worth saying only where the ways differ in it
  return `<div class="chips vchips">${vb.variants.map((w, i) => `<button class="chip" data-verb="${vb.id}" data-choice="${i}" ${w.refused ? `disabled ${tip(w.label, [`b:${cap(w.refused)}`])}` : ''}>${esc(w.label)}${timed && w.minutes != null ? ` <span class="muted">${dur(w.minutes)}</span>` : ''}</button>`).join('')}</div>`;
};
function menuButton(vb, { name, sub, lines = [], pressed, open, choice = null }) {
  return `<button class="mi" ${open ? `data-open="${open}"` : `data-verb="${vb.id}"${choice != null ? ` data-choice="${choice}"` : ''}`} ${vb.refused && !open ? 'disabled' : ''} aria-pressed="${pressed}">
    ${img(verbIcon(vb))}<span>${px(name)}${vb.refused ? `<small class="no">${esc(cap(vb.refused))}</small>` : ''}${vb.progress ? smalls(progressLines(vb.progress)) : ''}${vb.does && !vb.refused ? smalls(vb.does.map(cap)) : ''}${smalls(lines)}</span><span class="m">${esc(vb.refused ? '' : sub)}</span></button>`;
}

/** The odds sheet: a big total, the bar with subtractions hatched, each factor. */
function oddsSheet(o, { title = 'Chance' } = {}) {
  const pos = o.terms.filter((t) => t.deltaPct > 0),
    neg = o.terms.filter((t) => t.deltaPct < 0);
  const top = o.basePct + pos.reduce((a, t) => a + t.deltaPct, 0),
    scale = Math.max(1, top);
  let x = 0;
  const seg = (w, cls) => {
    const s = `<span class="seg ${cls}" style="left:${(x / scale) * 100}%;width:${(Math.max(0, w) / scale) * 100}%"></span>`;
    x += w;
    return s;
  };
  let bar = seg(o.basePct, 'base') + pos.map((t) => seg(t.deltaPct, 'plus')).join('');
  const negSum = -neg.reduce((a, t) => a + t.deltaPct, 0);
  x = top - negSum;
  bar += neg.map((t) => seg(-t.deltaPct, 'minus')).join('');
  const row = (cls, name, v, why = '') =>
    `<div class="factor ${cls}"><span></span><span>${esc(name)}${why ? `<span class="why">${esc(why)}</span>` : ''}</span><span class="v">${v}</span></div>`;
  return `<div class="odds">
    <div class="odds-top"><span class="label">${esc(title)}</span><span class="odds-total">${Math.round(o.totalPct * 100)}<small>%</small></span></div>
    <div class="oddsbar">${bar}</div>
    <div class="factors">${row('base', o.base, `${Math.round(o.basePct * 100)}%`)}
      ${o.terms.map((t) => row(t.deltaPct >= 0 || t.bonus ? 'plus' : 'minus', t.factor, signed(+(t.deltaPct * 100).toFixed(Math.abs(t.deltaPct) < 0.1 ? 1 : 0), '%'), t.why ?? (t.op === 'scale' ? `×${t.value.toFixed(2)}` : ''))).join('')}
      ${o.capped ? row('', 'Capped', `${Math.round(o.totalPct * 100)}%`) : ''}</div></div>`;
}

let drawnDrawer = null;
function renderDrawer() {
  const d = S.drawer,
    v = S.view,
    pop = d?.kind === 'fire' && !v.combat;
  $('firepop').hidden = !pop;
  if (!pop) fx?.setOpen(false);
  $('drawer').hidden = !d || !!v.combat || pop;
  if (!d || v.combat) return;
  if (pop) return renderFirePop(d, v);
  const fresh = d !== drawnDrawer;
  drawnDrawer = d;
  drawScrolled(
    () => $('sideBody'),
    () => drawerBody(d, v),
    fresh,
  );
}
function drawerBody(d, v) {
  ({
    here: renderHere,
    feature: renderFeature,
    camp: renderCamp,
    place: renderPlace,
    make: renderMake,
    body: renderBody,
    feels: renderFeels,
    pack: renderPack,
    log: renderLog,
    save: renderSave,
    underway: renderUnderway,
    forage: renderForage,
    time: renderTime,
  })[d.kind](d, v);
}

/** A camp feature's verbs. The shelter's improve verbs share one material picker: pick the material once, then which
 *  part to improve with it, rather than a button for every part and material. */
function campSection(t) {
  const improve = t.menu.filter((x) => x.kind === 'improve' && x.variants),
    rest = t.menu.filter((x) => !improve.includes(x));
  const mats = improve[0]?.variants ?? [],
    pick = Math.min(S.improveWith, mats.length - 1);
  return `${
    improve.length
      ? `<p class="note">Improve it with:</p><div class="chips">${mats.map((m, i) => `<button class="chip" data-act="improvewith" data-i="${i}" aria-pressed="${i === pick}">${esc(m.label.replace(/^with /, ''))}</button>`).join('')}</div>
      <div class="menu">${improve.map((x) => menuButton({ ...x, refused: x.variants[pick]?.refused ?? x.refused }, { name: x.label, sub: verbTime(x), pressed: false, open: null, choice: pick })).join('')}</div>`
      : ''
  }
    ${rest.length ? `<div class="menu">${rest.map((x) => menuItem(x)).join('')}</div>` : ''}`;
}

/** Why the verbs that cannot be done now can't, as words, never a button: a line a reason, named by its verb where only one
 *  verb has it, bare where several share it. */
function refusals(verbs) {
  const why = new Map();
  for (const x of verbs) if (x.refused) why.set(cap(x.refused), [...(why.get(cap(x.refused)) ?? []), x]);
  return [...why]
    .map(
      ([reason, vs]) =>
        `<div class="refusal note">${vs.length === 1 ? `<span>${esc(vs[0].label)}</span>` : ''}<span class="no">${esc(reason)}</span></div>`,
    )
    .join('');
}
const condChips = (t) => t.conditions.map((c) => `<span class="cond">${esc(c.name)}</span>`).join('');

/** A thing on the tile, as a fact: what it is and its conditions. The pile's lines are what lies in it: its takes less the
 *  verb, then its unfinished work, which has no take; a forage ground's, how searched it is. What can be done with it is its dock button's. */
function hereFeature(v, t) {
  const pile = t.kind === 'pile',
    forage = isForage(v, t);
  const lines = pile
    ? [...t.menu.map((x) => x.label.replace(/^Take /, '')), ...t.unfinished]
    : forage && v.forage.quality
      ? [`${cap(v.forage.quality)} ground`]
      : [];
  const name = pile ? 'Items' : forage ? 'Forage' : cap(t.name);
  return `<div class="here-row"><div class="feature-h">${img(forage ? 'ui/foraging' : featureIcon(t))}<b>${px(name)}</b>${condChips(t)}</div>${smalls(lines)}</div>`;
}

/** What is here, as information only: no button acts in it, by ui-rules.md's "Here is for looking". Each thing's actions are
 *  its dock button's own menu, and the fire's the popup's. */
function renderHere(_d, v) {
  const p = v.place,
    f = v.fire;
  head(
    p.camp ? 'shelter' : 'ui/location',
    p.name,
    `${p.name !== p.terrain ? `<span class="terrain-chip">${esc(p.terrain)}</span>` : ''}
    <button class="act quiet info" data-act="tileinfo" aria-label="What you know here" ${tip('What you know here')}>${img('ui/inspect', '')}</button>`,
  );
  const fire = f
    ? `<div class="here-row"><div class="feature-h">${img('ui/fire')}<b>Fire</b></div>${smalls([f.phase, f.burning && f.fuelHours > 0 ? `${dur(f.fuelHours * 60)} of fuel` : null].filter(Boolean))}</div>`
    : '';
  const rows =
    fire +
    v.locationFeatures
      .filter((t) => t.kind !== 'fire')
      .map((t) => hereFeature(v, t))
      .join('');
  setHtml(
    $('sideBody'),
    `
    ${rows ? section('Here', `<div class="here-list striped">${rows}</div>`) : '<p class="note">Nothing here but the ground.</p>'}
    ${p.story ? `<p class="story">${esc(p.story)}</p>` : ''}`,
  );
}

/** A dock button's menu: one thing on the tile and what can be done with it, the reasons for what cannot under it. */
function renderFeature(d, v) {
  const t = v.locationFeatures.find((x) => featureKey(x) === d.of);
  if (!t?.menu.length) {
    S.drawer = null;
    return renderDrawer();
  } // gone, or nothing left to do with it
  head(featureIcon(t), t.kind === 'pile' ? 'Items' : cap(t.name), condChips(t));
  setHtml(
    $('sideBody'),
    `<div class="menu">${t.menu
      .filter((x) => !x.refused)
      .map((x) => menuItem(x))
      .join('')}${refusals(t.menu)}</div>`,
  );
}

function renderCamp(_d, v) {
  head('shelter', v.place.camp ? 'Camp' : cap(campFeatures(v)[0]?.name ?? 'Camp'), '');
  setHtml(
    $('sideBody'),
    `${campFeatures(v)
      .map((t) => section(cap(t.name), campSection(t), '', FEATURE_ICON[t.kind]))
      .join('')}`,
  );
}

// ---------------------------------------------------------------- the fire popup
// The old web game's FireOverlay: what goes into the fire on the left, an arrow, the fire itself on the right,
// tinted by its heat. Before it is lit the left is what a strike uses and the right its odds;
// once lit, the left is the fuel and the right how it burns.

let fx = null;
const fireFx = () =>
  (fx ??= createFireFx($('fpCanvas'), {
    onStrike: (p, word) => {
      $('fpFill').style.width = `${p * 100}%`;
      $('fpStage').textContent = word;
      $('fpPhase').textContent = p < 0.25 ? 'No fire' : 'Smouldering';
    },
  }));
const fpRow = (cls, label, value, why = '') =>
  `<div class="fp-stat ${cls}"><span>${esc(label)}${why ? `<small>${esc(why)}</small>` : ''}</span><b>${value}</b></div>`;
function fuelRow(vb, i) {
  return `<button class="fp-fuel ${vb.refused ? 'cold' : ''}" data-verb="${vb.id}" ${vb.refused ? 'aria-disabled="true"' : ''}>${img(stackIcon('fuel', vb.resource))}
    <span class="n">${esc(vb.label)}<small>${esc(vb.refused ? cap(vb.refused) : (vb.uses?.join(', ') ?? ''))}</small></span><span class="m">${esc(verbTime(vb))}</span>${i < 9 ? `<span class="key">${i + 1}</span>` : ''}</button>`;
}

function renderFirePop(d, v) {
  const f = v.fire,
    light = lightVerb(v),
    fire = fireFeature(v),
    fuels = fuelVerbs(v);
  const lit = !!f?.burning && !d.striking; // a strike shows its bar to the end before the fire it lit
  const fx = fireFx();
  fx.setFire(d.striking ? {} : { heatF: f?.temperatureF ?? 0, burning: !!f?.burning, embers: f?.phase === 'Embers' });
  fx.setOpen(true);
  $('fpTitle').textContent = lit ? 'Tend fire' : 'Start fire';
  const other = fire ? fire.menu.filter((x) => x.kind !== 'fuel' && x.kind !== 'fire') : [];
  const otherHtml = other.length
    ? `<div class="fp-sec">${sym('more_horiz')}At the fire</div><div class="menu">${other.map((x) => menuItem(x)).join('')}</div>`
    : '';
  if (!lit) {
    const [tinder, ...rest] = light?.uses ?? [],
      tool = rest.pop(),
      kindling = rest[0];
    const embers = f?.phase === 'Embers' && fuels.length;
    setHtml(
      $('fpLeft'),
      `<div class="fp-ph">${sym('handyman')}<span>Materials</span></div>
      ${
        light?.odds
          ? `<div class="fp-sec">${sym('construction')}Tool</div><div class="fp-item">${img('ui/fire')}<span>${esc(cap(tool ?? light.odds.base))}</span></div>
        ${tinder ? `<div class="fp-sec">${sym('grass')}Tinder</div><div class="fp-item">${img('ui/tinder')}<span>${esc(cap(tinder))}<small>each strike</small></span></div>` : ''}
        ${kindling ? `<div class="fp-sec">${sym('park')}Kindling</div><div class="fp-need">${sym('check_circle')}<span>${esc(cap(kindling))}<small>go on if it catches</small></span></div>` : ''}`
          : `<p class="note">${esc(cap(light?.refused ?? 'No fire-starting tool in the pack.'))}</p>`
      }
      ${embers ? `<div class="fp-sec">${sym('local_fire_department')}Or feed the embers</div><div class="fp-fuels">${fuels.map(fuelRow).join('')}</div>` : ''}
      ${otherHtml}`,
    );
    const o = light?.odds;
    setHtml(
      $('fpRight'),
      o
        ? `<div class="fp-stats">${fpRow('', o.base, pct(o.basePct))}
        ${o.terms.map((t) => fpRow(t.deltaPct >= 0 ? 'plus' : 'minus', t.factor, signed(+(t.deltaPct * 100).toFixed(Math.abs(t.deltaPct) < 0.1 ? 1 : 0), '%'), t.why ?? '')).join('')}
        ${o.capped ? fpRow('', 'Capped', pct(o.totalPct)) : ''}</div>
      <div class="fp-chance"><span>Chance it catches</span><b class="${o.totalPct >= 0.7 ? '' : o.totalPct >= 0.4 ? 'mid' : 'low'}">${pct(o.totalPct)}</b></div>`
        : '',
    );
    if (!d.striking) {
      $('fpPhase').textContent = f ? f.phase : 'No fire';
      $('fpPhase').style.color = '';
      $('fpFill').style.width = d.result && !d.result.good ? $('fpFill').style.width : '0';
      $('fpStage').textContent = d.result ? d.result.text : light && !light.refused ? 'Ready' : '';
    }
    $('fpBar').className = `fp-bar ${d.striking ? '' : d.result ? (d.result.good ? 'ok' : 'fail') : ''}`;
  } else {
    setHtml(
      $('fpLeft'),
      `<div class="fp-ph">${sym('local_fire_department')}<span>Fuel</span></div>
      ${fuels.length ? `<div class="fp-fuels">${fuels.map(fuelRow).join('')}</div>` : '<p class="note">No fuel to hand.</p>'}
      ${otherHtml}
      <p class="note fp-foot">A hotter fire takes bigger wood.</p>`,
    );
    const k = heatK(f.temperatureF),
      warm = v.feels.terms.find((t) => t.name === 'Fire');
    $('fpPhase').textContent = f.phase;
    $('fpPhase').style.color = `rgb(${fireRGB(Math.max(0.3, k))})`;
    setHtml(
      $('fpRight'),
      `<div class="fp-ramp" style="background:${FIRE_GRADIENT}" ${tip('Heat', [`${deg(f.temperatureF)}`])}><i style="left:${k * 100}%"></i></div>
      <div class="fp-stats">${fpRow('', 'Heat', deg(f.temperatureF))}${fpRow('', 'Burning', `${dur(f.fuelHours * 60)} left`)}
        ${f.emberHours > 0 ? fpRow('', 'Embers after', dur(f.emberHours * 60)) : ''}${warm ? fpRow('plus', 'Warms you', signed(Math.round(warm.deltaF), '°F')) : ''}
        ${f.charcoalKg > 0 ? fpRow('', 'Charcoal', `${f.charcoalKg} kg`) : ''}</div>
      ${f.fuel.length ? `<div class="fp-sec">${sym('inventory_2')}In the fire</div><div class="fp-stats">${f.fuel.map((x) => fpRow(x.burning ? 'plus' : '', `${x.name} ${x.kg} kg`, dur(x.hours * 60))).join('')}</div>` : ''}`,
    );
  }
  $('fpProg').hidden = lit;
  const hist = S.strikes.length
    ? `<span class="hist" ${tip('Strikes', [`${S.strikes.filter(Boolean).length} of ${S.strikes.length} caught`])}>${S.strikes.map((s) => `<span class="${s ? 's' : 'f'}"></span>`).join('')}</span>`
    : '';
  setHtml($('fpHist'), hist);
  const canStrike = !lit && light && !light.refused;
  setHtml(
    $('fpActs'),
    `${canStrike ? `<button class="btn btn--primary fp-strike" data-verb="${light.id}" ${S.busy ? 'disabled' : ''}>${d.striking ? 'Striking…' : `Strike <span class="num">(1 min)</span> <span class="key">F</span>`}</button>` : ''}
    <button class="btn" data-act="close">Done <span class="key">Esc</span></button>`,
  );
  setHtml($('fpSound'), sym(isMuted() ? 'volume_off' : 'volume_up', ''));
  $('fpSound').setAttribute('aria-label', isMuted() ? 'Sound off' : 'Sound on');
}

// ---------------------------------------------------------------- the trip card
// A neighbouring tile's trip is a card on the map by that tile, not a sheet: where it goes, how
// long and why in one bar, a segment a part, the fall risk, and Go and what you know of the tile. The walk keys walk without it.

function openTrip(dir) {
  const v = S.view,
    w = walkVerb(v, dir);
  if (!w) return;
  S.selected = { x: v.place.x + DIRS[dir][0], y: v.place.y + DIRS[dir][1] };
  S.trip = dir;
  S.drawer = null;
  render();
}
function closeTrip() {
  S.trip = null;
  S.selected = null;
  render();
}

const TRIP_PART = {
  Walking: ['walking', '#b3a68e'],
  Terrain: ['terrain', '#8a6a3a'],
  Pace: ['pace', '#5f7f8f'],
  'Snow and ground': ['snow', '#c9d6dc'],
};
function renderTripCard() {
  const card = $('tcard'),
    v = S.view,
    dir = S.trip;
  if (!dir || S.busy || v.combat) {
    card.hidden = true;
    return;
  }
  const w = walkVerb(v, dir),
    t = w?.trip;
  if (!w) {
    S.trip = null;
    card.hidden = true;
    return;
  }
  const risk = (trip) => (trip?.risk && Math.round(trip.risk.totalPct * 100) > 0 ? trip.risk : null);
  const bar = t
    ? `<div class="tbar">${t.terms
        .map(
          (x, i) => `<i style="flex:${x.minutes};background:${(TRIP_PART[x.factor] ?? [undefined, '#888'])[1]}"
      ${tip(x.factor, [i === 0 ? `${x.minutes} min` : signed(x.minutes, ' min')])}></i>`,
        )
        .join('')}</div>`
    : '';
  const note = !t
    ? `<p class="risk">${esc(cap(w.refused ?? 'You cannot go that way.'))}</p>`
    : risk(t)
      ? `<p class="risk">Fall risk <b>${pct(t.risk.totalPct)}</b></p>`
      : '';
  const go =
    t && !w.refused
      ? `<button class="act" data-verb="${w.id}">Go <span class="num">${t.totalMinutes} min</span></button>`
      : '';
  const info = `<button class="act quiet info" data-act="tileinfo" aria-label="What you know here" ${tip('What you know here')}>${img('ui/inspect', '')}</button>`;
  card.innerHTML = `<div class="h"><b>${px(t ? cap(t.to) : `Walk ${dir}`)}</b><span class="sub">${esc(dir)}</span>${t && !t.toKnown ? '<span class="sub">unexplored</span>' : ''}
      ${t ? `<span class="num">${t.totalMinutes} min</span>` : ''}<button class="xbtn" data-act="closetrip" aria-label="Close">✕</button></div>
    ${bar}${note}<div class="tbtns">${go}${info}</div>`;
  card.hidden = false;
  placeTripCard();
}
/** Keeps the card on its tile as the camera moves: every frame while it is open. */
function placeTripCard() {
  const card = $('tcard');
  if (card.hidden || !S.trip || !S.selected) return;
  const at = map.screenOf(S.selected.x, S.selected.y),
    m = $('mapArea').getBoundingClientRect();
  if (!at) return;
  const st = $('status').getBoundingClientRect();
  const strip = st.top - m.top < 24 ? st.bottom - m.top : 0; // the vitals along the map's top, however wide
  const p = cardPlace(
    at,
    { w: card.offsetWidth, h: card.offsetHeight },
    { w: m.width, h: m.height, top: strip },
    S.trip === 'north' ? 'above' : 'below',
    map.screenOf(S.view.place.x, S.view.place.y),
  );
  card.style.left = `${p.left}px`;
  card.style.top = `${p.top}px`; // the tile's brackets mark which tile it is for
}
(function follow() {
  requestAnimationFrame(follow);
  if (S.trip) placeTripCard();
})();
document.addEventListener('click', (e) => {
  const b = e.target.closest('[data-act="closetrip"],[data-act="tileinfo"]');
  if (b?.dataset.act === 'closetrip') return closeTrip();
  if (b?.dataset.act === 'tileinfo') {
    const at = S.drawer?.kind === 'here' ? S.view.place : S.selected;
    return openSheet(at.x, at.y);
  }
  // A tap anywhere but the card and the map puts the card away; the map's own tap picks another tile.
  if (S.trip && !e.target.closest('#tcard, #world')) {
    S.trip = null;
    S.selected = null;
    renderTripCard();
  }
});

/** The tile openSheet looked at, as its menu: the host builds it in each view while the drawer is open. Who is
 *  opened in it is the drawer's own, kept while they are there. */
function renderPlace(d, v) {
  const menu = v.look?.x === d.x && v.look?.y === d.y ? v.look : null;
  if (!menu) {
    head('ui/location', '');
    return setHtml($('sideBody'), '');
  }
  d.picked = pickOf(menu.actors, d.picked);
  head('ui/location', menu.place, tileMenuChips(menu));
  setHtml(
    $('sideBody'),
    tileMenuBody(menu, {
      now: v.minute,
      picked: d.picked,
      unseen: 'You have never seen this ground.',
      pileOpen: S.pileOpen,
    }),
  );
}
/** Opens a tile's menu: the host builds it for the tile looked at, in this view and each after. */
async function openSheet(x, y) {
  if (S.busy || !S.view) return;
  S.trip = null;
  S.selected = { x, y };
  openDrawer({ kind: 'place', x, y });
  try {
    apply(await client.act({ look: { x, y } }));
  } catch (e) {
    console.error(e);
    toast('ui/warning', String(e.message ?? e));
  }
}

function renderMake(_d, v) {
  head('ui/project', 'Make', '');
  const makes = v.make.filter((x) => x.kind === 'make'),
    abandons = v.make.filter((x) => x.kind === 'abandon'),
    builds = v.make.filter((x) => x.kind === 'build');
  // A repair is one entry per piece it works on: the recipe and the target name it.
  const key = (x) => (x.make.target ? `${x.make.recipe}:${x.make.target}` : x.make.recipe);
  if (!S.makeSel || !makes.some((x) => key(x) === S.makeSel))
    S.makeSel = key(makes.find((x) => !x.refused) ?? makes[0] ?? { make: {} });
  const sel = makes.find((x) => key(x) === S.makeSel);
  let detail = '',
    action = '';
  if (sel) {
    const mk = sel.make;
    // The odds sheet of a recipe: everything to plan, less each outcome's share; what is left is the plain result.
    const sheet = {
      base: 'Goes to plan',
      basePct: 1,
      totalPct: mk.plainPct,
      rawPct: mk.plainPct,
      capped: false,
      terms: mk.outcomes.map((o) => ({
        factor: o.text,
        op: 'add',
        value: -o.odds.totalPct,
        deltaPct: -o.odds.totalPct,
        bonus: !o.failureLike,
        why: o.odds.terms.map((t) => `${t.factor} ×${t.value.toFixed(2)}`).join(', '),
      })),
    };
    detail = `
      ${section(mk.name, oddsSheet(sheet, { title: mk.result.toLowerCase() === mk.name.toLowerCase() ? 'Comes out as planned' : `Comes out as planned: ${mk.result.toLowerCase()}` }), mk.progressPct != null ? `${pct(mk.progressPct)} done` : '')}
      ${section(
        'Takes',
        `<div class="factors">
        ${mk.materials.map((m) => `<div class="kv">${img('ui/materials')}<span>${esc(m)}</span><span class="v"></span></div>`).join('')}
        ${mk.tools.map((t) => `<div class="kv">${img('ui/gear')}<span>A tool for ${esc(t)}</span><span class="v"></span></div>`).join('')}
        ${mk.requires.map((t) => `<div class="kv">${img('ui/warning')}<span>Needs ${esc(t)}</span><span class="v"></span></div>`).join('')}
        <div class="kv">${img('ui/clock')}<span>Work</span><span class="v">${dur(mk.workMinutes)}</span></div></div>`,
      )}
      ${mk.facts?.length ? section(`What ${mk.result.toLowerCase()} is`, `<div class="facts">${mk.facts.map((f) => `<div class="fact"><span>${esc(f.label)}</span><span>${esc(f.value)}</span></div>`).join('')}</div>`) : ''}`;
    action = `<div class="row">${sel.refused ? `<p class="note">${esc(cap(sel.refused))}</p>` : `<button class="act" data-verb="${sel.id}">${px(sel.label)} <span class="num">(${dur(mk.workMinutes)})</span></button>`}</div>
      ${sel.variants && !sel.refused ? `<p class="note">Or choose what goes in:</p>${variantChips(sel)}` : ''}`;
  }
  let lastCat = '';
  const row = (x) =>
    menuItem(x, {
      name: x.make.name,
      sub: x.refused ? '' : dur(x.make.workMinutes),
      lines: x.refused ? [] : [`${pct(x.make.plainPct)} goes to plan`],
      pressed: key(x) === S.makeSel,
      open: `recipe:${key(x)}`,
    });
  const can = makes.filter((x) => !x.refused);
  const list = makes
    .filter((x) => x.refused)
    .map((x) => {
      const cat = x.make.category !== lastCat ? `<div class="cat">${esc(x.make.category)}</div>` : '';
      lastCat = x.make.category;
      return cat + row(x);
    })
    .join('');
  setHtml(
    $('sideBody'),
    `${action}${detail}
    ${builds.length ? section('Build here', `<div class="menu">${builds.map((x) => menuItem(x)).join('')}</div>`) : ''}
    ${abandons.length ? section('Unfinished', `<div class="menu">${abandons.map((x) => menuItem(x)).join('')}</div>`) : ''}
    ${can.length ? section('You can make', `<div class="menu">${can.map(row).join('')}</div>`) : ''}
    ${list ? section(can.length ? 'Other recipes' : 'Recipes', `<div class="menu">${list}</div>`) : ''}`,
  );
}

/** ' fresh' on the Body tab's buttons while isFreshHurt holds for an injury. */
const bodyFresh = () =>
  S.drawer?.kind !== 'body' && S.hurt && S.view.body.injuries.some((i) => isFreshHurt(i, S.hurt.seen)) ? ' fresh' : '';
/** An injury as the body lists it: what and where, then what dealt it on a line of its own. */
const injuryText = (i) =>
  `<span>${esc(i.text)}${i.cause ? `<span class="sub">${esc(cap(i.cause))}</span>` : ''}</span>`;
const freshCls = (i, seen) => (isFreshHurt(i, seen) ? ' fresh' : '');

function renderBody(d, v) {
  const b = v.body;
  if (S.hurt) S.hurt.seen = Math.max(S.hurt.seen, lastHurt(b)); // one that lands while it is open
  head('ui/person', 'Body', '');
  const g = (name, ic, val, color, text, stat, cls = LOW(val)) =>
    `<div class="gauge ${cls}"><span class="name">${name}</span><span class="val">${stat && trendDir(stat) ? `<span class="trend ${trendDir(stat)}">${trendDir(stat) === 'up' ? '▲' : '▼'} ${esc(trendRate(stat))}</span>` : ''}${text}</span>
      ${img(ic)}<span class="vtrack" style="--c:${color}"><i style="width:${Math.round(Math.min(1, Math.max(0, val)) * 100)}%"></i></span></div>`;
  const vit = Object.fromEntries(v.vitals.map((x) => [x.stat, x]));
  const f = v.feels;
  const acts = v.tile.filter((x) => BODY_KINDS.has(x.kind));
  setHtml(
    $('sideBody'),
    `
    ${acts.length ? `<div class="menu">${acts.map((x) => menuItem(x)).join('')}</div>` : ''}
    <div class="sec">
      ${g('Vitality', 'ui/vitality', vit.vitality.pct, '#d97a6a', pct(vit.vitality.pct))}
      ${vit.vitality.details.map((d) => `<p class="note">${esc(d)}</p>`).join('')}
      ${g('Warmth', 'ui/temperature', vit.warmth.pct, '#8fa6b7', `${b.coreTempF.toFixed(1)}°F`, 'warmth')}
      ${g('Food', 'ui/food', vit.food.pct, '#eadfc8', `${Math.round(b.caloriesKcal)} kcal`, 'food')}
      ${g('Water', 'ui/water', vit.water.pct, '#b9d3dc', `${(b.hydrationMl / 1000).toFixed(1)} L`, 'water')}
      ${g('Rest', 'ui/energy', vit.rest.pct, '#eadfc8', pct(b.restedPct), 'rest')}
      ${g('Company', 'ui/company', vit.company.pct, 'var(--company-violet)', pct(vit.company.pct), null, vitalLevel(vit.company))}
      ${b.bloodPct < 0.995 ? g('Blood', 'ui/vitality', b.bloodPct, '#d97a6a', pct(b.bloodPct), null, b.bloodPct < 0.7 ? 'low' : '') : ''}
    </div>
    ${v.alerts.length ? section('Now', `<div class="factors">${v.alerts.map((a) => `<div class="kv minus">${img(a.icon)}<span>${esc(a.text)}${smalls(a.lines)}</span><span class="v"></span></div>`).join('')}</div>`) : ''}
    ${b.effects.length ? section('Effects', `<div class="effects">${b.effects.map((e) => `<span class="eff">${esc(e.name)} <span class="muted num">${pct(e.severity)}</span></span>`).join('')}</div>`) : ''}
    ${b.impaired.length ? section('Impaired', `<div class="caps">${b.impaired.map((c) => `<div class="cap"><span>${esc(c.name)}</span><span class="minibar" style="--c:${c.pct < 0.7 ? 'var(--minus)' : 'var(--bone-2)'}"><i style="width:${c.pct * 100}%"></i></span><span class="num">${pct(c.pct)}</span></div>`).join('')}</div>`) : ''}
    ${b.injuries.length ? section('Injuries', `<div class="factors">${b.injuries.map((i) => `<div class="kv minus${freshCls(i, d.seen)}">${img('ui/blood')}${injuryText(i)}<span class="v"></span></div>`).join('')}</div>`) : ''}
    ${section('Feels like', `<div class="feels"><span class="big">${deg(f.totalF)}</span></div><div class="factors">${feelsShares(f)}</div>`)}
    ${section('Wearing', v.pack.worn.map((gr) => `<div class="slot"><span class="where">${esc(gr.slot ?? '')}</span><span class="nm">${esc(gr.name)}</span><span class="minibar" style="--c:${gr.conditionPct < 0.5 ? 'var(--minus)' : 'var(--lichen)'}"><i style="width:${gr.conditionPct * 100}%"></i></span></div>`).join(''), `${b.clothing.clo} clo`)}
    ${b.skills.length ? section('Skills', b.skills.map((s) => `<div class="kv">${img('ui/confirm')}<span>${esc(s.name)}</span><span class="v">${s.level}</span></div>`).join('')) : ''}`,
  );
}

/** The felt air's shares, opened from its number in the top strip. */
function renderFeels(_d, v) {
  head('ui/temperature', 'Feels like', `<span class="cost num">${deg(v.feels.totalF)}</span>`);
  setHtml($('sideBody'), section('What makes it', `<div class="factors">${feelsShares(v.feels)}</div>`));
}

function renderPack(_d, v) {
  const p = v.pack;
  head('ui/backpack', 'Pack', `<span class="cost num">${p.packKg.toFixed(1)} / ${p.capacityKg} kg</span>`);
  // One list of everything carried and worn; a click opens a row: what it is, then what you can do with it.
  const rows = [
    ...p.stacks.map((s) => ({
      key: `r:${s.resource}`,
      icon: stackIcon(s.kind, s.resource),
      name: s.name,
      amount: s.amount,
      kg: s.kg,
      kind: s.kind,
      facts: s.facts,
      verbs: v.packVerbs.filter((x) => x.resource === s.resource),
    })),
    ...[...p.gear.map((g) => ({ g, worn: false })), ...p.worn.map((g) => ({ g, worn: true }))].map(
      ({ g, worn }, i) => ({
        key: `g:${i}:${g.kind}`,
        icon: 'ui/gear',
        name: g.name,
        amount: worn
          ? `worn${g.slot ? `, ${g.slot.toLowerCase()}` : ''}`
          : g.holds
            ? g.holds
            : g.conditionPct < 1
              ? `${pct(g.conditionPct)} wear left`
              : '',
        kg: g.kg,
        kind: g.category,
        facts: g.facts,
        verbs: v.packVerbs.filter((x) => x.gear === g.kind && (worn ? x.kind === 'takeoff' : x.kind !== 'takeoff')),
      }),
    ),
  ];
  const others = v.packVerbs.filter((x) => !x.resource && !x.gear);
  setHtml(
    $('sideBody'),
    `
    <div class="capacity"><div class="bar"><i style="width:${Math.min(1, p.packKg / p.capacityKg) * 100}%"></i></div></div>
    ${
      rows.length
        ? `<div class="bag">${rows
            .map(
              (
                r,
              ) => `<button class="it kind-${r.kind}" data-act="item" data-key="${esc(r.key)}" aria-expanded="${S.openItem === r.key}">
        ${img(r.icon)}<span>${esc(r.name)}<small>${esc(r.amount)}</small></span><span class="kg">${Names.kg(r.kg)}</span></button>
      ${
        S.openItem === r.key
          ? `<div class="item-open">${r.facts.length ? `<div class="facts">${r.facts.map((f) => `<div class="fact"><span>${esc(f.label)}</span><span>${esc(f.value)}</span></div>`).join('')}</div>` : ''}
        ${r.verbs.length ? `<div class="menu">${r.verbs.map((x) => menuItem(x)).join('')}</div>` : ''}</div>`
          : ''
      }`,
            )
            .join('')}</div>`
        : '<p class="note">Nothing.</p>'
    }
    ${p.projects.length ? section('Unfinished', p.projects.map((pr) => `<div class="it">${img('ui/project')}<span>${esc(pr.name)}</span><span class="kg">${pct(pr.progressPct)}</span></div>`).join('')) : ''}
    ${others.length ? section('Also', `<div class="menu">${others.map((x) => menuItem(x)).join('')}</div>`) : ''}`,
  );
}
const Names = { kg: (kg) => (kg >= 1 ? `${kg.toFixed(1)} kg` : `${Math.round(kg * 1000)} g`) };

function renderLog(_d, v) {
  head('ui/journal', 'Journal', '');
  let day = null;
  const rows = [...v.log]
    .reverse()
    .map((l) => {
      const dd = dayOf(l.minute),
        hdr = dd !== day ? `<div class="day">Day ${dd}</div>` : '';
      day = dd;
      return `${hdr}<div class="e ${l.kind === 'bad' ? 'bad' : l.kind === 'rare' ? 'rare' : ''}"><span class="t">${clock(minuteOfDay(l.minute))}</span>${img(l.icon)}<span>${esc(l.text)}</span></div>`;
    })
    .join('');
  setHtml($('sideBody'), `<div class="log">${rows || '<p class="note">Nothing yet.</p>'}</div>`);
}
// The view gives the clock for now; any other minute is placed by its offset from now.
const minuteOfDay = (m) => S.view.clock.minuteOfDay + (m - S.view.minute);
const dayOf = (m) => S.view.clock.day + Math.floor((S.view.clock.minuteOfDay + (m - S.view.minute)) / 1440);

async function renderSave(d) {
  head('ui/storage', 'Save', '');
  let slot = d.slot;
  if (slot === undefined) {
    d.slot = null;
    slot = null;
    getSave()
      .then((s) => {
        d.slot = s ?? false;
        if (S.drawer === d) renderDrawer();
      })
      .catch(() => {
        d.slot = false;
      });
  }
  setHtml(
    $('sideBody'),
    `
    ${section(
      'In this browser',
      `${slot ? `<div class="slot-meta">Day ${slot.meta.day}, ${esc(slot.meta.time)}<br>${esc(slot.meta.place)}<br><span class="muted">saved ${new Date(slot.savedAt).toLocaleString()}</span></div>` : `<p class="note">${slot === null ? 'Looking…' : 'No save yet.'}</p>`}
      <div class="row"><button class="act" data-act="save">${sym('save')}Save here</button><button class="act quiet" data-act="load" ${slot ? '' : 'disabled'}>${sym('restore')}Load</button></div>`,
    )}
    ${section('As a file', `<div class="row"><button class="act quiet" data-act="download">${sym('download')}Download</button><button class="act quiet" data-act="upload">${sym('upload')}Upload</button></div>`)}
    ${section('Sound', `<div class="row"><button class="act quiet" data-act="sound" aria-pressed="${isMuted()}">${sym(isMuted() ? 'volume_off' : 'volume_up')}${isMuted() ? 'Sound off' : 'Sound on'}</button></div>`)}
    ${collectorAt || playLogOff(store) ? section('Play logs', `<p class="note">${PLAY_LOG_NOTE}</p><div class="row"><button class="act quiet" data-act="playlog" aria-pressed="${!playLogOff(store)}">${sym(playLogOff(store) ? 'cloud_off' : 'cloud_upload')}${playLogOff(store) ? 'Logs off' : 'Logs on'}</button></div>`) : ''}
    ${section('Start again', `<div class="row again"><button class="act quiet" data-act="new">${sym('restart_alt')}New game</button></div>`)}
    ${d.note ? `<p class="note" id="saveNote">${esc(d.note)}</p>` : ''}`,
  );
}

/** The forage ground's feature: the one whose menu holds the forage screen's Keep Walking. */
const isForage = (v, t) => v.forage && t.menu.some((x) => x.id === v.forage.walkVerb);

// The forage screen, the old ForageOverlay in the prototype's style, in two: choose what to look for and how long;
// then the search, its bar and finds as they turn up and the ground, until Done brings back the choice.
function renderForage(d, v) {
  const f = v.forage;
  if (!f) {
    closeDrawer();
    return;
  }
  const focus = forageFocus(f);
  S.forage.focus = focus.focus;
  head('ui/foraging', 'Forage', costChip(dur(S.forage.mins)));
  setHtml($('sideBody'), S.busy || d.done ? forageSearch(d, v, f) : forageChoose(f, focus));
}
function forageChoose(f, focus) {
  return `
    <div class="row"><button class="act" data-verb="${focus.verb}" data-forage="1">Search <span class="num">(${dur(S.forage.mins)})</span> <span class="key">G</span></button><button class="act quiet" data-verb="${f.walkVerb}" ${tip('Keep walking', ['Spend 5 minutes walking the ground, searching it'])}>Keep walking <span class="num">(5 min)</span> <span class="key">K</span></button></div>
    <div class="sec"><span class="label">Look for</span><div class="chips">${f.foci.map((x) => `<button class="chip" data-focus="${x.focus}" aria-pressed="${x.focus === focus.focus}" ${tip(cap(x.focus), [x.hint])}>${img(FOCUS_ICON[x.focus] ?? 'ui/foraging')}${esc(x.focus === 'anything' ? 'General' : cap(x.focus))}</button>`).join('')}</div>
      <p class="note">${esc(focus.hint)}</p></div>
    <div class="sec"><span class="label">How long</span><div class="chips">${(byId(focus.verb)?.durations ?? []).map((m) => `<button class="chip" data-mins="${m}" aria-pressed="${S.forage.mins === m}">${dur(m)}</button>`).join('')}</div></div>`;
}
function forageSearch(d, v, f) {
  const running = S.busy,
    underway = running ? v.underway : d.done?.underway;
  const pack = v.pack,
    full = pack.packKg >= pack.capacityKg - 0.05;
  const ended = !running && d.done && showFindsOf(underway);
  const showFinds = showFindsOf(underway);
  const walked = !running && d.done?.walked;
  const done = showFinds ? Math.min(1, underway.doneMinutes / (underway.totalMinutes || 1)) : walked ? 1 : 0;
  const finds = showFinds ? (underway.finds ?? []) : [];
  const lines =
    !running && d.done?.lines ? d.done.lines : d.logFrom ? v.log.filter((l) => !d.logFrom.has(logKey(l))) : [];
  const rare = lines.filter((l) => l.kind === 'rare'),
    told =
      !running && d.done && !d.done.walked
        ? lines.filter(
            (l) => (l.kind !== 'rare' && l.icon !== 'ui/foraging') || (l.icon === 'ui/foraging' && finds.length === 0),
          )
        : [];
  return `
    <div class="row">${
      running
        ? `<button class="act quiet" data-act="stop">Stop <span class="key">Esc</span></button>`
        : `<button class="act" data-act="foragedone">Done <span class="key">Esc</span></button>`
    }</div>
    <div class="run">
      <div class="runbar ${!running && d.done ? 'ok' : ''}"><span class="fill" style="width:${done * 100}%"></span><span class="ticks10"></span></div>
      <div class="runmeta">${
        running
          ? '<span class="mood wait">Searching</span>'
          : underway?.outcome === 'stopped'
            ? '<span class="mood wait">Stopped</span>'
            : underway && (underway.outcome === 'interrupted' || underway.outcome === 'refused') && underway.reason
              ? `<span class="mood thin">${esc(cap(underway.reason))}</span>`
              : '<span></span>'
      }<span class="num"><span class="${full ? 'minus' : ''}">pack ${pack.packKg.toFixed(1)} / ${pack.capacityKg} kg</span></span></div>
    </div>
    ${ended && finds.length && full ? '<p class="note">Your pack is full: what did not fit is on the ground.</p>' : ''}
    ${
      walked
        ? ''
        : `<div class="found">${finds.length || rare.length ? '' : `<span class="empty">${told.length ? esc(told[told.length - 1].text) : ended ? 'Nothing found this time.' : 'Finds appear here as you search.'}</span>`}
      ${rare.map((l) => `<div class="item rare">${img(l.icon)}<span>${esc(l.text)}</span></div>`).join('')}
      ${finds.map((x) => `<div class="item cat-${x.category}">${img(stackIcon(x.category, x.resource))}${esc(cap(x.name))}<span class="n">${esc(x.quantity)}</span></div>`).join('')}</div>`
    }
    ${
      oddsWhy(f.yield, { base: false }).length
        ? `<p class="note odds-line">Search speed <b class="${f.yield.totalPct < 1 ? 'minus' : 'plus'}">×${f.yield.totalPct.toFixed(2)}</b>${oddsWhy(
            f.yield,
            { base: false },
          )
            .map((w) => `<br>${esc(w)}`)
            .join('')}</p>`
        : ''
    }
    <div class="sec"><div class="sec-h"><span class="label">The ground</span><span class="aside">${esc(f.effort)}</span></div>
      <p class="ground">${f.quality ? `What's left looks <b>${esc(f.quality)}</b>.` : "You haven't foraged here yet."}</p></div>`;
}
/** Done: the search's results give way to the choice, empty of them. */
function forageDone() {
  if (S.drawer?.kind !== 'forage' || S.busy) return;
  Object.assign(S.drawer, { done: null, logFrom: null });
  renderDrawer();
}
const showFindsOf = (underway) => !!underway && underway.kind === 'gather';
/** The chosen focus, or General where the ground does not offer it. */
const forageFocus = (f) => f.foci.find((x) => x.focus === S.forage.focus) ?? f.foci[f.foci.length - 1];
const FOCUS_ICON = {
  fuel: 'ui/sticks',
  food: 'ui/food',
  medicine: 'ui/medicine',
  materials: 'ui/materials',
  anything: 'ui/foraging',
};
document.addEventListener('click', (e) => {
  const b = e.target.closest('[data-focus],[data-mins]');
  if (!b || S.busy) return;
  if (S.drawer?.kind === 'time' && b.dataset.mins) {
    S.mins[S.drawer.verbKind] = +b.dataset.mins;
    return renderDrawer();
  }
  if (S.drawer?.kind !== 'forage') return;
  if (b.dataset.focus) S.forage.focus = b.dataset.focus;
  else S.forage.mins = +b.dataset.mins;
  renderDrawer();
});

/** How long a tile verb with durations has chosen: its own length until one is picked. */
const timeMins = (vb) => (vb.durations.includes(S.mins[vb.kind]) ? S.mins[vb.kind] : vb.minutes);
// A verb whose length is the player's choice: the lengths, then Go.
function renderTime(d, v) {
  const vb = v.tile.find((x) => x.kind === d.verbKind && x.durations);
  if (!vb) {
    closeDrawer();
    return;
  }
  const mins = timeMins(vb),
    forecast = sleepForecast(v.body.coreTempF, vb, mins);
  head(verbIcon(vb), vb.label, costChip(dur(mins)));
  setHtml(
    $('sideBody'),
    `
    <div class="row"><button class="act" data-verb="${vb.id}" data-run-mins="${mins}">${esc(vb.label)} <span class="num">(${dur(mins)})</span>${vb.kind === 'sleep' ? ' <span class="key">Z</span>' : ''}</button></div>
    <div class="sec"><span class="label">How long</span><div class="chips">${vb.durations.map((m) => `<button class="chip" data-mins="${m}" aria-pressed="${m === mins}">${dur(m)}</button>`).join('')}</div>
      ${forecast ? `<p class="note">${esc(forecast)}</p>` : ''}
      ${vb.kind === 'sleep' ? '<p class="note">You wake sooner once fully rested, or if something disturbs you.</p>' : ''}</div>`,
  );
}

function renderUnderway(d, v) {
  // Once done it shows what came of it as it ended: the clock runs on, and the view's activity under way and log with it.
  const underway = d.done ? null : v.underway;
  const done = underway?.doneMinutes ?? 0,
    total = d.done ? d.done.total : underway?.totalMinutes;
  const shown = S.displayMinute != null ? Math.round(S.displayMinute - d.startMinute) : done;
  head(verbIcon({ kind: d.verbKind, label: d.label }), d.label, total ? costChip(dur(total)) : '');
  const f = d.done ? 1 : total ? Math.min(1, Math.max(0, shown) / total) : 0;
  const lines = d.done ? d.done.lines : v.log.filter((l) => !d.logFrom.has(logKey(l)));
  setHtml(
    $('sideBody'),
    `
    <div class="row">${d.done ? `${d.back ? `<button class="act quiet" data-act="back" data-to="${d.back}">Back to making</button>` : ''}<button class="act" data-act="close">Done <span class="key">Esc</span></button>` : `<button class="act quiet" data-act="stop">Stop</button>`}</div>
    <div class="run"><div class="runbar ${d.done ? (d.done.outcome === 'interrupted' || d.done.outcome === 'refused' ? 'fail' : 'ok') : ''}"><span class="fill" style="width:${f * 100}%"></span><span class="ticks10"></span></div>
      <div class="runmeta"><span class="num">${dur(Math.max(0, d.done ? d.done.minutes : shown))}${total && !d.done ? ` of ${dur(total)}` : ''}</span><span>${d.done ? esc(cap(d.done.reason ?? 'done')) : 'under way'}</span></div></div>
    ${lines.length ? section(d.done ? 'What came of it' : 'So far', `<div class="factors">${lines.map((l) => `<div class="kv ${l.kind === 'bad' ? 'minus' : l.kind === 'good' || l.kind === 'rare' ? 'plus' : ''}">${img(l.icon)}<span>${esc(l.text)}</span><span class="v"></span></div>`).join('')}</div>`) : ''}`,
  );
}

// ---------------------------------------------------------------- the fight

function renderCombat() {
  const c = S.view.combat;
  $('world').hidden = !!c;
  $('grid').hidden = !c;
  $('combatside').hidden = !c;
  if (!c) return;
  const units = c.units
    .map(
      (
        u,
      ) => `<div class="unit ${u.inField ? '' : 'out'} ${u.index === c.target ? 'target' : ''}"><img src="${src(u.isPlayer ? 'player' : u.species)}" alt="">
    <span><b>${esc(u.name)}</b><small>${esc(u.condition)}</small>${u.isPlayer ? '' : `<small>${esc(u.state)}</small>`}${u.weapon ? `<small>${esc(u.weapon)}</small>` : ''}${u.inField ? '' : '<small>Out of the fight</small>'}</span>
    <span class="c">${u.team === 0 ? '' : u.index === c.target ? 'target' : ''}</span></div>`,
    )
    .join('');
  const recent = c.lines.slice(-5).reverse();
  setHtml(
    $('combatside'),
    `<div class="side-head">${img('ui/target', 'ico x2')}<h2>Fight</h2><span class="cost num">round ${c.round}</span></div>
    <div class="side-body"><div class="sec"><div class="sec-h"><span class="label">Range</span><span class="zone">${esc(c.zone)}</span></div>
      <p class="note">${c.targetM} m to the target.</p>
      <p class="note">Click the ground to move, up to ${c.moveM} m a round.</p></div>
      ${section('On the ground', `<div class="place-feats">${units}</div>`)}
      ${recent.length ? section('Just now', `<div class="factors">${recent.map((l) => `<div class="kv ${l.kind === 'bad' ? 'minus' : ''}">${img(l.icon)}<span>${esc(l.text)}</span><span class="v"></span></div>`).join('')}</div>`) : ''}</div>`,
  );
}

// ---------------------------------------------------------------- receipt, end of the run, toasts

function showReceipt(r) {
  const lines = r.lines
    .map(
      (l) =>
        `<div class="line ${l.kind === 'bad' ? 'bad' : l.kind === 'rare' ? 'rare' : ''}"><span class="t">${clock(minuteOfDay(l.minute))}</span>${img(l.icon, 'who')}<span>${esc(l.text)}</span><span class="amt"></span></div>`,
    )
    .join('');
  $('veil').innerHTML =
    `<div class="plate receipt" role="dialog" aria-label="${esc(r.title)}"><header><h3>${px(r.title)}</h3>
    <div class="span">${img('ui/clock')}${r.sinceMinute != null ? `${clock(minuteOfDay(r.sinceMinute))} to ${clock(minuteOfDay(r.minute))}` : clock(minuteOfDay(r.minute))}</div>${r.full ? '' : '<div class="span">What you can see for yourself</div>'}</header>
    <div class="lines">${lines || '<p class="note">Nothing changed.</p>'}</div>
    <footer><button class="act" data-act="continue">Continue <span class="key">Space</span></button></footer></div>`;
  setVeil('receipt');
}
/** New game over a run still going: a plate that asks first, so a stray tap cannot end the run. Keep playing
 *  leads; the button that ends the run wakes only after a moment, so the second tap of a double tap lands on nothing. */
const SURE_MS = 600;
async function confirmNew() {
  const v = S.view,
    kept = await getSave().catch(() => null);
  $('veil').innerHTML =
    `<div class="plate end confirm" role="alertdialog" aria-label="Start a new game?"><header>${img('ui/warning', 'ico x2')}<h3>Start a new game?</h3>
    <div class="span muted">Day ${v.clock.day}, ${clock(v.clock.minuteOfDay)}<br>${esc(v.place.name)}</div></header>
    <div class="lines"><div class="line bad"><span class="t"></span>${img('ui/storage', 'who')}<span>${
      kept
        ? `This run ends here. Your save from day ${kept.meta.day}, ${esc(kept.meta.time)} stays in this browser: Load brings it back.`
        : 'This run ends here, and nothing of it is saved.'
    }</span><span></span></div></div>
    <footer><button class="act" data-act="continue">Keep playing</button><button class="act quiet" data-act="newsure" disabled>New game</button></footer></div>`;
  setVeil('confirm');
  setTimeout(() => {
    const b = $('veil').querySelector('[data-act="newsure"]');
    if (b) b.disabled = false;
  }, SURE_MS);
}
/** Puts the veil up as a kind, or takes it down with none. The veil itself stops only the pointer, so behind a run's
 *  end, and the start screen a failed Continue leaves it for, the page is inert: no focus and no key press reaches it. */
function setVeil(kind) {
  const veil = $('veil');
  veil.hidden = !kind;
  veil.dataset.kind = kind;
  for (const behind of [...$('app').children, $('firepop')])
    if (behind !== veil) behind.inert = kind === 'end' || kind === 'start';
}
function closeVeil() {
  if ($('veil').dataset.kind !== 'end') setVeil('');
}

/** A died view starts the death's clock the first time the page sees it: the page renders
 *  again when the facts show and when their buttons wake. Any other view ends it, and the world is heard again at once. */
function followDeath(v) {
  if (v.outcome !== 'died') {
    if (S.dying) {
      S.dying.timers.forEach(clearTimeout);
      S.dying = null;
      fadeWorld(1);
    }
    return;
  }
  S.dying ??= {
    from: performance.now(),
    timers: [
      setTimeout(render, deathEndsMs),
      // The timer, not a second read of the clock, wakes the buttons: a timer may fire a hair early.
      setTimeout(() => {
        if (S.dying) S.dying.awake = true;
        render();
      }, deathEndsMs + SURE_MS),
    ],
  };
}

/** A death plays out first: the map held and washed under an empty veil that takes no input, then the facts.
 *  The end plate's buttons wake only after a moment, so a press made during the hold lands on nothing. */
function renderEnd() {
  const v = S.view,
    veil = $('veil');
  if (v.outcome === 'surviving') {
    veil.classList.remove('dying', 'washed');
    if (veil.dataset.kind === 'end') setVeil('');
    return;
  }
  const died = v.outcome === 'died';
  if (died && !deathAt(dyingMsNow()).facts) {
    veil.innerHTML = '';
    veil.classList.add('dying');
    setVeil('end');
    return;
  }
  const asleep = died && !S.dying?.awake ? ' disabled' : '';
  veil.classList.remove('dying');
  veil.classList.toggle('washed', died);
  const days = v.clock.day;
  // A death is its facts, striped one to a row as ui-rules.md says, and nothing about what to have done.
  const rows = (rs) =>
    rs
      .map(([l, val]) =>
        val
          ? `<div class="fact"><span>${esc(l)}</span><span>${esc(val)}</span></div>`
          : `<div class="fact whole"><span>${esc(l)}</span></div>`,
      )
      .join('');
  const body = died
    ? `</header><div class="death">${deathFacts(v.death)
        .map(
          ([head, rs]) =>
            `${head ? `<div class="facts-head">${esc(head)}</div>` : ''}<div class="facts striped">${rows(rs)}</div>`,
        )
        .join('')}</div>`
    : `<div class="span muted">Day ${days}, ${clock(v.clock.minuteOfDay)}<br>${esc(v.clock.season)}</div></header>
    <div class="lines"><div class="line rare"><span class="t"></span>${img('ui/sun', 'who')}<span>Over the mountains, with ${days} ${days === 1 ? 'day' : 'days'} behind you. The run is won.</span><span></span></div>
      <div class="line"><span class="t"></span>${img('ui/location', 'who')}<span>${esc(v.place.name)}</span><span></span></div></div>`;
  veil.innerHTML = `<div class="plate end ${v.outcome}" role="dialog"><header>${img(died ? 'body' : 'overlook', 'ico x2')}<h3>${died ? 'You died' : 'You crossed the pass'}</h3>
    ${body}
    <footer><button class="act" data-act="new"${asleep}>New game</button><button class="act quiet" data-act="resume"${asleep}>Continue from your last save</button></footer></div>`;
  setVeil('end');
}

/** A note in the narrative pane, in the page's own words: it never covers the map or the menus. */
let noteSeq = 0,
  noteT = 0;
const NOTE_MS = 4000; // a fresh note stands out this long
function toast(ic, text) {
  S.notes.push({ icon: ic, text, minute: S.view?.minute ?? 0, seq: ++noteSeq, at: performance.now() });
  S.notes = S.notes.slice(-6);
  if (!S.view) return;
  renderNarrative();
  clearTimeout(noteT);
  noteT = setTimeout(() => S.view && renderNarrative(), NOTE_MS);
}
/** An injury landing: the screen's edge flashes and the map shakes, both as hard as hurtNews says the blow was, and the
 *  hurt sound plays; for frostbite, kind 'cold', white-blue and thinner. */
function hurtFlash(kind, severity) {
  const f = $('hurt');
  f.style.setProperty('--hurt-peak', String(0.35 + 0.65 * severity));
  f.style.setProperty('--hurt-spread', `${Math.round(14 + 30 * severity)}px`);
  f.style.animationDuration = `${600 + 1200 * severity}ms`;
  f.classList.remove('on');
  void f.offsetWidth;
  f.classList.toggle('cold', kind === 'cold');
  f.classList.add('on');
  map.shake(severity);
  play(kind === 'cold' ? 'hurtCold' : 'hurt');
}
function shake(id) {
  const b = document.querySelector(`[data-verb="${id}"]`);
  if (b) {
    b.classList.remove('shake');
    void b.offsetWidth;
    b.classList.add('shake');
  }
}

// ---------------------------------------------------------------- tips

// A mouse shows a tip on hover. A finger has no hover: a tap on something that only has a tip
// pins it, and the next tap anywhere only puts it away, so it never walks or acts.
const ftip = $('ftip');
let pinned = false,
  swallow = false;
function showTip(el) {
  const [title, ...lines] = el.dataset.tip.split('|');
  ftip.innerHTML = `<div class="t">${px(title)}</div>${lines
    .map((l) => {
      const m = /^([gbmw]):(.*)$/.exec(l);
      return `<div class="${m ? m[1] : ''}">${esc(m ? m[2] : l)}</div>`;
    })
    .join('')}`;
  ftip.hidden = false;
  const r = el.getBoundingClientRect(),
    w = ftip.offsetWidth,
    h = ftip.offsetHeight;
  // Placed by a transform, so a tip moving from one thing to the next is not a layout shift.
  const x = Math.max(8, Math.min(innerWidth - w - 8, r.left + r.width / 2 - w / 2)),
    y = Math.min(innerHeight - h - 8, r.top - h - 8 < 8 ? r.bottom + 8 : r.top - h - 8);
  ftip.style.transform = `translate(${x}px, ${y}px)`;
}
function hideTip() {
  ftip.hidden = true;
  pinned = false;
}
document.addEventListener('pointerover', (e) => {
  if (e.pointerType !== 'mouse') return;
  const el = e.target.closest('[data-tip]');
  if (el) showTip(el);
  else hideTip();
});
// Each touch decides afresh whether it only puts a tip away, so a swipe, whose pan ends in pointercancel
// with no click to swallow, never leaves the next tap swallowed.
document.addEventListener(
  'pointerdown',
  (e) => {
    if (e.pointerType === 'mouse') return;
    swallow = pinned;
    if (pinned) hideTip();
  },
  true,
);
document.addEventListener(
  'pointercancel',
  () => {
    swallow = false;
  },
  true,
);
document.addEventListener(
  'click',
  (e) => {
    if (swallow) {
      swallow = false;
      e.stopPropagation();
      e.preventDefault();
    }
  },
  true,
);
document.addEventListener('pointerup', (e) => {
  if (e.pointerType === 'mouse' || swallow) return;
  const el = e.target.closest('[data-tip]');
  if (el && !el.closest('button, [data-verb], [data-open], [data-act], [data-sheet]')) {
    showTip(el);
    pinned = true;
  }
});

// ---------------------------------------------------------------- the map's hover and click

const tipEl = $('tip');
function hoverTile(t, e) {
  if (!t || !S.view) {
    tipEl.hidden = true;
    return;
  }
  const m = S.view.map,
    code = m.known[t.y * m.width + t.x];
  const named = m.named.find((n) => n.x === t.x && n.y === t.y);
  const rows = [];
  if (code !== '.') {
    const p = m.places.find((q) => q.x === t.x && q.y === t.y);
    if (p?.fire) rows.push(`${img(p.fire === 'Embers' || p.fire === 'Cold' ? 'embers' : 'fire')}Fire: ${esc(p.fire)}`);
    if (p?.station) rows.push(`${img(p.stationIcon)}${esc(p.stationWhat)}, ${p.station}`);
    if (p?.shelter) rows.push(`${img('shelter')}${esc(p.shelter)}`);
    if (p?.bedding) rows.push(`${img('bed')}${esc(p.bedding)}`);
    for (const s of m.sightings.filter((s) => s.x === t.x && s.y === t.y)) {
      rows.push(
        `${img(s.species)}${s.name ? esc(s.name) : `${s.count > 1 ? `${s.count} × ` : ''}${esc(s.species.split('/').pop())}`}`,
      );
      rows.push(`${img('ui/clock')}Seen ${ago(S.view.minute - s.minute)}`);
      if (s.activity) rows.push(`${img(s.activityIcon)}${esc(s.activity)}`);
    }
    const dir = dirTo(S.view.place, t),
      w = dir && walkVerb(S.view, dir);
    if (w?.trip) rows.push(`${img('ui/clock')}${w.trip.totalMinutes} min to cross`);
    if (w?.trip?.risk && Math.round(w.trip.risk.totalPct * 100) > 0)
      rows.push(`${img('ui/warning')}Fall risk ${pct(w.trip.risk.totalPct)}`);
    if (!map.inSight(t.x, t.y)) rows.push('<span class="muted">as you last saw it</span>');
  }
  tipEl.innerHTML = `<div class="t">${px(named?.name ?? (code === '.' ? 'Unexplored' : cap(map.terrainName(code, t.x, t.y))))}</div>${rows.map((r) => `<div class="r">${r}</div>`).join('')}`;
  const r = $('mapArea').getBoundingClientRect();
  tipEl.style.left = `${e.clientX - r.left}px`;
  tipEl.style.top = `${e.clientY - r.top - 14}px`;
  tipEl.hidden = false;
}
function clickTile(t) {
  if (S.busy || !S.view) return;
  cue('tick');
  const here = S.view.place;
  S.trip = null;
  if (t.x === here.x && t.y === here.y) return openDrawer({ kind: 'here' });
  const dir = dirTo(here, t);
  if (dir) return openTrip(dir);
  openSheet(t.x, t.y);
}
/** How far in from each of the map's edges what covers it reaches, in CSS px: a status strip
 *  along its top, and an open drawer, wherever the layout put it, as the largest part of the map it leaves clear. */
function mapCoverPx() {
  const m = $('mapArea').getBoundingClientRect(),
    st = $('status').getBoundingClientRect(),
    d = $('drawer');
  const top = st.width > m.width / 2 && st.top - m.top < 24 ? Math.max(0, st.bottom - m.top) : 0;
  const strip = top ? [[0, 0, m.width, top]] : [];
  if (d.hidden) return { top, right: 0, bottom: 0, left: 0, rects: strip };
  const r = d.getBoundingClientRect();
  return {
    ...clearOf(m, r, top),
    rects: [...strip, [r.left - m.left, r.top - m.top, r.right - m.left, r.bottom - m.top]],
  };
}
// The body heard, on the map's clock: the heart beats with the red at the map's edge.
const bodySound = createBodySound(),
  listener = createListener();
// A death holds what was last heard of the body, its breath fading with the world and the heart only its last beats.
let bodyHeard = SILENCE;
const hearBody = ({ feel, dtS, beat, beatGain, dyingMs }) => {
  if (dyingMs != null) {
    const { worldPct } = deathAt(dyingMs);
    fadeWorld(worldPct);
    bodySound.update({
      ...bodyHeard,
      breath: { ...bodyHeard.breath, level: bodyHeard.breath.level * worldPct },
      heart: 0,
    });
    if (beat) bodySound.beat(beatGain);
    return;
  }
  bodyHeard = S.view?.outcome === 'surviving' ? listener.step(feel, S.walking, dtS) : SILENCE;
  bodySound.update(bodyHeard);
  if (beat) bodySound.beat();
};
/** The arrows down now, which pan the map. */
const arrows = heldArrows();
/** Whether an open panel keeps the arrows for itself, as ui-rules.md's "A panel holds the page" says. */
const panelHolds = () => !$('veil').hidden || (S.drawer && !(S.busy && showsWork()));
const map = createMap($('world'), () => ({ ...S, coverPx: mapCoverPx(), panDir: panelHolds() ? null : arrows.dir() }), {
  onHover: hoverTile,
  onClick: clickTile,
  onBody: hearBody,
});
createGrid($('grid'), () => S, {
  cover: mapCoverPx,
  onCell: (c) => {
    const mv = S.view?.combat?.actions.find((a) => a.kind === 'fight-move');
    if (mv && !S.busy) run(mv.id, { to: c });
  },
});

// ---------------------------------------------------------------- keys

const MODIFIERS = new Set(['Shift', 'Control', 'Alt', 'Meta', 'CapsLock']);

// Let go of what the page can't see released: a key let go in another window, and on a Mac one let go under Cmd.
window.addEventListener('blur', () => arrows.clear());
document.addEventListener('keyup', (e) => (e.key === 'Meta' ? arrows.clear() : arrows.release(e.key)));

document.addEventListener('keydown', (e) => {
  const saveChord = isSaveKey(e);
  if (saveChord) e.preventDefault(); // never the browser's own save dialog, whatever the page is doing
  if (!S.view || S.loading || (!saveChord && (e.metaKey || e.ctrlKey || e.altKey))) return;
  const v = S.view,
    k = e.key;
  if (!$('veil').hidden) {
    const does = veilKey($('veil').dataset.kind, k);
    // a key held since before the dialog came up is no answer to it
    if (does === 'keep' || e.repeat) return;
    closeVeil();
    if (does === 'close') {
      e.preventDefault();
      return;
    }
  }
  if (!saveChord && keepsKeys(e.target, k)) return;
  if (playtest && k.toLowerCase() === 'n' && !e.repeat) {
    markLog();
    return;
  }
  const walk = saveChord ? undefined : walkDir(k);
  if (!walk && !MODIFIERS.has(k)) S.nextWalk = null;
  if (k === 'Escape' && S.drawer?.striking) {
    fireFx().skip();
    return;
  }
  if (k === 'Escape') {
    if (S.busy && (showsWork() || S.run)) S.stop = true;
    else if (S.trip) closeTrip();
    else if (S.drawer?.kind === 'forage' && S.drawer.done) forageDone();
    else closeDrawer();
    return;
  }
  if (isArrow(k)) {
    if (panelHolds() || v.combat) return;
    e.preventDefault();
    if (!e.repeat) arrows.press(k);
    return;
  }
  // A walk key pressed during a walk is kept, the last one only, for when the walk lands. A held key's repeats are
  // not: they walk on as they come once nothing is under way, and stop with the key.
  if (walk && S.busy && S.pressed?.kind === 'walk' && !v.combat) {
    if (!e.repeat) S.nextWalk = walk;
    return;
  }
  if (S.busy || v.combat) return;
  if (saveChord) {
    if (S.drawer?.kind !== 'save') openDrawer({ kind: 'save' });
    return;
  }
  if (walk) {
    const w = walkVerb(v, walk);
    if (w) run(w.id); // a refused walk toasts its reason
    return;
  }
  const key = k.toLowerCase();
  if (S.drawer?.kind === 'fire' && /^[1-9]$/.test(k) && v.fire?.burning) {
    const vb = fuelVerbs(v)[+k - 1];
    if (vb) run(vb.id);
    return;
  }
  if (key === 'enter' && S.trip) {
    const w = walkVerb(v, S.trip);
    if (w) run(w.id);
  } else if (key === 'f') {
    const light = lightVerb(v);
    if (S.drawer?.kind === 'fire' && light && !v.fire?.burning) run(light.id);
    else openDrawer({ kind: 'fire' });
  } else if (S.drawer?.kind === 'forage' && S.drawer.done && (key === 'g' || key === 'k')) {
    /* the results show no Search: Done first */
  } else if (key === 'g') {
    if (S.drawer?.kind === 'forage') run(forageFocus(v.forage).verb, { minutes: S.forage.mins });
    else if (v.forage) openDrawer({ kind: 'forage' });
  } else if (key === 'k') {
    if (S.drawer?.kind === 'forage' && v.forage) run(v.forage.walkVerb);
  } else if (key === 'z') {
    const s = v.tile.find((x) => x.kind === 'sleep');
    if (s?.durations && !s.refused) {
      if (S.drawer?.kind === 'time' && S.drawer.verbKind === 'sleep') run(s.id, { minutes: timeMins(s) });
      else openDrawer({ kind: 'time', verbKind: 'sleep' });
    } else if (s) run(s.id);
  } else if (key === ' ') {
    e.preventDefault(); // not a press of the focused button, nor a scroll
    const s = v.tile.find((x) => x.kind === 'wait');
    if (s) run(s.id);
  } else if (key === 'm') S.drawer?.kind === 'make' ? closeDrawer() : openDrawer({ kind: 'make' });
  else if (key === 'x') S.drawer?.kind === 'here' ? closeDrawer() : openDrawer({ kind: 'here' });
  else if (key === 'b') S.drawer?.kind === 'body' ? closeDrawer() : openDrawer({ kind: 'body' });
  else if (key === 'i') S.drawer?.kind === 'pack' ? closeDrawer() : openDrawer({ kind: 'pack' });
  else if (key === 'j') S.drawer?.kind === 'log' ? closeDrawer() : openDrawer({ kind: 'log' });
});

// ---------------------------------------------------------------- saving

const saveName = (day = S.view.clock.day) => `text-survival-day${day}.json`;
const saveMeta = () => ({
  day: S.view.clock.day,
  time: clock(S.view.clock.minuteOfDay),
  place: S.view.place.name,
  build: buildId,
});
async function doSave() {
  const bytes = await client.save();
  await putSave(bytes, saveMeta());
  openDrawer({ kind: 'save', note: `Saved: day ${S.view.clock.day}, ${clock(S.view.clock.minuteOfDay)}.` });
}
async function doLoad() {
  const s = await getSave();
  if (!s) return toast('ui/warning', 'No save in this browser');
  await loadBytes(s.bytes, `Loaded: day ${s.meta.day}, ${s.meta.time}.`);
}
async function doDownload() {
  download(await client.save(), saveName());
}
async function doUpload() {
  const bytes = await upload();
  if (bytes) await loadBytes(bytes, 'Loaded the file.');
}
/** Holds the idle clock while a game is started or loaded, its minute in flight answered first. */
async function loading(work) {
  S.loading = true;
  clearTimeout(walkSaveTimer); // the walk it waited on was the last game's
  walkUnsavedAt = null;
  try {
    await S.idle;
    return await work();
  } finally {
    S.loading = false;
    S.idleHeld = false;
    S.savedMinute = null; // the game's clock is another now
  }
}

async function loadBytes(bytes, note) {
  try {
    const v = await loading(() => client.load(bytes));
    setVeil('');
    S.strikes = [];
    S.notes = [];
    S.hurt = null;
    apply(v);
    openDrawer({ kind: 'save', note });
  } catch (e) {
    toast('ui/warning', `Could not load: ${e.message}`);
  }
}

// ---------------------------------------------------------------- the playtest log, ?log

/** A mark in the log, its wall-clock time shown on the chip a while, to say into the voice memo. */
let markedAt = null,
  markT = 0;
function markLog() {
  markedAt = playtest.mark();
  clearTimeout(markT);
  markT = setTimeout(() => {
    markedAt = null;
    renderLogChip();
  }, 4000);
  renderLogChip();
}

/** The recording chip: how many calls are logged, a mark, and the log as a file. */
function renderLogChip() {
  if (!playtest) return;
  let chip = $('logChip');
  if (!chip) {
    chip = Object.assign(document.createElement('div'), { id: 'logChip', className: 'plate logchip' });
    $('mapArea').append(chip);
  }
  const s = playtest.sink,
    posting = logging.endpoint
      ? [`${s.failures && s.sent < playtest.entries.length ? 'Not posting' : 'Posted'} ${s.sent}`]
      : [];
  chip.innerHTML = `<span class="rec${markedAt ? ' marked' : ''}" ${tip('Playtest log', [`${playtest.entries.length} entries`, ...posting, s.lastError ?? 'N marks the moment'])}>${markedAt ? `Marked ${markedAt}` : `REC ${playtest.entries.length}`}</span>
    <button class="act quiet" data-act="mark">Mark <span class="key">N</span></button><button class="act quiet" data-act="logfile">Log file</button>`;
}

// ---------------------------------------------------------------- the play log, posting

/** Where this build posts the play log, or null: read once, for the notice and the switch in Save. */
let collectorAt = null;
collector.then((u) => {
  collectorAt = u;
});

/** Turns posting off now, or back on from the next load: a page that stopped has forgotten what it had. */
function togglePlayLog() {
  const off = !playLogOff(store);
  setPlayLogOff(store, off);
  if (off) log?.stopPosting();
  S.drawer.note = off ? 'Play logs are off in this browser.' : 'Play logs go out again from the next load.';
  renderDrawer();
}

/** The press, for the play log: a control by what it does, else the map or the box it fell in. */
function pressedWhat(el) {
  const b = el.closest?.('[data-verb],[data-open],[data-act],[data-focus],[data-mins]');
  if (b) {
    const d = b.dataset;
    if (d.act) return `act:${d.act}`;
    if (d.open) return `open:${d.open}`;
    if (d.verb) return `verb:${d.verb}`;
    return d.focus ? `focus:${d.focus}` : `mins:${d.mins}`;
  }
  if (el.id === 'world' || el.id === 'grid') return 'map';
  const box = el.closest?.('[id]');
  return box ? `in:${box.id}` : 'page';
}
document.addEventListener('pointerdown', (e) => log?.ui({ click: pressedWhat(e.target) }), { capture: true });

const PLAY_LOG_NOTE = 'Anonymous logs of play go to the developer, to make the game better.';
let readyNoted = false;
/** The first moment the page takes input, in ms since the page was asked for. */
function noteReady(at) {
  if (readyNoted) return;
  readyNoted = true;
  log?.ui({ ready: Math.round(performance.now()), at });
}

// ---------------------------------------------------------------- render and start

function render() {
  if (!S.view) return;
  followDeath(S.view);
  hear();
  renderTop();
  renderStatus();
  renderPanels();
  renderDock();
  renderCombat();
  renderDrawer();
  renderTripCard();
  renderNarrative();
  renderEnd();
  renderLogChip();
  markPressed();
}

async function newGame(seed) {
  S.starting = true;
  try {
    await startNew(seed);
  } finally {
    S.starting = false;
  }
}

async function startNew(seed) {
  setVeil('');
  S.drawer = null;
  S.strikes = [];
  S.notes = [];
  S.selected = null;
  S.hurt = null;
  await clearAutosave().catch((e) => console.warn('clearing the autosave', e)); // Continue never brings back the run this one replaces
  apply(await loading(() => firstView(seed)));
  $('loading').hidden = true;
  gameReady();
}

/** A new game's first view. With the Advanced option on, the settling pass runs first, on the generation screen. */
async function firstView(seed) {
  if (!worldGen.settle) return client.newGame({ seed, ...worldGen });
  $('loading').hidden = false;
  $('loadingTitle').textContent = 'Settling the valley';
  $('loadingNote').textContent = 'Making the world';
  $('loadingBar').hidden = false;
  $('gen').hidden = false;
  const stop = new AbortController(),
    button = $('genStop');
  button.disabled = true; // it wakes only after a moment, so the second tap of New game lands on nothing
  setTimeout(() => {
    button.disabled = stop.signal.aborted;
  }, SURE_MS);
  button.onclick = () => {
    stop.abort();
    button.disabled = true;
  };
  let began = null;
  try {
    return await client.newGame(
      { seed, ...worldGen },
      (p) => {
        began ??= performance.now(); // the clock starts with the pass, not with building the world
        const lines = settlingProgress(p);
        $('loadingNote').textContent = lines.day;
        $('genMarching').textContent = lines.marching;
        $('genCrossed').textContent = lines.crossed;
        $('genDied').textContent = lines.died;
        $('genLeft').textContent = stop.signal.aborted
          ? 'Stopping'
          : settleTimeLeft(p.donePct, p.days, performance.now() - began);
        $('loadingBar').firstElementChild.style.width = lines.width;
      },
      stop.signal,
    );
  } finally {
    $('loadingBar').hidden = true;
    $('gen').hidden = true;
    button.onclick = null;
  }
}

// ---------------------------------------------------------------- the start: straight in, or Continue / New game

let gameReady = () => {};
const aGame = new Promise((r) => {
  gameReady = r;
}); // window.ui.ready: settles once there is a game to look at
let buildId = 'unknown';

let walkSaveTimer = 0,
  walkUnsavedAt = null; // when the first walk since the last save landed
/** Autosaves once the player has stood still WALK_SAVE_MS since the last walk landed, or waits as long again while
 *  anything is under way. A tab put away saves at once, or once the walk under way lands: the page may not come back. */
function saveWhenStill() {
  clearTimeout(walkSaveTimer);
  walkSaveTimer = setTimeout(() => {
    walkSaveTimer = 0;
    if (S.busy || S.pressing || S.idle || S.loading) saveWhenStill();
    else autosave(S.view, true);
  }, WALK_SAVE_MS);
}
document.addEventListener('visibilitychange', () => {
  if (document.hidden && walkSaveTimer && !S.busy && !S.pressing && !S.idle && !S.loading) autosave(S.view, true);
});

/** After a verb, when nothing is under way and the run goes on: the autosave slot. A failure says nothing over the verb's result.
 *  A refused verb changed nothing and saves nothing, unless `walked`: the walks before it are still to save. */
async function autosave(v, walked = false) {
  if (!v.underway?.finished || (v.underway.outcome === 'refused' && !walked) || v.combat || v.outcome !== 'surviving')
    return;
  clearTimeout(walkSaveTimer); // this save writes what a walk's pending one would
  walkSaveTimer = 0;
  walkUnsavedAt = null;
  const meta = saveMeta(); // read now: the page takes presses again while the save is written, and a press changes S.view
  S.savedMinute = v.minute;
  try {
    await putAutosave(await client.save(), meta);
  } catch (e) {
    console.warn('autosave', e);
  }
}

/** Continue: the newest save, then the other if that one will not load, as a save from an older build may not. */
async function resume() {
  const saves = await savesNewestFirst();
  for (const s of saves) {
    try {
      S.strikes = [];
      S.notes = [];
      S.hurt = null;
      apply(await loading(() => client.load(s.bytes)));
      setVeil('');
      gameReady();
      return;
    } catch (e) {
      console.warn('continue', e);
    }
  }
  showStart(
    saves.length
      ? `That save is from an older build${saves[0].meta.build ? ` (${saves[0].meta.build.slice(0, 7)})` : ''} and will not load here. Download it to keep it, or start a new game.`
      : 'No save in this browser.',
  );
}

/** The new-game screen's world-generation choices, kept for every new game this page starts: the URL's to begin with. */
const worldGen = worldGenFrom(params);

/** The Advanced section: shut until opened, as a first-time player has no need of it. */
const advanced = () =>
  `<div class="adv"><button class="mi adv-row" data-act="advanced" aria-expanded="false"><span></span><span>Advanced</span>${sym('chevron_right', 'adv-chev')}</button>
  <div class="adv-body" id="advBody" hidden>
    <label class="adv-opt"><span>People at your camp<small>Who made it through the crossing with you.</small></span><input type="number" min="0" max="${CAMP_MAX}" inputmode="numeric" data-gen="camp" value="${worldGen.camp}"></label>
    <label class="adv-opt"><span>Starting season</span><select data-gen="season">${SEASONS.map((s) => `<option value="${s}"${s === worldGen.season ? ' selected' : ''}>${s}</option>`).join('')}</select></label>
    <label class="adv-opt"><input type="checkbox" data-gen="settle" ${worldGen.settle ? 'checked' : ''}><span>Settle the valley first<small>A band marches for the crossing before you arrive. Takes minutes.</small></span></label>
    <label class="adv-opt"><span>Days to settle</span><input type="number" min="1" max="${WORLD_GEN_MAX}" inputmode="numeric" data-gen="days" data-settle value="${worldGen.days}" ${worldGen.settle ? '' : 'disabled'}></label>
    <label class="adv-opt"><span>Band size</span><input type="number" min="1" max="${WORLD_GEN_MAX}" inputmode="numeric" data-gen="people" data-settle value="${worldGen.people}" ${worldGen.settle ? '' : 'disabled'}></label>
  </div></div>`;

function openAdvanced(row) {
  const open = row.getAttribute('aria-expanded') !== 'true';
  row.setAttribute('aria-expanded', String(open));
  $('advBody').hidden = !open;
}

$('veil').addEventListener('change', (e) => {
  const key = e.target.dataset?.gen;
  if (!key) return;
  if (key === 'settle') {
    worldGen.settle = e.target.checked;
    for (const n of $('veil').querySelectorAll('[data-settle]')) n.disabled = !worldGen.settle;
  } else if (key === 'season') worldGen.season = e.target.value;
  else if (key === 'camp') e.target.value = worldGen.camp = worldGenNumber(e.target.value, worldGen.camp, 0, CAMP_MAX);
  else e.target.value = worldGen[key] = worldGenNumber(e.target.value, worldGen[key]);
});

async function showStart(note = '') {
  const s = (
    await savesNewestFirst().catch((e) => {
      console.warn('reading saves', e);
      return [];
    })
  )[0];
  $('loading').hidden = true;
  $('veil').innerHTML =
    `<div class="plate end start" role="dialog" aria-label="Text Survival"><header>${img('fire', 'ico x2')}<h3>Text Survival</h3>
    <div class="span muted">Separated from the tribe in the crossing. Your goal is to cross the dangerous mountain pass in the east.</div></header>
    <div class="lines">${s ? `<div class="line"><span class="t"></span>${img('ui/storage', 'who')}<span>Day ${s.meta.day}, ${esc(s.meta.time)}<br>${esc(s.meta.place)}<br><span class="muted">saved ${new Date(s.savedAt).toLocaleString()}</span></span><span></span></div>` : ''}
      ${note ? `<p class="note">${esc(note)}</p>` : ''}
      ${(await collector) ? `<p class="note muted">${PLAY_LOG_NOTE} Turn them off under Save.</p>` : ''}</div>
    ${advanced()}
    <footer>${s && !note ? '<button class="act" data-act="resume">Continue</button>' : ''}<button class="act ${s && !note ? 'quiet' : ''}" data-act="new">New game</button>
      ${note && s ? '<button class="act quiet" data-act="downloadsave">Download the save</button>' : ''}</footer></div>`;
  setVeil('start');
  noteReady('start');
}

async function start() {
  const t0 = performance.now();
  buildId = await build().catch(() => 'unknown');
  try {
    if (!startsAtOnce(params)) {
      await showStart();
      return aGame;
    }
    S.view = await firstView(+(params.get('seed') ?? 1));
    if (params.get('scenario')) S.view = await client.scenario(params.get('scenario'));
    S.hurt = hurtNews(null, S.view).marks;
    S.drawPos = { x: S.view.place.x, y: S.view.place.y };
    render();
    S.loading = false;
    $('loading').hidden = true;
    console.log(`ready in ${Math.round(performance.now() - t0)} ms`);
    noteReady('game');
  } catch (e) {
    $('loading').classList.add('err');
    $('loadingNote').textContent = String(e.message ?? e);
    throw e;
  }
}
window.ui.ready = start();
idleT = setTimeout(idleTick, IDLE_MS);
window.ui.run = run;
window.ui.apply = apply;
window.ui.openDrawer = openDrawer;
window.ui.hoverTile = hoverTile;
window.ui.render = render;
window.ui.loadBytes = loadBytes;
window.ui.doSave = doSave;
window.ui.doLoad = doLoad;
window.ui.openTrip = openTrip;
window.ui.openSheet = openSheet;
window.ui.map = map;
window.ui.allVerbs = () => allVerbs(S.view);
