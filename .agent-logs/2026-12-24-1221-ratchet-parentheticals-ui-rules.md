# #1221: Ratchet: parentheticals-docs, ui-rules.md

Hypothesis:
- Changes: documentation/ui-rules.md, .github/parentheticals-allowed.txt
- Affects: wording of the page's UI rules; no rule changes, no code
- Stays green: ./run lint
- First red: none, a doc change; `parentheticals.py show documentation/ui-rules.md` lists the asides before and nothing after
