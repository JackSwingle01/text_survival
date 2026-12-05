// The fire popup's picture and sound: the fire icon on a canvas, tinted by the fire's heat, with its smoke,
// sparks and embers, and every sound made in the browser with Web Audio. It shows what the view says and
// decides nothing: a strike's outcome comes from the sim, and only where on the bar a failure lands is
// chosen here, for show.

/** A real flame's colour is its glowing soot: deep red, red, orange, yellow as it gets hotter. The game's °F tops
 *  out near oak's 950 (Content/fire.json), so the ramp runs along that scale rather than real flame temperatures. */
const FIRE_RAMP = [[0, [110, 20, 10]], [0.25, [185, 42, 18]], [0.45, [222, 82, 24]], [0.65, [244, 132, 34]], [0.85, [255, 182, 68]], [1, [255, 218, 120]]];
export const HOTTEST_F = 950;
export const heatK = f => Math.max(0, Math.min(1, f / HOTTEST_F));
export function fireRGB(t) {
  t = Math.max(0, Math.min(1, t));
  for (let i = 1; i < FIRE_RAMP.length; i++) {
    const [b, cb] = FIRE_RAMP[i], [a, ca] = FIRE_RAMP[i - 1];
    if (t <= b) { const u = (t - a) / (b - a); return ca.map((v, j) => Math.round(v + (cb[j] - v) * u)); }
  }
  return FIRE_RAMP.at(-1)[1];
}
export const FIRE_GRADIENT = `linear-gradient(90deg,${FIRE_RAMP.map(([t, c]) => `rgb(${c}) ${t * 100}%`).join(',')})`;
/** The strike's own ramp, before anything is lit: cold grey, a dull red ember, orange. */
const STRIKE_RAMP = [[58, 63, 70], [112, 38, 22], [245, 129, 31], [255, 205, 100]];
const strikeRGB = t => { t = Math.max(0, Math.min(1, t)) * 3; const i = Math.min(2, Math.floor(t)), u = t - i; return STRIKE_RAMP[i].map((v, j) => Math.round(v + (STRIKE_RAMP[i + 1][j] - v) * u)); };
const rgb = (c, a = 1) => `rgba(${c[0]},${c[1]},${c[2]},${a})`;

/** Where on the bar a failed strike dies: anywhere past the first fifth, mostly late (u is uniform in [0, 1)). */
export const failPoint = u => 0.2 + 0.75 * Math.pow(u, 0.35);
/** How big a piece of fuel is, for how hard the fire flares when it goes on. */
export const fuelSize = resource => /Tinder|Bark|Amadou|Usnea|Chaga/.test(resource ?? '') ? 0.35 : /Stick/.test(resource ?? '') ? 0.55 : /Oak|Bone/.test(resource ?? '') ? 1 : 0.8;
/** What the strike looks like at p of the bar, in words. */
export const strikeWord = p => p < 0.25 ? 'Drilling' : p < 0.5 ? 'Smoke' : p < 0.8 ? 'An ember…' : 'Blowing on it…';

// The game's fire icon, in its 24-unit square.
const OUTER = 'M12 1.5C12.8 5 16.8 7.2 18.6 10.6 20.6 14.4 19.4 19.6 15 21.6 13 22.5 10.6 22.5 8.6 21.6 4.6 19.8 3.6 15.2 5.4 11.6 6.3 9.8 7.8 8.6 8.6 7.2 9 9.4 10.2 10.8 11.4 11.2 10.4 8.2 10.6 4.6 12 1.5Z';
const INNER = 'M12 12.5C12.6 14.6 15 15.4 15 18 15 19.9 13.6 21 12 21 10.4 21 9 19.9 9 18.2 9 16.6 10.2 15.8 10.8 14.6 11.2 15.6 11.8 16 12.3 16 11.7 14.9 11.6 13.7 12 12.5Z';

