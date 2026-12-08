// The sounds that hold as long as their conditions do: wind (deadened by falling snow), rain, the fire on the tile, footsteps.
// ambienceOf reads them from the view (what the player perceives, nothing more); mixOf turns them into levels;
// createAmbience plays those levels on beds started once, fading slowly so a day passing under Wait changes the air smoothly.
import { onReady, loop, glide, every, rand, hit } from './sound.js';
import { CUES } from './cues.js';
import { createFireSound } from './fire-sound.js';
import { heatK } from './fire-fx.js';
import { asleepIn } from './body-feel.js';

/** What the ambient sound follows, from the view and the page: page.walking is the walk being shown on the map,
 *  page.firePopup the fire popup open (it sounds the fire itself). */
export function ambienceOf(v, { walking = false, firePopup = false } = {}) {
  return {
    windMph: v.clock.windMph,
    sheltered: v.feels.terms.some(t => t.name === 'Shelter'),
    falling: v.clock.falling,
    fallingPct: v.clock.fallingPct,
    fireLevel: v.fire?.burning && !firePopup ? Math.max(0.1, heatK(v.fire.temperatureF)) : 0,
    asleep: asleepIn(v),
    walking,
  };
}

/** The wind's speed at which its sound is loudest. */
const LOUDEST_WIND_MPH = 40;
/** Under a shelter the wind is heard through it: quieter, and only its low end. */
const SHELTER_WIND_PCT = 0.35;
/** The wind whistles only past this share of its loudest. */
const WHISTLE_FROM = 0.35;
/** A fire on the tile is heard at this share of the fire popup's loudness. */
const FIRE_ON_TILE_PCT = 1 / 3;
/** Asleep, the world is heard faintly (and dull: body-feel.js SLEEP_MUFFLE_LEVEL). */
const ASLEEP_PCT = 0.3;
/** How long the world takes to fade as sleep comes, and to come back on waking (time constants, s). */
const FALL_ASLEEP_S = 2, WAKE_S = 0.4;

/** Each layer's level from what it follows. Gusts, drops and crackles vary around these. */
export function mixOf(a) {
  const wind = Math.min(1, a.windMph / LOUDEST_WIND_MPH);
  const snow = a.falling === 'snow' || a.falling === 'blizzard', rain = a.falling === 'rain';
  // Falling snow makes no sound of its own: it deadens the rest, the wind duller and quieter the harder it falls.
  const heard = snow ? 0.8 - 0.4 * a.fallingPct : 1;
  return {
    windGain: wind * 0.5 * (a.sheltered ? SHELTER_WIND_PCT : 1) * heard,
    windHz: (a.sheltered ? 160 + 120 * wind : 200 + 650 * wind) * heard,
    whistleGain: a.sheltered ? 0 : Math.max(0, wind - WHISTLE_FROM) ** 2 * 0.9 * heard * heard,
    rainGain: rain ? 0.03 + 0.06 * a.fallingPct : 0,
    dropsPerSec: rain ? 4 + 12 * a.fallingPct : 0,
    fireLevel: a.fireLevel,
    fireLoudnessPct: a.fireLevel ? FIRE_ON_TILE_PCT : 0,
    steps: a.walking,
    busGain: a.asleep ? ASLEEP_PCT : 1,
    busFadeS: a.asleep ? FALL_ASLEEP_S : WAKE_S,
  };
}

/** The whistle's pitch between gusts. */
const WHISTLE_HZ = 700;
const SILENT = mixOf({ windMph: 0, sheltered: false, falling: 'none', fallingPct: 0, fireLevel: 0, asleep: false, walking: false });
const FADE_S = 1.5;
/** How often the rain's drops roll for a sound. */
const ROLL_MS = 50;

export function createAmbience() {
  let mix = SILENT, L = null;
  // The gust under way: a change of conditions glides the wind to it at once, and a new gust changes it.
  let gusting = { gainFactor: 0.8, hzFactor: 0.85, whistleFactor: 0.6, whistleHz: WHISTLE_HZ };
  const fire = createFireSound('ambient');
  const blow = () => {
    glide(L.wind.g.gain, mix.windGain * gusting.gainFactor, 1.2); glide(L.wind.f.frequency, mix.windHz * gusting.hzFactor, 1.5);
    glide(L.whistle.g.gain, mix.whistleGain * gusting.whistleFactor, 1.6); glide(L.whistle.f.frequency, gusting.whistleHz, 2);
  };
  const gust = () => { gusting = { gainFactor: rand(0.45, 1.15), hzFactor: rand(0.6, 1.1), whistleFactor: rand(0.2, 1), whistleHz: rand(500, 950) }; blow(); };
  function apply() {
    if (!L) return;
    glide(L.bus.gain, mix.busGain, mix.busFadeS);
    fire.set(mix.fireLevel, mix.fireLoudnessPct);
    glide(L.hiss.g.gain, mix.rainGain * 0.5, FADE_S);
    glide(L.wash.g.gain, mix.rainGain, FADE_S);
    blow();
  }

  onReady(E => {
    L = { bus: E.bus.ambient, wind: loop('brown', 'lowpass', 300), whistle: loop('white', 'bandpass', WHISTLE_HZ, { q: 28 }),
      hiss: loop('pink', 'highpass', 5000), wash: loop('pink', 'bandpass', 2200, { q: 0.6 }) };
    every(1200, 3800, gust);
    every(ROLL_MS, ROLL_MS, () => {
      if (Math.random() < mix.dropsPerSec * ROLL_MS / 1000) hit({ f0: rand(1500, 4500), q: 3, gain: rand(0.02, 0.07), dur: 0.02, pan: rand(-0.6, 0.6), bus: 'ambient' });
    });
    let side = 1;
    every(480, 580, () => { if (mix.steps) { side = -side; CUES.step(0.15 * side); } });
    apply();
  });
  return {
    /** Follows these conditions (ambienceOf), or silence for null. */
    update(a) { mix = a ? mixOf(a) : SILENT; apply(); },
  };
}
