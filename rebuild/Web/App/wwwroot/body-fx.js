// The body written over the map's edges (body-feel.js's feelings): one row per look, painted in this order over the
// world and under the map's vignette. A new feeling is a new row. The numbers are the look tuned in the Body Feel
// prototype. Only the map moves (ui-rules.md, "The map is the world"): a shiver's twitch, a blow's shake.

const clamp = (x, a = 0, b = 1) => Math.max(a, Math.min(b, x));

/** A radial ramp over the whole screen, an ellipse reaching the mid-edges at 1: clear inside r0, full by r1. */
function ramp(ctx, w, h, r0, r1, inner, outer) {
  ctx.save();
  ctx.translate(w / 2, h / 2);
  ctx.scale(w / 2, h / 2);
  const g = ctx.createRadialGradient(0, 0, Math.max(0, r0), 0, 0, Math.max(r0 + 0.01, r1));
  g.addColorStop(0, inner);
  g.addColorStop(1, outer);
  ctx.fillStyle = g;
  ctx.fillRect(-2, -2, 4, 4);
  ctx.restore();
}
function blend(ctx, op, paint) {
  ctx.globalCompositeOperation = op;
  paint();
  ctx.globalCompositeOperation = 'source-over';
}

export const LAYERS = [
  {
    name: 'Hunger drains the whole picture',
    from: 'starve',
    paint: (ctx, w, h, k) =>
      blend(ctx, 'saturation', () => {
        ctx.fillStyle = `rgba(128,128,128,${0.85 * k})`;
        ctx.fillRect(0, 0, w, h);
      }),
  },
  {
    name: 'Thirst drains the edges',
    from: 'thirst',
    paint: (ctx, w, h, k) =>
      blend(ctx, 'saturation', () =>
        ramp(ctx, w, h, 1.35 - 1.05 * k, 1.45 - 0.5 * k, 'rgba(128,128,128,0)', `rgba(128,128,128,${k})`),
      ),
  },
  {
    name: 'Deep cold turns the world blue',
    from: 'severe',
    paint: (ctx, w, h, k) =>
      blend(ctx, 'color', () => {
        ctx.fillStyle = `rgba(80,135,205,${0.6 * k})`;
        ctx.fillRect(0, 0, w, h);
      }),
  },
  {
    name: 'Cold creeps in blue from the edges',
    from: 'frost',
    paint: (ctx, w, h, k) => {
      blend(ctx, 'multiply', () =>
        ramp(ctx, w, h, 1.2 - 0.95 * k, 1.55 - 0.6 * k, 'rgba(255,255,255,0)', `rgba(70,125,200,${0.45 + 0.4 * k})`),
      );
      ramp(ctx, w, h, 1.35 - 1.1 * k, 1.75 - 0.85 * k, 'rgba(150,195,240,0)', `rgba(150,195,240,${0.28 * k})`);
    },
  },
  {
    name: "A fire's warmth glows amber at the edges",
    from: 'warm',
    paint: (ctx, w, h, k, now, o) => {
      const flicker = o.reduce ? 1 : 0.94 + 0.06 * Math.sin(now / 600) * Math.sin(now / 230 + 1); // lasts: a slow waver
      blend(ctx, 'multiply', () =>
        ramp(
          ctx,
          w,
          h,
          1.2 - 0.55 * k,
          1.6 - 0.25 * k,
          'rgba(255,255,255,0)',
          `rgba(235,165,100,${0.55 * k * flicker})`,
        ),
      );
      blend(ctx, 'screen', () =>
        ramp(ctx, w, h, 1.25 - 0.55 * k, 1.6 - 0.2 * k, 'rgba(224,136,48,0)', `rgba(224,128,40,${0.6 * k * flicker})`),
      );
    },
  },
  {
    name: 'Exhaustion closes the edges in',
    from: 'spent',
    paint: (ctx, w, h, k) =>
      ramp(ctx, w, h, 1.35 - 1.0 * k, 1.55 - 0.55 * k, 'rgba(0,0,0,0)', `rgba(4,6,8,${0.95 * k})`),
  },
  {
    name: 'Lost blood pulses red with the heart',
    from: 'bleed',
    paint: (ctx, w, h, k, _now, o) =>
      ramp(
        ctx,
        w,
        h,
        1.3 - 0.65 * k,
        1.55 - 0.3 * k,
        'rgba(110,8,8,0)',
        `rgba(120,10,10,${(0.25 + 0.55 * (o.reduce ? 0.5 : o.pulse)) * k})`,
      ),
  },
];

/** Paints every layer whose feeling shows. pulse: the heartbeat, 1 on a beat and falling away. */
export function drawBody(ctx, w, h, feel, now, { pulse = 0, reduce = false } = {}) {
  for (const l of LAYERS) {
    const k = clamp(feel[l.from]);
    if (k > 0.005) l.paint(ctx, w, h, k, now, { pulse, reduce });
  }
}

/** The heartbeat's clock, which the red pulse and the heartbeat's sound share: beat is true on the frame it lands.
 *  forced, true or false: whether a beat lands this frame, set from elsewhere (a death's last beats, death.js). */
