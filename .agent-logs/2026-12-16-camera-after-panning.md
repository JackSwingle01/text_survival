# #1130: Clicking a tile after panning no longer throws the map away from the player

Hypothesis: map.js judges `lazyCamera` from `rest`, but draws at `rest + pan`, so on a dragged map a tile tapped in
the clear looks off screen and the camera jumps; closing its sheet then moves it again to fetch the player. Judging from
`rest + pan`, and letting the player go while panned, fixes both and changes nothing with no pan.
Revised: scouted inline rather than by a sub-agent: the issue names the line, the cause and the fix, simulated.
Revised: the issue's three lines went into util.js as `pannedCamera`, beside `lazyCamera`, so page.test.mjs checks
both criteria in node: a tap in the clear moves nothing, one under the drawer moves 3.75 cells, just enough.
Revised: `--steady`'s camera check judged the player too, so a panned map with the player off screen would pass
before the fix. The recorder now reads `map.panned()`, and while panned the check judges the picked tile alone;
with nothing picked, any move is red.
Revised: the new `pan` scene taps tiles by their place on screen, a new `spot` move, since `tile` aims from the
player, who after the drag may be near the edge. On the desktop the tile sheet covers the middle, so there the
scene checks "moves only enough"; on phones it checks "stays put".
Revised: a scene with `scenario: null` loads no scenario; before, `??` fell through to the scene's name.
Follow-up: TileSheet.Cause has no arm for OpinionCause.GaveMe or GaveWhatINeeded, so the companion's sheet after a
gift throws in `--steady`'s start scene, on main as here. Not filed: the GitHub token had expired.
Follow-up: the full `--steady` over every scene ran past 30 min here; the start and pan scenes ran on every viewport.
