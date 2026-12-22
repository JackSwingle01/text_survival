// The map: drawn from what the player knows, never from the world. Explored ground in
// colour where it is in sight now, desaturated where it is only remembered, dark where it was never
// seen. Fires, shelters and animals are drawn as last seen, with their age when out of sight.
// The ground itself is terrain.js: one art pixel per CSS pixel, so cells are CELL wide on every
// screen and stay crisp at a device pixel ratio of 1 or 2.
import { icon, ago, cameraTarget, pannedCamera, panStep, placeIcons, walkerAt } from './util.js';
import { createTerrain, TERRAIN } from './terrain.js';
import { CELL } from './terrain-core.js';
import { createGround, worldState } from './ground-state.js';
import { fireGlow, fireRGB, heatK, phaseHeatK } from './fire-fx.js';
import { feelOf, asleepIn } from './body-feel.js';
import {
  drawBody,
  createPulse,
  createTwitch,
  createShake,
  createBlink,
  createSleep,
  createBob,
  packFill,
} from './body-fx.js';
import { createSky } from './sky.js';
import { createDarkness, flamesSeen, POOL_RADIUS_TILES } from './darkness.js';
import { deathAt, beatsIn, washOf } from './death.js';
/** How fast a held arrow pans, in CSS px a second whatever the zoom, as a drag's px are. */
const PAN_PX_S = 600;
const reduce = matchMedia('(prefers-reduced-motion: reduce)').matches;

/** state(): { view, displayMinute, drawPos: {x,y}, walking, coverPx: {top,right,bottom,left,rects}, selected: {x,y}|null,
 *  panDir: {x,y}|null, the unit vector held arrows pan the map along,
 *  dying: {from}|null }, from being the performance.now() of the death.
 * onBody({ feel, dtS, beat, beatGain, dying }): each frame, how the body feels and whether its heart beat, which the
 * body's sound hears and the map's red pulses with; while dying, the beat is one of death.js's last beats, at beatGain, and
 * dyingMs is the time since the death. A death holds the map: the walker where it fell, the camera on its aim then. */
