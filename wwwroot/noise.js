// The noise every sound is filtered from, as samples. The ambient beds loop it for as long as the page is open,
// so a buffer's end must run into its start with no step (loopable).

/** White noise: each sample on its own. */
export function white(rand) {
  return () => rand() * 2 - 1;
}

/** Brown noise: a leaky walk, so its power falls steeply with frequency (the wind's rumble). */
export function brown(rand) {
  let l = 0;
  return () => {
    l = (l + 0.02 * (rand() * 2 - 1)) / 1.02;
    return l * 3.5;
  };
}

/** Pink noise, by Paul Kellet's filter: equal power in each octave (rain's wash). */
export function pink(rand) {
  let b0 = 0,
    b1 = 0,
    b2 = 0,
    b3 = 0,
    b4 = 0,
    b5 = 0,
    b6 = 0;
  return () => {
    const w = rand() * 2 - 1;
    b0 = 0.99886 * b0 + w * 0.0555179;
    b1 = 0.99332 * b1 + w * 0.0750759;
    b2 = 0.969 * b2 + w * 0.153852;
    b3 = 0.8665 * b3 + w * 0.3104856;
    b4 = 0.55 * b4 + w * 0.5329522;
    b5 = -0.7616 * b5 - w * 0.016898;
    const out = (b0 + b1 + b2 + b3 + b4 + b5 + b6 + w * 0.5362) * 0.11;
    b6 = w * 0.115926;
    return out;
  };
}

/** n samples of next() that loop without a seam: the fadeN samples drawn past the end fade out over the first
 *  fadeN as the start fades in, so the last sample runs on into the first as it would into the next. The two are
 *  unrelated noise, so the fade keeps their power (cos and sin) rather than their sum. */
export function loopable(next, n, fadeN, into = new Float32Array(n)) {
  for (let i = 0; i < n; i++) into[i] = next();
  for (let i = 0; i < fadeN; i++) {
    const a = ((i / fadeN) * Math.PI) / 2;
    into[i] = next() * Math.cos(a) + into[i] * Math.sin(a);
  }
  return into;
}