/** The fire on canvas. onStrike(p, word) follows the strike's bar. */
export function createFireFx(canvas, { onStrike = () => {}, mutedKey = 'fireSoundOff' } = {}) {
  const cx = canvas.getContext('2d'), outer = new Path2D(OUTER), inner = new Path2D(INNER);
  const parts = [], glints = Array.from({ length: 30 }, () => ({ x: 6 + Math.random() * 12, y: 12 + Math.random() * 9, ph: Math.random() * 7 }));
  const F = { heat: 0, burning: false, embers: false, punch: 0, glow: 0, smoke: 0, open: false, raf: 0, last: 0,
    strike: null, // { t, len, ok, failAt, done, fade }
    stroke: { t: 1, len: 0 }, muted: localStorage.getItem(mutedKey) === '1' };
  let W = 0, H = 0, dpr = 1;
  const resize = () => { dpr = Math.min(2, devicePixelRatio || 1); W = canvas.clientWidth; H = canvas.clientHeight; canvas.width = W * dpr; canvas.height = H * dpr; };
  new ResizeObserver(resize).observe(canvas);

  // ---- sound
  let A = null;
  function audio() {
    if (A) { if (A.ctx.state === 'suspended') A.ctx.resume(); return A; }
    const ctx = new (window.AudioContext || window.webkitAudioContext)();
    const out = ctx.createDynamicsCompressor(); out.connect(ctx.destination);
    const master = ctx.createGain(); master.gain.value = F.muted ? 0 : 0.9; master.connect(out);
    const noise = (secs, fill) => { const b = ctx.createBuffer(1, ctx.sampleRate * secs, ctx.sampleRate); fill(b.getChannelData(0)); return b; };
    const white = noise(2, d => { for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1; });
    const brown = noise(2, d => { for (let i = 0, l = 0; i < d.length; i++) { l = (l + 0.02 * (Math.random() * 2 - 1)) / 1.02; d[i] = l * 3.5; } });
    const pink = noise(3, d => { // Paul Kellet's filter
      for (let i = 0, b0 = 0, b1 = 0, b2 = 0, b3 = 0, b4 = 0, b5 = 0, b6 = 0; i < d.length; i++) {
        const w = Math.random() * 2 - 1;
        b0 = 0.99886 * b0 + w * 0.0555179; b1 = 0.99332 * b1 + w * 0.0750759; b2 = 0.969 * b2 + w * 0.153852; b3 = 0.8665 * b3 + w * 0.3104856;
        b4 = 0.55 * b4 + w * 0.5329522; b5 = -0.7616 * b5 - w * 0.016898; d[i] = (b0 + b1 + b2 + b3 + b4 + b5 + b6 + w * 0.5362) * 0.11; b6 = w * 0.115926;
      }
    });
    const loop = (buffer, type, freq, q) => {
      const s = ctx.createBufferSource(); s.buffer = buffer; s.loop = true;
      const f = ctx.createBiquadFilter(); f.type = type; f.frequency.value = freq; if (q) f.Q.value = q;
      const g = ctx.createGain(); g.gain.value = 0;
      s.connect(f).connect(g).connect(master); s.start(); return { f, g };
    };
    A = { ctx, master, white, brown, pink,
      scrape: loop(white, 'bandpass', 900, 1.4), // the drill's wood on wood
      hiss: loop(white, 'highpass', 4200),       // the smoking ember
      bed: loop(brown, 'lowpass', 380) };        // a fire's low roar
    return A;
  }
  const set = (param, v, k = 0.05) => A && param.setTargetAtTime(v, A.ctx.currentTime, k);
  function burst({ type = 'bandpass', f0 = 2500, f1 = f0, q = 1, gain = 0.3, attack = 0.002, dur = 0.06 }) {
    if (!A || F.muted) return;
    const { ctx } = A, t = ctx.currentTime;
    const s = ctx.createBufferSource(); s.buffer = A.white;
    const f = ctx.createBiquadFilter(); f.type = type; f.Q.value = q;
    f.frequency.setValueAtTime(f0, t); f.frequency.exponentialRampToValueAtTime(Math.max(40, f1), t + dur);
    const g = ctx.createGain(); g.gain.setValueAtTime(0.0001, t);
    g.gain.exponentialRampToValueAtTime(gain, t + attack); g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
    s.connect(f).connect(g).connect(A.master); s.start(t, Math.random() * 1.5); s.stop(t + dur + 0.05);
  }
  const crackle = (amp = 1) => burst({ f0: 1200 + Math.random() * 4000, q: 2 + Math.random() * 4, gain: (0.08 + Math.random() * 0.35) * amp, dur: 0.015 + Math.random() * 0.05 });
  /** A swell of pink noise through a moving filter: f and g are [seconds, value] points; gain ramps linearly so nothing hits at once. */
  function swell({ type = 'bandpass', q = 0.7, f, g }) {
    if (!A || F.muted) return;
    const { ctx } = A, t = ctx.currentTime, end = g.at(-1)[0];
    const src = ctx.createBufferSource(); src.buffer = A.pink;
    const fl = ctx.createBiquadFilter(); fl.type = type; fl.Q.value = q;
    fl.frequency.setValueAtTime(f[0][1], t); for (const [d, v] of f.slice(1)) fl.frequency.exponentialRampToValueAtTime(v, t + d);
    const gn = ctx.createGain(); gn.gain.setValueAtTime(0.0001, t); for (const [d, v] of g) gn.gain.linearRampToValueAtTime(v, t + d);
    src.connect(fl).connect(gn).connect(A.master); src.start(t, Math.random() * Math.max(0, 2.9 - end)); src.stop(t + end + 0.05);
  }
  const crackles = (n, over, amp = 1, from = 0, late = false) => { for (let i = 0; i < n; i++) { const u = Math.random(); setTimeout(() => crackle(amp), 1000 * (from + over * (late ? Math.sqrt(u) : u))); } };
  // Kindle: small at first, the crackles thickening as it takes.
  const catchSound = () => { swell({ type: 'lowpass', f: [[0, 200], [1.2, 1200], [2.5, 600]], g: [[1.0, 0.3], [2.5, 0]] }); crackles(26, 2.2, 1, 0, true); };
  // Breath: air rushing in, the fire's body swelling under it.
  const feedSound = z => {
    swell({ type: 'highpass', q: 0.5, f: [[0, 900], [0.1, 2200], [0.45 + 0.3 * z, 1200]], g: [[0.05, 0.12 + 0.12 * z], [0.4 + 0.3 * z, 0]] });
    swell({ type: 'lowpass', f: [[0, 150], [0.2, 500 + 300 * z], [0.9 + 0.5 * z, 200]], g: [[0.15, 0.2 + 0.25 * z], [0.9 + 0.5 * z, 0]] });
    crackles(2 + 5 * z, 0.7, 0.9, 0.2);
  };
  const fizzle = () => { burst({ type: 'highpass', f0: 5000, f1: 1500, gain: 0.25, attack: 0.02, dur: 0.9 }); swell({ type: 'lowpass', f: [[0, 500], [0.4, 120]], g: [[0.06, 0.18], [0.45, 0]] }); };

  // ---- the picture
  const geo = () => { const size = Math.min(W * 0.8, H * 0.78); return { s: size / 24, x0: W / 2 - size / 2, y0: H / 2 - size / 2, size }; };
  function spawn(kind, n, k = 0.5) {
    const { s, x0, y0 } = geo();
    for (let i = 0; i < n; i++) {
      if (kind === 'smoke') parts.push({ kind, x: x0 + (12 + (Math.random() - 0.5) * 4) * s, y: y0 + 3 * s, vx: (Math.random() - 0.3) * 8, vy: -14 - Math.random() * 18, r: s * (0.5 + Math.random() * 0.6), life: 0, max: 2.2 + Math.random() * 2, a: 0.12 + 0.3 * k });
      else parts.push({ kind, x: x0 + (12 + (Math.random() - 0.5) * 6) * s, y: y0 + 8 * s, vx: (Math.random() - 0.5) * 80, vy: -60 - Math.random() * 120, life: 0, max: 0.5 + Math.random() });
    }
  }
  function draw(now, dt) {
    cx.setTransform(dpr, 0, 0, dpr, 0, 0);
    cx.clearRect(0, 0, W, H);
    const { s, y0, size } = geo(), lit = F.burning || F.embers, live = F.burning;
    F.punch *= Math.pow(0.02, dt); // a feed's flare is gone in about a second
    const pu = F.punch, k = heatK(F.heat), kk = Math.min(1, k + 0.2 * pu);
    // Before it catches, the strike's ramp from cold grey; once lit, the fire's own ramp by heat; embers stay deep red.
    const body = live ? fireRGB(kk) : F.embers ? fireRGB(Math.min(kk, 0.3)) : strikeRGB(F.glow);
    const core = live ? Math.max(0, (kk - 0.15) / 0.85) : lit ? 0 : Math.max(0, (F.glow - 0.3) / 0.7);
    const coreCol = (live ? fireRGB(Math.min(1, kk + 0.25)) : strikeRGB(Math.min(1, F.glow + 0.3))).map(v => Math.round(v + (255 - v) * (live ? 0.15 + 0.5 * kk : 0.55)));
    const aura = live ? 0.25 + 0.75 * kk + 0.5 * pu : F.embers ? 0.25 : F.glow; // its reach and brightness are the fire's size
    if (aura > 0.01) {
      const g = cx.createRadialGradient(W / 2, y0 + 15 * s, 4, W / 2, y0 + 15 * s, size * (0.25 + 0.55 * Math.min(1.5, aura)));
      g.addColorStop(0, rgb(body, 0.38 * Math.min(1, aura))); g.addColorStop(1, rgb(body, 0));
      cx.fillStyle = g; cx.fillRect(0, 0, W, H);
    }
    cx.save();
    const scale = 1 + 0.08 * pu;
    cx.translate(W / 2, y0 + 22 * s); cx.scale(s * scale, s * scale); cx.translate(-12, -22);
    cx.fillStyle = rgb(body, F.embers && !live ? 0.75 : 1); cx.fill(outer);
    if (core > 0.01) { cx.fillStyle = rgb(coreCol, core); cx.fill(inner); }
    const glint = live ? 0 : F.embers ? 1 : F.glow; // embers glinting: while it takes, and when it is down to coals
    if (glint > 0.05) {
      cx.save(); cx.clip(outer);
      for (const e of glints) {
        const on = Math.sin(now / 150 + e.ph) * 0.5 + 0.5; if (on * glint < 0.25) continue;
        cx.fillStyle = `rgba(255,${150 + 80 * on},70,${Math.min(1, on * glint * 1.5)})`; cx.fillRect(e.x, e.y, 0.45, 0.45);
      }
      cx.restore();
    }
    cx.lineWidth = 0.7; cx.lineJoin = 'round'; cx.strokeStyle = rgb(body, 0.8); cx.stroke(outer);
    cx.restore();
    for (let i = parts.length - 1; i >= 0; i--) {
      const p = parts[i]; p.life += dt;
      if (p.life > p.max) { parts.splice(i, 1); continue; }
      const q = p.life / p.max; p.x += p.vx * dt; p.y += p.vy * dt;
      if (p.kind === 'smoke') { p.vx += 5 * dt; p.r += s * 0.9 * dt; cx.fillStyle = `rgba(160,158,155,${p.a * (1 - q) * Math.min(1, q * 4)})`; cx.beginPath(); cx.arc(p.x, p.y, p.r, 0, 7); cx.fill(); }
      else { p.vy += 70 * dt; cx.fillStyle = `rgba(255,200,110,${1 - q})`; cx.fillRect(p.x, p.y, 2, 2); }
    }
  }

  // ---- the strike: the bar fills over its length; a failure dies where failAt says, once the sim has said so
  function stepStrike(dt) {
    const st = F.strike;
    if (st.fade != null) { // it died: the glow and smoke fall away
      st.fade -= dt; F.glow *= Math.pow(0.08, dt); F.smoke *= Math.pow(0.3, dt);
      if (Math.random() < dt * 4 * F.smoke) spawn('smoke', 1, F.smoke);
      if (A) { set(A.scrape.g.gain, 0, 0.03); set(A.hiss.g.gain, 0, 0.3); set(A.bed.g.gain, 0, 0.3); }
      if (st.fade <= 0) { F.strike = null; F.glow = 0; st.done(); }
      return;
    }
    st.t += dt;
    // Until the sim answers, the bar may not pass 95%.
    const p = Math.min(st.ok == null ? 0.95 : 1, st.len ? st.t / st.len : 1);
    F.smoke = Math.pow(p, 1.3); F.glow = Math.pow(p, 2.2) * (0.8 + Math.random() * 0.4);
    onStrike(p, strikeWord(p));
    if (Math.random() < dt * (1 + 12 * F.smoke)) spawn('smoke', 1, F.smoke);
    if (A) {
      // the drill: only the first quarter, in uneven strokes with grit, fading out by 25%
      const drill = p < 0.18 ? 1 : p < 0.25 ? (0.25 - p) / 0.07 : 0, sk = F.stroke;
      sk.t += dt;
      if (sk.t >= sk.len) Object.assign(sk, { t: 0, len: 0.2 + Math.random() * 0.22, f: 1500 + Math.random() * 1700, q: 0.8 + Math.random() * 2 });
      const u = sk.t / sk.len, env = Math.min(1, u * 7) * Math.min(1, (1 - u) * 10) * (0.7 + Math.random() * 0.6);
      set(A.scrape.g.gain, F.muted ? 0 : 0.045 * drill * env, 0.008);
      set(A.scrape.f.frequency, sk.f * (0.85 + 0.3 * u), 0.01); set(A.scrape.f.Q, sk.q, 0.02);
      if (!F.muted && drill > 0 && Math.random() < dt * 70 * env * drill) burst({ f0: 2500 + Math.random() * 4500, q: 5, gain: 0.015 + Math.random() * 0.035, dur: 0.006 + Math.random() * 0.012 });
      set(A.hiss.g.gain, F.muted ? 0 : 0.18 * Math.pow(p, 2.2));
      set(A.bed.g.gain, F.muted ? 0 : 0.1 * F.glow);
      if (!F.muted && Math.random() < dt * 9 * Math.pow(p, 3)) crackle(0.5);
    }
    if (st.ok === false && p >= st.failAt) { fizzle(); st.fade = 1.3; }
    else if (st.ok && p >= 1) { catchSound(); F.punch = 1; spawn('spark', 40); F.strike = null; F.glow = 0; st.done(); }
  }
  function stepFire(dt) {
    const k = heatK(F.heat);
    if (F.burning || F.embers) {
      if (Math.random() < dt * (0.4 + 3 * (1 - k))) spawn('smoke', 1, 0.15 + 0.5 * (1 - k)); // a weak fire smokes; a hot one burns clean
      if (F.burning && Math.random() < dt * (0.3 + 3 * k)) spawn('spark', 1);
    }
    if (A) {
      set(A.scrape.g.gain, 0, 0.05);
      const on = !F.muted && F.burning;
      set(A.hiss.g.gain, on ? 0.015 + 0.02 * k : 0, 0.3);
      set(A.bed.g.gain, on ? 0.12 + 0.55 * k : 0, 0.4); set(A.bed.f.frequency, 250 + 500 * k, 0.4);
      if (on && Math.random() < dt * (2 + 14 * k)) crackle(0.4 + k);
    }
  }
  function frame(now) {
    if (!F.open) { F.raf = 0; return; }
    F.raf = requestAnimationFrame(frame);
    const dt = Math.min(0.1, (now - F.last) / 1000); F.last = now;
    if (!W) resize();
    if (F.strike) stepStrike(dt); else stepFire(dt);
    draw(now, dt);
  }
  function silence() { if (A) { set(A.scrape.g.gain, 0, 0.02); set(A.hiss.g.gain, 0, 0.2); set(A.bed.g.gain, 0, 0.3); } }

  return {
    /** The fire as the view has it. */
    setFire({ heatF = 0, burning = false, embers = false }) { F.heat = heatF; F.burning = burning; F.embers = embers; },
    /** Shows or hides it: it draws and sounds only while open. */
    setOpen(open) {
      if (open === F.open) return;
      F.open = open;
      if (open) { F.last = performance.now(); if (!F.raf) F.raf = requestAnimationFrame(frame); return; }
      silence();
      const st = F.strike; // a strike put away ends at once, or as soon as the sim answers
      if (st) { if (st.ok != null) { F.strike = null; F.glow = 0; st.done(); } else st.closed = true; }
    },
    get striking() { return !!F.strike; },
    /** The strike starts at once, before the sim answers: the bar fills for lenMs, and play() resolves when it ends. */
    strike(lenMs) {
      audio();
      return new Promise(done => { F.strike = { t: 0, len: lenMs / 1000, ok: null, failAt: 1, done }; if (!F.open) this.setOpen(true); });
    },
    /** The sim's answer: a failure dies somewhere past where the bar is now. */
    resolve(ok) {
      const st = F.strike; if (!st) return;
      if (st.closed) { F.strike = null; F.glow = 0; st.done(); return; }
      const p = st.len ? Math.min(1, st.t / st.len) : 1;
      st.ok = ok; st.failAt = ok ? 1 : Math.max(Math.min(0.97, p + 0.03), failPoint(Math.random()));
    },
    /** Jumps a strike to its end. */
    skip() { const st = F.strike; if (st && st.ok != null && st.fade == null) st.t = (st.ok ? 1 : st.failAt) * st.len; },
    feed(size) { audio(); F.punch = Math.min(1.2, F.punch + 0.5 + 0.5 * size); feedSound(size); spawn('spark', Math.round(12 + 30 * size)); spawn('smoke', 2, 0.4); },
    refuse() { audio(); burst({ type: 'highpass', f0: 3000, f1: 1200, gain: 0.12, attack: 0.01, dur: 0.35 }); },
    get muted() { return F.muted; },
    setMuted(m) { F.muted = m; localStorage.setItem(mutedKey, m ? '1' : '0'); if (A) A.master.gain.value = m ? 0 : 0.9; },
  };
}
