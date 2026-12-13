Last modified: 2026-12-13

# #1035: Decide loop 7: every plan has at least one step

Hypothesis:
- Changes: `Deciding.Commit` (`Deciding/Steps.cs`) makes every planner answer into steps: its own, its trip's source, a
  Go to where it goes, or, for work where it stands, one step at `Here` with a new verb `StepVerb.Work`; `PlanRunner.Adopt`
  takes the plan with its steps and throws on none, as `PlanRunner.Commit` does; `IStepper.Work` for a Work step asks
  the plan's planner again each decision and does its act in place, hands back when the answer walks, and is done when
  there is no answer. Readers of a head step: `Deciding.Head` (the look's news), `Memories.DoingOf` (what others are seen
  doing), the tile sheet's plan lines and `Words.StepIcon`.
- Affects (scout, done in this session: no sub-agent tool here): every plan whose planner answers with a bare act
  today (`SleepHere`/`RestHere`, `LightOrTend`/`AtFire`, `InHand` drink and pile water, `MeltHere`, `EatToHand`,
  `WashHere`, sharpening, the job's in-place work such as a hunt from camp, company's `Beside`, an animal's `FeedHere`,
  `HuntOf` and `Carrion` waits) is held stepless: `InForce` asks its planner each decision, and `PlanRunner.WorkSteps`
  never runs, so the at-the-step detours (`InHand`, so `JobInHand`'s dusk close, and `MakeRoom`) are never read. The
  runner's interrupts (`Interrupt`) are read for stepless plans already. `NothingWanted` with no plan in force adopts no
  plan, so it is out of this rule until the idle tier (#1037).
- Stays green: `OneMindArchitectureTests`, `PlanRunnerTests`, `JobTests`, `NpcNeedTests`, `CampTests`, the save tests and
  fixture, `EnumCatchAllTests`, the Host tile sheet tests, the fast suite.
- First red: a `Minds.Decide` test that a person asleep at camp holds a Rest plan with one `Work` step at its tile.
- Measurement: the band run's "still at it when night fell" over seeds 1 to 6, 4 days, every member exploring
  (96 reports), before on main and after; NPC bench and `FOOD_BENCH` against `baselines`; `ANIMAL_DECIDES` before and after.
Decision (no user to agree it; chosen here, as the issue leaves it to the builder): one verb, `StepVerb.Work`, that
  carries no activity but asks the plan's planner afresh each decision (`Deciding.WorkHere`), rather than a verb per kind
  or a step holding the activity. A held activity goes stale under a detour pushed over it and would put an `Activity`
  in every saved step; a verb per kind would add a verb for each planner's in-place work. The planner's answer is asked
  once a decision (`Deciding.Answer`), so committing an in-place answer and working it cost one planner call, as before.
Decision: `NothingWanted` with no plan in force adopts no plan, so it gets no step here; the idle tier (#1037) makes its
  Sleep and Wait plans. As a plan's own answer (company's `Beside`, `WaitOn`) it already becomes a step.
Revised: `StepVerb.Work`'s `PerMinute` is 0, which the food interrupts read as a roam → `Deciding.Head`, the step the
  look's news is about, passes over a Work step: it goes nowhere, and its planner is asked again each decision anyway.
Revised: `Memories.DoingOf` read a step at its tile as its verb, so a sleeper would be seen "at work" → a Work step reads
  as its act, as a stepless plan did; the tile sheet's plan lines show a Work step by its act too.
Revised: `NpcNeedTests.OakOnThePile_WarmthAtNeed_ItDoesNotPace` went red with a NeedStuck at minute 38: the Work step's
  time limit, twice a one-minute forecast plus 30, failed the warmth plan mid-rest, and with the plan gone its
  seen-to hysteresis no longer held it Cold → a Work step's minutes are the plan's time limit over the factor, so the
  plan's own time limit ends it first, as it did a stepless plan.
Revised: `NpcHealthTests.HealthAndWater_AtTheSamePriority_HealthIsAnswered` (pre-existing) went red: the health plan's
  in-place dressing is now a step, and its at-the-step detour drinks the water in hand first → the test asserts the
  Health plan, the drink as an InHand detour over its Work step, then the dressing once the water is met.
Revised: `OneMindArchitectureTests.ANewPlanOverOneInForce_IsRefused` (pre-existing) called `Adopt(plan)` → `Adopt`
  takes the plan with its steps; the test passes one. `InABusyValley_NoPlanIsReplacedWithoutNews` now also asserts
  that people and animals both adopted plans, so the run is the proof that no planner answers stepless.
Decision: a hunt from camp under the day's job reads no InHand detour at its step: any Need of the person's own
  displaces the job, an interrupt. Its test shows a Stanch detour kept over its step and a Need ending it.
Revised: the first cut made a Work step for an answer at its own tile, but the Work verb did an answer only with no
  target, so such an answer was handed back and found again each decision → one predicate, `Deciding.WorkedHere`, read
  by both `StepsOf` and `WorkHere`.
Measured: the band run, `Band.Start` seeds 1 to 6, 4 days, every living member set "explore" each dawn (a throwaway
  probe, not committed): main 521efb8d 50 of 88 job reports "still at it when night fell" (6 at camp, 44 away), 21
  "back at camp at dusk"; this branch 37 of 88 (9 at camp, 28 away), 36 "back at camp at dusk". 88, not 96: members
  who died take no job on later days.
Follow-up: 9 of the 37 still open at nightfall in the band run were at camp, so another plan held them there with no
  in-hand read of the job: likely a walked plan whose head is elsewhere, or a Critical. The job as a goal, #1036, removes
  the dusk close altogether; whether it is worth chasing before then is Jack's.
Revised: the fast suite's `CommentHygieneTests.SimComments_StayUnderTheRatchet` went red on `Plan.cs`, `Memories.cs` and
  `Steps.cs` → the comments that restated the code went, the whys kept.
Measured: `ANIMAL_DECIDES`, seeds 17, 42, 123, 23 for 72 h: main 521efb8d and this branch identical, line for line.
Measured: NPC bench, 20 seeds, 60 days, against `baselines` at 637e26e1: alive 14 → 13, starvation deaths 2 → 3
  (seeds 5, 42, 1111); main's last twelve nightly benches ran 12 to 16 alive and 0 to 4 starved, so within the spread.
  `FOOD_BENCH`, 20 seeds, 60 days, against `baselines`: every row within a few hundredths, week 1 nearly identical.
Review (done in this session, no sub-agent tool): read the diff against the ticket, the spec and principles-code.md;
  no finding beyond the comment ratchet above.
