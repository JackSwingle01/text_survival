// The Tribe page's job menu, built from the host's job list: run with
//   node --test tools/band-jobs.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { FREE, bandJob, dealtJob, jobMenu, jobOf } from '../App/wwwroot/band-jobs.js';

/** A BandViewDto's jobs, as BandHost.View writes them. */
const jobs = [
  { label: 'Forage for food', kind: 'Forage', focus: 'Food', choices: [] },
  { label: 'Forage for fuel', kind: 'Forage', focus: 'Fuel', choices: [] },
  { label: 'Set snares', kind: 'Trap', choices: [] },
  { label: 'Build', kind: 'Build', choices: [{ id: 'lean_to', name: 'Lean-to' }] },
  { label: 'Fetch water', kind: 'Water', choices: [] },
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

test('a choice is sent as the host reads a job: kind, a forage focus, a build recipe; free sends nothing', () => {
  assert.deepEqual(bandJob(7, jobs[1], undefined), { who: 7, kind: 'Forage', focus: 'Fuel' });
  assert.deepEqual(bandJob(7, jobs[3], 'lean_to'), { who: 7, kind: 'Build', recipe: 'lean_to' });
  assert.deepEqual(bandJob(7, jobs[4], undefined), { who: 7, kind: 'Water' });
  assert.equal(bandJob(7, null, undefined), null);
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
