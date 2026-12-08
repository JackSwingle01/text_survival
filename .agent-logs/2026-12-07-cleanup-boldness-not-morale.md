# Cleanup: combat says boldness and resolve, not morale, courage or nerve

## Hypothesis

GLOSSARY.md's **Boldness** avoids "morale, courage, aggression" and **Resolve** avoids "margin, nerve,
morale", yet combat's code names them: `MoraleEvent`, `Morale(...)`, `RoundMorale`, seven `*Morale`
constants, `Courage(...)` and a `nerve` local in `CombatAI.cs`, their callers in `Combat.cs`, and
comments in `Fauna.cs` and `Fire.cs`. `NoBannedGlossaryWords` held `Margin`
but not these, so nothing stopped them. A rename changes no behaviour: none of these names is saved
(`CombatUnit.BoldnessModifier` and `SignalModifier`, which are, keep their names).

Renames: `MoraleEvent` → `BoldnessEvent`, `Morale` → `ShiftBoldness`, `RoundMorale` →
`RoundBoldness`, `XMorale` → `XBoldness`, `Courage` → `BoldnessWithoutAllies` (the species' boldness,
the fight's shift and the wound's cost, before `AllyBonus`), `nerve` → `boldness`. The four words
join `BannedWords`, so the check holds them out of the Sim.

Proof class: refactor.

## Revisions

- Revised: `Cell.DirectionTo`'s comment said "morale reads its raw dot products"; nothing reads its
  dot products (its callers move along it or turn it sideways), so the comment went rather than being
  renamed into another false claim.
- Revised: `PileFeedingTests`' "ravens (no nerve at all)" stays: a raven's boldness is 0.3, so
  "no boldness" would be false, and it is a test's prose, not a Sim identifier.

## Left alone

- `CombatTests.OpeningMoraleAndTheFearAFightLeaves` keeps its name: the busy parity checklist cites it.
- `Tools/Tune/runs/2026-11-21-shakedown/` and the dated docs: records of their day.
- species.json's header calls threat, boldness and cohesion "the morale numbers": content is outside what a cleanup may change.
- `CombatUnit.BoldnessModifier` and `SignalModifier` add to boldness, so by the naming table they are
  Deltas; they are saved fields, and renaming them changes the save format.

## Follow-ups

- Rename the saved `CombatUnit.BoldnessModifier` and `SignalModifier` to `...Delta` with the save
  fixture regenerated (`documentation/save-format.md`).
