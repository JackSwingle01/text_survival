namespace Survival;

internal sealed partial class Deciding
{
    /// Before a trip for its top Need, water or food, hands ask one beside it who would give, and wait while the player may answer.
    (Next Next, Stat Stat)? AskFirst()
    {
        if (!Hands || ranked is not [var (stat, priority), ..] || priority != Priority.Need || stat is not (Stat.Water or Stat.Food)
            || mind.Plan is { Priority: >= Priority.Need })
            return null;
        var waiting = new Next(WaitHere, 1, 1);
        if (Proposals.OpenAsk(world, agent) is { } open) return open.Ask.For == stat ? (waiting, stat) : null;
        foreach (var other in Nearby.At(world, Here))
            if (Proposals.WouldAsk(world, agent, other, stat) && Allowed<AskFor>(a => a.From == other.Id && a.For == stat) is { } ask)
                return (new Next(ask, 1, 1), stat);
        return null;
    }

    /// One travelling with others says what it leaves for, when a plan at Need or worse takes it off its tile.
    Next SetOut(Next next, Stat stat, Priority priority)
    {
        if (priority >= Priority.Need && stat != Stat.Job && (next.Activity is Travel || mind.Steps.Any(s => s.At != Here))
            && Travelling.Companions(world, agent).Count > 0)
            events.Add(new GoesFor(world.Minute, Id, Here, stat));
        return next;
    }
}
