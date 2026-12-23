// The dock's buttons, read off the view: what can be done here.

import { CAMP_KINDS, campFeatures, featureIcon, fireFeature, fireLit, isForage, lightVerb } from './features.js';
import { cap, dockOrder, dur, durRange, esc, featureSlot, img, pct, px, tip, verbIcon, verbTime } from './util.js';

/** The tile's verbs that are the Body drawer's, not the dock's. */
export const BODY_KINDS = new Set(['wash']);

export function verbButton(vb, { name = vb.label, sub = verbTime(vb), key = '', open = null, small = false } = {}) {
  const refused = vb?.refused;
  return `<button class="verb${small ? ' small' : ''}" ${open ? `data-open="${open}"` : `data-verb="${vb.id}"`} ${refused && !open ? 'aria-disabled="true"' : ''}
      ${refused ? tip(name, [`b:${cap(refused)}`]) : key ? tip(name, [sub, `m:Press ${key}`]) : ''}>
    ${img(verbIcon(vb), 'vi')}<span class="vn">${px(name)}${key ? ` <span class="key">${key}</span>` : ''}</span>
    <span class="vt ${refused ? 'no' : ''}">${esc(refused ? cap(refused) : sub)}</span></button>`;
}

/** The recipe that makes a camp: off camp it is the one make a player looks for first, so the dock holds it. */
const MAKE_CAMP = 'make_camp';

export function dockVerbs(v) {
  const out = [];
  const put = (slot, button) => out.push({ slot, html: button });
  const fire = fireFeature(v),
    light = lightVerb(v),
    camp = campFeatures(v),
    makeCamp = v.make.find((x) => x.make?.recipe === MAKE_CAMP);
  if (fire || light)
    put(
      'fire',
      verbButton(
        { id: 'fire', kind: 'fire', label: 'Fire' },
        {
          name: fireLit(v) ? 'Fire' : 'Start fire',
          sub: fireLit(v)
            ? v.fire.fuelHours > 0
              ? `${dur(v.fire.fuelHours * 60)} fuel`
              : v.fire.phase.toLowerCase()
            : light?.odds
              ? `${pct(light.odds.totalPct)} chance`
              : v.fire
                ? v.fire.phase.toLowerCase()
                : verbTime(light),
          key: 'F',
          open: 'fire',
        },
      ),
    );
  if (camp.length)
    put(
      'camp',
      verbButton(
        { id: 'camp', kind: 'improve', label: 'Camp' },
        {
          name: v.place.camp ? 'Camp' : cap(camp[0].name),
          sub: `${camp.reduce((n, t) => n + t.menu.length, 0)} things to do`,
          open: 'camp',
        },
      ),
    );
  else if (makeCamp && !v.place.camp) put('camp', verbButton(makeCamp, { sub: dur(makeCamp.make.workMinutes) }));
  for (const t of v.locationFeatures) {
    if (t.kind === 'fire' || CAMP_KINDS.has(t.kind) || t.menu.length === 0) continue;
    const slot = featureSlot(t);
    if (isForage(v, t)) {
      put(
        slot,
        verbButton(t.menu[0], {
          name: 'Forage',
          sub: v.forage.quality ? `${v.forage.quality} ground` : 'unsearched',
          key: 'G',
          open: 'forage',
        }),
      );
      continue;
    }
    if (t.action) {
      const a = t.menu.find((x) => x.id === t.action);
      put(
        slot,
        verbButton(a, {
          sub: a.refused ? '' : verbTime(a),
          key: a.kind === 'gather' && a.label === 'Forage' ? 'G' : '',
        }),
      );
    } else if (t.interact) {
      // A feature with a menu opens a drawer of its own; the pile's is its Items. A person shows as themself, not as the first thing to do with them.
      const can = t.menu.filter((x) => !x.refused).length,
        pile = t.kind === 'pile',
        name = pile ? 'Items' : cap(t.name);
      put(
        slot,
        verbButton(
          {
            ...t.menu[0],
            kind: pile ? 'take' : t.menu[0].kind,
            label: name,
            refused: can ? null : t.menu[0].refused,
            ...(t.kind === 'agent' && { icon: featureIcon(t) }),
          },
          {
            name,
            sub: pile ? `${can} to take` : `${can} things to do`,
            open: `feature:${v.locationFeatures.indexOf(t)}`,
          },
        ),
      );
    }
  }
  for (const vb of v.tile) {
    if (vb.kind === 'fire' || BODY_KINDS.has(vb.kind)) continue;
    put(
      vb.kind,
      verbButton(vb, {
        key: vb.kind === 'sleep' ? 'Z' : vb.kind === 'wait' ? 'Space' : '',
        small: vb.kind === 'wait' || vb.kind === 'rest',
        open: vb.durations && !vb.refused ? `time:${vb.kind}` : null,
        sub: vb.durations ? durRange(vb.durations) : verbTime(vb),
      }),
    );
  }
  const makeable = v.make.filter((x) => x.kind === 'make' && !x.refused).length;
  put(
    'make',
    verbButton(
      { id: 'make', kind: 'make', label: 'Make' },
      { name: 'Make', sub: makeable ? `${makeable} ready` : 'nothing yet', key: 'M', open: 'make' },
    ),
  );
  return dockOrder(out)
    .map((e) => e.html)
    .join('');
}
