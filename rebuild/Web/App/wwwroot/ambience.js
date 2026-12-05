// The sounds that hold as long as their conditions do: wind (deadened by falling snow), rain, the fire on the tile, footsteps.
// ambienceOf reads them from the view (what the player perceives, nothing more); mixOf turns them into levels;
// createAmbience plays those levels, fading slowly so a day passing under Wait changes the air smoothly.
import { onReady, loop, glide, every, rand, hit } from './sound.js';
import { CUES } from './cues.js';
import { heatK } from './fire-fx.js';

/** What the ambient sound follows, from the view and the page: page.walking is the walk being shown on the map,
 *  page.firePopup the fire popup open (it sounds the fire itself). */
export function ambienceOf(v, { walking = false, firePopup = false } = {}) {
  return {
    windMph: v.clock.windMph,
    sheltered: v.feels.terms.some(t => t.name === 'Shelter'),
    falling: v.clock.falling,
    fallingPct: v.clock.fallingPct,
    fireLevel: v.fire?.burning && !firePopup ? Math.max(0.1, heatK(v.fire.temperatureF)) : 0,
    asleep: v.job?.kind === 'sleep' && !v.job.finished,
    walking,
  };
}

/** The wind's speed at which its sound is loudest. */
const LOUDEST_WIND_MPH = 40;
/** Under a shelter the wind is heard through it: quieter, and only its low end. */
const SHELTER_WIND_PCT = 0.35;
/** The wind whistles only past this share of its loudest. */
const WHISTLE_FROM = 0.35;
/** Asleep, the world is heard faintly. */
const ASLEEP_PCT = 0.3;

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
    fireGain: a.fireLevel ? 0.05 + 0.18 * a.fireLevel : 0,
    fireHz: 250 + 450 * a.fireLevel,
    cracklesPerSec: a.fireLevel ? 0.5 + 4 * a.fireLevel : 0,
    steps: a.walking,
    busGain: a.asleep ? ASLEEP_PCT : 1,
  };
}

const SILENT = mixOf({ windMph: 0, sheltered: false, falling: 'none', fallingPct: 0, fireLevel: 0, asleep: false, walking: false });
const FADE_S = 1.5;
/** How often the random layers (drops, crackles) roll for a sound. */
const ROLL_MS = 50;

export function createAmbience() {
  let mix = SILENT, L = null;
  function apply() {
    if (!L) return;
    glide(L.bus.gain, mix.busGain, 2);
    glide(L.hiss.g.gain, mix.rainGain * 0.5, FADE_S);
    glide(L.wash.g.gain, mix.rainGain, FADE_S);
    glide(L.bed.g.gain, mix.fireGain, FADE_S); glide(L.bed.f.frequency, mix.fireHz, FADE_S);
  }
  const gust = () => {
    glide(L.wind.g.gain, mix.windGain * rand(0.45, 1.15), 1.2); glide(L.wind.f.frequency, mix.windHz * rand(0.6, 1.1), 1.5);
    glide(L.whistle.g.gain, mix.whistleGain * rand(0.2, 1), 1.6); glide(L.whistle.f.frequency, rand(500, 950), 2);
  };

  onReady(E => {
    L = { bus: E.bus.ambient, wind: loop('brown', 'lowpass', 300), whistle: loop('white', 'bandpass', 700, { q: 28 }),
      hiss: loop('pink', 'highpass', 5000), wash: loop('pink', 'bandpass', 2200, { q: 0.6 }), bed: loop('brown', 'lowpass', 400) };
    every(1200, 3800, gust);
    every(ROLL_MS, ROLL_MS, () => {
      if (Math.random() < mix.dropsPerSec * ROLL_MS / 1000) hit({ f0: rand(1500, 4500), q: 3, gain: rand(0.02, 0.07), dur: 0.02, pan: rand(-0.6, 0.6), bus: 'ambient' });
      if (Math.random() < mix.cracklesPerSec * ROLL_MS / 1000) hit({ f0: rand(1200, 5200), q: rand(2, 6), gain: rand(0.03, 0.14) * (0.5 + mix.fireGain * 4), dur: rand(0.015, 0.06), pan: rand(-0.3, 0.3), bus: 'ambient' });
    });
    let side = 1;
    every(480, 580, () => { if (mix.steps) { side = -side; CUES.step(0.15 * side); } });
    apply(); gust();
  });
  return {
    /** Follows these conditions (ambienceOf), or silence for null. */
    update(a) { mix = a ? mixOf(a) : SILENT; apply(); },
  };
}
