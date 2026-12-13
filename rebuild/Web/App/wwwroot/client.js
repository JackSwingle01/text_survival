// The page's whole interface to the game: newGame (or newSettledGame), act, view, save and load, each a promise. This
// implementation runs the game in a Web Worker; a server would replace this one file with fetch calls
// to the same five operations (documentation/rebuild/2026-11-21-wasm-hosting-spike.md).
/** The game minutes of a settling pass each message to the worker lives: how often its progress is heard, and how
 *  soon a Stop lands. */
const SETTLE_SLICE_MINUTES = 10;

export function createClient(url = new URL('./worker.js', import.meta.url)) {
  const worker = new Worker(url, { type: 'module' });
  const pending = new Map();
  let next = 0;
  worker.onmessage = ({ data }) => {
    const p = pending.get(data.id);
    pending.delete(data.id);
    if (data.ok) p.resolve(data.value);
    else p.reject(new Error(data.error));
  };
  worker.onerror = (e) => {
    for (const p of pending.values()) p.reject(new Error(e.message || 'worker failed'));
    pending.clear();
  };
  const call = (op, arg, transfer) =>
    new Promise((resolve, reject) => {
      const id = ++next;
      pending.set(id, { resolve, reject });
      worker.postMessage({ id, op, arg }, transfer ?? []);
    });
  return {
    /** A new world from this seed; resolves to the first view. */
    newGame: (seed) => call('newGame', seed),
    /** A new world with its settling pass of { days, people } run first, which takes minutes; resolves to the first
     *  view. onProgress hears { donePct, day, days, crossed, dead, inValley } after each slice: the pass is cut up so
     *  that there is something to hear. Once signal aborts, the next message stops the pass where it has got to. */
    newSettledGame: async (seed, { days, people }, onProgress = () => {}, signal = null) => {
      let at = await call('newSettledGame', { seed, days, people });
      for (onProgress(at); !at.done; onProgress(at))
        at = await (signal?.aborted ? call('stopSettling') : call('settle', SETTLE_SLICE_MINUTES));
      return call('view');
    },
    /** { verb: id } starts a verb; { advance: minutes } runs it on; { stop: true } drops it. */
    act: (action) => call('act', action),
    view: () => call('view'),
    /** The world as bytes (a versioned JSON save). */
    save: () => call('save'),
    load: (bytes) => call('load', bytes),
    /** Development only: a state for screenshots (Host Scenarios). */
    scenario: (name) => call('scenario', name),
    /** Development only: Observer mode (Host Observer), a world with no player in it. */
    observe: {
      /** Resolves to what never changes: terrain, named places, the camp, what can be spawned. */
      newWorld: (seed) => call('observeNew', seed),
      view: () => call('observeView'),
      map: () => call('observeMap'),
      advance: (minutes) => call('observeAdvance', minutes),
      spawn: (kind, x, y) => call('observeSpawn', { kind, x, y }),
      inspect: (x, y) => call('observeInspect', { x, y }),
    },
    /** The band prototype, answered by BandHost: four people set jobs at dawn, a dusk report at night. */
    band: {
      newBand: (seed) => call('bandNew', seed),
      view: () => call('bandView'),
      /** Sets the jobs, lives the day and the night; resolves to the next dawn's view with the report. */
      day: (jobs) => call('bandDay', { jobs }),
      /** Sets the jobs and starts the day to be watched; resolves to { live, dusk }. */
      dawn: (jobs) => call('bandDawn', { jobs }),
      /** Runs the watched day on, no further than dusk; at dusk view() has the report. */
      watch: (minutes) => call('bandWatch', minutes),
      /** The whole valley as it is, a MapDto for the live map. */
      map: () => call('bandMap'),
      /** A tile: the band's people on it with the player's side panels and their minds, and anyone else there. */
      inspect: (x, y) => call('bandInspect', { x, y }),
      /** Someone by id: { menu } of the tile they are on now, or { lost } in words once they can be followed no longer. */
      follow: (id) => call('bandFollow', id),
    },
  };
}
