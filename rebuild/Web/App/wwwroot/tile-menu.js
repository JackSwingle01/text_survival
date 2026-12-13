// A clicked tile's menu, TileMenuDto from the host's TileMenu: the main game's drawer and the band's page both show it. The tile's
// sheet first, its empty groups left off, then who is there, the one selected opening its side panels beneath its row.
import {
  clothingTip,
  deg,
  esc,
  img,
  opinionHtml,
  pct,
  sheetEntryHtml,
  sheetHtml,
  sym,
  titleTip,
  vitalLevel,
} from './util.js';

/** The bar colours and glyphs of the player's survival panel, by vital. */
const VITALS = {
  vitality: ['health', 'monitor_heart', 'Vitality'],
  warmth: ['temp', 'thermostat', 'Warmth'],
  food: ['food', 'restaurant', 'Food'],
  water: ['water', 'water_drop', 'Water'],
  rest: ['energy', 'bolt', 'Rest'],
  company: ['company', 'groups', 'Company'],
};
const LEVEL = { crit: 'danger', low: 'warning' };
const panel = (glyph, title, body) =>
  `<div class="panel"><div class="panel__header">${sym(glyph)}${esc(title)}</div>${body}</div>`;
const row = (label, value) =>
  `<div class="stat-row"><span class="stat-row__label">${esc(label)}</span><span class="stat-row__value">${value}</span></div>`;
/** A panel only when it has something to hold: an empty list is no panel, not one that says "None". */
const panelOf = (glyph, title, items) => (items.length ? panel(glyph, title, items.join('')) : '');

/** The clothing, ClothingDto, as the old web game's orange bar filled by the heat it holds, never coloured low, its tip
 *  clothingTip's; named and with its share beside it where it stands among the vitals. A native title, for the Tribe
 *  page has no hover tip. */
export const clothingBar = (c, named = false) =>
  `<div class="survival-stat" ${titleTip(...clothingTip(c))}><span class="stat-icon">${sym('apparel', '')}</span>
    ${named ? '<span class="tile-vital">Clothing</span>' : ''}<div class="bar bar--warmth"><div class="bar__fill" style="width:${Math.round(c.pct * 100)}%"></div></div>
    ${named ? `<span class="num tile-vital-v">${pct(c.pct)}</span>` : ''}</div>`;

/** One on the tile as the player's side panels show the player: their mind, with their opinion of the player where there is
 *  one, vitals and alerts, then effects, injuries, capacities and pack where there are any. */
function actorDetail(a, now) {
  const p = a.panel;
  const bars = p.vitals
    .map((v) => {
      const [kind, glyph, name] = VITALS[v.stat];
      return `<div class="survival-stat" title="${esc([pct(v.pct), ...v.details].join('\n'))}"><span class="stat-icon">${sym(glyph, '')}</span>
        <span class="tile-vital">${name}</span><div class="bar bar--${kind}"><div class="bar__fill ${LEVEL[vitalLevel(v)] ?? ''}" style="width:${Math.round(v.pct * 100)}%"></div></div>
        <span class="num tile-vital-v">${pct(v.pct)}</span></div>`;
    })
    .join('');
  const b = p.body;
  const pack = p.pack && [
    ...p.pack.stacks.map((x) => row(x.name, `${x.kg} kg`)),
    ...p.pack.gear.map((g) => row(g.name, g.holds ?? pct(g.conditionPct))),
  ];
  return `<div class="tile-detail">
    ${panel(
      'psychology',
      'Mind',
      `<div class="ses">${p.mind.map((e) => sheetEntryHtml(e, now)).join('')}${a.opinion ? `<div class="se">${opinionHtml(a.opinion, now)}</div>` : ''}</div>`,
    )}
    ${panel(
      'favorite',
      'Survival',
      `${bars}${clothingBar(b.clothing, true)}${p.alerts.map((x) => `<div class="effect-item ${x.kind === 'danger' ? 'danger' : 'warning'}">${esc(x.text)}</div>`).join('')}
      ${row('Body', deg(b.coreTempF))}${row('Stomach', `${Math.round(b.caloriesKcal)} kcal`)}${row('Water', `${(b.hydrationMl / 1000).toFixed(1)} L`)}`,
    )}
    ${panelOf(
      'error',
      'Effects',
      b.effects.map(
        (e) =>
          `<div class="effect-item ${e.severity >= 0.5 ? 'danger' : 'warning'}"><span>${esc(e.name)}</span> <span>${pct(e.severity)}</span></div>`,
      ),
    )}
    ${panelOf(
      'healing',
      'Injuries',
      b.injuries.map(
        (i) => `<div class="injury-item moderate">${esc(i.name)} <span class="muted">${pct(i.severity)}</span></div>`,
      ),
    )}
    ${panelOf(
      'accessibility_new',
      'Capacities',
      b.impaired.map((c) => row(c.name, pct(c.pct))),
    )}
    ${pack ? panelOf('backpack', `Pack ${p.pack.packKg.toFixed(1)} / ${p.pack.capacityKg} kg`, pack) : ''}
  </div>`;
}

