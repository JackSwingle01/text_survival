# #1055: Load only the icons the page uses

Hypothesis:
- Changes: `index.html`, `band.html` (Google's full Material Symbols link out, a preload of a self-hosted subset in), `style.css` (`@font-face` for it), a new `tools/icon-font.mjs` that collects the page's glyph names and fetches the subset from Google into `wwwroot/fonts/`, `page.test.mjs` (a test that the subset holds every name the page uses), `shots.mjs` (each shot fails on an icon showing its name), `serve.mjs` (woff2 MIME type).
- Affects: every Material Symbols glyph on the game page and the band page; today they come from a 4.0 MB variable font on Google, and show as their names until it arrives or forever when Google is blocked.
- Stays green: `node --test rebuild/Web/tools/*.test.mjs`; shots.mjs states on desktop and phone, `--band-follow`.
- First red: the new page.test.mjs test fails on a missing subset names file.

Revised: the issue points at `page.test.mjs:826` as already collecting the names; nothing there does, and many glyphs reach `sym()` through helpers' arguments (`panel`, `statRow`, `statBar`, the VITALS tuples) → collect every string literal in the page's JS and HTML that names a Material Symbol, checked against Google's full name list committed as a fixture; a few words that are also glyph names (`water`, `map`) ride along at a few hundred bytes each.
Revised: scouted in this session rather than in a sub-agent: the surface is two `<link>` tags, one CSS rule and the test files, all read above.
Revised (review): a glyph name missing from the committed full list would drop out of the collected names and pass the test → a second test checks the names the code certainly means as glyphs (the values of SYMBOL, SKY_SYMBOL and FRONT_SYMBOL, the literals inside `sym(...)`, and the HTML's icon spans) against the subset with no filter.
Revised (review): the subset's names file would be published under wwwroot → it lives in `tools/fixtures/` beside the full list.
Revised (review): an unversioned font URL lets a browser keep a cached font that lacks a glyph added later → the URL carries `?v=<hash of the font>` in `style.css` and both pages' preloads, and the test checks the hash matches the file.
Revised (review): a width over 1.5× the box's height misses a three-letter name in fallback text → the shots check flags an icon whose content is wider than 1.25em or zero, skipping elements with no box.
Revised: the review suggested Google's metadata endpoint for the full list (5.8 MB, every family) → kept the codepoints file from google/material-design-icons; the names the page uses that are newest (`skeleton`, `deceased`, `weather_mix`, `clear_day`, `severe_cold`) are all in it.
Revised: the shots check first measured the icon's box, `scrollWidth`, which is a fixed 20 px for a 15 px panel-header glyph and flagged every one → it measures the glyph's text through a Range, and a published copy with `ui/clock` pointed at `whatshot` fails it with `the icon "whatshot" shows as text`.
Revised: removed `font-variation-settings` from `.ms`: the subset is one static instance, so the axes it set no longer exist.
Follow-up: `shots.mjs --band-follow` fails on main as on this branch, "the one followed moved only 0 tiles in a minute"; it predates this change.
Revised (review): the tool and the test each built the set of named glyphs, and the test added `question_mark` by hand → one `namedGlyphs()` in icon-font.mjs, with util.js's tables inside `certainGlyphs()`; `ALL` and `NAMERS` renamed `ALL_NAMES` and `FONT_URL_FILES`, the font's path one constant; the README no longer copies the font's size.
