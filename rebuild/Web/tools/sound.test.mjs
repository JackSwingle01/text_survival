// The page's sound rules, away from the browser: run with
//   node --test tools/sound.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { CUES, KIND_CUE, cueForVerb, drawerCue, chooseCue, thudOf, pressCue, kgMoved } from '../App/wwwroot/cues.js';
import { ambienceOf, mixOf, groundUnder, stepOf } from '../App/wwwroot/ambience.js';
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

test('a thud falls in pitch and grows longer with the kg moved, on one curve from a pebble to a full load', () => {
  const kgs = [0, 0.05, 0.3, 1, 3, 8, 15, 40];
  const thuds = kgs.map(thudOf);
  for (let i = 1; i < thuds.length; i++) {
    assert.ok(thuds[i].f0 <= thuds[i - 1].f0 && thuds[i].dur >= thuds[i - 1].dur, `${kgs[i - 1]} kg -> ${kgs[i]} kg`);
  }
  assert.ok(thudOf(15).f0 < thudOf(0.05).f0 / 2, 'a full load is far deeper than a pebble');
  assert.ok(thudOf(15).dur > thudOf(0.05).dur * 2, 'and far longer');
  assert.deepEqual(thudOf(40), thudOf(15), 'past a full load it is no deeper');
  assert.deepEqual(thudOf(0), thudOf(0.05), 'below a pebble it is no lighter');
});

test('a take or a put ticks at the press and thuds when it lands; other cues sound at the press', () => {
  assert.equal(pressCue('take'), 'tick');
  assert.equal(pressCue('put'), 'tick');
  assert.equal(pressCue('eat'), 'eat');
  assert.equal(pressCue('none'), 'none');
  assert.equal(pressCue('refused'), 'refused');
});

test('what lands weighs the change in the pack; a finished move that changed nothing thuds as a pebble, a failed one not at all', () => {
  const pack = (packKg) => ({ pack: { packKg }, underway: { outcome: 'finished' } });
  assert.equal(kgMoved({ packKg: 2 }, pack(5.5)), 3.5);
  assert.equal(kgMoved({ packKg: 5.5 }, pack(2)), 3.5);
  assert.equal(kgMoved({ packKg: 2 }, pack(2)), 0);
  assert.equal(kgMoved({ packKg: 2 }, { pack: { packKg: 2 }, underway: { outcome: 'refused' } }), null);
  assert.equal(kgMoved({ packKg: 2 }, { pack: { packKg: 2 }, underway: { outcome: 'interrupted' } }), null);
  assert.equal(kgMoved({ packKg: 2 }, { pack: { packKg: 3 }, underway: { outcome: 'interrupted' } }), 1);
});

const view = ({
  windMph = 0,
  sky = { falling: 'none', fallingPct: 0 },
  terms = [],
  fire = null,
  underway = null,
  map,
  place,
  pack,
} = {}) => ({
  clock: { windMph, ...sky },
  feels: { terms: [{ name: 'Air', deltaF: 10 }, ...terms] },
  fire,
  underway,
  map,
  place,
  pack,
});

test('a still, clear day with no fire is silent', () => {
  const m = mixOf(ambienceOf(view()));
  for (const k of ['windGain', 'whistleGain', 'rainGain', 'dropsPerSec', 'fireLevel', 'fireLoudnessPct'])
    assert.equal(m[k], 0, k);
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
  assert.ok(at('rain', 0.5).rainGain > 0);
  assert.equal(at('snow', 0.5).rainGain, 0);
  assert.ok(at('rain', 0.9).dropsPerSec > at('rain', 0.1).dropsPerSec);
});

test('falling snow is heard as the wind deadened, more so the harder it falls', () => {
  const at = (falling, fallingPct) => mixOf(ambienceOf(view({ windMph: 35, sky: { falling, fallingPct } })));
  const clear = at('none', 0),
    light = at('snow', 0.2),
    heavy = at('blizzard', 0.9);
  assert.ok(light.windGain < clear.windGain && heavy.windGain < light.windGain);
  assert.ok(light.windHz < clear.windHz && heavy.windHz < light.windHz);
  assert.ok(heavy.whistleGain < clear.whistleGain);
});

test('a burning fire on the tile is heard at a third of the popup, by its heat, and not under the fire popup', () => {
  const at = (temperatureF, firePopup = false) =>
    mixOf(ambienceOf(view({ fire: { burning: true, temperatureF } }), { firePopup }));
  assert.ok(at(300).fireLoudnessPct > 0 && at(300).fireLoudnessPct < 1);
  assert.ok(at(900).fireLevel > at(300).fireLevel);
  assert.equal(at(900, true).fireLoudnessPct, 0);
  assert.equal(mixOf(ambienceOf(view({ fire: { burning: false, temperatureF: 200 } }))).fireLoudnessPct, 0);
});

test('a hotter fire is louder', () => {
  assert.ok(heatScale(0.9).levelPct > heatScale(0.2).levelPct);
});

test('asleep the world is quieter; walking makes steps', () => {
  assert.ok(mixOf(ambienceOf(view({ underway: { kind: 'sleep', finished: false } }))).busGain < 1);
  assert.equal(mixOf(ambienceOf(view({ underway: { kind: 'sleep', finished: true } }))).busGain, 1);
  // the world fades slowly as sleep comes and comes back faster on waking
  const fade = (finished) => mixOf(ambienceOf(view({ underway: { kind: 'sleep', finished } }))).busFadeS;
  assert.ok(fade(false) > fade(true) && fade(true) * 3 <= 1.5);
  assert.equal(mixOf(ambienceOf(view(), { walking: true })).steps, true);
});

test("the ground underfoot is the player's tile: snow from where the map draws patches, else earth", () => {
  const at = (surface) => groundUnder(view({ place: { x: 1, y: 2 }, map: { width: 4, surface } }));
  assert.equal(at([]), 'earth');
  assert.equal(at([{ i: 9, snowCm: 12 }]), 'snow');
  assert.equal(at([{ i: 9, snowCm: 2 }]), 'earth');
  assert.equal(at([{ i: 9, mudLevel: 0.6 }]), 'earth');
  assert.equal(at([{ i: 8, snowCm: 30 }]), 'earth', 'snow on the next tile is not underfoot');
  assert.equal(groundUnder(view()), 'earth');
});

test('a step on snow is a crunch, on earth a duller thud', () => {
  const snow = stepOf('snow'),
    earth = stepOf('earth');
  assert.notDeepEqual(snow, earth);
  assert.ok(snow.crunch.n > earth.crunch.n, 'more crunch on snow');
  assert.ok(earth.thud.f0 < snow.thud.f0 && earth.thud.gain > snow.thud.gain, 'a lower, fuller thud on earth');
  assert.throws(() => stepOf('lava'));
  assert.equal(
    mixOf(
      ambienceOf(view({ place: { x: 0, y: 0 }, map: { width: 1, surface: [{ i: 0, snowCm: 20 }] } }), {
        walking: true,
      }),
    ).stepGround,
    'snow',
  );
});

test('a fuller pack slows the steps with the bob', () => {
  const at = (packKg) => mixOf(ambienceOf(view({ pack: { packKg, capacityKg: 15 } }), { walking: true })).stepGapPct;
  assert.equal(at(0), 1);
  assert.ok(at(15) > at(5) && at(5) > at(0));
  assert.equal(mixOf(ambienceOf(view(), { walking: true })).stepGapPct, 1);
});
