# Real burn rate: activity factors, paid shivering, forage food to match

Asked (Jack, playtesting thread): bring the food burn up to realistic levels; expected about 0.5 kg of fat a day fasting.

Found: the base rate is right (Katch-McArdle, 1,660 kcal/day for the 68 kg man) and the fat/lean split on a deficit
follows Forbes' rule, which matches physiology. The activity multiples were about half of real (sleep 0.5, idle 1.0,
walking and labour 1.5, chopping 1.8), and Shivering added +3 °F/h of heat at full severity that no calorie paid for
(the 2026-11-21 body review's B1 and B6). Measured on the starting body: 1,385 kcal/day at rest, 1,660 with 8 h of
labour; 0.14-0.17 kg fat a day fasting; starvation on day 51 resting.

0.5 kg of fat a day needs about 3,850 kcal from fat alone: right for hard work in the cold, too high at rest (about 0.2).

Jack chose: real factors and paid shivering, no fasting adaptation; then raise forage food so seven foraging hours
still feed a day (#286's rule).

Done:
- `Hold`: asleep 0.95, idle 1.3, busy 1.8, walking and labouring 3.5, chopping 5.0 (Compendium METs). Fighting stays 1.0.
- Shivering: `metabolicHeatDelta` 2.0 (three times the hold's rate at full severity) instead of free core heat; content
  check widened to -1..4.
- Sore: builds above light work (1.8) at 0.6% per level, so walking and chopping build about what they did.
- Food forage rows: 2.16 times their pre-#152 weight (were 1.28), so the haul day's 3,230 kcal burn is met.

Measured after (probe, fasting, starting body, water kept up): rest 70 °F 1,970 kcal/day, 0.2 kg fat/day, dead day 36;
8 h labour 3,190, 0.33 kg; at 20 °F rest 3,050 (shivering), hard work 3,850, about 0.4 kg fat a day.

Knock-ons seen in tests:
- A working body is warm now: at 23 °F in the starting 1.2 clo, walking sweats 120 ml/h more water, chopping 290.
- Time-pinned work in the cold is a minute quicker again (hands warmer).
- NPCs: a walking NPC no longer cools, so tests that leaned on the walk chilling it were moved colder; an NPC at
  -10 °C working through the day does not light its fire before night.
- NpcNeedTests.AtNeed_ItDoesNotPace(Warmth, OneTile) fails: with no fuel anywhere and a warm walk, Explore reaches far
  edges and the step flips between walking to the site and exploring, 63 reversals. Walking 1.5 alone makes it pass.
