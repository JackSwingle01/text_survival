# Cleanup: delete dev/README.md

Hypothesis: `dev/README.md` is a generic "Dev Docs Pattern" guide copied from another project
(2025-11-01). It tells agents to keep each task's plan as three files under `dev/active/<task>/`,
made and updated with `/dev-docs` and `/dev-docs-update` slash commands. It also points to
`dev/active/public-infrastructure-repo/`, `dev/archive/` and `CLAUDE_INTEGRATION_GUIDE.md`. None of
these exist. Its examples (PostController, Sentry, Zod) are not this game's. CLAUDE.md says
otherwise: tickets are GitHub issues, big plans are wayfinder maps, and work logs go in
`.agent-logs/`. No doc links the README; only two archived plans under `dev/complete/` mention
`/dev-docs-update`. Deleting it changes no build output, so the proof's class is docs.

Survey notes: `documentation/clean-room-architecture.md`'s "Where things go" also cites stale line
numbers (`Fauna.cs ~L416` for stealth, which now sits near L619). That's a smaller fix.
`ClothingHeatStoredF` still has no caller.

Follow-up: the "Today also" cells in "Where things go" need checking one by one against the code.
