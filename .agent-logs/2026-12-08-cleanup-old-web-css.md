# Cleanup: old-web.css holds only what the page uses

## Hypothesis

`rebuild/Web/App/wwwroot/old-web.css` says, in its header and in the decision
`2026-12-03-the-old-web-games-look-for-the-ui.md`, that it carries the old web game's tokens and only the
components the rebuild's page uses. Half of it is rules for components the page never builds: modals and
overlays, option buttons, section headers, stats rows, size and colour variants of bars, buttons, panels and
stat rows, the bar-chart effect and injury rows, storage and available-action rows, and the `data-stat`
icon colours. A class-by-class search of every `.js` and `.html` under `wwwroot`, `style.css`, `observe.css`
and the host's C# found no element that carries them; the page builds its classes in template strings and
three `classList` calls (`on`, `shake`, `err`, `two`, `one`, `dragging`, `spawning`), and the dynamic ones
(`bar--${kind}`, `FIRE_STATUS`, `danger`/`warning`, `moderate`) were checked by hand and kept. Then 24
tokens no rule reads any more went too. No rule that matches an element changed, so the page looks the
same. Proof class: refactor (page).

## Revisions

(none)

## Left alone

- The tokens and rules the page reads, even where `style.css` overrides some of their properties: which
  property wins is the cascade's call, and a deletion there could change a pixel.

## Follow-ups

(none)
