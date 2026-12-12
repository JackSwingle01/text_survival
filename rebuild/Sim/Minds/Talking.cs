namespace Survival;

/// Two people on a tile talking: each minute fills both one's company, the pair full in about a quarter hour from none.
public static class Talking
{
    public const int Minutes = 15;
    const double FillPctPerMinute = 1.0 / Minutes;

    public static readonly StopReason NoOneToTalkTo = StopReason.Stopped("no one to talk to");

    internal static readonly ActivityDef[] Activities =
    [
        new ActivityDef<Talk>("talk")
        {
            Refuse = Refusal,
            Minute = (world, agent, d, _) => Talked(world, agent, (Talk)d.Activity),
            Holds = Hold.Idle,
            Page = _ => "talk",
        },
    ];

    static Refusal? Refusal(World world, Talk talk)
    {
        if (talk.With == talk.Who) throw new ArgumentException($"{talk.Who} cannot talk to itself", nameof(talk));
        var me = world.Agent(talk.Who);
        string name = Names.Cap(Cause.Describe(world, talk.With));
        if (!world.Agents.TryGetValue(talk.With, out var other) || !Fauna.HasHands(me) || !Fauna.HasHands(other) || other.Tile != me.Tile
            || !Sim.InTheWorld(world, other))
            return new($"{name} is not here");
        return Sim.Looks(other, Sim.ActivityOf(other)) ? null : new($"{name} is asleep");
    }

    static StopReason? Talked(World world, Agent me, Talk talk)
    {
        if (Refusal(world, talk) != null) return NoOneToTalkTo;
        foreach (var body in (ReadOnlySpan<BodyState>)[me.Body, world.Agent(talk.With).Body]) body.CompanyPct = Math.Min(1, body.CompanyPct + FillPctPerMinute);
        return null;
    }
}
