// A death as the page plays it (death.js): run with
//   node --test tools/death.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { washOf, DEATH, deathAt, beatsIn, deathEndsMs } from '../App/wwwroot/death.js';

/** Every cause the view can send (ViewBuilder.DeathOf: the Sim's cause, capitalised, or Blood loss or Wounds where an
 *  attacker struck), and its wash. */
const CAUSES = {
  'The cold': 'cold',
  'Thirst': 'grey', 'Starvation': 'grey',
  'Blood loss': 'blood', 'Wounds': 'blood',
  'A stumble': 'blood', 'A fall on sharp rock': 'blood', 'A slip on ice': 'blood', 'A fall on rock': 'blood',
  'A hard fall': 'blood', 'A wrench': 'blood', 'A slip at work': 'blood', 'A fight': 'blood',
};

test('each cause the view can send washes in its colour', () => {
  for (const [cause, wash] of Object.entries(CAUSES)) assert.equal(washOf(cause).name, wash, cause);
});

test('the causes above are every cause the Sim can leave a dead player with', () => {
  const src = f => readFileSync(new URL(`../../${f}`, import.meta.url), 'utf8');
  const named = [
    ...[...src('Sim/Body/BodySurvival.cs').matchAll(/new\(null, "([^"]+)"\)/g)].map(m => m[1]),
    ...[...src('Sim/Land/Travel.cs').matchAll(/Pool\("\w+", "([^"]+)"\)/g)].map(m => m[1]),
    ...[...src('Sim/Things/Make.cs').matchAll(/Slip = new\(null, "([^"]+)"\)/g)].map(m => m[1]),
    ...[...src('Sim/Combat/CombatAftermath.cs').matchAll(/new Cause\(null, "([^"]+)"\)/g)].map(m => m[1]),
    ...[...src('Web/Host/ViewBuilder.cs').matchAll(/BloodLoss = "([^"]+)", Wounds = "([^"]+)"/g)].flatMap(m => [m[1], m[2]]),
  ].map(s => s[0].toUpperCase() + s.slice(1));
  assert.deepEqual([...new Set(named)].sort(), Object.keys(CAUSES).sort());
});

test('a cause the page does not know washes red, as wounds do', () => {
  assert.equal(washOf('Something new').name, 'blood');
  assert.equal(washOf(undefined).name, 'blood');
});

test('the sequence fades the world, beats slower to a last beat, washes, then shows the facts', () => {
  const steps = name => DEATH.filter(s => s.step === name);
  const [fade] = steps('fade'), [wash] = steps('wash'), [facts] = steps('facts'), beats = steps('beat');
  const gaps = beats.slice(1).map((b, i) => b.from - beats[i].from);
  assert.ok(gaps.every((g, i) => i === 0 || g > gaps[i - 1]), `the heart slows: ${gaps}`);
  assert.ok(beats.at(-1).from >= fade.from + fade.ms, 'the last beat comes after the world has gone quiet');
  assert.ok(wash.from >= beats.at(-1).from, 'the wash comes after the last beat');
  assert.ok(facts.from >= wash.from + wash.ms, 'the facts come after the wash');
  assert.equal(deathEndsMs, facts.from);
});

test('it ends in silence: no world, no beat, the wash full and the facts shown', () => {
  for (const reduce of [false, true]) {
    const end = deathAt(deathEndsMs, reduce);
    assert.deepEqual(end, { world: 0, wash: 1, facts: true }, `reduce ${reduce}`);
    assert.equal(beatsIn(deathEndsMs - 1, deathEndsMs + 60_000).length, 0);
  }
});

test('before the facts the facts are hidden, and the wash is full only once its step ends', () => {
  const [wash] = DEATH.filter(s => s.step === 'wash');
  assert.equal(deathAt(0).facts, false);
  assert.equal(deathAt(deathEndsMs - 1).facts, false);
  assert.equal(deathAt(wash.from - 1).wash, 0);
  const mid = deathAt(wash.from + wash.ms / 2).wash;
  assert.ok(mid > 0 && mid < 1, `half way: ${mid}`);
  assert.equal(deathAt(wash.from + wash.ms).wash, 1);
});

test('reduced motion: the wash appears at once at its step; the sound still fades', () => {
  const [wash] = DEATH.filter(s => s.step === 'wash'), [fade] = DEATH.filter(s => s.step === 'fade');
  assert.equal(deathAt(wash.from - 1, true).wash, 0);
  assert.equal(deathAt(wash.from, true).wash, 1);
  const half = deathAt(fade.from + fade.ms / 2, true).world;
  assert.ok(half > 0 && half < 1, `the world half faded: ${half}`);
  assert.equal(deathAt(fade.from, true).world, 1);
});

test('each beat is heard once, quieter than the last', () => {
  const beats = DEATH.filter(s => s.step === 'beat');
  const heard = [];
  for (let t = 0; t < deathEndsMs; t += 16) heard.push(...beatsIn(t, t + 16));
  assert.deepEqual(heard.map(b => b.from), beats.map(b => b.from));
  assert.ok(heard.every((b, i) => i === 0 || b.gain < heard[i - 1].gain), 'each fainter');
});
