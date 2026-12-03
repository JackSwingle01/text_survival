# #543: Per-chip eat minutes and the NPC cook forecast by piece

Hypothesis:
- Changes: Verbs (Variant, Ways), Work (Eat offer), Stations (piece pick, work factor preview), Npc (EatToHand forecast), Host (VariantDto), web main.js chips
- Affects: every verb with variants (put down, take, bury, make, improve, put on) gets a Minutes it copies from the verb
- Stays green: PieceChoiceTests, FrozenTests, NpcFireTests, Host.Tests, node suites
- First red: eat chips test fails on Variant.Minutes missing; the NPC test fails because a frozen cut is put on a fire that cannot finish it

Revised: chips for every verb would each print the verb's one time (put down 1 min on six chips) → the page shows a chip's time only where the verb's ways differ in it
Follow-up: Npc.StationMinutes (the plan's cook-time estimate for a trip) still forecasts at the recipe's own factor; not part of this ticket
