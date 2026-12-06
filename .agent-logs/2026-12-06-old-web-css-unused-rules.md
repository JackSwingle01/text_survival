# Cleanup: old-web.css rules and tokens nothing uses

## Hypothesis

`rebuild/Web/App/wwwroot/old-web.css` (971 lines) says it holds "the components the rebuild's page uses",
yet 69 of its 111 classes appear in no script, page or host string: the old game's modals, overlays,
option buttons, section headers, injury and effect bars, button and panel modifiers, `data-stat` icon
colours (no element sets `data-stat`) and the `compact-stat` twin of `survival-stat`. The deletion test
holds for every one: nothing renders them, so deleting the rules, then the 23 custom properties only
those rules read, changes no pixel. Dynamic class names were checked first: `bar--${kind}` (temp,
health, food, water, energy, carry), `FIRE_STATUS` (cold, fire-safe, fire-warning, fire-critical),
`effect-item` with danger or warning, `injury-item` with moderate or nothing. The rules that keep a live
selector stay, in their order, so the cascade is unchanged. Proof class: refactor (the page).

## Revisions

- (none)

## Left alone

- `style.css` has about twenty classes no script names as a whole word (`big-stat`, `clock-row`, `dayband`,
  `pips`, `trk`, `tween`...). Its markup builds class names from view fields (`${a.kind}`,
  `${esc(l.line.kind)}`, `${cls}`), so each needs reading against the host before it can go; `main.js`
  and `util.js` are claimed files today.

## Follow-ups

- The unused `style.css` rules above, checked one by one against what the host sends.
