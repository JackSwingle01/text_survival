namespace Survival;

internal sealed partial class Deciding
{
    /// A source here for water or food at Need, beside what is in hand and before any trip: one beside it who would give is asked,
    /// and it waits while the player may answer.
    Next? AskHere(Stat stat, Priority priority)
    {
        if (!Hands || priority != Priority.Need) return null;
        if (Proposals.OpenAsk(world, agent) is { } open) return open.Ask.For == stat ? new Next(WaitHere, 1, 1) : null;
        foreach (var other in Nearby.At(world, Here))
            if (Proposals.WouldAsk(world, agent, other, stat) && Allowed<AskFor>(a => a.From == other.Id && a.For == stat) is { } ask)
                return new Next(ask, 1, 1);
        return null;
    }

    /// One travelling with others says what it leaves for, when a plan at Need or worse takes it off its tile.
    Next SetOut(Next next, Goal goal, Priority priority)
    {
        if (priority >= Priority.Need && Goals.StatOf(goal) is Stat stat && (next.Activity is Travel || mind.Steps.Any(s => s.At != Here))
            && Travelling.Companions(world, agent).Count > 0)
            events.Add(new GoesFor(world.Minute, Id, Here, stat));
        return next;
    }
}
