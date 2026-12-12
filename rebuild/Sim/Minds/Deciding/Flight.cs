namespace Survival;

internal sealed partial class Deciding
{
    /// In reach of a threat it remembers, or a walker keeping off a held kill (KeepsOffAHeldKill): the flee detour's step.
    PlanStep? FleeStep()
    {
        if (KeepsOffAHeldKill() && CanMove)
        {
            Fauna.Ran(world, agent, Fauna.PredatorsAt(world, Here, agent.Species));
            (running, holdingGround) = (null, null);
        }
        return ThreatsToRunFrom.ThreatTo(Here) != null && CanMove ? Runner.FleeStep(Camp, ThreatsToRunFrom) : null;
    }

    Move? FleeOn(PlanStep fleeing) => CanMove ? Runner.FleeOn(fleeing, ThreatsToRunFrom) : null;

    /// At Need as it began to decide, unless what it needs found nothing (a Wait), it holds its ground against a threat it outruns.
    AgentView ThreatsToRunFrom => (decidedAt ?? PrioritiesNow) is var then && (then.Worst < Priority.Need || then.Worst == Priority.Need && PlanHead is { Verb: StepVerb.Wait })
        ? running ??= new(this, world, remembered: true)
        : holdingGround ??= new(this, world, remembered: false);

    AgentView? running, holdingGround;

    StatPriorities? decidedAt;

    PlanStep? PlanHead => Runner.PlanHead();
}
