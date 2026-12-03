# #537: Animals heal through Body.Heal, not Fauna.Mend

Hypothesis:
- Changes: Fauna (Mend goes, Live calls Body.Heal), Species/Content.Tables (a per-species Healing), Body (Heal overload taking a healing), species.json (healDays, default the old pace)
- Affects: animal wound recovery in hunts and herds; blood mending stays flat in Fauna
- Stays green: HerdTests, CombatTests, InjuryTests, ContentTests, the fast suite
- First red: InjuryTests.AWoundedAnimal_HealsAtItsSpeciesPace fails to compile (no Body.Heal overload)

Revised: the parity fixture's mend lines come from the oldest-first Fauna.Mend, which a per-injury Body.Heal does not reproduce → dropped the mend section from InjuryParityTests and its fixture lines (as #344 did for the person's healing)
Follow-up: injuries healing in parallel (Body.Heal) rather than oldest-first (Region.Mend) makes a many-wound animal finish with its longest injury, not the sum; the benches show the effect, no species is tuned apart from the default yet
Follow-up: the food bench (20 seeds, 60 days) and the full 20-seed NPC bench did not finish on the shared, overloaded machine (load 40-57); a harness that runs the benches on a quiet runner would let an agent attach them, so only 4 NPC seeds were compared against main at the branch base
