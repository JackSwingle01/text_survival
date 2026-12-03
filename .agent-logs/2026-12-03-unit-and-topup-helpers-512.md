# #512: Items.AddUnit and TestKit.TopUp

Hypothesis:
- Changes: Items (new AddUnit), Stations, Pools, TestKit and the test classes that repeat a top-up
- Affects: nothing observable; the three IsDiscrete branches and the top-up copies become calls
- Stays green: the fast suite; the save fixture is untouched
- First red: none, a behaviour-free refactor

Revised: CarcassTests.Refresh set food 1500 and water 3000, not full → TestKit.TopUp fills them; its tests still pass unchanged
Revised: Pools.AddUnit kept its PieceKgs branch (whole-stack pieces), only its single-unit branches call Items.AddUnit → one helper still replaces the IsDiscrete branch
Follow-up: SleepDebtTests.TopUp, BalanceReport.TopUp and the one-field sleep resets differ in what they fill, so they stay as they are
