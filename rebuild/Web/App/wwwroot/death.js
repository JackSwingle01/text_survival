// A death as the page plays it (documentation/review/2026-12-07-game-feel.md, idea 9): the map held where it fell, the
// world's sound fading out while the heart slows to one last beat, then silence; the picture washed in the cause's
// colour; then the facts. DEATH is the one table of its timing; deathAt and beatsIn read it (pure, tested); map.js
// paints the wash and keeps the beats, main.js fades the sound and shows the facts.

const clamp = (x, a = 0, b = 1) => Math.max(a, Math.min(b, x));

/** The sequence, in ms from the death. fade: the world's sound, 1 to 0. beat: one heartbeat, each fainter and further
 *  apart, the last one after the world has gone. wash: the cause's colour over the picture, 0 to 1. facts: the end
 *  screen. */
export const DEATH = Object.freeze([
  { step: 'fade', from: 0, ms: 3600 },
  { step: 'beat', from: 300, gain: 0.8 },
  { step: 'beat', from: 1300, gain: 0.65 },
  { step: 'beat', from: 2600, gain: 0.5 },
  { step: 'beat', from: 4300, gain: 0.38 },
  { step: 'wash', from: 4900, ms: 2400 },
  { step: 'facts', from: 7600 },
]);
const only = name => DEATH.find(s => s.step === name);
const FADE = only('fade'), WASH = only('wash'), FACTS = only('facts');
const BEATS = DEATH.filter(s => s.step === 'beat');
/** When the sequence is over: the facts show, and nothing more is heard. */
export const deathEndsMs = FACTS.from;

const progress = (s, ms) => s.ms ? clamp((ms - s.from) / s.ms) : ms >= s.from ? 1 : 0;
const ease = u => u * u * (3 - 2 * u);

/** Where the sequence is, ms after the death: world, how loud the world still is (0 to 1); wash, how far the picture
 *  is washed (0 to 1); facts, whether the end screen shows. Reduced motion: the wash is whole the moment it starts. */
export function deathAt(ms, reduce = false) {
  return {
    world: 1 - ease(progress(FADE, ms)),
    wash: reduce ? (ms >= WASH.from ? 1 : 0) : ease(progress(WASH, ms)),
    facts: ms >= FACTS.from,
  };
}

/** The beats that land in [t0, t1) ms after the death, each { from, gain }. */
export const beatsIn = (t0, t1) => BEATS.filter(b => b.from >= t0 && b.from < t1);

/** The washes: cold white-blue, blood red, hunger and thirst grey. paint(ctx, w, h, k) lays one over the picture. */
const WASHES = {
  cold: { name: 'cold', paint(ctx, w, h, k) {
    blend(ctx, 'color', `rgba(185,215,245,${0.75 * k})`, w, h);
    blend(ctx, 'screen', `rgba(205,225,245,${0.45 * k})`, w, h);
  } },
  blood: { name: 'blood', paint(ctx, w, h, k) {
    blend(ctx, 'color', `rgba(170,20,16,${0.7 * k})`, w, h);
    blend(ctx, 'multiply', `rgba(150,30,24,${0.55 * k})`, w, h);
  } },
  grey: { name: 'grey', paint(ctx, w, h, k) {
    blend(ctx, 'saturation', `rgba(128,128,128,${k})`, w, h);
    blend(ctx, 'source-over', `rgba(60,62,64,${0.35 * k})`, w, h);
  } },
};
function blend(ctx, op, fill, w, h) {
  ctx.globalCompositeOperation = op; ctx.fillStyle = fill; ctx.fillRect(0, 0, w, h); ctx.globalCompositeOperation = 'source-over';
}

/** The wash for a death's cause, as the view names it (ViewBuilder.DeathOf): cold for the cold; grey for thirst and
 *  starvation; red for blood loss, wounds and every accident, and for a cause the page does not know. */
export function washOf(cause) {
  const c = String(cause ?? '').toLowerCase();
  return c === 'the cold' ? WASHES.cold : c === 'thirst' || c === 'starvation' ? WASHES.grey : WASHES.blood;
}
