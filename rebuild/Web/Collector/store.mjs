// The collector's store in Postgres: a row per page session and a row per chunk, keyed by the session and
// the chunk's number so a resent chunk is stored once. The tables are made on start if missing.

export const SCHEMA = `
create table if not exists sessions (
  id uuid primary key,
  player uuid,
  build text,
  user_agent text,
  started_at timestamptz,
  first_seen timestamptz not null default now(),
  last_seen timestamptz not null default now()
);
create index if not exists sessions_player on sessions (player);
create table if not exists chunks (
  session uuid not null references sessions (id),
  seq integer not null,
  received_at timestamptz not null default now(),
  entries jsonb not null,
  primary key (session, seq)
);
`;

/** pool: a pg Pool. */
export function pgStore(pool) {
  return {
    init: () => pool.query(SCHEMA),
    async save(session, chunks) {
      const c = await pool.connect();
      try {
        await c.query('begin');
        await c.query(
          `insert into sessions (id, player, build, user_agent, started_at) values ($1, $2, $3, $4, $5)
           on conflict (id) do update set last_seen = now(), build = coalesce(sessions.build, excluded.build)`,
          [session.id, session.player, session.build, session.userAgent, session.startedAt],
        );
        let stored = 0;
        if (chunks.length) {
          const r = await c.query(
            `insert into chunks (session, seq, entries)
             select $1::uuid, seq, entries from unnest($2::int[], $3::jsonb[]) as t (seq, entries)
             on conflict do nothing`,
            [session.id, chunks.map((k) => k.seq), chunks.map((k) => JSON.stringify(k.entries))],
          );
          stored = r.rowCount;
        }
        await c.query('commit');
        return stored;
      } catch (e) {
        await c.query('rollback');
        throw e;
      } finally {
        c.release();
      }
    },
  };
}
