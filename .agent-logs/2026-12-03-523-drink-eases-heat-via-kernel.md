# #523: Drink eases overheating through the effects kernel

Hypothesis:
- Changes: Work.cs Drink case writes Hyperthermia through Effects.Set; WorkTests gains a cold-water test.
- Affects: how a drink lowers Hyperthermia (same amount, 0.15 per quarter litre).
- Stays green: WorkTests, quick suite.
- First red: none expected; the test pins behaviour that must not change.
