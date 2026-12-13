namespace Survival;

public enum Proposal { AskForWater, AskForFood, ComeWithMe, GoYourOwnWay, WouldYou }

public enum Answer { Agreed, ThinksTooLittle, NoneToSpare, SeeingToItself, DoesNotKnowHow }

/// Answered: given, or put to a person, who answers at once; an ask of the player is open until then, for Proposals.AskOpenMinutes.
public sealed record Ask(Stat For, long Minute, bool Answered = false);

/// What one person proposes to another on its tile. The other decides from its own needs and its opinion of the one proposing
/// (proposals, not commands: the design on #704); its answer is an event the log tells, and nothing waits on it.
public static class Proposals
{
    /// At or above its opinion of the asker a person hands over what it can spare (Npc.Spares), agrees to come along, and takes on
    /// a job asked of it.
    public const double SharesAtOpinion = 0.25, ComesAtOpinion = 0.25, WorksAtOpinion = 0.25;
    /// What may be asked for at once: water in litres, food in kcal.
    public static readonly double[] WaterAsks = [0.5, 1, 2], FoodAsks = [250, 500, 1000];
    /// A person's ask of the player is offered as a give this long; one person asks another at most once an hour.
    public const int AskOpenMinutes = 10, AskEveryMinutes = 60;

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
        Proposed<WouldYou>("wouldyou", "work", (world, _, w, v) => v with
        {
            Variants = Verbs.Ways(world, AskableJobs.Ways().Select(j => (j.Label, (Activity)(w with { Job = j.Job }))), v.Minutes),
        }),
    ];

    static ActivityDef<T> Proposed<T>(string save, string page, Func<World, Agent, T, Verb, Verb>? offer = null) where T : Activity => new(save)
    {
        Refuse = Refusal,
        Begin = (world, a, events) => new Begun(Acted: Act(world, a, events)),
        Holds = Hold.Busy,
        Page = _ => page,
        Offer = offer,
    };

    /// A person's menu, offered by Verbs: what the proposer carries to give, water and food to ask for, travelling together and a
    /// job, or the job it set released.
    /// While the person's ask of the proposer is open, the gives that would answer it lead, named for it: "Give Ilva water".
    internal static List<(string Label, Activity Activity, int Minutes)> To(World world, AgentId who, AgentId person, Inventory? pack)
    {
        if (pack == null) return [];
        if (world.Agent(person).Mind.FromInput && Answers(world.Agent(who))) return Asking(who, person);
        if (!Answers(world.Agent(person))) return [];
        Stat? asked = OpenAsk(world, world.Agent(person)) is { } open && open.Of == who ? open.Ask.For : null;
        string name = Cause.Describe(world, person);
        var gives = Items.Totals(pack)
            .Select(x => (ForAsk: asked != null && StatOf(x.Resource) == asked, x.Resource, x.Kg))
            .OrderBy(x => !x.ForAsk)
            .Select(x => (x.ForAsk ? $"Give {name} {Names.Of(x.Resource)}" : $"Give {Names.Held(pack, x.Resource)}", (Activity)new Give(who, person, x.Resource, x.Kg), 1));
        return
        [
            .. gives,
            .. Asking(who, person),
            .. SetBy(world.Agent(person), who)
                ? [("Go your own way", (Activity)new GoYourOwnWay(who, person), 1)]
                : new[] { ("Come with me", (Activity)new ComeWithMe(who, person), 1), ("Would you...?", new WouldYou(who, person, AskableJobs.Ways().First().Job), 1) },
        ];
    }

    static List<(string, Activity, int)> Asking(AgentId who, AgentId person) =>
    [
        ("Ask for water", new AskFor(who, person, Stat.Water, AskAmount(Stat.Water)), 1),
        ("Ask for food", new AskFor(who, person, Stat.Food, AskAmount(Stat.Food)), 1),
    ];

    static Stat? StatOf(Resource r) => r == Resource.Water ? Stat.Water : Items.Resources[r].Category == ResourceCategory.Food ? Stat.Food : null;

    static IEnumerable<(string, Activity)> Asks(AskFor a) => a.For == Stat.Water
        ? WaterAsks.Select(l => (Names.Amount(Resource.Water, l, 0), (Activity)(a with { Amount = l })))
        : FoodAsks.Select(kcal => ($"{kcal:0} kcal", (Activity)(a with { Amount = kcal })));

    static AgentId Other(Activity a) => a switch
    {
        Give g => g.To,
        AskFor x => x.From,
        ComeWithMe c => c.With,
        GoYourOwnWay p => p.With,
        WouldYou w => w.With,
        _ => throw new NotSupportedException($"{a.GetType().Name} is not a proposal"),
    };

    static Refusal? Refusal(World world, Activity activity)
    {
        var me = world.Agent(activity.Who);
        var id = Other(activity);
        if (id == me.Id) throw new ArgumentException($"{me.Id} cannot propose to itself", nameof(activity));
        string name = Names.Cap(Cause.Describe(world, id));
        var other = world.Agents.GetValueOrDefault(id);
        // Parting needs no one's consent, nor anyone there.
        if (activity is GoYourOwnWay) return other != null && SetBy(other, me.Id) ? null : new($"{name} is doing nothing you asked");
        // A person asks the player as it would anyone; nothing else a person proposes goes to the player.
        bool proposable = other != null && (Answers(other) || activity is AskFor && Answers(me) && other.Mind.FromInput);
        if (other == null || !proposable || other.Tile != me.Tile || !Sim.InTheWorld(world, other))
            return new($"{name} is not here");
        if (!Sim.Looks(other, Sim.ActivityOf(other))) return new($"{name} is asleep");
        switch (activity)
        {
            case Give g:
                if (g.Kg <= 0) throw new ArgumentOutOfRangeException(nameof(activity), g.Kg, "Give a positive amount");
                var pack = Items.PackOf(me)!;
                if (Items.Have(pack, g.Resource) <= 0) return new($"no {Names.Of(g.Resource)} to give", new MissingResource(g.Resource, g.Kg));
                if (!Items.Holds(pack, g.Resource, g.Pieces)) return new($"that {Names.PieceWord(g.Resource)} is no longer in your pack");
                double room = Items.RoomKg(Items.PackOf(other)!, g.Resource);
                return room <= Items.SliverKg || Items.LightestKg(pack, g.Resource, g.Pieces) > room
                    ? new(Items.InContainers(g.Resource) ? $"no room in {name}'s water containers for it" : $"no room in {name}'s pack for it") : null;
            case AskFor a:
                if (a.For is not (Stat.Water or Stat.Food)) throw new ArgumentOutOfRangeException(nameof(activity), a.For, "Only water and food are asked for");
                if (a.Amount <= 0) throw new ArgumentOutOfRangeException(nameof(activity), a.Amount, "Ask for a positive amount");
                if (a.For == Stat.Water)
                    return Items.WaterIsFull(Items.PackOf(me)!) ? Work.WaterFull(Items.PackOf(me)!) : null;
                return Items.PackRoomKg(Items.PackOf(me)!) <= 0 ? new("your pack is full", new MissingState(Lack.PackRoomKg, Have: 0)) : null;
            case ComeWithMe:
                return Travelling.With(me, other) ? new($"{name} is already travelling with you") : null;
            case WouldYou w:
                if (w.Job.Kind == JobKind.ComeAlong) throw new ArgumentOutOfRangeException(nameof(activity), w.Job.Kind, "Coming along is asked by ComeWithMe");
                if (w.Job.Kind == JobKind.Build && w.Job.Recipe == null || w.Job.Kind == JobKind.Research && w.Job.Technology == null)
                    throw new ArgumentException($"A {w.Job.Kind} job names what it is for", nameof(activity));
                return SetBy(other, me.Id) ? new($"{name} is already doing something you asked") : null;
            default:
                throw new NotSupportedException($"{activity.GetType().Name} is not a proposal");
        }
    }

    static StopReason? Act(World world, Activity activity, List<WorldEvent> events)
    {
        if (Refusal(world, activity) is { } refused) throw new InvalidOperationException($"Proposals.Act on a refused proposal: {refused}");
        var (me, other) = (world.Agent(activity.Who), world.Agent(Other(activity)));
        switch (activity)
        {
            case Give g:
                if (Hand(world, me, other, g.Resource, g.Kg, g.Pieces, events) > 0 && OpenAsk(world, other) is { } open
                    && open.Of == me.Id && open.Ask.For == StatOf(g.Resource))
                    other.Mind.Asked![me.Id] = open.Ask with { Answered = true };
                break;
            case AskFor a:
                if (Answers(me)) Made(world, me, other.Id, a.For, answered: Answers(other), events);
                if (Answers(other) && AnswerToAsking(world, me, other, a, events) is { } no) events.Add(no);
                break;
            case ComeWithMe:
                var answer = AnswerToJob(world, me, other, Proposal.ComeWithMe, null);
                if (answer.Answer == Answer.Agreed) Travelling.Agree(world, me.Id, other.Id);
                events.Add(answer);
                break;
            case WouldYou w:
                var job = w.Job with { AskedBy = me.Id, Closed = null };
                var answered = AnswerToJob(world, me, other, Proposal.WouldYou, job);
                if (answered.Answer == Answer.Agreed) Take(other, job with { DropOff = me.Mind.Camp ?? me.Tile });
                events.Add(answered);
                break;
            case GoYourOwnWay:
                if (other.Mind.Job is { } released && released.Closed == null) events.Add(new JobClosed(world.Minute, other.Id, other.Tile, released.Kind, "released"));
                other.Mind.Job = null;
                events.Add(new Answered(world.Minute, other.Id, me.Id, me.Tile, Proposal.GoYourOwnWay, Answer.Agreed));
                break;
        }
        return null;
    }

    /// The opinion of the one asking at which a person agrees to what it is asked.
    public static double AgreesAtOpinion(Proposal proposal) => proposal switch
    {
        Proposal.AskForWater or Proposal.AskForFood => SharesAtOpinion,
        Proposal.ComeWithMe => ComesAtOpinion,
        Proposal.WouldYou => WorksAtOpinion,
        Proposal.GoYourOwnWay => throw new ArgumentOutOfRangeException(nameof(proposal), proposal, "Parting needs no one's consent"),
    };

    /// A job asked, Come along or another: thought too little of, its own Critical first, or not knowing how; else agreed.
    static Answered AnswerToJob(World world, Agent asker, Agent person, Proposal proposal, Job? job)
    {
        Answered Say(Answer answer, double? opinion = null, Stat? need = null, string? lacks = null) =>
            new(world.Minute, person.Id, asker.Id, asker.Tile, proposal, answer, job, opinion, need, lacks);
        double opinion = Opinion.Of(person, asker);
        if (opinion < AgreesAtOpinion(proposal)) return Say(Answer.ThinksTooLittle, opinion: opinion);
        if (Critical(Priorities.Of(world, person.Id)) is { } need) return Say(Answer.SeeingToItself, need: need);
        if (job != null && !KnowsHow(person, job, out var lacks)) return Say(Answer.DoesNotKnowHow, lacks: lacks);
        return Say(Answer.Agreed);
    }

    /// The stat at Critical that the ladder puts first.
    static Stat? Critical(StatPriorities priorities) => Enum.GetValues<Stat>().Where(s => priorities[s] == Priority.Critical)
        .OrderBy(s => Array.IndexOf(Priorities.Ladder, Goals.Of(s))).Cast<Stat?>().FirstOrDefault();

    /// A build of a recipe it may make, and snares to set that it carries or may make; lacks, the technology it would take.
    static bool KnowsHow(Agent person, Job job, out string? lacks)
    {
        lacks = null;
        switch (job.Kind)
        {
            case JobKind.Build:
                var recipe = Recipes.Get(job.Recipe!);
                lacks = recipe.Technology;
                return Technologies.Refusal(person.Mind, recipe) == null;
            case JobKind.Trap:
                var snares = Recipes.All.Where(r => r.Result.Gear is string kind && Items.GearKinds[kind].Tool == ToolType.Snare).ToList();
                lacks = snares.Select(r => r.Technology).FirstOrDefault(t => t != null);
                return person.Mind.Pack.Gear.Any(g => Items.Def(g).Tool == ToolType.Snare) || snares.Any(r => Technologies.Refusal(person.Mind, r) == null);
            case JobKind.Forage or JobKind.Hunt or JobKind.Process or JobKind.Research or JobKind.Water or JobKind.ComeAlong or JobKind.Explore:
                return true;
            default:
                throw new ArgumentOutOfRangeException(nameof(job), job.Kind, null);
        }
    }

    /// Set to a job asked of it, its takings for the job's drop-off: the person keeps its own camp.
    static void Take(Agent person, Job job)
    {
        person.Mind.Job = job;
        person.Mind.OnTheJob = true;
    }

    static bool SetBy(Agent person, AgentId asker) => person.Mind.Job is { Closed: null } job && job.AskedBy == asker;

    /// Its refusal, or null when it handed something over.
    static Answered? AnswerToAsking(World world, Agent asker, Agent person, AskFor a, List<WorldEvent> events)
    {
        var proposal = a.For == Stat.Water ? Proposal.AskForWater : Proposal.AskForFood;
        double opinion = Opinion.Of(person, asker);
        if (opinion < AgreesAtOpinion(proposal)) return new(world.Minute, person.Id, asker.Id, asker.Tile, proposal, Answer.ThinksTooLittle, Opinion: opinion);
        double handed = 0;
        foreach (var (r, kg) in Npc.Spares(world, person, a.For, a.Amount)) handed += Hand(world, person, asker, r, kg, null, events);
        return handed > 0 ? null : new(world.Minute, person.Id, asker.Id, asker.Tile, proposal, Answer.NoneToSpare);
    }

    /// As much as the receiver's pack has room for; a gift of water or food is needed while the receiver's own priority for it is
    /// at Need or worse (OpinionWriters.GaveWhatINeeded).
    static double Hand(World world, Agent from, Agent to, Resource r, double kg, ChosenPieces? chosen, List<WorldEvent> events)
    {
        var (give, get) = (Items.PackOf(from)!, Items.PackOf(to)!);
        var wants = Priorities.Of(world, to.Id);
        bool needed = r == Resource.Water ? wants.Water >= Priority.Need : Items.Resources[r].Category == ResourceCategory.Food && wants.Food >= Priority.Need;
        int had = Items.Count(give, r);
        double moved = Items.Move(give, get, r, kg, Math.Max(0, Items.RoomKg(get, r)), chosen: chosen);
        if (moved > 0) events.Add(new Gave(world.Minute, from.Id, to.Id, from.Tile, r, moved, had - Items.Count(give, r), needed));
        return moved;
    }

    /// One with hands the Sim answers for: the player's answers are their own.
    static bool Answers(Agent other) => Fauna.HasHands(other) && !other.Mind.FromInput;
    /// The middle of the player's own asks.
    public static double AskAmount(Stat stat) => stat switch
    {
        Stat.Water => WaterAsks[1],
        Stat.Food => FoodAsks[1],
        Stat.Warmth or Stat.Rest or Stat.Dirty or Stat.Health or Stat.Company => throw new ArgumentOutOfRangeException(nameof(stat), stat, "Only water and food are asked for"),
    };

    /// One a person would ask for this: beside it, awake, thought at least nothing of, not asked within the hour, and holding spare.
    public static bool WouldAsk(World world, Agent me, Agent other, Stat stat) =>
        other.Id != me.Id && Fauna.HasHands(other) && Beside(world, me, other)
        && Opinion.Of(me, other) >= 0
        && !(me.Mind is { Asked: { } asked } && asked.TryGetValue(other.Id, out var last) && world.Minute - last.Minute < AskEveryMinutes)
        && HoldsSpare(world, other, stat, AskAmount(stat));

    /// A person's spare is what Npc.Spares would hand over; the player keeps back no camp stock, so it holds spare when it carries what is asked.
    static bool HoldsSpare(World world, Agent holder, Stat stat, double amount) => Answers(holder)
        ? Npc.Spares(world, holder, stat, amount).Count > 0
        : Items.PackOf(holder) is { } pack && Npc.StockHeld(pack, stat) >= amount;

    static void Made(World world, Agent me, AgentId of, Stat stat, bool answered, List<WorldEvent> events)
    {
        var mind = me.Mind;
        var asked = mind.Asked ??= [];
        foreach (var old in asked.Where(x => world.Minute - x.Value.Minute >= AskEveryMinutes).Select(x => x.Key).ToList()) asked.Remove(old);
        asked[of] = new Ask(stat, world.Minute, answered);
        events.Add(new Asked(world.Minute, me.Id, of, me.Tile, stat));
    }

    /// Its ask still open: unanswered, made within AskOpenMinutes, the one asked still beside it, and not yet gone for its own.
    public static (AgentId Of, Ask Ask)? OpenAsk(World world, Agent person)
    {
        if (person.Mind is not { Asked: { } asked } mind) return null;
        foreach (var (of, ask) in asked)
            if (!ask.Answered && world.Minute - ask.Minute < AskOpenMinutes && !(mind.Plan?.Goal == Goals.Of(ask.For) && Sim.ActivityOf(person) is not (null or AskFor or Wait))
                && world.Agents.TryGetValue(of, out var other) && Beside(world, person, other))
                return (of, ask);
        return null;
    }

    /// On its tile, in the world and awake: one who can be proposed to.
    static bool Beside(World world, Agent me, Agent other) =>
        other.Tile == me.Tile && Sim.InTheWorld(world, other) && Sim.Looks(other, Sim.ActivityOf(other));

    internal static void Forget(World world, AgentId gone)
    {
        foreach (var a in world.Agents.Values)
            if (a.Mind is { Asked: { } asked } mind && asked.Remove(gone) && asked.Count == 0) mind.Asked = null;
    }
}
