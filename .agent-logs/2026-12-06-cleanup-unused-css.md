# Cleanup: CSS the page never uses

## Hypothesis

`old-web.css` says it holds "only the blocks" of the old game's stylesheet "the rebuild's page uses",
but more than half of it styles markup the page never writes: modals, overlays, section headers,
option buttons, the effect and injury bars, storage rows, the bar sizes and the warmth bar, and the
`data-stat` icon colours. `style.css` has the same in the first page's leftovers (`.thermo`,
`.dayband`, `.pips`, `.trk`, `.pf`, `.result-line`...). That is dead code, and it misleads anyone
who reads the stylesheet to learn what the page draws (`principles-code.md`, "Self-documenting";
the header says the opposite of what the file holds).

A class counts as unused when its name appears nowhere in `wwwroot/*.js`, `*.html` or `Web/Host/*.cs`.
Class names the page builds at run time are kept: `bar--${kind}` (health, food, water, energy, temp,
carry, progress), `kind-${…}`, `cat-${…}`, the fire status's classes and the alert kinds. A rule goes
when every selector in it names an unused class; a selector list loses only its unused selectors.
Then the custom properties and keyframes that only the deleted rules read go too. Proof class: page
refactor (the page's node suites and shots on both builds).

## Revisions

- (none)

## Left alone

- Classes whose name is also an ordinary word the scripts contain (`skill`, `top`, `up`, `on`): a
  word match keeps them, so a rule that may be dead stays rather than risk a rule the page needs.

## Follow-ups

- (none)
