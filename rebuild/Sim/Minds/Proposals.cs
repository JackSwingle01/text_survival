namespace Survival;

public enum Proposal { AskForWater, AskForFood, ComeWithMe, GoYourOwnWay }

public enum Answer { Agreed, ThinksTooLittle, NoneToSpare, SeeingToItself }

/// What one person proposes to another on its tile. The other decides from its own needs and its opinion of the one proposing
/// (proposals, not commands: the design on #704); its answer is an event the log tells, and nothing waits on it.
public static class Proposals
{
    /// At or above its opinion of the asker a person hands over what it can spare (Npc.Spares), and agrees to come along.
    public const double SharesAtOpinion = 0.25, ComesAtOpinion = 0.25;
    /// What may be asked for at once: water in litres, food in kcal.
    public static readonly double[] WaterAsks = [0.5, 1, 2], FoodAsks = [250, 500, 1000];

    internal static readonly ActivityDef[] Activities =
    [
        Proposed<Give>("give", "give", (world, agent, g, v) => v with
        {
            Resource = g.Resource,
            Variants = Verbs.Ways(world, Verbs.AmountWays(Items.PackOf(agent)!, g.Resource, kg => g with { Kg = kg }, c => g with { Kg = c.SumKg(), Pieces = c }), v.Minutes),
        }),
        Proposed<AskFor>("askfor", "ask", (world, _, a, v) => v with { Variants = Verbs.Ways(world, Asks(a), v.Minutes) }),
        Proposed<ComeWithMe>("comewithme", "together"),
        Proposed<GoYourOwnWay>("goyourownway", "part"),
    ];

    static ActivityDef<T> Proposed<T>(string save, string page, Func<World, Agent, T, Verb, Verb>? offer = null) where T : Activity => new(save)
    {
        Refuse = Refusal,
        Begin = (world, a, events) => new Begun(Acted: Act(world, a, events)),
        Holds = Hold.Busy,
        Page = _ => page,
        Offer = offer,
    };

    /// A person's menu, offered by Verbs: what the proposer carries to give, water and food to ask for, and travelling together.
    internal static List<(string Label, Activity Activity, int Minutes)> To(World world, AgentId who, AgentId person, Inventory? pack) =>
        pack == null || Answers(world.Agent(person)) is false ? [] :
        [
            .. Items.Totals(pack).Select(x => ($"Give {Names.Held(pack, x.Resource)}", (Activity)new Give(who, person, x.Resource, x.Kg), 1)),
            ("Ask for water", new AskFor(who, person, Stat.Water, WaterAsks[1]), 1),
            ("Ask for food", new AskFor(who, person, Stat.Food, FoodAsks[1]), 1),
            Travelling.With(world.Agent(who), person) ? ("Go your own way", new GoYourOwnWay(who, person), 1) : ("Come with me", new ComeWithMe(who, person), 1),
        ];

    static IEnumerable<(string, Activity)> Asks(AskFor a) => a.For == Stat.Water
        ? WaterAsks.Select(l => (Names.Amount(Resource.Water, l, 0), (Activity)(a with { Amount = l })))
        : FoodAsks.Select(kcal => ($"{kcal:0} kcal", (Activity)(a with { Amount = kcal })));

    static AgentId Other(Activity a) => a switch
    {
        Give g => g.To,
        AskFor x => x.From,
        ComeWithMe c => c.With,
        GoYourOwnWay p => p.With,
        _ => throw new NotSupportedException($"{a.GetType().Name} is not a proposal"),
    };

