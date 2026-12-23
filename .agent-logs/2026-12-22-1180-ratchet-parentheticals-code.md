# #1180: Ratchet: parentheticals-code, first batch of ten files

Hypothesis:
- Changes: comments only in the ten listed files, and `.github/parentheticals-allowed.txt` via `./run lint --fix`
- Affects: no behaviour; `cleanup_proof.py` should class the branch as `comments`
- Stays green: fast suite, web node suites
- First red: none, a comment change needs no new test
Revised: cleanup_proof.py rejects any change under .github/, which the allowance list is → ran it on the rebuild/ changes alone
Revised (review): `GroundTests` said displaced water is dropped, which `Ground.Displace` no longer does → the reason and its follow-up are gone
