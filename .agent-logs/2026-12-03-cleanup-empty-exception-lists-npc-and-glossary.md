# Retire the last empty exception lists: the NPC's public interface, its fuel rules and the glossary's words

## Hypothesis

#644 retired four architecture checks' empty exception lists and named what it left. Three more lists
were empty and have no `dev/ratchets.md` section, so nothing would ever retire them:
`NpcInternalUses` and `NpcFireRules` (empty `SetRatchet` lists) and `BannedWords`, whose every count
is 0 (a `CountRatchet` held at zero). Each check now reports every hit directly with the same fix text;
`BannedGlossaryWords_Ratchet` becomes `NoBannedGlossaryWords`, and "Where things go" names it.

## Revisions

None.

## Left alone

- `TierBreachesToday` (empty): a test asserts `TierProblems`' ratchet messages, and a cleanup changes no
  assertions (as #644 said).
- `SpeciesNamedInCode` has debt but no `dev/ratchets.md` section (#644's follow-up); burning it down
  needs design (#381, #386).
- `WorkSession.DoneKg` is read by nothing, but it is saved, so deleting it changes the save format.

## Follow-ups

- `WorkSession.DoneKg`: saved, never read.
