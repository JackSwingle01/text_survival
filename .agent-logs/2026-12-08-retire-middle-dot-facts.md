# Retire middle-dot-facts ratchet (#861)

- Deleted `MiddleDotLines` from `PlayerTextTests`; `PlayerText_JoinsNoFactsWithMiddleDots` now fails on any `·` outside comments, like the em-dash test.
- Removed the `middle-dot-facts` section and the `MiddleDotLines` mention from `documentation/ratchets.md`.
- `PlayerTextTests` pass; `ratchets.py list` runs. Fast suite not run: only this test class and a doc changed.
