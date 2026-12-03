# Cleanup: a remembered fire's hours are aged in one place

Hypothesis: `TileMemory.FireHours` (hours a fire will burn, as of `VisitedMinute`) is aged by each
reader with its own copy of the arithmetic: `Npc.RememberedFireMinutes` (`h * 60 - (now - (Visited ??
Seen))`) and `MapView`'s place marks (`h - (now - v) / 60.0`). The architecture doc's Memory row flags
it ("aged by its readers, to be merged"). That breaks "Single source of truth" (principles-code.md).
Fix: one read on the memory, `TileMemory.LitHoursLeftAt(minute)`, both readers call it, and the doc's
note goes.

Behaviour-free because `FireHours` is written only in `Memories.Observe`, on the same line pair that
sets `VisitedMinute`, so the Npc's `?? SeenMinute` fallback never ran (the save fixture agrees). The
Npc's arithmetic moves from minutes to hours, so bits may differ at the last place; the fingerprint
decides.

Revision: first named it `FireHoursLeftAt`; `OnlyFire_EstimatesBurnTime` flags any member named
`*FireHours*`. This read ages Fire's own reckoning (`Fire.HoursItWillBurn`) rather than estimating a
burn, so renamed to `LitHoursLeftAt` instead of adding an exception.

Not touched: `TileSheet` shows the unaged `FireHours` with its visited minute, a fact as of then,
which is the field's meaning.

Survey also found, not taken: `WorkSession.DoneKg` is saved but never read or written; `Narration.Pct`
copies `Names.Pct`; `terrain-core.js` exports `WINTER` and `WINTER_WORLD` that nothing imports;
`CommentHygieneTests.NotYetSwept` is an empty list with a branch reading it.