export function createMap(canvas, state, { onHover, onClick, onBody = () => {} }) {
  const ctx = canvas.getContext('2d');
  const TS = CELL,
    terrain = createTerrain(),
    ground = createGround((code) => TERRAIN[code]);
  // `rest` is where in cells the camera means to look, `cam` where it looks this frame, easing toward it.
  let dpr = 1,
    cam = null,
    rest = null,
    hover = null,
    flakes = [],
    last = performance.now();
  let visible = new Set(),
    visibleFor = null;
  // A drag or a held arrow pans the view off the player by `pan` cells, `framed` being what the last frame showed; it
  // goes back when the player moves. `returning` is a walk begun while it was panned.
  let pan = { x: 0, y: 0 },
    panFor = null,
    framed = null,
    panning = false,
    wasWalking = false,
    returning = false,
    drag = null,
    dragged = false;
  // The wheel or a pinch steps the zoom; the world is drawn at CELL and scaled, so the art keeps its pixels.
  const ZOOMS = [0.5, 0.75, 1, 1.5, 2];
  let zoomIndex = ZOOMS.indexOf(1),
    pinch = null;
  const touches = new Map();
  // How the body feels, read once a view, and the movements it puts into the map.
  let feel = null,
    feelFor = null,
    feelWalking = null;
  const pulse = createPulse(),
    twitch = createTwitch(),
    shake = createShake(),
    blink = createBlink(),
    sleep = createSleep(),
    bob = createBob();
  const sky = createSky(),
    darkness = createDarkness();
  // A death: where the walker stood when it came, and how many ms into it the last frame was.
  let heldAt = null,
    dyingBeforeMs = 0;

  function resize() {
    const r = canvas.getBoundingClientRect();
    dpr = Math.min(2, devicePixelRatio || 1);
    canvas.width = Math.round(r.width * dpr);
    canvas.height = Math.round(r.height * dpr);
    flakes = Array.from({ length: Math.round((r.width * r.height) / 9000) }, () => ({
      x: Math.random() * r.width,
      y: Math.random() * r.height,
      s: 1 + Math.random() * 1.5,
      v: 12 + Math.random() * 20,
    }));
  }
  new ResizeObserver(resize).observe(canvas);

  const sprite = (name, px, py, size, alpha = 1) => {
    const im = icon(name);
    if (!im) return;
    ctx.globalAlpha = alpha;
    ctx.imageSmoothingEnabled = false;
    ctx.drawImage(im, px, py, size, size);
    ctx.globalAlpha = 1;
    darkness.icon(im, px, py, size);
  };
  function label(text, px, py, color = '#eadfc8') {
    ctx.font = '600 15px "Barlow Semi Condensed", "Arial Narrow", sans-serif';
    const w = ctx.measureText(text).width + 10,
      plate = [Math.round(px - w / 2), Math.round(py - 10), Math.round(w), 20];
    ctx.fillStyle = 'rgba(22,17,13,.88)';
    ctx.fillRect(...plate);
    darkness.box(...plate);
    ctx.fillStyle = color;
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText(text, Math.round(px), Math.round(py));
  }
  /** Labels stacked a fact to a line, the last centred at py. */
  function labels(texts, px, py, color) {
    texts.forEach((t, i) => {
      label(t, px, py - (texts.length - 1 - i) * 20, color);
    });
  }
  function brackets(px, py, color) {
    ctx.fillStyle = color;
    const L = 9,
      k = 2;
    for (const [a, b, sx, sy] of [
      [px, py, 1, 1],
      [px + TS, py, -1, 1],
      [px, py + TS, 1, -1],
      [px + TS, py + TS, -1, -1],
    ]) {
      for (const bar of [
        [sx > 0 ? a : a - L, sy > 0 ? b : b - k, L, k],
        [sx > 0 ? a : a - k, sy > 0 ? b : b - L, k, L],
      ]) {
        ctx.fillRect(...bar);
        darkness.box(...bar);
      }
    }
  }

  function frame(now) {
    requestAnimationFrame(frame);
    const S = state(),
      v = S.view;
    const dt = Math.min(0.1, (now - last) / 1000);
    last = now;
    const sleepDark = sleep.step(!!v && asleepIn(v), dt, reduce); // stepped while the map is hidden too, so it is never stale
    const r = canvas.getBoundingClientRect(),
      w = r.width,
      h = r.height;
    if (!v || canvas.hidden || w === 0 || h === 0) return;
    const m = v.map,
      W = m.width,
      H = m.height;
    if (visibleFor !== m.visible) {
      visible = new Set(m.visible);
      visibleFor = m.visible;
    }
    const known = (x, y) => x >= 0 && y >= 0 && x < W && y < H && m.known.charCodeAt(y * W + x) !== 46; // '.'
    const inSight = (x, y) => visible.has(y * W + x);
    const dyingMs = S.dying ? Math.max(0, now - S.dying.from) : null,
      dead = dyingMs != null;
    const holding = dead && heldAt != null; // the death's first frame takes its aim, as any frame does
    if (dead) heldAt ??= { ...S.drawPos };
    else heldAt = null;
    const pos = dead ? heldAt : S.drawPos,
      walking = !dead && S.walking;
    if (feelFor !== v || feelWalking !== walking) {
      feel = feelOf(v, { walking });
      feelFor = v;
      feelWalking = walking;
    }
    // a frame that comes long after the last hears no beat it missed
    const lastBeats = dead ? beatsIn(Math.max(dyingBeforeMs, dyingMs - 150), dyingMs) : [];
    dyingBeforeMs = dyingMs ?? 0;
    const beat = pulse.step(feel, dt, dead ? lastBeats.length > 0 : null);
    onBody({ feel, dtS: dt, beat: beat.beat, beatGain: lastBeats.at(-1)?.gain, dyingMs });

    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.fillStyle = '#0d1216';
    ctx.fillRect(0, 0, w, h);
    const z = ZOOMS[zoomIndex],
      vw = w / z,
      vh = h / z;
    ctx.setTransform(dpr * z, 0, 0, dpr * z, 0, 0);
    const cover = {
      top: S.coverPx.top / z,
      right: S.coverPx.right / z,
      bottom: S.coverPx.bottom / z,
      left: S.coverPx.left / z,
      rects: (S.coverPx.rects ?? []).map((r) => r.map((v) => v / z)),
    };
    const standing = `${pos.x},${pos.y}`;
    const moved = panFor !== standing;
    if (walking !== wasWalking) returning = walking && !!(pan.x || pan.y);
    wasWalking = walking;
    if (moved || walking) {
      pan = { x: 0, y: 0 };
      panFor = standing;
    }
    // ui-rules.md asks for a lazy camera: it moves only to keep the player and the picked tile clear of what covers the map;
    // pannedCamera says how a drag changes that.
    // A walk is the exception, which it follows, and so is the player put somewhere new, which it centres. A walk begun on
    // a panned map is seen from the tile it goes to: following the walker, the camera would come back and then turn round.
    const view = { w: vw, h: vh };
    framed = { cover, view, land: { w: W, h: H } };
    panning = !!S.panDir && !walking && !dead;
    if (panning) {
      const cells = (PAN_PX_S * dt) / (TS * z);
      panBy(S.panDir.x * cells, S.panDir.y * cells);
    }
    const goal = (returning && walkerAt({ ...v.underway, doneMinutes: v.underway.totalMinutes }, 1, 0, v.place)) || pos;
    if (!rest || !holding)
      rest =
        !rest || moved || walking
          ? cameraTarget(goal, cover, TS, view)
          : pannedCamera(rest, pan, S.selected, pos, cover, TS, view);
    const tx = rest.x + pan.x,
      ty = rest.y + pan.y;
    if (!cam) cam = { x: tx, y: ty };
    cam.x += (tx - cam.x) * Math.min(1, dt * 5);
    cam.y += (ty - cam.y) * Math.min(1, dt * 5);
    const ox = Math.round(vw / 2 - cam.x * TS),
      oy = Math.round(vh / 2 - cam.y * TS);
    const x0 = Math.max(0, Math.floor(-ox / TS)),
      y0 = Math.max(0, Math.floor(-oy / TS));
    const x1 = Math.min(W - 1, Math.ceil((vw - ox) / TS)),
      y1 = Math.min(H - 1, Math.ceil((vh - oy) / TS));
    const at = (x, y) => [ox + x * TS, oy + y * TS];
    frame.ox = ox * z;
    frame.oy = oy * z;
    frame.TS = TS * z;
    // A blow shakes the world's drawing only: the camera, and what a tap picks, stay where they are.
    const jolt = shake.at(now, reduce);
    ctx.translate(jolt.x / z, jolt.y / z);
    // the light, eased across the minutes a verb plays
    const light = sky.at(v.clock, v.minute, S.displayMinute);
    darkness.begin(ctx, light.night);
    for (const { x, y } of flamesSeen(v, pos, inSight))
      darkness.pool(ox + (x + 0.5) * TS, oy + (y + 0.5) * TS, POOL_RADIUS_TILES * TS);

    // ground: only what is known is drawn at all
    ground.see(m);
    terrain.draw(ctx, { m, ox, oy, x0, y0, x1, y1, camera: cam, groundStates: ground, look: worldState(v.clock) });
    for (let y = y0; y <= y1; y++)
      for (let x = x0; x <= x1; x++) {
        const [px, py] = at(x, y);
        if (!inSight(x, y)) darkness.outOfSight(px, py, TS);
        if (!known(x, y)) {
          ctx.fillStyle = 'rgba(13,18,22,.96)';
          ctx.fillRect(px, py, TS, TS);
        } else if (!inSight(x, y)) {
          ctx.globalCompositeOperation = 'saturation';
          ctx.fillStyle = 'rgba(128,128,128,.85)';
          ctx.fillRect(px, py, TS, TS);
          ctx.globalCompositeOperation = 'source-over';
          ctx.fillStyle = 'rgba(30,44,58,.34)';
          ctx.fillRect(px, py, TS, TS);
        }
      }
    // a dithered edge where the known meets the unknown
    ctx.fillStyle = 'rgba(13,18,22,.6)';
    for (let y = y0; y <= y1; y++)
      for (let x = x0; x <= x1; x++) {
        if (known(x, y)) continue;
        const [px, py] = at(x, y);
        for (const [dx, dy] of [
          [1, 0],
          [-1, 0],
          [0, 1],
          [0, -1],
        ]) {
          if (!known(x + dx, y + dy)) continue;
          for (let i = 0; i < TS; i += 4)
            for (let j = 0; j < 8; j += 4) {
              if (((i + j) / 4) % 2) continue;
              const ex = dx === 1 ? px + TS - 8 + j : dx === -1 ? px + j : px + i;
              const ey = dy === 1 ? py + TS - 8 + j : dy === -1 ? py + j : py + i;
              ctx.fillRect(ex, ey, 4, 4);
            }
        }
      }

    const sp = 32; // 16 px art at an exact 2x on 48 px cells
    const onScreen = (x, y) => x >= x0 - 1 && x <= x1 + 1 && y >= y0 - 1 && y <= y1 + 1;
    // prints, pressed into the ground they lie on
    terrain.drawPrints(ctx, { m, ox, oy, x0: x0 - 1, y0: y0 - 1, x1: x1 + 1, y1: y1 + 1 });
    // the camp: always known
    if (m.campX != null && onScreen(m.campX, m.campY)) {
      const [px, py] = at(m.campX, m.campY);
      sprite('shelter', px + 2, py + 2, sp * 0.8, inSight(m.campX, m.campY) ? 1 : 0.6);
    }
    const glows = []; // drawn after the night, which they light
    for (const p of m.places) {
      if (!onScreen(p.x, p.y)) continue;
      const [px, py] = at(p.x, p.y),
        vis = inSight(p.x, p.y),
        age = v.minute - p.seenMinute;
      const lit = p.fire && p.fire !== 'Cold';
      if (vis && lit) {
        // the fire at the player's feet is known to the degree; any other only by its phase
        const here = v.fire && p.x === v.place.x && p.y === v.place.y;
        const k = here ? heatK(v.fire.temperatureF) : phaseHeatK(p.fire);
        const { radius, alpha } = fireGlow(k, v.clock.dimLevel);
        if (alpha > 0)
          glows.push({ x: px + TS / 2, y: py + TS / 2, r: radius * TS, alpha, rgb: fireRGB(0.5 + 0.5 * k) });
      }
      // the camp's shelter is drawn above
      const mark = p.x === m.campX && p.y === m.campY ? { ...p, shelter: null } : p;
      for (const i of placeIcons(mark, { cell: TS, sp, vis })) sprite(i.name, px + i.x, py + i.y, i.size, i.alpha);
      if (lit && !vis) labels([p.fire, ago(age)], px + TS / 2, py - 8, '#b3a68e');
    }
    // what was seen, where it was seen
    for (const s of m.sightings) {
      if (!onScreen(s.x, s.y)) continue;
      const [px, py] = at(s.x, s.y),
        now_ = s.minute === v.minute && inSight(s.x, s.y);
      sprite(s.species, px + TS / 2 - sp / 2, py + TS / 2 - sp / 2, sp, now_ ? 1 : 0.55);
      if (!now_)
        labels(
          [
            `${s.name ?? s.species.split('/').pop().replace(/_\d$/, '')}${s.count > 1 ? ` ×${s.count}` : ''}`,
            ago(v.minute - s.minute),
          ],
          px + TS / 2,
          py - 6,
          '#cf6f4c',
        );
      else if (s.name) label(s.name, px + TS / 2, py - 6);
      else if (s.count > 1) label(`×${s.count}`, px + TS - 10, py + 10);
    }
    for (const n of m.named)
      if (onScreen(n.x, n.y)) {
        const [px, py] = at(n.x, n.y);
        label(n.name, px + TS / 2, py + TS + 8);
      }

    // the player, standing or bobbing under the pack's load as it walks
    {
      const px = ox + pos.x * TS + twitch.at(feel, now, reduce || dead),
        py = oy + pos.y * TS;
      const up = bob.at(packFill(v.pack), walking, dt * 1000, reduce || dead);
      ctx.fillStyle = 'rgba(0,0,0,.18)';
      ctx.fillRect(px + TS / 2 - 10, py + TS - 7, 20, 4);
      sprite('player', Math.round(px + TS / 2 - sp / 2), Math.round(py + TS - sp - 4 - up), sp);
    }

    if (S.selected) {
      const [px, py] = at(S.selected.x, S.selected.y);
      brackets(px, py, '#ffc93c');
    }
    if (hover) {
      const [px, py] = at(hover.x, hover.y);
      brackets(px, py, '#eadfc8');
    }

    darkness.lay(ctx);
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0); // the tints, the snow and the vignette cover the canvas, not the world
    if (light.dusk > 0) {
      ctx.fillStyle = `rgba(140,80,50,${light.dusk})`;
      ctx.fillRect(0, 0, w, h);
    }
    if (light.dawn > 0) {
      ctx.fillStyle = `rgba(205,135,70,${light.dawn})`;
      ctx.fillRect(0, 0, w, h);
    }
    if (glows.length) {
      ctx.setTransform(dpr * z, 0, 0, dpr * z, jolt.x * dpr, jolt.y * dpr);
      ctx.globalCompositeOperation = 'screen'; // with the world, shake and all
      const fl = reduce ? 1 : 0.88 + Math.sin(now / 90) * 0.06 + Math.random() * 0.06; // never past the reach
      for (const {
        x,
        y,
        r,
        alpha,
        rgb: [cr, cg, cb],
      } of glows) {
        const R = r * fl,
          g = ctx.createRadialGradient(x, y, 2, x, y, R);
        g.addColorStop(0, `rgba(${cr},${cg},${cb},${alpha})`);
        g.addColorStop(0.5, `rgba(${cr},${cg},${cb},${alpha * 0.45})`);
        g.addColorStop(1, `rgba(${cr},${cg},${cb},0)`);
        ctx.fillStyle = g;
        ctx.fillRect(x - R, y - R, R * 2, R * 2);
      }
      ctx.globalCompositeOperation = 'source-over';
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    }
    if (!reduce && /snow|blizzard|whiteout/i.test(v.clock.sky)) {
      ctx.fillStyle = 'rgba(240,246,248,.75)';
      const heavy = /heavy|blizzard|whiteout/i.test(v.clock.sky);
      for (const f of flakes) {
        f.y += f.v * dt * (heavy ? 2 : 1);
        f.x -= f.v * 0.35 * dt * (heavy ? 3 : 1);
        if (f.y > h) {
          f.y = -4;
          f.x = Math.random() * (w + 60);
        }
        if (f.x < -4) f.x = w;
        ctx.fillRect(Math.round(f.x), Math.round(f.y), f.s, f.s);
      }
    }
    // the body, felt at the edges of the picture
    drawBody(ctx, w, h, feel, now, { pulse: beat.pulse, reduce });
    // eyes shut by a blink or by sleep, drawn over the body, so waking shows the body as it is
    const shut = Math.max(blink.at(feel, now, reduce || dead), 0.85 * sleepDark);
    if (shut > 0) {
      ctx.fillStyle = `rgba(4,6,8,${shut})`;
      ctx.fillRect(0, 0, w, h);
    }
    const shock = shake.shock(now);
    if (shock && !reduce) {
      ctx.fillStyle = shock;
      ctx.fillRect(0, 0, w, h);
    }
    // a death washes the picture in its cause's colour
    const washLevel = dead ? deathAt(dyingMs, reduce).washLevel : 0;
    if (washLevel > 0) washOf(v.death.cause).paint(ctx, w, h, washLevel);
    const vg = ctx.createRadialGradient(w / 2, h / 2, Math.min(w, h) * 0.35, w / 2, h / 2, Math.max(w, h) * 0.75);
    vg.addColorStop(0, 'rgba(13,18,22,0)');
    vg.addColorStop(1, 'rgba(13,18,22,.55)');
    ctx.fillStyle = vg;
    ctx.fillRect(0, 0, w, h);
  }
  requestAnimationFrame(frame);

  /** Moves the ground by so many cells at once, with no easing, as far as panStep lets it, and says how far that was. */
  function panBy(x, y) {
    if (!rest) return { x: 0, y: 0 };
    const { cover, view, land } = framed,
      step = panStep({ x: rest.x + pan.x, y: rest.y + pan.y }, { x, y }, state().selected, cover, TS, view, land);
    pan = { x: pan.x + step.x, y: pan.y + step.y };
    cam = { x: cam.x + step.x, y: cam.y + step.y };
    hover = null; // the tile under a still pointer is another now
    onHover(null);
    return step;
  }
  const tileAt = (e) => {
    const r = canvas.getBoundingClientRect();
    if (frame.TS == null) return null;
    const x = Math.floor((e.clientX - r.left - frame.ox) / frame.TS),
      y = Math.floor((e.clientY - r.top - frame.oy) / frame.TS);
    const m = state().view?.map;
    return m && x >= 0 && y >= 0 && x < m.width && y < m.height ? { x, y } : null;
  };
  // Dragging a finger or the mouse pans; a press that moves under 6 px is a tap, and picks the tile.
  const spread = () => {
    const [a, b] = [...touches.values()];
    return Math.hypot(a.x - b.x, a.y - b.y);
  };
  const zoomBy = (step) => {
    zoomIndex = Math.max(0, Math.min(ZOOMS.length - 1, zoomIndex + step));
  };
  canvas.addEventListener(
    'wheel',
    (e) => {
      e.preventDefault();
      zoomBy(e.deltaY < 0 ? 1 : -1);
    },
    { passive: false },
  );
  canvas.addEventListener('pointerdown', (e) => {
    if (e.pointerType === 'touch') touches.set(e.pointerId, { x: e.clientX, y: e.clientY });
    if (touches.size === 2) {
      pinch = spread();
      drag = null;
      dragged = true;
      return;
    }
    drag = { id: e.pointerId, x: e.clientX, y: e.clientY, moved: false };
    dragged = false;
  });
  canvas.addEventListener('pointermove', (e) => {
    if (touches.has(e.pointerId)) touches.set(e.pointerId, { x: e.clientX, y: e.clientY });
    if (pinch != null && touches.size === 2) {
      const d = spread();
      if (d > pinch * 1.35) {
        zoomBy(1);
        pinch = d;
      } else if (d < pinch / 1.35) {
        zoomBy(-1);
        pinch = d;
      }
      return;
    }
    if (drag && drag.id === e.pointerId) {
      const dx = e.clientX - drag.x,
        dy = e.clientY - drag.y;
      if (!drag.moved && Math.hypot(dx, dy) < 6) return;
      if (!drag.moved) {
        drag.moved = true;
        canvas.setPointerCapture(e.pointerId);
      }
      // From where the ground last was under the finger, so past a limit it waits for the finger to come back.
      const cell = TS * ZOOMS[zoomIndex],
        step = panBy(-dx / cell, -dy / cell);
      drag.x -= step.x * cell;
      drag.y -= step.y * cell;
      return;
    }
    if (e.pointerType !== 'mouse') return;
    hover = tileAt(e);
    onHover(hover, e);
  });
  const endDrag = (e) => {
    touches.delete(e.pointerId);
    if (touches.size < 2) pinch = null;
    if (drag && drag.id === e.pointerId) {
      dragged = drag.moved;
      drag = null;
    }
  };
  canvas.addEventListener('pointerup', endDrag);
  canvas.addEventListener('pointercancel', endDrag);
  canvas.addEventListener('mouseleave', () => {
    hover = null;
    onHover(null);
  });
  canvas.addEventListener('click', (e) => {
    if (dragged) {
      dragged = false;
      return;
    }
    const t = tileAt(e);
    if (t) onClick(t);
  });

  return {
    /** Whether a drag or an arrow has moved the view off the player since the player last moved. */
    panned: () => !!(pan.x || pan.y),
    /** Whether a held arrow panned the map in the last frame. */
    panning: () => panning,
    /** A blow, from a graze at severity 0 to nearly dying at 1, shakes the map for a moment unless motion is reduced. */
    shake: (severity) => shake.start(performance.now(), severity),
    /** A tile's top-left on the canvas in CSS px, and a cell's size, as last drawn; null before the first frame. */
    screenOf: (x, y) =>
      frame.TS == null ? null : { x: frame.ox + x * frame.TS, y: frame.oy + y * frame.TS, size: frame.TS },
    known: (x, y) => {
      const m = state().view.map;
      return m.known.charCodeAt(y * m.width + x) !== 46;
    },
    inSight: (x, y) => visible.has(y * state().view.map.width + x),
    /** A known tile's name for the hover: a Water tile is the lake it holds, frozen as the map draws it. */
    terrainName: (code, x, y) => {
      if (code === 'W') {
        const m = state().view.map;
        return m.frozenWater.includes(y * m.width + x) ? 'frozen lake' : 'lake';
      }
      return { c: 'cave', e: 'cave mouth', D: 'deep water' }[code] ?? TERRAIN[code];
    },
  };
}
