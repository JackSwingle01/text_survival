# Cleanup: Work's refusals are one switch over twenty activity types

Hypothesis: `Work.Refusal(World, Activity)` was a 170-line switch over every work activity, the
Sim's most complex method by SonarAnalyzer (cognitive complexity 164). "Where things go" says an
activity is declared once with every facet together, yet every work declaration pointed at that one
switch, which asked again which activity it was. One overload per activity, passed in its own
`Worked<T>` declaration as `Feeding` does for eating and drinking, keeps each refusal's checks and
their order exactly: the shared prelude, nothing to work with and then the body, becomes `Unfit`,
run first in each overload. Callers that name a concrete type, `HandFeeding` and the tests, bind
to the matching overload unchanged.

Revised: `Work.Begin` guarded on `Refusal(world, activity)` with an `Activity`, which no overload
takes. It now asks the activity's declaration, `Activities.Of(activity).Refuses`, the refusal Step
already gave before Begin runs. For Eat and Drink that is Feeding's refusal, which holds whenever
Work's does, so the guard fires on the same states in play.

Survey also found, left alone: the smaller refusal switches in `Shelters`, `Snares`, `Making`,
`Stations`, `Fire` and `Proposals` follow the same shape, and `Work.Begin` and `Work.WorkMinute`
are switches of the same kind; `Fire.cs` and `Proposals.cs` are busy.
