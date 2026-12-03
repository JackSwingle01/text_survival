# #515: IntakeSinkTests covers Remains and Store intake

Hypothesis:
- Changes: rebuild/Sim.Tests/IntakeSinkTests.cs only
- Affects: nothing in Sim
- Stays green: IntakeSinkTests, fast suite
- First red: none expected, Fauna.FeedMinute already reports both kinds

Revised: an earlier builder left uncommitted tests with a shared helper → read them, kept them, finished.
