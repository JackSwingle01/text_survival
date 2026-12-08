# Cleanup: the README describes the game the repository builds

## Hypothesis

The root README is the first doc anyone reads, and three of its sections describe the old game as if
it were the project. "Core Systems" and "Status" promise "contextual events with tensions", which
`2026-11-20-no-tensions` and `2026-11-21-no-moments-no-director` ruled out for the rebuild. "Project
Structure" draws only the old game's tree, while `./run` plays `rebuild/`. That tree was stale even
for the old game: it lists `Web/` and `wwwroot/` at the root, and neither exists. The fix: drop
"Core Systems" and "Status", and make "Project Structure" draw `rebuild/`, point at the docs that
hold the rules, and say where the old game is and how to run it. Vision, Design Philosophy and Build
and Run stay as they are: they agree with `principles.md` and `./run`.

Proof class: docs.

## Revisions

- Revised: the first draft listed `Web/` and `wwwroot/` among the old game's folders, copied from the
  old tree. Neither exists, so the line now names `text_survival.csproj` and folders that are there.
- Revised: a Python rewrite turned the file's CRLF line endings into LF. They are back to CRLF, so
  the diff holds only the change.

## Left alone

- `Cli/ViewText.Pct` copies `Names.Pct`, and `Narration.Pct` is a third copy, but `Narration.cs` is
  busy, so the three can't be merged in one PR.
- `documentation/rebuild/2026-12-04-code-cleanup-backlog.md` is a deferred list, which AGENTS.md says
  the repo doesn't keep. Its pointers are still right (only `Animals/Fauna.cs` is now
  `Animals/Fauna/Fauna.cs`). Turning its entries into issues means filing several issues, which one
  cleanup run can't do.

## Follow-ups

- One percent formatter: merge `ViewText.Pct` and `Narration.Pct` into `Names.Pct` once
  `Narration.cs` is free.
