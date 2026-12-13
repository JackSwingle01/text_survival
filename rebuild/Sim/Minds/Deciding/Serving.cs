using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    const int HuntStintMinutes = 30;

    /// Less room than this in the pack, and a duty that fills it goes back to camp to put its takings down; a build's go to its site.
    const double PackFullRoomKg = 1;
    const int DuskSlackMinutes = 30;
    static readonly Interruption OnDuty = new("on its duty");

    /// The day's duty, while nothing of its own is at Need: walked to and worked at by the verbs offered there, its takings
    /// put on the camp pile, and back at camp before dark. A refusal it can wait out leaves it to the rest of the mind; any
    /// other closes the duty with the refusal's reason.
    Next? Serve()
    {
        var work = Serving();
        mind.Serving = work != null;
        return work;
    }

    Next? Serving()
    {
        if (mind.Duty is not { Closed: null } duty || !Hands) return null;
        bool dusk = Weather.IsDarkOut(world, world.Minute)
            || Weather.MinutesUntilDark(world, world.Minute) <= ToSite(Camp).MinutesTo(Here, double.PositiveInfinity) + DuskSlackMinutes;
        if (dusk && AtCamp) return PutDownSpare(new HashSet<Resource>()) ?? Close(duty, BandWords.BackAtDusk);
        if (ranked is [var (stat, priority), ..] && priority >= Priority.Need)
        {
            if (mind.Serving) events.Add(new DutyHeld(world.Minute, Id, Here, duty.Kind, stat, priority));
            return null;
        }
        if (dusk) return WalkTo(Camp);
        if (RoomKg < PackFullRoomKg && duty.Kind != DutyKind.Build) return AtCamp ? PutDownSpare(new HashSet<Resource>()) : WalkTo(Camp) ?? Close(duty, "no way back to camp");
        if (duty.Kind == DutyKind.Trap && AtCamp && !pack.Gear.Any(IsSnare) && SnareToTake() is { } snare) return snare;
        if (duty.Kind == DutyKind.Water) return FetchWater(duty);
        if (duty.At is not { } at)
        {
            if (GroundFor(duty) is not { } picked) return Close(duty, "no ground known for it");
            mind.Duty = duty = duty with { At = picked };
            at = picked;
        }
        if (duty.Kind == DutyKind.Build && Here != at && BuildFetch(duty, at) is { } fetching) return fetching;
        if (Here != at) return WalkTo(at) ?? Close(duty, "no way there");
        return duty.Kind switch
        {
            DutyKind.Forage => Do<Gather>(duty, g => g.Focus == duty.Focus, Verbs.ForageMinutes),
            DutyKind.Trap => Trap(duty),
            DutyKind.Hunt => Do<HuntSmallGame>(duty, _ => true, HuntStintMinutes),
            DutyKind.Build => Build(duty),
            DutyKind.Process => Process(duty),
            DutyKind.Water => FetchWater(duty),
            DutyKind.Research => Technologies.Knows(mind, duty.Technology!)
                ? Close(duty, $"learned {Technologies.NameOf(duty.Technology!)}")
                : Do<Study>(duty, st => st.Technology == duty.Technology, Technologies.Get(duty.Technology!).StudyMinutes, Technologies.NoRack),
        };
    }


    const int GroundStintMinutes = 120, GroundWalkMinutes = 120;

    /// The ground a person picks for a gathering duty that names none: of the places they know within a walk, the one
    /// whose forecast for a stint there brings most for the time there and back. Camp for any other duty.
    TileId? GroundFor(Duty duty)
    {
        if (duty.Kind is not (DutyKind.Forage or DutyKind.Trap or DutyKind.Hunt)) return Camp;
        TileId? best = null;
        double bestRate = 0;
        foreach (var (t, minutes) in FromHere().Minutes.Where(x => x.Value <= GroundWalkMinutes).OrderBy(x => x.Key))
        {
            double rate = Yield(duty, t, (int)minutes) / (2 * minutes + GroundStintMinutes);
            if (rate > bestRate) (best, bestRate) = (t, rate);
        }
        return best;
    }

    /// For food, kcal; for anything else, kg of what the focus gathers.
    double Yield(Duty duty, TileId t, int startIn)
    {
        if (duty.Kind != DutyKind.Forage) return SmallGame.HuntForecastAt(world, agent, t, GroundStintMinutes, startIn).Kcal;
        var pools = Pools.At(world, t);
        double sum = 0;
        for (int i = 0; i < pools.Count; i++)
        {
            var id = new PoolId(t, i);
            if (pools[i] is not ForagePool || !Pools.Knows(world, Id, id) || Barred(new LocationFeature(LocationFeatureKind.Pool, t, i))) continue;
            foreach (var (r, kg) in Expected(id, duty.Focus, GroundStintMinutes, startIn, memory.Place(world, t)))
                if (duty.Focus == ForageFocus.General || Work.InFocus(r, duty.Focus))
                    sum += kg * (duty.Focus == ForageFocus.Food ? Items.Resources[r].KcalPerKg : 1);
        }
        return sum;
    }

    /// Water to last everyone who keeps this camp WaterDutyStocks times what each keeps unasked: carried in the containers from
    /// the water they know, or melted at camp, as a person stocks it for themself.
    Next? FetchWater(Duty duty)
    {
        int mouths = world.Agents.Values.Count(a => Sim.IsAlive(a) && Fauna.HasHands(a) && a.Mind.Camp == Camp);
        var stock = WaterStock with { Amount = Math.Max(1, mouths) * Npc.WaterStockL * WaterDutyStocks };
        if (StockCamp(stock, Stat.Water).Step is { } step) return step;
        return Close(duty, StockShort(stock) <= 1e-6 ? "the camp's water stocked" : "knew no spring or pool to fill a skin at");
    }

    const int WaterDutyStocks = 2;

    static bool IsSnare(Gear g) => Items.Def(g).Tool == ToolType.Snare;

    Next? SnareToTake() =>
        Allowed<PickUpGear>(p => p.From == null && Items.GearKinds[p.Gear].Tool == ToolType.Snare) is { } take ? new(take, 1, 1)
        : Allowed<Make>(m => m.Target == null && m.Prefer == null && Recipes.Get(m.Recipe).Result.Gear is string kind && Items.GearKinds[kind].Tool == ToolType.Snare) is { } make
            ? new(make, Verbs.UntilDoneMinutes, Recipes.Get(make.Recipe).Minutes) : null;

    /// Each snare here checked once a day and each one carried set; then the snares are seen to.
    Next? Trap(Duty duty)
    {
        bool checkedToday = memory.Place(world, Here)?.Snare is { } seen && seen.Minute >= world.Minute - Weather.MinuteOfDay(world.Minute);
        if (!checkedToday && Allowed<CheckSnare>() is { } check) return new(check, Snares.CheckMinutes, Snares.CheckMinutes);
        if (pack.Gear.Any(IsSnare)) return Do<SetSnare>(duty, _ => true, Snares.SetMinutes);
        return Close(duty, "snares seen to");
    }

    /// The recipe worked until it stands, what it lacks fetched first, by daylight; refused after working at it, it is done.
    Next? Build(Duty duty)
    {
        bool worked = mind.Choice is Make { } was && was.Recipe == duty.Recipe;
        if (Pick<Make>(m => m.Recipe == duty.Recipe && m.Target == null && m.Prefer == null) is not { } offered) return Close(duty, "nothing to build there");
        if (offered.Refused is not { } refused) return new(offered.Act, Verbs.UntilDoneMinutes, Recipes.Get(duty.Recipe!).Minutes);
        if (WaitsOut(refused)) return null;
        if (!worked && refused.Missing is MissingResource m)
        {
            if (Weather.IsDarkOut(world, world.Minute)) return null;
            if (Build(Here, [Of(m) with { Counted = m.Count > 0 }]) is { Missing.Count: 0 } fetch && NextLeaf(fetch) is { } leaf) return leaf;
        }
        return Close(duty, worked ? $"built the {Names.Lower(Recipes.Get(duty.Recipe!).Name)}" : refused.Reason);
    }

    /// Away from the site by daylight: the recipe's materials gathered on the way there, a piece counted at its middling weight.
    /// Nothing left to gather, or nothing known to gather it from, is the walk there, where the recipe says what is still short.
    Next? BuildFetch(Duty duty, TileId site)
    {
        if (Weather.IsDarkOut(world, world.Minute)) return null;
        var reqs = Recipes.Get(duty.Recipe!).Materials.Select(m => m.Count > 0
            ? Of(new MissingResource(m.AnyOf, m.Kg)) with { PerKg = r => 2 / (Items.Resources[r].MinPieceKg + Items.Resources[r].MaxPieceKg), Amount = m.Count }
            : Of(new MissingResource(m.AnyOf, m.Kg))).ToList();
        return reqs.Count > 0 && Build(site, reqs) is { Missing.Count: 0 } fetch && fetch.Leaves.Any(l => l.Tile != site) ? NextLeaf(fetch) : null;
    }

    /// At the fire and racks here: what is finished taken off, then raw goods off the pile put on, each the way its result keeps
    /// longest and, of those, the quickest; a way refused, unknown or full, is passed over for the next.
    Next? Process(Duty duty)
    {
        if (Allowed<TakeFinished>() is { } take) return new(take, Stations.HandlingMinutes, Stations.HandlingMinutes);
        var ways = Recipes.All.Where(r => r.Station != null && !Stations.FromSnow(r) && r.Result.Resource != null)
            .OrderBy(r => Items.Resources[r.Result.Resource!.Value].SpoilingRateFactor).ThenBy(r => r.Minutes).ThenBy(r => r.Id).ToList();
        var inputs = ways.Select(Stations.InputOf).Distinct().ToList();
        bool full = false;
        foreach (var input in inputs.Where(i => Items.Have(pack, i) > Items.SliverKg))
            foreach (var r in ways.Where(r => Stations.InputOf(r) == input))
                if (Pick<PutOn>(p => p.Recipe == r.Id) is { } put)
                {
                    if (put.Refused == null) return new(put.Act, Stations.HandlingMinutes, Stations.HandlingMinutes);
                    if (put.Refused.Missing is MissingState { Lack: Lack.StationRoom }) full = true;
                }
        if (full) return Close(duty, "the racks and fire are full");
        foreach (var input in inputs)
            if (Items.Have(pack, input) <= Items.SliverKg && PileHere is { } pile && Items.Have(pile, input) is var kg and > Items.SliverKg
                && Allowed<PickUp>(p => p.Resource == input && p.From == null, p => p with { Kg = Math.Min(kg, RoomKg) }) is { } pick)
                return new(pick, 1, 1);
        return Close(duty, "nothing left to process");
    }

    Next? Do<T>(Duty duty, Func<T, bool> match, int minutes, string unoffered = "nothing to do there") where T : Activity
    {
        if (Pick(match) is not { } offered) return Close(duty, unoffered);
        if (offered.Refused is not { } refused) return new(offered.Act, minutes, minutes);
        return WaitsOut(refused) ? null : Close(duty, refused.Reason);
    }

    /// Dark, a fire out or cold: the day may bring them round, and the rest of the mind may see to them.
    static bool WaitsOut(Refusal refused) => refused.Missing is MissingState { Lack: Lack.Light or Lack.BurningFire or Lack.FireHeatF };

    Next? Close(Duty duty, string reason)
    {
        mind.Duty = duty with { Closed = reason };
        events.Add(new DutyClosed(world.Minute, Id, Here, duty.Kind, reason));
        return null;
    }
}
