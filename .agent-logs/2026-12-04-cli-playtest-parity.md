# CLI: the blind playtest's findings, to the page's information and no further

Hypothesis: most of what the blind playtest (#669) blamed on the game is the CLI dropping what the view already
carries, or a CLI rule that breaks a script: `MapDto.Edges` and the terrain names (the page's hover), the tile
sheet (`ActDto.Look`, the page's click), the walk buttons the page always shows, and the page's Stop button. The
fix is in `rebuild/Cli` alone: no host, Sim or page change, and the world it plays must not change, which the
fingerprint's saves can prove (same commands, `stops off`, old and new CLI).

Revised: a job stopping at every bad log line (Tone.Bad) stopped a forage at "You are wet." at 1%. The page's
own attention channel is its alert chips, so the stop reads those (a new alert id since the job began) and the
fire here ceasing to burn, which is the one thing the playtest slept through that is not an alert.

Revised: `wait` is a loop of ten-minute Waits, each finished in one chunk, so a watch begun per job never saw
news; the watch now spans the whole `wait`.

Revised: in-script `do N` read the number off the current view, not the listing it came from, so a verb used up
shifted the rest (the playtest's `do 30 3` dropping water). Reproduced on seed 7: the camp piles empty (most likely Hesk) in
the first hour, and `do 7 2` ran "Improve insulation" instead of taking firewood.

Checked: chunking at 10 minutes instead of 60 plays the same world: the fingerprint's four seeds give identical
saves on main's CLI and this one.

Follow-up: GUI-shared and game findings are listed in `documentation/review/2026-12-04-cli-playtest-triage.md`,
not filed: Jack asked for them noted.
