using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    const int HuntStintMinutes = 30;

    /// Less room than this in the pack, and a job that fills it goes back to camp to put its takings down; a build's go to its site.
    const double PackFullRoomKg = 1;
    internal const int DuskSlackMinutes = 30;

    /// The job's place on the ladder: Need while a job is open; a marcher's is the march's own. Come along is Need once its lead
    /// is on the move away from it, held until it is beside them: a lead standing still pulls no one back from their own Wants.
    Priority JobPriority()
    {
        if (march != null) return MarchPriority();
        if (mind.Job is not { Closed: null } job || !Hands) return Priority.None;
        if (job.Kind != JobKind.ComeAlong) return Priority.Need;
        return Lead(job) is { } lead && !Beside(lead) && (lead.Crossing != null || mind.Plan?.Goal == Goal.Job) ? Priority.Need : Priority.None;
    }

    Agent? Lead(Job job) => job.AskedBy is AgentId id && world.Agents.GetValueOrDefault(id) is { } lead && Travelling.Holds(agent, lead)
        && Sim.InTheWorld(world, lead) ? lead : null;

    bool Beside(Agent lead) => lead.Tile == Here && lead.Crossing?.From != Here;

    /// The job's steps: the march's leg, the lead followed, or the band's day. No step names why, so the ladder passes it over.
    Pursuit ForJob()
    {
        if (march != null) return ForMarch();
        if (mind.Job is not { Closed: null } job) return Pursuit.Cannot("no job");
        if (job.Kind == JobKind.ComeAlong) return Lead(job) is { } lead ? FollowStep(lead, Company.Headed(lead)) : Pursuit.Cannot("no one to come along with");
        return Hands ? AtTheJobsCamp(job, () => ForTheDay(job)) : Pursuit.Cannot("no hands to work");
    }

    /// The job's work reads its drop-off as the camp, so its takings go there; the person's own camp is untouched.
    T AtTheJobsCamp<T>(Job job, Func<T> work)
    {
        if (job.DropOff is not TileId dropOff || dropOff == mind.Camp) return work();
        (jobsCamp, fireSite) = (dropOff, null);
        try
        {
            return work();
        }
        finally
        {
            (jobsCamp, fireSite) = (null, null);
        }
    }

    TileId? jobsCamp;

    /// Told once, as the ladder turns from the job to a stat of its own at Need or worse.
    void NoteTheJob()
    {
        if (mind.Job is not { Closed: null } job) return;
        var serves = mind.LastDecision?.Serves;
        if (mind.OnTheJob && serves is Goal goal && Goals.StatOf(goal) is Stat s && PrioritiesNow[goal] >= Priority.Need)
            events.Add(new JobHeld(world.Minute, Id, Here, job.Kind, s, PrioritiesNow[goal]));
        mind.OnTheJob = serves == Goal.Job;
    }

    /// The day's job: walked to by a Go step, worked by the verbs offered there, its takings to the camp pile by dark. A refusal it
    /// can wait out leaves it to the rest of the ladder; any other closes the job with the refusal's reason.
    Pursuit ForTheDay(Job job)
    {
        if (Dusk && AtCamp) return PutDownSpare(new HashSet<Resource>()) ?? Close(job, BandWords.BackAtDusk);
        if (Dusk) return GoFor(job, Camp, "no way back to camp");
        if (RoomKg < PackFullRoomKg && job.Kind != JobKind.Build)
            return AtCamp ? PutDownSpare(new HashSet<Resource>()) ?? Pursuit.Cannot("a full pack and nothing to put down") : GoFor(job, Camp, "no way back to camp");
        if (job.Kind == JobKind.Trap && AtCamp && !pack.Gear.Any(IsSnare) && SnareToTake() is { } snare) return snare;
        if (job.Kind == JobKind.Water) return FetchWater(job);
        if (job.Kind == JobKind.Explore) return ExploreLeg(job);
        if (job.At is not { } at)
        {
            if (GroundFor(job) is not { } picked) return Close(job, "no ground known for it");
            mind.Job = job = job with { At = picked };
            at = picked;
        }
        if (job.Kind == JobKind.Build && Here != at && BuildFetch(job, at) is { } fetching) return fetching;
        if (Here != at) return GoFor(job, at, "no way there");
        return job.Kind switch
        {
            JobKind.Forage => Do<Gather>(job, g => g.Focus == job.Focus, Verbs.ForageMinutes),
            JobKind.Trap => Trap(job),
            JobKind.Hunt => Do<HuntSmallGame>(job, _ => true, HuntStintMinutes),
            JobKind.Build => Build(job),
            JobKind.Process => Process(job),
            JobKind.Water => FetchWater(job),
            JobKind.Research => Technologies.Knows(mind, job.Technology!)
                ? Close(job, $"learned {Technologies.NameOf(job.Technology!)}")
                : Do<Study>(job, st => st.Technology == job.Technology, Technologies.Get(job.Technology!).StudyMinutes, Technologies.NoRack),
            JobKind.Explore => ExploreLeg(job),
            JobKind.ComeAlong => throw new ArgumentOutOfRangeException(nameof(job), job.Kind, "Come along is followed, not worked"),
        };
    }

    /// The nearest frontier it can walk to and still be back before Dusk calls it home; none such, home, to wait there for dusk.
    Pursuit ExploreLeg(Job job)
    {
        double minutesLeft = Weather.MinutesUntilDark(world, world.Minute) - DuskSlackMinutes;
        if (Frontier.Next(world, memory, Here, FromHere(), ToSite(Camp), minutesLeft, WayHomeStandingAt) is TileId leg) return GoFor(job, leg, "no way there");
        return AtCamp ? Pursuit.Cannot("waits: no new ground near enough to be back by dusk") : GoFor(job, Camp, "no way back to camp");
    }

    bool WayHomeStandingAt(TileId there)
    {
        var avoiding = View.Avoiding(Here);
        bool home = false;
        Trip.Routes(world, Id, into: Camp, refused: n => !View.InRange(n, there) || avoiding(n), until: (t, _) => home = t == there);
        return home;
    }

    bool Dusk => Weather.IsDarkOut(world, world.Minute)
        || Weather.MinutesUntilDark(world, world.Minute) <= ToSite(Camp).MinutesTo(Here, double.PositiveInfinity) + DuskSlackMinutes;

    /// Back at camp at dusk, a day's job is ended in hand, whatever else is at Need: its takings put down, then closed.
    Next? JobInHand()
    {
        if (!Hands || mind.Job is not { Closed: null, Kind: not JobKind.ComeAlong } job || march != null) return null;
        return AtTheJobsCamp(job, () => !AtCamp || !Dusk ? null : PutDownSpare(new HashSet<Resource>()) ?? Close(job, BandWords.BackAtDusk).Step);
    }

    Pursuit GoFor(Job job, TileId to, string noWay)
    {
        var routes = FromHere();
        if (!routes.Reaches(to)) return Close(job, noWay);
        double minutes = routes.Minutes[to];
        return new Next(WaitHere, 1, minutes, to, Steps: [new PlanStep(StepVerb.Go, to)], Route: [.. routes.RouteTo(to)], RouteMinutes: minutes);
    }

    const int GroundStintMinutes = 120, GroundWalkMinutes = 120;

    /// The ground a person picks for a gathering job that names none: of the places they know within a walk, the one
    /// whose forecast for a stint there brings most for the time there and back. Camp for any other job.
    TileId? GroundFor(Job job)
    {
        if (job.Kind is not (JobKind.Forage or JobKind.Trap or JobKind.Hunt)) return Camp;
        TileId? best = null;
        double bestRate = 0;
        foreach (var (t, minutes) in FromHere().Minutes.Where(x => x.Value <= GroundWalkMinutes && !View.RefusesSource(x.Key, Here)).OrderBy(x => x.Key))
        {
            double rate = Yield(job, t, (int)minutes) / (2 * minutes + GroundStintMinutes);
            if (rate > bestRate) (best, bestRate) = (t, rate);
        }
        return best;
    }

    double Yield(Job job, TileId t, int startIn)
    {
        if (job.Kind != JobKind.Forage) return SmallGame.HuntForecastAt(world, agent, t, GroundStintMinutes, startIn).Kcal;
        var pools = Pools.At(world, t);
        double sum = 0;
        for (int i = 0; i < pools.Count; i++)
        {
            var id = new PoolId(t, i);
            if (pools[i] is not ForagePool || !Pools.Knows(world, Id, id) || Barred(new LocationFeature(LocationFeatureKind.Pool, t, i))) continue;
            foreach (var (r, kg) in Expected(id, job.Focus, GroundStintMinutes, startIn, memory.Place(world, t)))
                if (job.Focus == ForageFocus.General || Work.InFocus(r, job.Focus))
                    sum += kg * (job.Focus == ForageFocus.Food ? Items.Resources[r].KcalPerKg : 1);
        }
        return sum;
    }

    /// Water to last everyone who keeps this camp WaterJobStocks times what each keeps unasked: carried in the containers from
    /// the water they know, or melted at camp, as a person stocks it for themself.
    Pursuit FetchWater(Job job)
    {
        int mouths = world.Agents.Values.Count(a => Sim.IsAlive(a) && Fauna.HasHands(a) && a.Mind.Camp == Camp);
        var stock = WaterStock with { Amount = Math.Max(1, mouths) * Npc.WaterStockL * WaterJobStocks };
        if (StockCamp(stock, Goal.Water).Step is { } step) return step;
        return Close(job, StockShort(stock) <= 1e-6 ? "the camp's water stocked" : "knew no spring or pool to fill a skin at");
    }

    const int WaterJobStocks = 2;

    static bool IsSnare(Gear g) => Items.Def(g).Tool == ToolType.Snare;

    Next? SnareToTake() =>
        Allowed<PickUpGear>(p => p.From == null && Items.GearKinds[p.Gear].Tool == ToolType.Snare) is { } take ? new(take, 1, 1)
        : Allowed<Make>(m => m.Target == null && m.Prefer == null && Recipes.Get(m.Recipe).Result.Gear is string kind && Items.GearKinds[kind].Tool == ToolType.Snare) is { } make
            ? new(make, Verbs.UntilDoneMinutes, Recipes.Get(make.Recipe).Minutes) : null;

    /// Each snare here checked once a day and each one carried set; then the snares are seen to.
    Pursuit Trap(Job job)
    {
        bool checkedToday = memory.Place(world, Here)?.Snare is { } seen && seen.Minute >= world.Minute - Weather.MinuteOfDay(world.Minute);
        if (!checkedToday && Allowed<CheckSnare>() is { } check) return new Next(check, Snares.CheckMinutes, Snares.CheckMinutes);
        if (pack.Gear.Any(IsSnare)) return Do<SetSnare>(job, _ => true, Snares.SetMinutes);
        return Close(job, "snares seen to");
    }

    /// The recipe worked until it stands, what it lacks fetched first, by daylight; refused after working at it, it is done.
    Pursuit Build(Job job)
    {
        bool worked = mind.Choice is Make { } was && was.Recipe == job.Recipe;
        if (Pick<Make>(m => m.Recipe == job.Recipe && m.Target == null && m.Prefer == null) is not { } offered) return Close(job, "nothing to build there");
        if (offered.Refused is not { } refused) return new Next(offered.Act, Verbs.UntilDoneMinutes, Recipes.Get(job.Recipe!).Minutes);
        if (WaitsOut(refused)) return Waits(refused);
        if (!worked && refused.Missing is MissingResource m)
        {
            if (Weather.IsDarkOut(world, world.Minute)) return Pursuit.Cannot("waits for light to fetch by");
            if (Build(Here, [Of(m) with { Counted = m.Count > 0 }]) is { Missing.Count: 0 } fetch && NextLeaf(fetch) is { } leaf) return leaf;
        }
        return Close(job, worked ? $"built the {Names.Lower(Recipes.Get(job.Recipe!).Name)}" : refused.Reason);
    }

    /// Away from the site by daylight: the recipe's materials gathered on the way there, a piece counted at its middling weight.
    /// Nothing left to gather, or nothing known to gather it from, is the walk there, where the recipe says what is still short.
    Next? BuildFetch(Job job, TileId site)
    {
        if (Weather.IsDarkOut(world, world.Minute)) return null;
        var reqs = Recipes.Get(job.Recipe!).Materials.Select(m => m.Count > 0
            ? Of(new MissingResource(m.AnyOf, m.Kg)) with { PerKg = r => 2 / (Items.Resources[r].MinPieceKg + Items.Resources[r].MaxPieceKg), Amount = m.Count }
            : Of(new MissingResource(m.AnyOf, m.Kg))).ToList();
        return reqs.Count > 0 && Build(site, reqs) is { Missing.Count: 0 } fetch && fetch.Leaves.Any(l => l.Tile != site) ? NextLeaf(fetch) : null;
    }

    /// At the fire and racks here: what is finished taken off, then raw goods off the pile put on, each the way its result keeps
    /// longest and, of those, the quickest; a way refused, unknown or full, is passed over for the next.
    Pursuit Process(Job job)
    {
        if (Allowed<TakeFinished>() is { } take) return new Next(take, Stations.HandlingMinutes, Stations.HandlingMinutes);
        var ways = Recipes.All.Where(r => r.Station != null && !Stations.FromSnow(r) && r.Result.Resource != null)
            .OrderBy(r => Items.Resources[r.Result.Resource!.Value].SpoilingRateFactor).ThenBy(r => r.Minutes).ThenBy(r => r.Id).ToList();
        var inputs = ways.Select(Stations.InputOf).Distinct().ToList();
        bool full = false;
        foreach (var input in inputs.Where(i => Items.Have(pack, i) > Items.SliverKg))
            foreach (var r in ways.Where(r => Stations.InputOf(r) == input))
                if (Pick<PutOn>(p => p.Recipe == r.Id) is { } put)
                {
                    if (put.Refused == null) return new Next(put.Act, Stations.HandlingMinutes, Stations.HandlingMinutes);
                    if (put.Refused.Missing is MissingState { Lack: Lack.StationRoom }) full = true;
                }
        if (full) return Close(job, "the racks and fire are full");
        foreach (var input in inputs)
            if (Items.Have(pack, input) <= Items.SliverKg && PileHere is { } pile && Items.Have(pile, input) is var kg and > Items.SliverKg
                && Allowed<PickUp>(p => p.Resource == input && p.From == null, p => p with { Kg = Math.Min(kg, RoomKg) }) is { } pick)
                return new Next(pick, 1, 1);
        return Close(job, "nothing left to process");
    }

    Pursuit Do<T>(Job job, Func<T, bool> match, int minutes, string unoffered = "nothing to do there") where T : Activity
    {
        if (Pick(match) is not { } offered) return Close(job, unoffered);
        if (offered.Refused is not { } refused) return new Next(offered.Act, minutes, minutes);
        return WaitsOut(refused) ? Waits(refused) : Close(job, refused.Reason);
    }

    /// Dark, a fire out or cold: the day may bring them round, and the rest of the mind may see to them.
    static bool WaitsOut(Refusal refused) => refused.Missing is MissingState { Lack: Lack.Light or Lack.BurningFire or Lack.FireHeatF };

    static Pursuit Waits(Refusal refused) => Pursuit.Cannot($"waits: {refused.Reason}");

    Pursuit Close(Job job, string reason)
    {
        mind.Job = job with { Closed = reason };
        events.Add(new JobClosed(world.Minute, Id, Here, job.Kind, reason));
        return Pursuit.Cannot(reason);
    }
}
