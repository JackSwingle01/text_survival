# Frostbite's journal line has an icon

Hypothesis:
- Cause: `Words.Icon` has no arm for `Frostbitten`, which `Narration` tells, so the host throws on the act that brings frostbite
- Affects: the page's journal and nothing in the Sim
- First red: `GameHostTests.Frostbite_is_a_journal_line_with_an_icon`

Found by running #1165 and #1171 together: colder nights gave the torch scenario's player frostbite.
