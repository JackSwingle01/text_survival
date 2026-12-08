// The page's sound rules, away from the browser: run with
//   node --test tools/sound.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { CUES, KIND_CUE, cueForVerb, drawerCue, chooseCue } from '../App/wwwroot/cues.js';
import { ambienceOf, mixOf } from '../App/wwwroot/ambience.js';
import { heatScale } from '../App/wwwroot/fire-sound.js';

test('every verb kind with a sound of its own names a sound that exists', () => {
  for (const [kind, name] of Object.entries(KIND_CUE)) assert.ok(CUES[name], `${kind} -> ${name}`);
});

test('a verb sounds its kind, a refusal, or the tick when its kind has none', () => {
  assert.equal(cueForVerb({ kind: 'eat' }), 'eat');
  assert.equal(cueForVerb({ kind: 'putdown' }), 'put');
  assert.equal(cueForVerb({ kind: 'butcher' }), 'tick');
  assert.equal(cueForVerb({ kind: 'a kind added tomorrow' }), 'tick');
  assert.equal(cueForVerb({ kind: 'eat', refused: 'nothing to eat' }), 'refused');
});

test('in the fire popup the popup sounds a refusal and a feed itself', () => {
  assert.equal(cueForVerb({ kind: 'fuel', refused: 'too wet' }, { firePopup: true }), 'none');
  assert.equal(cueForVerb({ kind: 'fuel' }, { firePopup: true }), 'none');
  assert.equal(cueForVerb({ kind: 'fuel' }), 'put');
});

test('the pack opens and closes with its own sound; other drawers tick', () => {
  assert.equal(drawerCue(null, { kind: 'pack' }), 'packOpen');
  assert.equal(drawerCue({ kind: 'here' }, { kind: 'pack' }), 'packOpen');
  assert.equal(drawerCue({ kind: 'pack' }, null), 'packClose');
  assert.equal(drawerCue({ kind: 'pack' }, { kind: 'log' }), 'packClose');
  assert.equal(drawerCue({ kind: 'here' }, { kind: 'log' }), 'tick');
  assert.equal(drawerCue(null, { kind: 'body' }), 'tick');
});

test('of the sounds one press asks for, the particular one wins over the tick', () => {
  assert.equal(chooseCue(['tick']), 'tick');
  assert.equal(chooseCue(['tick', 'eat']), 'eat');
  assert.equal(chooseCue(['tick', 'none']), 'none');
  assert.equal(chooseCue(['tick', 'packOpen', 'tick']), 'packOpen');
});

const view = ({ windMph = 0, sky = { falling: 'none', fallingPct: 0 }, terms = [], fire = null, job = null } = {}) =>
  ({ clock: { windMph, ...sky }, feels: { terms: [{ name: 'Air', deltaF: 10 }, ...terms] }, fire, job });

test('a still, clear day with no fire is silent', () => {
  const m = mixOf(ambienceOf(view()));
  for (const k of ['windGain', 'whistleGain', 'rainGain', 'dropsPerSec', 'fireLevel', 'fireLoudnessPct']) assert.equal(m[k], 0, k);
  assert.equal(m.steps, false);
  assert.equal(m.busGain, 1);
});

test('the wind grows with its speed, and a shelter muffles it', () => {
  const at = (mph, terms) => mixOf(ambienceOf(view({ windMph: mph, terms })));
  assert.ok(at(30).windGain > at(10).windGain);
  assert.ok(at(30).windHz > at(10).windHz);
  const sheltered = at(30, [{ name: 'Shelter', deltaF: 8 }]);
  assert.ok(sheltered.windGain < at(30).windGain);
  assert.ok(sheltered.windHz < at(30).windHz);
});

test('only a strong wind in the open whistles', () => {
  const at = (mph, terms) => mixOf(ambienceOf(view({ windMph: mph, terms })));
  assert.equal(at(10).whistleGain, 0);
  assert.ok(at(35).whistleGain > 0);
  assert.equal(at(35, [{ name: 'Shelter', deltaF: 8 }]).whistleGain, 0);
});

test('rain sounds when it falls, harder when it falls harder', () => {
  const at = (falling, fallingPct) => mixOf(ambienceOf(view({ sky: { falling, fallingPct } })));
  assert.ok(at('rain', 0.5).rainGain > 0); assert.equal(at('snow', 0.5).rainGain, 0);
  assert.ok(at('rain', 0.9).dropsPerSec > at('rain', 0.1).dropsPerSec);
});

test('falling snow is heard as the wind deadened, more so the harder it falls', () => {
  const at = (falling, fallingPct) => mixOf(ambienceOf(view({ windMph: 35, sky: { falling, fallingPct } })));
  const clear = at('none', 0), light = at('snow', 0.2), heavy = at('blizzard', 0.9);
  assert.ok(light.windGain < clear.windGain && heavy.windGain < light.windGain);
  assert.ok(light.windHz < clear.windHz && heavy.windHz < light.windHz);
  assert.ok(heavy.whistleGain < clear.whistleGain);
});

test('a burning fire on the tile is heard at a third of the popup, by its heat, and not under the fire popup', () => {
  const at = (temperatureF, firePopup = false) => mixOf(ambienceOf(view({ fire: { burning: true, temperatureF } }), { firePopup }));
  assert.ok(at(300).fireLoudnessPct > 0 && at(300).fireLoudnessPct < 1);
  assert.ok(at(900).fireLevel > at(300).fireLevel);
  assert.equal(at(900, true).fireLoudnessPct, 0);
  assert.equal(mixOf(ambienceOf(view({ fire: { burning: false, temperatureF: 200 } }))).fireLoudnessPct, 0);
});

test('a hotter fire is louder', () => {
  assert.ok(heatScale(0.9).levelPct > heatScale(0.2).levelPct);
});

test('asleep the world is quieter; walking makes steps', () => {
  assert.ok(mixOf(ambienceOf(view({ job: { kind: 'sleep', finished: false } }))).busGain < 1);
  assert.equal(mixOf(ambienceOf(view({ job: { kind: 'sleep', finished: true } }))).busGain, 1);
  // the world fades slowly as sleep comes and is back within a second or two of waking
  const fade = finished => mixOf(ambienceOf(view({ job: { kind: 'sleep', finished } }))).busFadeS;
  assert.ok(fade(false) > fade(true) && fade(true) * 3 <= 1.5);
  assert.equal(mixOf(ambienceOf(view(), { walking: true })).steps, true);
});
