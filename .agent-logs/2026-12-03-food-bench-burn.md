# #531: Metabolic burn in the food chain bench

Hypothesis:
- Changes: Sim/Intake.cs (IIntakeSink.Spent), Sim/Fauna.cs (Live reports its burn), Sim.Tests FoodBench, FoodBenchText
- Affects: nothing in play; the sink is null outside the bench
- Stays green: IntakeSinkTests, FoodBenchTests, the quick suite
- First red: ARestingCaribou_ReportsItsPerMinuteRateAsBurn fails to compile (no Spent)

Revised: Travel's spend for a herd is Fauna.Live's basal burn each minute (Travel.KcalPerMinute is only a planner estimate) → one Spent call at Fauna.Live covers Fauna.Burn and travel
Follow-up: Body.Burst and Body.Sprint/Cover (chase and flight costs, Combat.cs) spend kcal without reaching the sink; add Spent there if the balance pass wants chase cost in the burn
