# #1179: Ratchet: parentheticals-docs — ratchets.md

Hypothesis:
- Changes: documentation/ratchets.md, .github/parentheticals-allowed.txt
- Affects: the job text the daily ratchet run files into issues
- Stays green: ./run lint, parentheticals_test.py, ratchets.py list and run --dry-run
- First red: none, a doc change; parentheticals.py show lists the asides before and nothing after

Revised: the job text called `Category!=Slow&Category!=LongRun` the fast suite, which `AGENTS.md` calls the quick tests → said quick tests and dropped the copied commands
Revised: `OverCommentLimit`, named in the one-type-per-file job, is in no test → deleted it with the rest of that list
Revised: `./run lint` fails here under `CI=true` on tools this runner lacks → ran it with `CI` unset, which skips those steps; none of them reads a changed file
