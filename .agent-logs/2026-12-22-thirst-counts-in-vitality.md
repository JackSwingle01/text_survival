# Thirst counts in vitality

Hypothesis:
- Changes: `Alive.Vitality` reads blood as thirst thins it, as speed and strength already do; the vitality bar's words name it
- Affects: the player's health bar, and anything that reads vitality: threat, healing, NPC priorities
- Stays green: death from blood loss, which stays at the same loss; hunger and tiredness leave vitality alone
- First red: `DeprivationTests.ThirstAtFull_LowersSpeedAndStrengthThroughBlood_AndVitality_AndLeavesStoredBloodAlone`
Revised: changed pre-existing test `ThirstAtFull_LowersSpeedAndStrengthThroughBlood_AndLeavesStoredBloodAndAliveAlone` → `ThirstAtFull_LowersSpeedAndStrengthThroughBlood_AndVitality_AndLeavesStoredBloodAlone`: vitality is now 0.7 of a watered body's, since it reads thirst-thinned blood
Revised: changed pre-existing test `AllThreeAtFull_LeaveVitalityAlone` → `HungerAndTirednessAtFull_LeaveVitalityAlone`: compared with a thirsty body, since thirst lowers vitality
