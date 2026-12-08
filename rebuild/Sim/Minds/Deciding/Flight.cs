namespace Survival;

internal sealed partial class Deciding
{
    // ---- danger ----

    /// In reach of a threat it remembers, or where it just ran from: the flee detour (PlanRunner.Flee), ties going nearer camp.
    /// A scavenger first keeps off a kill a predator holds; a body that cannot move gives its flight up.
    Next? FleeThreats()
    {
        if (KeepOff() is { } off) return off;
        if (CanMove) return ToNext(Runner.Flee(Camp, FlightView));
        Runner.GiveUpFlight();
        return null;
    }

    /// At Need it holds its ground against a threat it outruns, unless what it needs found nothing (a Wait): it runs from
    /// one that outruns it and from where it just ran from always, and from the rest with nothing at Need.
    AgentView FlightView => flightView ??= new(this, world, remembered: PrioritiesNow.Worst < Priority.Need
        || PrioritiesNow.Worst == Priority.Need && mind.Steps is [{ Verb: StepVerb.Wait }, ..]);

    AgentView? flightView;
}
