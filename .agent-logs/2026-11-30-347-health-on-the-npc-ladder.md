# #347: Health on the NPC ladder

Hypothesis:
- Changes: Priorities (Stat.Health, first on the Ladder; StatPriorities.Health defaulting to None), Npc (Mind.Priorities ranks HealthPriority; ForHealth pursues it; a Critical health with a dressing carried is answered before anything else; the bleeding-by-the-fire special case folded into ForHealth's Critical answer).
- Affects: today an NPC bleeding badly (HealthPriority Critical) with nothing else Critical, at camp by a burning fire, sleeps (Npc.cs:184); otherwise health has no rank and the NPC never uses UseRemedy or makes a remedy. Sharpening waits on HealthPriority < Need (Npc.cs:192). Herds and the player read StatPriorities without Health, and stay so (Health None for them).
- Stays green: NpcNeedTests, NpcTests, NpcFireTests, NpcWashTests, PrioritiesTests, RemedyTests, SaveTests.
- First red: NpcHealthTests.BleedingOut_WithADressing_UsesItAwayFromCamp fails: Decide returns a Travel or Rest, not UseRemedy (Stat has no Health).
Revised (review): Critical can come from low blood with nothing bleeding, for days → head for camp only while it bleeds; at camp with no fire it is passed over, as today.
Revised (review): re-dressing at Critical every decision would use up the pack, and amadou (a starter, no dressed hours) would never leave the wound dressed → dress only an undressed injury, with a carried dressing that has dressed hours, strongest stanch first.
Revised (review): dressing before the predator flee stands still beside the wolf that cut it → the Critical dressing comes right after the flee; "before anything else" is read as before any other need.
Revised (review): a Health at Need with no answer would interrupt every other plan each decision (a worse priority) and reset its budget → Interrupt counts Health as worse only when ForHealth has a step.
Revised (review): at Need away from camp a carried dressing went unused while the reason said it lacked one → InHand(Health) dresses an undressed bleed from the pack anywhere, at Need or Critical (a slice of #348's Need rule, the dressing only).
Revised: the issue's build text says "else head for camp" while its criterion says "behaves as today" for no dressing → followed the build text (away and bleeding, it walks to camp); at camp it is today's rule, now serving Health, not Rest.
Revised: a warmth trip puts the dressing makings down on the camp pile as the heaviest thing it is not carrying home, and Make reads only the pack → MakeDressing takes a lacking making off the pile at camp before it makes.
Revised: Want for health (any harm left) ranks above another stat's Want, so an NPC with a bruise and the makings makes its two dressings before topping up the fire; Need still beats it, as the ladder says.
Revised: the bench has 15 of 20 alive against the baselines' 17; seed 42 dies of the cold on day 16.6 on this branch's base too (main moved since the baselines), and 909 dies of the cold on day 22 where its base lives: its trace shows 4 dressings made and none used in 22 days, then cold and no food with the way to its fire cut ("lacks bridge"), a divergence, not a health answer gone wrong → reported in the PR, no change.
Follow-up: the bench has no column for remedies made or used, so it cannot show how often NPCs dress a wound; a "dressed N, made M" column would.
Revised (review): the in-hand loop dressed a Need bleed before a Critical warmth with nothing in hand for it, against the criterion → InHand(Health) answers only when no stat is at a worse priority than Health; a test covers warmth Critical away from camp.
Revised (review): bleeding out under a fibre wrap with a sealed bandage carried, the undressed-only rule kept the bandage in the pack → a carried dressing may replace a weaker one on the worst bleed; it never replaces an equal or stronger one, so there is no re-dressing loop.
Revised (review): MakeDressing could haul sphagnum off the pile for a moss bandage it lacks the cutting tool for → it fetches only for a recipe whose tools it holds.
Revised (review): the "leaves a wound dressed" rule was written twice in Npc → Remedies.LeavesDressed, which the NPC asks.
Revised (review): an unhurt NPC keeps no dressings (stock is the Want answer, and an unhurt body has health at None) → kept, as the spec puts stock under Want; the PR says so.
Revised (review): an open cut that has stopped bleeding is not dressed, though the spec's Want says "any undressed open injury" → kept: #346's remedy-use refuses a dressing on a wound that has stopped bleeding, and the NPC uses only that activity.
