# A kill you watch on your tile is told (#611)

Hypothesis:
- Changes: `Narration.ForPlayer` tells a `Killed` by an animal on the player's tile while they are awake;
  the line reuses `Of`'s existing "{killer} kills a {species}." words via a new bring-down line.
- Affects: the journal only; no sim state, no save format.
- Stays green: kills the player makes themselves still read "You kill ...".
- Check: NarrationTests (kill on tile awake, asleep, other tile).
