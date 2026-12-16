# Company leaves the Survival panel; a Lonely chip (#1135)

## Hypothesis
Company drains about 3% an hour alone, from human cohesion 0.5: 0.5 × 0.5⁴ per hour. It costs something only under
`Priorities.CompanyWantPct`, 0.5, where `Body.Lonely` is above 0: sleep repays less and the sleeper can wake. The
page draws it in three places: the desktop Survival panel's bar list in `renderPanels`, the phone's vitals strip in
`renderStatus`, which draws every `v.vitals` entry, and the Body drawer's gauge. The first two go and the drawer
stays. `ViewBuilder.Alerts` gains a `lonely` chip whenever `Body.Lonely(b) > 0`, the same test the sleep cost reads,
so the chip and the cost start at the same moment. The view's `Vitals` list keeps company, because the drawer and
the person panels read it.

## Revised
- Skipped the scout and adversarial design-review sub-agents: the change is two filters and one chip, and the ticket
  names each place. I read the code myself.
- "Use the names table for the words": `names.json` holds words for enum values only, and no enum value means
  loneliness. `Deprivation` is the nearest, but adding `Lonely` there would put it on the consciousness and event
  paths. So the chip's words stay inline, as every other chip's do in `Alerts`.
- The chip's lines are `Company N%` and then "Sleep is less restful". The first line follows the Bleeding chip's
  `Blood N%`.
- The Host test failed alone at first: seed 42's start has a companion within reach, Sura, who filled company. The
  test now removes the other people first, as the fire-out test does, and spawns one beside the player for the
  with-company case.
- Rank 15 and kind `warn`: below every other chip, because it costs only sleep quality.

## Beyond the ticket
- `lonely` scenario plus `lonely` and `lonely-body` shot states, so the chip and the drawer can be screenshotted.
- `ViewBuilder.Panel` shares `Alerts`, so a lonely person's panel in the tile menu shows the Lonely chip too. Their
  company bar stays in that panel: the ticket is about the player's own Survival panel.
- Removed the dead `.panels .survival-stat[data-stat="company"]` CSS rule and `VITAL_BAR.company`.

## Evidence
- New Host test: fails without the chip, passes with it.
- Fast suite, `rebuild/tests.slnf`, `Category!=Slow`: Sim 3436 passed, 3 skipped; Host 218; Tune 40.
- Node suites: 259 pass. `shots.mjs --run`: exit 0. Biome clean.

## Review
- Applied: the scenario's company is derived from the Need and Want lines; the dead `company` colour in
  `renderStatus` is gone; the comments keep only the why.
- Not applied: one shared "drawer-only" set for the two page filters. The panel's list is fixed and ordered, the
  strip follows the view's order, and a constant for one vital would be speculative.

## Follow-ups
None.
