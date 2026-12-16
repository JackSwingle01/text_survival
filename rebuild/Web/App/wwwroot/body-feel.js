// The body as the map and the sound show it (documentation/review/2026-12-07-game-feel.md, idea 1): each feeling 0 to 1.
// It reads the Sim's own lines (its effects and deprivations, each already 0 to 1 from where the Sim starts it) and adds
// no physiology; the curves are the look tuned in the Body Feel prototype.

const clamp = (x, a = 0, b = 1) => Math.max(a, Math.min(b, x));
/** 0 at a, 1 at b, eased at both ends; a may be above b. */
const smooth = (a, b, x) => {
  const u = clamp((x - a) / (b - a));
  return u * u * (3 - 2 * u);
};
const severity = (v, name) => v.body.effects.find((e) => e.name === name)?.severity ?? 0;

/** The cold shows from a little above where the Sim starts shivering (97°F) and is full by 89.5°F. */
const COLD_FROM_F = 98.2,
  COLD_FULL_F = 89.5;
/** A fire warming the body by this much (the Fire term of how the air feels) shows fully. */
const FULL_WARMTH_F = 20;
/** The fire's glow is none where the air feels this mild without it, and full where it feels this cold. */
const MILD_F = 60,
  COLD_AIR_F = 35;

/** Asleep, the world is heard through sleep, dull: what carries is the wind's and the fire's low end. */
export const SLEEP_MUFFLE_LEVEL = 0.7;

/** Whether the player is asleep: a sleep chosen, or one the body fell into, still under way. */
export const asleepIn = (v) => v.underway?.kind === 'sleep' && !v.underway.finished;

/** What the body feels like now. walking: the walk being shown on the map. */
export function feelOf(v, { walking = false } = {}) {
  const core = v.body.coreTempF,
    c = smooth(COLD_FROM_F, COLD_FULL_F, core),
    cold = 1 - (1 - c) ** 2;
  const fireF = v.feels.terms.find((t) => t.name === 'Fire')?.deltaF ?? 0;
  // the glow is relief, so it fades as the air without the fire is mild, and is none while the body is too hot
  const overheated = severity(v, 'Sweating') > 0 || severity(v, 'Hyperthermia') > 0;
  const warm = overheated ? 0 : clamp(fireF / FULL_WARMTH_F) * smooth(MILD_F, COLD_AIR_F, v.feels.totalF - fireF);
  const shiver = severity(v, 'Shivering'),
    severe = smooth(0, 0.5, severity(v, 'Hypothermic'));
  const spent = severity(v, 'Tired'),
    thirst = severity(v, 'Thirsty'),
    starve = severity(v, 'Hungry');
  const bleed = smooth(0.98, 0.5, v.body.bloodPct);
  return {
    frost: cold * (1 - 0.6 * warm),
    warm,
    severe,
    shiver,
    spent,
    thirst,
    starve,
    bleed,
    muffle: Math.max(
      smooth(95.5, 88, core),
      spent * 0.55,
      bleed * 0.45,
      thirst * 0.2,
      asleepIn(v) ? SLEEP_MUFFLE_LEVEL : 0,
    ),
    heartBpm: 72 + 70 * bleed + 25 * thirst + 18 * spent + 10 * shiver - 42 * smooth(93, 86, core),
    heart: Math.max(bleed, severe, smooth(0.7, 0.96, spent) * 0.7, thirst * 0.45),
    // a fit body breathes about 12 a minute at rest and 16 on an easy walk
    breathPerMin: 12 + (walking ? 4 : 0) + 7 * shiver + 9 * spent - 6 * smooth(92, 87, core),
    // heard only when something is wrong: a fine body walking breathes unheard
    breath: clamp(
      Math.max(
        shiver * 0.7,
        spent * 0.9,
        thirst * 0.3,
        bleed * 0.6,
        cold * 0.35,
        walking ? 0.3 * Math.max(cold, spent, starve) : 0,
      ),
    ),
  };
}

/** A body that feels nothing: before the first view, and after death. */
export const NOTHING = Object.freeze(
  feelOf({ body: { coreTempF: 98.6, bloodPct: 1, effects: [] }, feels: { totalF: 70, terms: [] } }),
);

/** The steps at which a body sound comes back to notice. */
export const STEPS = [0.15, 0.35, 0.6, 0.85];
/** How long a noticed body sound takes to fade to a third, in seconds: gone in about 15. */
const GETTING_USED_S = 6;

/** Noticing one body sound: it comes in when its strength rises a step, fades as you get used to it, and comes in again
 *  only if it gets worse again or eased back a step first. Returns how much it is heard, 0 to 1. */
export function createNoticing() {
  let step = 0,
    heard = 0;
  return {
    update(strength, dtS) {
      const now = STEPS.filter((l) => strength > l).length;
      if (now > step) {
        step = now;
        heard = 1;
      } else if (step > 0 && strength < STEPS[step - 1] - 0.08) step--;
      heard *= Math.exp(-dtS / GETTING_USED_S);
      return heard;
    },
    /** Brought back to notice whatever the step: a walk ending winded. */
    renew(level) {
      heard = Math.max(heard, level);
    },
    get heard() {
      return heard;
    },
  };
}
