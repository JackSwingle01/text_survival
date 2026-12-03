# Cleanup: delete dev/TESTING.md

Hypothesis: `dev/TESTING.md` tells agents to drive the game through `play_game.sh` and a
`TEST_MODE` file I/O ("CRITICAL: ALWAYS use the play_game.sh script"). Both were removed in
d6b7b70c (2025-12-26); `git grep TEST_MODE` finds no code. No live doc links the guide, only
archives under `dev/complete/`. Deleting it changes no build output; the proof's class is docs.

Survey notes: a pass for production members that nothing calls found only `ClothingHeatStoredF`
(BodySurvival.cs) and `SubstrateProfile.Impassable` (Ground.cs, a busy file) with no caller at all;
the rest are called by tests, and removing them would change tests.

Follow-up: `documentation/temperature-balance-analysis.md` still shows `play_game.sh` commands in a
historical analysis; left as a record of how that analysis was run.