/** A row of the tile's list: the map's icon, the name, what they are doing and an animal's group; it only opens, so a chevron. */
const actorRow = (a, open) =>
  `<button class="mi tile-actor" data-actor="${a.id}" aria-expanded="${open}">${img(a.icon)}<span>${esc(a.name)}<small>${esc(a.doing)}</small>${a.group ? `<small>${esc(a.group)}</small>` : ''}</span>${sym('chevron_right', 'tile-chev')}</button>`;

/** Who is selected as the menu comes back: the one picked while they are still there; else, where one alone is there, them. null
 *  is a choice, the list closed, and stays; undefined is none made yet. */
export const pickOf = (actors, picked) =>
  picked === null || actors.some((a) => a.id === picked) ? picked : actors.length === 1 ? actors[0].id : null;

/** What trails the place's name in the header: its terrain where the name is not it. */
export const tileMenuChips = (d) =>
  d.terrain && d.place !== d.terrain ? `<span class="terrain-chip">${esc(d.terrain)}</span>` : '';

/** Draws a menu again in the box it scrolls in: where it was scrolled, or from the top when fresh, a tile or drawer the box did
 *  not show. The box keeps one height, style.css's --menu-h, so what changes in it as the clock runs scrolls inside it. */
export function drawScrolled(box, draw, fresh) {
  const top = fresh ? 0 : (box()?.scrollTop ?? 0);
  draw();
  box().scrollTop = top;
}

/** The menu's body. now: the view's minute, for how long ago a fact was so; picked: the actor opened, by id; unseen: what ground
 *  never seen says; lead: who heads it, by id, above the tile's sheet: the band's page puts the one it follows there, so the
 *  sheet, which differs from tile to tile, never moves them as they go: nothing on the page moves on its own; pileOpen: whether
 *  the player has opened the pile to its goods, kept by the page until they shut it. */
export function tileMenuBody(d, { now, picked, unseen, lead: first, pileOpen = false }) {
  if (!d.sheet) return `<div class="tile-menu"><p class="note">${esc(unseen)}</p></div>`;
  const sheet = { ...d.sheet, groups: d.sheet.groups.filter((g) => g.entries.length) };
  const lead = d.actors.filter((a) => a.id === first);
  const actors = [...lead, ...d.actors.filter((a) => a.id !== first)];
  const list = actors.length
    ? `<div class="sec"><div class="sec-h"><span class="label">Who is here</span></div><div class="menu">${actors.map((a) => actorRow(a, a.id === picked) + (a.id === picked ? actorDetail(a, now) : '')).join('')}</div></div>`
    : '';
  const facts = sheet.groups.length || sheet.seenMinute != null ? sheetHtml(sheet, now, { pileOpen }) : '';
  return `<div class="tile-menu">${lead.length ? list + facts : facts + list}</div>`;
}

/** Whom the menu follows, above its header: their name and the way to stop; or, once they can be followed no longer, why in the
 *  host's words, and that the menu has stopped. f: { name, lost? }. */
export const followBar = (f) =>
  f.lost
    ? `<div class="follow-bar lost" role="status">${sym('location_disabled')}<div><b>${esc(f.name)}</b><div>${esc(f.lost)}</div><div class="muted">No longer following.</div></div></div>`
    : `<div class="follow-bar">${sym('my_location')}<div>Following <b>${esc(f.name)}</b></div><button class="band-btn" id="unfollow">Stop following</button></div>`;
