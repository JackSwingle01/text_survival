# #999: salvage holds no meat, caches give gear, true stock-ran-out wording

## Hypothesis

- Raw meat reaches salvage through two loot tables, `BasicMeat` (the kill site, the bear's cache) and `SmallGame`
  (the bear's cache's other outcome). No other salvage, site stock or find rolls raw meat. `DriedMeat` is in three
  people's caches (`HiddenCache`, `AncientCache`, `EliteShelter`): preserved provisions someone left, not scavenged
  meat, and it does not rot in the pile. It stays; what people leave behind is #1003's grilling.
- A cache holds only resources today: nothing puts gear into one (`PutDownGear` goes to the pile only), so
  "Take <gear>" from a cache needs a way in too. `PutDownGear`/`PickUpGear` gain an optional cache, mirroring
  `PutDown`/`PickUp`'s `Into`/`From`. NPC kit choices (`Kit.cs`, `Serving.cs`) stay on the pile.
- The stock-ran-out refusal and stop say "the {stock} is picked clean" in two places in `Work.cs`.

## Decisions

- Revised: scouted inline rather than in a sub-agent; the change touches three known places, all read above.
- Revised: the kill site and bear's cache become bone salvage, their lines and verbs rewritten to be true. Not
  turned into carcass finds: the spec says only that the meat loot comes out, and a real predator's real kill is
  the found meat.
- Revised: a content rule at load, "raw meat comes only off a carcass", keeps any future loot, find or site stock
  from adding it back, as firewood's rule does.
- Revised: added "Put <gear> in the <cache>" so gear can reach a cache at all (beyond the ticket).
- Revised: wording "nothing is left to take from the {stock}".
- Revised: NPC kit and snare choices (`Kit.cs`, `Serving.cs`) filter to the pile (`From`/`Into` null), so no NPC
  behaviour changes with the new cache offers.
- Revised: the tests were written before the code but first run after it; the new ones fail on main by
  construction (new record fields, new wording, the meat rule).

## Checks

- Targeted classes, then the fast suite (`Category!=Slow`): one failure, WoodTests' deadfall wording, updated; all pass.
- `./run lint --fix`: clean but for ruff, actionlint and shfmt, not installed here and not reached by this change.

## Review

A fresh-context review of the first commit found five points; four fixed in their own commit:

- Revised: gear put in a cache counts the water its going spills into the cache against the cache's room.
- Revised: the stock stop says "you need an axe" when only tool-bound items are left (a deadfall's firewood by
  hand), as the refusal after it does; it said the stock was empty when it was not.
- Revised: the kill site's opening reads "picked over to the bone", no longer "not empty".
- Revised: taking gear out of a snow cache tidies it away when emptied, as taking a resource does.
- Kept: no event for a gear take from a cache; the pile's gear take has none either.
- Fast suite after the fixes: 3212 passed, 0 failed.

## Follow-ups

- Not checked in the CLI or the page: getting a cache on a tile there needs a built one, and the verbs reach both
  only through `Verbs.At`, which the tests drive.
