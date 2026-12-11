// The collector as a service: `npm start`. DATABASE_URL names the Postgres; ALLOWED_ORIGINS the pages that
// may post, comma-separated; PORT the port, which Render sets.
import http from 'node:http';
import pg from 'pg';
import { createCollector } from './collector.mjs';
import { pgStore } from './store.mjs';

const need = (name) => {
  const v = process.env[name];
  if (!v) throw new Error(`${name} is not set`);
  return v;
};

const pool = new pg.Pool({ connectionString: need('DATABASE_URL'), max: 5 });
const store = pgStore(pool);
await store.init();
const origins = need('ALLOWED_ORIGINS')
  .split(',')
  .map((o) => o.trim())
  .filter(Boolean);
const port = Number(process.env.PORT ?? 10000);
http.createServer(createCollector({ store, origins })).listen(port, () => {
  console.log(`collector on ${port}, for ${origins.join(', ')}`);
});
