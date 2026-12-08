namespace Survival;

internal sealed partial class Deciding
{
    /// In reach of a threat it remembers, or where it just ran from: the flee detour (PlanRunner.Flee).
    Next? FleeThreats()
    {
        if (KeepOff() is { } off) return off;
        if (CanMove) return ToNext(Runner.Flee(Camp, FlightView));
        Runner.GiveUpFlight();
        return null;
    }

    /// At Need, unless what it needs found nothing (a Wait), it holds its ground against a threat it outruns.
    AgentView FlightView => flightView ??= new(this, world, remembered: PrioritiesNow.Worst < Priority.Need
        || PrioritiesNow.Worst == Priority.Need && mind.Steps is [{ Verb: StepVerb.Wait }, ..]);

    AgentView? flightView;
}