export function createPulse() {
  let phase = 0,
    pulse = 0;
  return {
    step(feel, dtS, forced = null) {
      phase += (dtS * feel.heartBpm) / 60;
      pulse *= Math.exp(-dtS * 5);
      const beat = forced ?? phase >= 1;
      if (beat) {
        phase %= 1;
        pulse = 1;
      }
      return { beat, pulse };
    },
  };
}

/** A shiver: now and then a one-pixel twitch of the walker, more often the harder it shivers, never a blur. */
export function createTwitch() {
  let next = 0,
    x = 0;
  return {
    at(feel, now, reduce) {
      if (reduce || feel.shiver <= 0) return 0;
      if (now >= next) {
        next = now + 70 + Math.random() * 60;
        x = Math.random() < feel.shiver * 0.5 ? (Math.random() < 0.5 ? -1 : 1) : 0;
      }
      return x;
    },
  };
}

/** The walk's bob with an empty pack (its sprite rises |sin| of the time over this many ms a radian, this many CSS px)
 *  and with a full one: slower and deeper under the load. */
const BOB_LIGHT = { msPerRad: 80, px: 2 },
  BOB_LADEN = { msPerRad: 130, px: 3.5 };
/** The bob at a pack this full (pack kg / capacity), overloaded as full. */
export function bobOf(fill) {
  const t = Math.min(1, Math.max(0, fill));
  return {
    msPerRad: BOB_LIGHT.msPerRad + (BOB_LADEN.msPerRad - BOB_LIGHT.msPerRad) * t,
    px: BOB_LIGHT.px + (BOB_LADEN.px - BOB_LIGHT.px) * t,
  };
}
/** How full the pack is (PackDto): its kg over its capacity, 0 for none. */
export const packFill = (pack) => (pack?.capacityKg > 0 ? pack.packKg / pack.capacityKg : 0);
/** The walker's bob, in CSS px up: its phase runs on at the pace of the pack's fill, so a change of pace never jumps
 *  the sprite. Standing, or under reduced motion, it is 0. */
export function createBob() {
  let phase = 0;
  return {
    at(fill, walking, dtMs, reduce) {
      if (!walking || reduce) return 0;
      const b = bobOf(fill);
      phase = (phase + dtMs / b.msPerRad) % (2 * Math.PI);
      return Math.abs(Math.sin(phase)) * b.px;
    },
  };
}

/** A blow lands as hard as it was (0 a graze, 1 nearly dying, hitSeverity in body-feel.js): the world's drawing shakes
 *  further and longer the harder, and near death a white blink of shock, then the world held dark a beat. Only the
 *  drawing moves: the camera, and so the steadiness checks, never do. */
const shakePx = (sev) => 2 + 12 * sev,
  shakeMs = (sev) => 200 + 450 * sev;
/** Near death's shock: how long the white blink, and how long the dark beat after it, in ms. */
const SHOCK_WHITE_MS = 120,
  SHOCK_DARK_MS = 980;
export function createShake() {
  let from = -Infinity,
    sev = 0;
  return {
    start(now, severity = 0.5) {
      from = now;
      sev = clamp(severity);
    },
    at(now, reduce) {
      const left = 1 - (now - from) / shakeMs(sev);
      if (reduce || left <= 0 || left > 1) return { x: 0, y: 0 };
      const a = shakePx(sev) * left;
      return { x: Math.round((Math.random() * 2 - 1) * a), y: Math.round((Math.random() * 2 - 1) * a) };
    },
    /** Near death only: a fill over the world this frame, or null. */
    shock(now) {
      const el = now - from;
      if (sev < 1 || el < 0) return null;
      if (el < SHOCK_WHITE_MS) return `rgba(255,240,230,${0.55 * (1 - el / SHOCK_WHITE_MS)})`;
      if (el < SHOCK_WHITE_MS + SHOCK_DARK_MS)
        return `rgba(4,6,8,${0.45 * Math.sin((Math.PI * (el - SHOCK_WHITE_MS)) / SHOCK_DARK_MS)})`;
      return null;
    },
  };
}

/** Spent: now and then the eyes close for a moment, heavy-lidded rather than shut (it repeats while spent, so it stays
 *  quiet). Returns how dark, 0 to BLINK_DARK. */
const BLINK_MS = 500,
  BLINK_DARK = 0.35;
export function createBlink() {
  let next = 0,
    until = 0;
  return {
    at(feel, now, reduce) {
      if (reduce || feel.spent < 0.55) {
        next = 0;
        return 0;
      }
      if (!next) next = now + 2500 + Math.random() * 4000 * (1.6 - feel.spent);
      if (now > next) {
        until = now + BLINK_MS;
        next = 0;
      }
      if (now >= until) return 0;
      const u = 1 - (until - now) / BLINK_MS;
      return BLINK_DARK * (u < 0.3 ? u / 0.3 : u < 0.45 ? 1 : 1 - (u - 0.45) / 0.55);
    },
  };
}

/** The time constant of the sleep's dark coming in and clearing. */
const SLEEP_FADE_S = 0.35;

/** The sleep's dark over the map, 0 to 1, eased in and out by a step each frame; reduced motion puts it there at
 *  once. */
export function createSleep() {
  let level = 0;
  return {
    step(asleep, dtS, reduce) {
      const want = asleep ? 1 : 0;
      level = reduce ? want : want + (level - want) * Math.exp(-dtS / SLEEP_FADE_S);
      return level;
    },
  };
}
