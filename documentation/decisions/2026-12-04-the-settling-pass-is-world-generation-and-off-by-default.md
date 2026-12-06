Last modified: 2026-12-06

# The settling pass is world generation, and off by default

A new world may be settled before the player's game begins (`SettlingPass`, `rebuild/Sim/Minds/Settling.cs`):
a band of 20, in households of 2 to 4, sets out from the starting camp for the crossing and is simulated
for 10 days by the ordinary step. Whoever stands on the far side has left the world; the rest become
ordinary NPCs, and the player and their companion enter at the camp when the pass ends, so the
player's first morning is day 11. The pass is a step of making the world, not part of a run, and three
things follow. The player is not in the world while it runs, so nothing can eat, see or starve them. The
march is state of the pass, which the world holds only while it runs (`World.Settling`, unsaved): a
marcher's mind reads it from there, `Finish` lets go of it, and a world cannot be saved during its pass, so
no save holds a march and a loaded game goes on as the one in memory would. And only the one march rule
that worked in the prototype (#684) was built: by day when nothing is at Need, hunger marched through, a
halt before dusk, into the pass only warm and watered, on a pass tile stopping for nothing, with kin
ahead on the way pulling a marcher on past the halt and past all but Critical. Settled kin walking to
each other's camps did not keep households together and was left out; what keeps survivors together is
their opinion of each other alone (familiarity when this was decided). It is off by default, asked for with `--settle` on the CLI and `?settle=1` on the
page, because ten days of the valley take about two minutes natively and an estimated fifteen or more in
the browser; it comes on by default when the simulation is fast enough. Asked for by Jack (2026-12-04);
the ownership of the march and the player's absence were chosen in the PR that built it.
