namespace Survival;

/// Two people on a tile talking: each minute fills both their company, full in about a quarter hour from none.
public static class Talking
{
    public const int Minutes = 15;
    const double FillPctPerMinute = 1.0 / Minutes;

    internal static readonly ActivityDef[] Activities =
    [
        new ActivityDef<Talk>("talk")
        {
            Refuse = Refusal,
            Minute = (world, agent, d, events) => Talked(world, agent, d, events),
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

    /// A minute talked, or the talk's end when the other is no longer there to talk to: it ran its course, told by how long it lasted.
    static StopReason? Talked(World world, Agent me, Doing d, List<WorldEvent> events)
    {
        var talk = (Talk)d.Activity;
        if (Refusal(world, talk) != null)
        {
            var why = world.Agents.TryGetValue(talk.With, out var other) && other.Tile == me.Tile && Sim.InTheWorld(world, other)
                && !Sim.Looks(other, Sim.ActivityOf(other)) ? TalkEnd.FellAsleep : TalkEnd.Left;
            events.Add(new TalkEnded(world.Minute, me.Id, talk.With, me.Tile, d.Lived, why));
            return StopReason.Finished($"{Names.Cap(Cause.Describe(world, talk.With))} {Ended(why)}");
        }
        foreach (var body in (ReadOnlySpan<BodyState>)[me.Body, world.Agent(talk.With).Body]) body.CompanyPct = Math.Min(1, body.CompanyPct + FillPctPerMinute);
        return null;
    }

    /// How a talk the other walked out of ended, after their name.
    public static string Ended(TalkEnd why) => why == TalkEnd.FellAsleep ? "fell asleep" : "left";
}
