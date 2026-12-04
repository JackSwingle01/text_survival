Last modified: 2026-11-29

# Content holds what things are built from, not forecasts

Content data holds the stats things are built from: a species' mass, speeds, attack and senses; an
item's weight and damage; a terrain's cost to cross. It never holds outcomes measured from running
the sim for agents to read in place of the rules, such as a table of how often a pack of wolves kills
a caribou. A forecast is a function in the system that owns the rule, worked out from the state as it
is now: the actual hunters and target, their wounds, hunger and fatigue, the herd that will defend,
the snow. `ForecastTests` keeps it honest against what the system then does. A stat may still be
chosen by watching the sim (a club's damage set so it fights a lone wolf about even): that is
calibrating an input, not storing an output.

A table of measured outcomes goes stale whenever the rules it was measured from change, and it can't
see the real animals. With `killChances` and `injuryChances` in `species.json` (#84, #267), a pack
judged a lame lone bison the same as a prime bull, never picked off the weak, and ignored its own
wounds; an allowlist of quarry and a megafauna exclusion grew around it to keep the outcomes sane.
"Tables go in content" was read as covering any per-species number; it covers construction stats
only.