    static Refusal? Refusal(World world, Activity activity)
    {
        var me = world.Agent(activity.Who);
        var id = Other(activity);
        if (id == me.Id) throw new ArgumentException($"{me.Id} cannot propose to itself", nameof(activity));
        string name = Names.Cap(Cause.Describe(world, id));
        // Parting needs no one's consent, nor anyone there.
        if (activity is GoYourOwnWay) return Travelling.With(me, id) ? null : new($"{name} is not travelling with you");
        if (!world.Agents.TryGetValue(id, out var other) || !Answers(other) || other.Tile != me.Tile || !Sim.InTheWorld(world, other))
            return new($"{name} is not here");
        if (!Sim.Looks(other, Sim.ActivityOf(other))) return new($"{name} is asleep");
        switch (activity)
        {
            case Give g:
                if (g.Kg <= 0) throw new ArgumentOutOfRangeException(nameof(activity), g.Kg, "Give a positive amount");
                var pack = Items.PackOf(me)!;
                if (Items.Have(pack, g.Resource) <= 0) return new($"no {Names.Of(g.Resource)} to give", new MissingResource(g.Resource, g.Kg));
                if (!Items.Holds(pack, g.Resource, g.Pieces)) return new($"that {Names.PieceWord(g.Resource)} is no longer in your pack");
                double room = Items.PackRoomKg(Items.PackOf(other)!);
                return room <= 0 || Items.LightestKg(pack, g.Resource, g.Pieces) > room ? new($"no room in {name}'s pack for it") : null;
            case AskFor a:
                if (a.For is not (Stat.Water or Stat.Food)) throw new ArgumentOutOfRangeException(nameof(activity), a.For, "Only water and food are asked for");
                if (a.Amount <= 0) throw new ArgumentOutOfRangeException(nameof(activity), a.Amount, "Ask for a positive amount");
                return Items.PackRoomKg(Items.PackOf(me)!) <= 0 ? new("your pack is full", new MissingState(Lack.PackRoomKg, Have: 0)) : null;
            case ComeWithMe:
                return Travelling.With(me, id) ? new($"{name} is already travelling with you") : null;
            default:
                throw new NotSupportedException($"{activity.GetType().Name} is not a proposal");
        }
    }

    static StopReason? Act(World world, Activity activity, List<WorldEvent> events)
    {
        if (Refusal(world, activity) is { } refused) throw new InvalidOperationException($"Proposals.Act on a refused proposal: {refused}");
        var (me, other) = (world.Agent(activity.Who), world.Agent(Other(activity)));
        void Tell(Proposal p, Answer answer) => events.Add(new Answered(world.Minute, other.Id, me.Id, me.Tile, p, answer));
        switch (activity)
        {
            case Give g:
                Hand(world, me, other, g.Resource, g.Kg, g.Pieces, events);
                break;
            case AskFor a:
                if (AnswerToAsking(world, me, other, a, events) is { } no) Tell(a.For == Stat.Water ? Proposal.AskForWater : Proposal.AskForFood, no);
                break;
            case ComeWithMe:
                var answer = Opinion.Of(other, me) < ComesAtOpinion ? Answer.ThinksTooLittle
                    : Priorities.Of(world, other.Id).Worst == Priority.Critical ? Answer.SeeingToItself
                    : Answer.Agreed;
                if (answer == Answer.Agreed) Travelling.Agree(world, me.Id, other.Id);
                Tell(Proposal.ComeWithMe, answer);
                break;
            case GoYourOwnWay:
                Travelling.End(world, me.Id, other.Id);
                Tell(Proposal.GoYourOwnWay, Answer.Agreed);
                break;
        }
        return null;
    }

    /// Its refusal, or null when it handed something over.
    static Answer? AnswerToAsking(World world, Agent asker, Agent person, AskFor a, List<WorldEvent> events)
    {
        if (Opinion.Of(person, asker) < SharesAtOpinion) return Answer.ThinksTooLittle;
        double handed = 0;
        foreach (var (r, kg) in Npc.Spares(world, person, a.For, a.Amount)) handed += Hand(world, person, asker, r, kg, null, events);
        return handed > 0 ? null : Answer.NoneToSpare;
    }

    /// As much as the receiver's pack has room for; a gift of water or food is needed while the receiver's own priority for it is
    /// at Need or worse (OpinionWriters.GaveWhatINeeded).
    static double Hand(World world, Agent from, Agent to, Resource r, double kg, ChosenPieces? chosen, List<WorldEvent> events)
    {
        var (give, get) = (Items.PackOf(from)!, Items.PackOf(to)!);
        var wants = Priorities.Of(world, to.Id);
        bool needed = r == Resource.Water ? wants.Water >= Priority.Need : Items.Resources[r].Category == ResourceCategory.Food && wants.Food >= Priority.Need;
        int had = Items.Count(give, r);
        double moved = Items.Move(give, get, r, kg, Items.PackRoomKg(get), chosen: chosen);
        if (moved > 0) events.Add(new Gave(world.Minute, from.Id, to.Id, from.Tile, r, moved, had - Items.Count(give, r), needed));
        return moved;
    }

    /// One with hands the Sim answers for: the player's answers are their own.
    static bool Answers(Agent other) => Fauna.HasHands(other) && !other.Mind.FromInput;
}
