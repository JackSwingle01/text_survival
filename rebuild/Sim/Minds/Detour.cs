namespace Survival;

/// A fact on the way that breaks into the plan in force without ending it, read by PlanRunner.Detour: Fires gives the step it pushes,
/// kept by every plan change; Work is that step's act, null once its done test passes or it cannot be done. OnTheWay: read
/// before every walk too, not only at the head step's tile.
public sealed record Detour(string Why, StepVerb Verb, Func<IStepper, PlanStep?> Fires, Func<IStepper, PlanStep, Move?> Work, bool OnTheWay = false)
{
    public override string ToString() => Why;
}
