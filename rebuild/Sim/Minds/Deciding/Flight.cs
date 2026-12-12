namespace Survival;

internal sealed partial class Deciding
{
    /// In reach of a threat it remembers, or where it just ran from: the flee detour (PlanRunner.Flee).
    Next? FleeThreats()
    {
        if (ShunHeldKill() is { } off) return off;
        if (CanMove) return ToNext(Runner.Flee(Camp, ThreatsToRunFrom));
        Runner.GiveUpFlight();
        return null;
    }

    /// At Need, unless what it needs found nothing (a Wait), it holds its ground against a threat it outruns.
    AgentView ThreatsToRunFrom => threatsToRunFrom ??= new(this, world, remembered: PrioritiesNow.Worst < Priority.Need
        || PrioritiesNow.Worst == Priority.Need && mind.Steps is [{ Verb: StepVerb.Wait }, ..]);

    AgentView? threatsToRunFrom;
}
