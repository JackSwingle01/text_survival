# Rewrite the code principles (#380)

Ask (Jack, #380, grilled 2026-11-30, decisions in the issue comment): `principles-code.md` holds the judgement
calls the architecture doc and decision records leave open; the stale parts of `principles.md` go; the
comment ratchet and the GitHub review point at the rules.

Hypothesis: a docs change plus two enforcement edits. `principles-code.md` rewritten to the agreed outline
(Modelling, Structure, Practice, Naming, The test with cause-first questions and the repo's smells, each
written as the move to the cause); `principles.md` loses tensions, authored events and expeditions, gains
Legibility; `CommentHygieneTests`' two limit messages say how to make room; `claude-review.yml` appends an
instruction naming `principles-code.md` and the mp smell baseline. Section names cited elsewhere
("Self-documenting", "Different layer", "preparation should matter") are kept so the citations still land.

Revised: "one agent model for the player, NPCs and herds" → herds are derived now
(decision 2026-11-22-animals-are-individuals), so the example says animals, with a herd derived from a tile.
Revised: the review instruction went into the prompt → into `--append-system-prompt`, because the prompt is a
slash command and trailing text would be parsed as its arguments.
Revised: `AGENTS.md` was to get the sharpened pointer → left alone; it defers to `CLAUDE.md`, which is the one
place the pointer lives.
Follow-up: read the Claude review on the PR: `pull_request` runs the merge commit's workflow, so it is the first run of the new instruction.
