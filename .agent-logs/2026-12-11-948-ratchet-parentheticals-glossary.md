# 948: parentheticals-docs, GLOSSARY.md

Hypothesis: GLOSSARY.md's 109 asides are mostly open-set examples, code names other files hold, and "_Avoid_" reasons; each entry's rule survives when the examples go and the _Avoid_ reasons are cut to the term each one belongs to.

Revised: no scout or design-review sub-agents, no TDD: one doc file and no code, so the check is the ratchet's own `show` and `./run lint`.

Revised: the `_Avoid_` lines kept their words and lost their reasons; each word they warned off has its own entry nearby. Two exceptions say where the word is still fine: "health anywhere but the bar's label", "wound anywhere but narration".

Revised: Light phase's five definitions became the names and `Weather.LightPhaseAt`, which holds where each begins; Vitality's aside was a real why and became "since effects disable but never kill"; Transformation keeps its one case, melting snow, as plain prose, and `Ongoing` in the glossary's "In code" form.

Follow-up: none. `./run lint` here lacked ruff, actionlint and shfmt; none of them reads a Markdown file.
