# Frostbite gets its moment: a dealt minute and a cold flash (#878)

## Hypothesis

Frostbite injuries are made in `Body.Frostbite` (inside `Body.Update`, which has no minute), deepen every cold minute,
and are told once, by `Frostbitten`, when they first break the skin (`Body.Tick`, which has `world.Minute`). Their
`Dealt` is never set, so the page's `hurtNews` never flashes for them. Stamping `Dealt` in `Tick` on the minute the skin
breaks, beside `Frostbitten`, gives the page that moment; adding the injury's kind to `InjuryDto` lets `hurtNews` ask
for a cold flash (white-blue edge, colder thinner sound) instead of the red.

Unchanged: blows still stamp through `DamageResult.StampLanded`; the save format already holds `Dealt`.

## Revised

- Unattended run: the scout, design review and code review were done inline by the build agent rather than by
  sub-agents; the change is small (one Sim line, one DTO field, a page branch).
- "When it forms" read as the minute frostbite breaks the skin (the minute `Frostbitten` tells it), not the first
  sub-visible minute of frost: the flash should land with the log's line, and a minute that deepens it never re-flashes.
  Frostbite that heals closed and opens again is stamped again, as it is told again.
- The `frostbite` scenario ran its cold through `Body.Update`, which has no minute and so could never stamp; it now runs
  the same minutes through `Body.Tick`, so its view carries the dealt minute.
- `InjuryDto` gains `Kind` (lower-case code, e.g. `frostbite`) so the page chooses the flash by kind, not by the words.
- When a blow and frostbite land in the same view, the red wins: a blow is the more urgent news.
- Review: the scenario's two hours of cold run on one clock minute (advancing it would move the scenario's clock two
  hours); kept, and said so in its comment. Its body rolls now draw from the world's `body` stream, not `scenario`, so the
  scenario's state differs slightly from main's; harmless for a prepared state.
- Review: the page picks the flash by `kind === 'frostbite'` rather than the Host sending a flash tone; kept, as the page's
  presentation choice, the way StackDto's Kind picks a colour.

## Follow-ups

None. A frostbite flash in a live run (walked into, not prepared) is shown only through the `hurt-cold` shot,
which forgets the scenario's marks so its frostbite lands with the next view.
