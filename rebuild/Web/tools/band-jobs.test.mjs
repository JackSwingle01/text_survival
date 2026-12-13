// The Tribe page's job menu, built from the host's job list: run with
//   node --test tools/band-jobs.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { FREE, amountOf, bandJob, dealtJob, heldChoice, jobMenu, jobOf } from '../App/wwwroot/band-jobs.js';

/** A BandViewDto's jobs, as BandHost.View writes them. */
const jobs = [
  { id: 'forage:food', label: 'Forage for food', unit: 'kcal', amount: 16000, choices: [] },
  { id: 'forage:fuel', label: 'Forage for fuel', unit: 'kg', amount: 18, choices: [] },
  { id: 'trap', label: 'Set snares', unit: 'kcal', amount: 16000, choices: [] },
  { id: 'build', label: 'Build', choices: [{ id: 'lean_to', name: 'Lean-to' }] },
  { id: 'water', label: 'Fetch water', unit: 'L', amount: 24, choices: [] },
];

test("the menu is free for the day, then the host's jobs by their labels, in its order", () => {
  assert.deepEqual(
    jobMenu(jobs).map((o) => o.label),
    ['Free for the day', 'Forage for food', 'Forage for fuel', 'Set snares', 'Build', 'Fetch water'],
  );
});

test('a menu option picks its job back, and free picks none', () => {
  for (const o of jobMenu(jobs).slice(1)) assert.equal(jobOf(jobs, o.id).label, o.label);
  assert.equal(jobOf(jobs, FREE), null);
});

test("a choice is sent as the host reads a job: its id, a build's recipe and the amount; free sends nothing", () => {
  assert.deepEqual(bandJob(7, jobs[1], undefined, 30), { who: 7, job: 'forage:fuel', amount: 30 });
  assert.deepEqual(bandJob(7, jobs[3], 'lean_to', undefined), { who: 7, job: 'build', recipe: 'lean_to' });
  assert.equal(bandJob(7, null, undefined, undefined), null);
});

test("with no amount chosen, the job's default is sent; a job with no unit sends none", () => {
  assert.deepEqual(bandJob(7, jobs[4], undefined, undefined), { who: 7, job: 'water', amount: 24 });
  assert.equal(amountOf(jobs[4], undefined), 24);
  assert.equal(amountOf(jobs[3], 5), undefined);
});

test('a job held from yesterday is its own choice on the menu, with its amount, so asking it again carries it on', () => {
  const held = heldChoice(jobs, { who: 7, job: 'water', amount: 48 });
  assert.equal(jobOf(jobs, held.kind).id, 'water');
  assert.deepEqual(bandJob(7, jobOf(jobs, held.kind), held.target, held.amount), { who: 7, job: 'water', amount: 48 });
  assert.equal(heldChoice(jobs, undefined), null);
});

test('each person starts on a job of the list, dealt round', () => {
  const dealt = [0, 1, 2, 3, 4, 5, 6].map((i) => jobOf(jobs, dealtJob(jobs, i)));
  assert.ok(dealt.every((j) => j !== null));
  assert.notEqual(dealt[0], dealt[1]);
});

test('the page holds no job list of its own', async () => {
  const fs = await import('node:fs');
  const src = fs.readFileSync(new URL('../App/wwwroot/band.js', import.meta.url), 'utf8');
  assert.doesNotMatch(src, /Forage for|Set snares|Hunt small game|Fetch water|Study/);
});
