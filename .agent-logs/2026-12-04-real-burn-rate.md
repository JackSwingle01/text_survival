# Real burn rate: activity factors from METs, shivering paid in calories

Hypothesis: food goes too far because the body burns too little, not because of the fat model. The basal rate
(Katch-McArdle, 1,660 kcal/day for the 68 kg man) and the fat/lean split on a deficit (Forbes' rule) match
physiology; the `Hold` activity factors are about half of real (sleep 0.5, idle 1.0, walking and labour 1.5,
chopping 1.8), and Shivering adds +3 °F/h of core heat no calorie pays for (the 2026-11-21 body review's B1, B6).
Measured on the starting body, fasting: 1,385 kcal/day at rest, 1,663 with 8 h of labour; 0.14-0.17 kg of fat a
day; starvation on day 51 at rest. Jack's 0.5 kg of fat a day needs about 3,850 kcal from fat alone: right for hard
work in the cold, not at rest (about 0.2). Fix, as Jack chose: holds from the Compendium of Physical Activities'
METs (asleep 0.95, idle 1.3, busy 1.8, walking and labouring 3.5, chopping 5.0) and Shivering as
`metabolicHeatDelta` 2.0 instead of free heat; no fasting adaptation.

Revised: Sore built per level above 1.0, so busy work at 1.8 now made a body sore and slowed timed work. It builds
above light work (`Hold.Busy`) at 0.6% a level, so walking and chopping build about what they did.

Revised: the haul rule (#286, seven food-focused forest hours feed a day) failed: 1,907 kcal found against the new
3,228 burn. Jack chose to raise the food: forage food rows weigh 2.16 times their pre-#152 weight (were 1.28).

Revised: a working body is warm now. At 23 °F in the starting 1.2 clo, walking sweats about 120 ml/h more water and
chopping about 290. Tests that leaned on a walk chilling a body moved colder or lower (NpcTests.NoTinder at -30 C,
NpcHealthTests.WarmthCritical at 93.5 °F), kept the forager fed and watered (WoodTests' night of fuel: 13.0 h at
camp, 3.0 h on forest, as on main), or cleared the ground of forage (ConditionsTests' frozen carcass, which richer
berries now outbid); timed work in the cold is a minute quicker again; the exposure rows and the forage food rate
are re-pinned with notes.

Revised: `NpcNeedTests.AtNeed_ItDoesNotPace(Warmth, OneTile)` fails, 63 reversals. With no fuel near and a walk
that no longer chills it, the NPC ranges far and its fire plan, rebuilt each step, swaps fuel sources near a tie
(pack room spent on one forage tile leaves the remembered pile out). Walking at 1.5 alone passes it; preferring
the plan's `At` in `NextLeaf` does not.

Measured after (fasting, starting body, water kept up): rest at 70 °F 1,967 kcal/day, 0.20 kg fat a day, dead on
day 36; 8 h labour 3,185, 0.33 kg, day 23; at 20 °F rest 3,064 (shivering all day), 0.33 kg; 6 h walk and 2 h chop
at 20 °F 3,855, 0.40 kg.

Follow-up: #686, the NPC fire plan's flip between fuel sources; this PR waits on it.
Follow-up: no way to vent or shed clothing, so hard work in the cold costs water.
Follow-up: the NPC bench against `baselines` is not yet run on this branch.
