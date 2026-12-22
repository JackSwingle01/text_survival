Last modified: 2026-12-22

# Cleanup: Work.Begin is one switch over twenty activity types

Hypothesis: `Work.Begin(World, Activity, ...)` was a 139-line switch over every work activity,
flagged by SonarAnalyzer as S138, the Sim's longest method. "Where things go" says an activity is
declared once with every facet together, and #1100 already gave each work declaration its own
refusal; its log named `Begin` as the same shape left behind. One `Begin` overload per activity,
passed in its own `Worked<T>` declaration beside its `Refusal`, keeps each case's statements and
their order exactly. The check they shared first, the declaration's refusal, becomes `Starting`, run first in
each overload. `HandFeeding`, which began Eat and Drink through the switch with an `Activity`, now
picks the Eat or Drink overload itself. The test that calls `Work.Begin` names a `Gather`, so it
binds to that overload unchanged.

Survey also found, left alone: `Work.WorkMinute` switches on the session's activity the same way,
but `HandFeeding` and the tests drive it with a bare `WorkSession`, so splitting it changes how
a session reaches its minute, which is a larger change than this one. Members only tests read
remain in `Ground` (`StandingWaterDepthM`), `Scent` (`FullLevel`) and `ContentOverrides`
(`Applied`).
