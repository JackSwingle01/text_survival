# #1190: The parentheticals ratchet can prove its change: cleanup_proof.py takes an allowance file

Hypothesis:
- Changes: `.github/scripts/cleanup_proof.py`, its test, `documentation/ratchets.md`
- Affects: which paths the no-behaviour proof rejects and which files its classes judge
- Stays green: `cleanup_proof_test.py`, `parentheticals_test.py`, `./run lint`
- First red: `test_an_allowed_allowance_file_leaves_the_rest_to_be_proved` fails on an unknown `--allow` argument
