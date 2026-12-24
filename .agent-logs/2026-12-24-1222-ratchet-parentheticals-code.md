# #1222: Ratchet: parentheticals-code, ten files

Hypothesis:
- Changes: comments in the ten listed files, a name where an aside shows it is wrong, and `.github/parentheticals-allowed.txt` via `./run lint --fix`
- Affects: no behaviour; `cleanup_proof.py` classes the comments as `comments`, and any rename as `refactor`
- Stays green: fast suite, web node suites
- First red: none, nothing behaves differently so no test can fail first

Revised: a scout, a design review and tdd seams have nothing to look at in a comment change → skipped; the facts each comment states were checked in the code, and the proof and the closing review stand in
