# Ratchet middle-dot-facts: Observer.cs, ViewBuilder.cs, observe.js (#743)

Hypothesis: ten `·` lines, all player- or observer-facing text. Observer's NPC insides (4) become one
fact to a line in the list it already returns. ViewBuilder's two vital details (food, water) and the eat
verb's meal line join facts in one string, so the DTO fields carry lines instead: `VitalDto.Detail`
becomes `Details` (a list; main.js already turns lists into tooltip lines), and `VerbDto.Does` becomes a
list (main.js shows each as its own `<small>`, which `.mi small` already blocks). observe.js's clock bar,
fire line and terrain/coordinates line become separate elements. The two `Host.Tests` asserts on the old
strings change with the shape; the CLI joins the lines in its one bracket.

Revised: no scout or adversarial-review sub-agents: three files, ten lines, all found by one grep, and
every reader of the two DTO fields found by grep (main.js, Cli/ViewText.cs, GameHostTests). Decided
alone (unattended run).

Revised: `Cli/ViewText.cs` read `VitalDto.Detail` too (the status line); it joins the details with
commas, as the rest of that line already does, and so does its `[Does]` bracket. The CLI is the text
front end; one line a vital is its own layout.

Follow-up: `shots.mjs --observe` on an interpreter (`-p:Aot=false`) build fails at "time barely moved"
(2 game min/s against 60 asked) before it reaches the inspector shots; the clock bar's shot
(observe-01) was taken. Not this change's (it touches no stepping); an AOT build or the nightly
run shows the inspector.

Revised (review): more pre-existing asserts changed than the hypothesis said: the four remedy tests in
`GameHostTests` read `Does` as one line (`.Does!.Single()` or a one-item list), and the food tip's
"muscle" is now "Muscle", each fact its own line starting with a capital. The `Does` ternary chain
became a switch like `Uses` beside it. Kept: the water and rest tips' bare percent lines (the tip's
title, "Water" or "Rest", labels them, as it labelled rest's bare percent before).
