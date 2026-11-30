# #427: The effects kernel serves any holder

Hypothesis:
- Today: `Effects.Add/Set/Decay` mutate `BodyState.Effects` (a `List<BodyEffect>`, saved as is) in place. The survival step calls `Decay(body, 1)` each minute (skipped when a headless fight already lived the minute), then `Set` for the levels (Wet, Bloody, Dirty) and `Add` for the rest of `Process`'s pairs; `TickWounds` (every animal, each minute) calls `Decay(body, 1)`. Nothing in Effects reads an `Exposure`: the body turns exposure into effect levels through its own physiology (`BodySurvival.Process`). About 25 production files read severities. `Work.cs`'s Drink lowers Hyperthermia by writing the object's severity directly, and can leave it held at 0 until the next fade.
- Changes: Effects gains one pure kernel, `Effects.Next(holder, effects, drives, minutes)`: fade over the minutes, then each drive in order (worsen to at least, or set a level), over immutable `HeldEffect` values; it refuses a kind whose row does not apply to the holder. `Add`, `Set` and `Decay` on a body become that kernel's body calls (read the list, call `Next`, write it back in order). effects.json rows gain a required `holders` list; every row is `["Body"]` except Wet, `["Body", "Thing"]` (the spec's one Wet row). The loader refuses an empty or repeated list and body-only fields on a row with no Body.
- Affects: nothing in play. The saved type (`List<BodyEffect>`) and the list's order are kept, so the save format hash and the fixture's bytes stay.
- Stays green: the goldens, SaveTests (`TheFormat_*`, the fixture's byte-for-byte round trip), SurvivalTests, the fast suite.
- First red: EffectsPropertyTests' laws run as a theory over Body and Thing; the Thing case fails to compile without `Effects.Next`.

Revised (review): the Item-holder tests would have been empty (no row applies to items, and Wet holds at rate 0) → `Next` has an internal overload taking the table, and the tests run every law for an item over the real rows widened to items (`Gens.ItemDefs`); every row stays `["Body"]`, Wet included: the Wet ticket widens it, and nothing would read it today.
Revised (review): drives read the spec's "exposure" narrowly: Spoiling's curve and Frozen's (1 − Frozen) factor are rates, which neither a level nor a worsening can say → kept for this prefactor (the body's physiology turns exposure into drives and takes an Rng, so it stays outside the kernel); the Spoiling ticket adds a rate drive or a row-driven exposure input to `Next`.
Revised (review): a body's `Update` would make one kernel call per driven effect a minute → `Process` returns `EffectDrive`s (levels for Wet, Bloody, Dirty, as `Update` used to decide), and `Update` applies them in one `Effects.Step`; the fade stays its own call before clotting, which reads Wet.
Revised: `Decay(body, 0)` no longer drops an effect held at 0 (only Drink's direct write to Hyperthermia leaves one; nothing calls Decay with 0); with no minutes, the kernel does not fade.
Revised: `Thing` is a banned identifier (GLOSSARY: item, location feature) → the holder is `EffectHolder.Item`.
Revised: the comment ratchet put Effects.cs and BodySurvival.cs over 10% → comments trimmed; BodySurvival's "Set: zero dries you off" went with the drive that says Level.
Revised: Stryker on the effects module came back 87% (new: the strict threshold and treatment latch through a drive, Step's negative minutes; main's: the heat and healing readouts) → a drive reference model over directly generated held effects (zeros included), the readouts asserted, a no-op early return in Step removed (an equivalent mutant). 94.79%.
Revised: pre-existing tests changed only where effects.json's text moved: ContentTests' null-row case now matches Sweating's row with its holders.
Follow-up: Work.cs's Drink lowers Hyperthermia by writing the BodyEffect's severity directly, outside the kernel, and can leave it held at 0 until the next fade. Routing it through `Set` would remove it a minute earlier and could change an EffectStarted/Ended event, a change of play this prefactor does not make.

Checks:
- Fast suite: 2475 passed, 2 skipped. Goldens and SaveFixtureTests unchanged and green.
- Stryker (stryker-config.json, Effects.cs and Deprivations.cs): 94.79%, break 90.
- CLI, seed 11, 22 game hours through rain (Wet 96%, Shivering 85%, Hypothermia 23%), on main and this branch: identical output, and the saves are byte for byte the same.
