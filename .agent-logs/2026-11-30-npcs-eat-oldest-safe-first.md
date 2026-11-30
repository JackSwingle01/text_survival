# #432: NPCs eat the oldest safe piece first

Hypothesis:
- Changes: `Nausea` (a `SafeBelow`-style test of a piece against nausea's threshold, effects.json
  `fromSpoilingLevel` 0.3, and the NPC eating order: most spoiled under it first, then least spoiled past
  it); `Items` (a move by weight over whole pieces in a given order, Move's rule otherwise); `Work`'s `Eat`
  (an `NpcMind` eater takes its pieces in that order; the player keeps lightest first, as the spec's ticket 4
  says).
- Affects: today every eater, NPC or player, eats lightest first (`Items.Move`), whatever the spoiling, so
  an NPC with a fresh and a 20% spoiled cut eats whichever is lighter and the other spoils on.
- Stays green: `NauseaTests`, `SpoilingTests`, `NpcTests`, `WorkTests`, the fast suite. The NPC and food
  benches may move a little: NPCs now finish older meat before it turns.
- First red: a new `NauseaTests` fact, an NPC with a fresh and a 20% spoiled cooked cut eats the 20% one;
  today it eats the lighter (fresh) one.
