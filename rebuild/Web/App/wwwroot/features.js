// The location features on the player's tile, read off the view: which is which, and each one's row in the Here drawer.

import { cap, esc, img, px, smalls } from './util.js';

export const fireFeature = (v) => v.locationFeatures.find((t) => t.kind === 'fire');
/** A fire that is burning or has embers to feed: it is tended, not started. */
export const fireLit = (v) => !!v.fire?.burning || v.fire?.phase === 'Embers';
/** The verb that lights a fire here: the tile's "Start a fire", or the cold pit's own "Light the fire". */
export const lightVerb = (v) =>
  v.tile.find((x) => x.kind === 'fire') ?? fireFeature(v)?.menu.find((x) => x.kind === 'fire');
/** The fire's fuel verbs, in the popup's order: what its keys 1 to 9 put on. */
export const fuelVerbs = (v) => fireFeature(v)?.menu.filter((x) => x.kind === 'fuel') ?? [];

/** The kinds the camp button and its drawer hold together. */
export const CAMP_KINDS = new Set(['shelter', 'rack', 'cache']);
export const campFeatures = (v) => v.locationFeatures.filter((t) => CAMP_KINDS.has(t.kind) && t.menu.length);

/** The forage ground's feature: the one whose menu holds the forage screen's Keep Walking. */
export const isForage = (v, t) => v.forage && t.menu.some((x) => x.id === v.forage.walkVerb);

/** A location feature as a menu drawer holds on to it: its place in the list shifts as things come and go. */
export const featureKey = (t) => `${t.kind}|${t.name}`;

/** A location feature's icon, by its LocationFeatureKind. */
export const FEATURE_ICON = {
  agent: 'ui/person',
  body: 'body',
  carcass: 'carcass',
  pool: 'ui/water',
  pile: 'ui/materials',
  fire: 'fire',
  shelter: 'shelter',
  track: 'ui/tracks',
  trodden: 'ui/tracks',
  rack: 'curing',
  cache: 'cache',
  bedding: 'bed',
  snare: 'ui/target',
};
/** A thing on the tile's own picture: a person's or animal's portrait where the host sends one, else its kind's. */
export const featureIcon = (t) => t.icon ?? FEATURE_ICON[t.kind] ?? 'ui/inspect';

export const condChips = (t) => t.conditions.map((c) => `<span class="cond">${esc(c.name)}</span>`).join('');

/** A thing on the tile, as a fact: what it is and its conditions. The pile's lines are what lies in it, its takes less the
 *  verb; a forage ground's, how searched it is. What can be done with it is its dock button's. */
export function hereFeature(v, t) {
  const pile = t.kind === 'pile',
    forage = isForage(v, t);
  const lines = pile
    ? t.menu.map((x) => x.label.replace(/^Take /, ''))
    : forage && v.forage.quality
      ? [`${cap(v.forage.quality)} ground`]
      : [];
  const name = pile ? 'Items' : forage ? 'Forage' : cap(t.name);
  return `<div class="here-row"><div class="feature-h">${img(forage ? 'ui/foraging' : featureIcon(t))}<b>${px(name)}</b>${condChips(t)}</div>${smalls(lines)}</div>`;
}
