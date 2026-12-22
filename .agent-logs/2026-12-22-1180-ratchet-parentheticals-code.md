# #1180: Ratchet: parentheticals-code, first batch of ten files

Hypothesis:
- Changes: comments only in the ten listed files, and `.github/parentheticals-allowed.txt` via `./run lint --fix`
- Affects: no behaviour; `cleanup_proof.py` should class the branch as `comments`
- Stays green: fast suite, web node suites
- First red: none, a comment change needs no new test
Follow-up: ground water is conserved only to a micrometre because displaced water under the negligible threshold is dropped; keeping it would change behaviour.
Revised: cleanup_proof.py rejects any change under .github/, which the allowance list is → ran it on the rebuild/ changes alone
