# 593 retire catch-ups ratchet

Removed `GoingBy`/`Necessary` from `LazyCatchUpTests.CatchUp`; the key-list test now covers every `CatchUps` entry. Deleted the `## catch-ups` section of `dev/ratchets.md`. `LazyCatchUpTests` passes (5/5); `ratchets.py list` runs. Fast suite not run: only that test class and a doc changed.
