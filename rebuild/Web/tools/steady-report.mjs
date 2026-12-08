// One steadiness report from runs made apart: `node steady-report.mjs <out> <dir>...` reads each <dir>/results.json
// (shots.mjs --steady --report <dir>, one viewport each so they can run in parallel) and writes <out>/index.html over
// them all, the never-pressed list judged across every run. The screenshots stay where they are; <out> must be the
// parent of each <dir>.
import fs from 'node:fs';
import path from 'node:path';
import { reportHtml, unpressed } from './steady.mjs';

const [out, ...dirs] = process.argv.slice(2);
if (!out || !dirs.length) {
  console.error('usage: node steady-report.mjs <out> <dir>...');
  process.exit(2);
}
const runs = [],
  offered = [],
  presses = [];
for (const dir of dirs) {
  const r = JSON.parse(fs.readFileSync(path.join(dir, 'results.json'), 'utf8')),
    rel = path.relative(out, dir);
  for (const run of r.runs)
    for (const sc of run.scenes) for (const st of sc.steps) if (st.shot) st.shot = path.join(rel, st.shot);
  runs.push(...r.runs);
  offered.push(...r.offered);
  presses.push(...r.presses);
}
const missing = unpressed(offered, presses);
fs.writeFileSync(path.join(out, 'index.html'), reportHtml(runs, { unpressed: missing }));
const red = runs.flatMap((r) => r.scenes.flatMap((s) => s.steps.filter((x) => x.problems.length))).length;
console.log(`${path.join(out, 'index.html')}: ${red} red steps, ${missing.length} actions never pressed`);
