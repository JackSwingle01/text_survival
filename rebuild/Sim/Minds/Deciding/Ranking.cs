using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    GoalPriorities? bodyWants;

    /// A stat is seen to only by a plan with a priority, water and food only by one at Need. The march and the asked goal are read here with the body, so their rising stops what it does.
    GoalPriorities BodyWants => bodyWants ??= new(Survival.Priorities.OfBody(Body, agent.Species, mind.FatUsedToKg(Body, agent.Species), world,
        s => mind.Plan is { Priority: > Priority.None } p && p.Goal == Goals.Of(s) && (s is not (Stat.Water or Stat.Food) || p.Priority >= Priority.Need)),
        March: march != null ? MarchPriority() : Priority.None, Asked: mind.AskedGoal, AskedPriority: AskedPriority());

    /// The body's ladder read again once it has chosen: a plan taken holds its stat's hysteresis, as every later read will.
    internal GoalPriorities BodyWantsNow()
    {
        bodyWants = null;
        return BodyWants;
    }

    /// Off its hours it lies down from this share of a waking day owed, until repaid.
    const double OffHoursRestWakingDayPct = 0.2;

    /// Hands keep a fire and the camp's stores off the march, top up a Want of water or rest, dress wounds and wash; out of its
    /// active hours, sleep owed is a Need.
    GoalPriorities Priorities() => BodyWants with
    {
        Stats = BodyWants.Stats with
        {
            Warmth = Hands && !OnTheMarch ? WarmthNow() : BodyWants.Stats.Warmth,
            Water = Hands ? BodyWants.Stats.Water : NoWant(BodyWants.Stats.Water),
            Rest = OffHoursRest(Hands ? BodyWants.Stats.Rest : NoWant(BodyWants.Stats.Rest)),
            Health = Hands ? BodyWants.Stats.Health : Priority.None,
            Dirty = Hands ? BodyWants.Stats.Dirty : Priority.None,
        },
        WaterStore = StoreWanted(Goal.WaterStore, () => Units(WaterStock, CampPile), WaterStock.Amount),
        FoodStore = StoreWanted(Goal.FoodStore, () => Units(FoodStock, CampPile), FoodStock.Amount),
        FuelStore = StoreWanted(Goal.FuelStore, () => FuelStoreHeld(Camp), SpareFireHours),
        Upkeep = Hands && UpkeepWanted() ? Priority.Want : Priority.None,
    };

    static Priority NoWant(Priority p) => p == Priority.Want ? Priority.None : p;

    /// GLOSSARY: Store.
    Priority StoreWanted(Goal store, Func<double> heldUnits, double topUpUnits) =>
        Hands && !OnTheMarch && !NoCampTonight && !Weather.IsDarkOut(world, world.Minute)
        && StockPriority(heldUnits(), topUpUnits, seeingTo: mind.Plan?.Goal == store) == Priority.Want ? Priority.Want : Priority.None;

    /// In hours of fire beyond tonight's, of the site's fuel lit with the pack's tinder.
    double FuelStoreHeld(TileId site) => Math.Max(0, RememberedLeftAt(site) + ForecastAt(site, 0, withPack: false).Hours - (TonightHours() - NightSlackHours));

    Priority OffHoursRest(Priority rest)
    {
        bool resting = mind.Plan is { Priority: > Priority.None } p && p.Goal == Goal.Rest;
        bool owed = Body.SleepDebtMinutes > (resting ? 0 : OffHoursRestWakingDayPct * SleepDebt.WakingDayMinutes(Stats));
        return rest < Priority.Need && owed && !Fauna.ActiveNow(world, agent.Species) ? Priority.Need : rest;
    }

    /// The core and tonight's fire, none with no camp to keep it at; short of tonight, a Need once gathering it takes the light left.
    Priority WarmthNow()
    {
        var site = FireSite;
        double coreF = site == Here ? Body.CoreTempF : CoreAtCampF();
        bool seeingTo = mind.Plan?.Goal == Goal.Warmth, needHeld = seeingTo && mind.Plan!.Priority >= Priority.Need;
        double fireHours = NoCampTonight ? 0 : RememberedLeftAt(site) + ForecastAt(site, 0).Hours, tonightHours = TonightHours() - NightSlackHours;
        int lightLeftMinutes = Weather.MinutesUntilDark(world, world.Minute);
        double gatheringMinutes = fireHours < tonightHours && lightLeftMinutes > 0 && !needHeld && CorePriority(coreF, seeingTo) == Priority.None ? GatheringMinutes(site) : 0;
        return WarmthPriority(coreF, seeingTo, fireHours, tonightHours, lightLeftMinutes, gatheringMinutes, needHeld);
    }

    double GatheringMinutes(TileId site)
    {
        var plan = FirePlan(site, TonightHours());
        if (plan.Impossible == null && plan.Lacking.Count > 0) return double.PositiveInfinity;
        return plan.ForecastMinutes + ToSite(site).MinutesTo(Here, double.PositiveInfinity);
    }

    IReadOnlyDictionary<Resource, double>? CampPile => AtCamp ? (PileHere is { } p ? Items.KgByResource(p) : null) : memory.Place(world, Camp)?.Pile;

    static double Units(Req req, IReadOnlyDictionary<Resource, double>? kg) => kg == null ? 0 : req.AnyOf.Sum(r => kg.GetValueOrDefault(r) * req.PerKg(r));

    internal double StockShort(Req stock) => CampShort(stock) - Units(stock, StockableKg());

    double CampShort(Req stock) => stock.Amount - Units(stock, CampPile);

    /// Hours until the sky is next light enough to see by, through the coming night if it is still day.
    double HoursToDaylight() => (Weather.MinutesUntilDark(world, world.Minute) + TonightMinutes()) / 60.0;

    double TonightHours() => TonightMinutes() / 60.0;

    int TonightMinutes()
    {
        long dusk = world.Minute + Weather.MinutesUntilDark(world, world.Minute);
        return Weather.MinutesUntilDaylight(world, dusk);
    }

    Dictionary<(TileId, double, bool), (FireForecast Forecast, bool Lit)>? forecasts;

    FireForecast ForecastAt(TileId site, double hoursWanted, bool withPack = true) => SiteForecast(site, hoursWanted, withPack).Forecast;

    /// From away, a new pit and the pile as remembered, for the hours the fire remembered there leaves wanting; lit if it outlasts the walk back.
    (FireForecast Forecast, bool Lit) SiteForecast(TileId site, double hoursWanted, bool withPack = true)
    {
        hoursWanted = Math.Max(0, hoursWanted - RememberedLeftAt(site));
        if ((forecasts ??= []).TryGetValue((site, hoursWanted, withPack), out var known)) return known;
        FireState? pit;
        Inventory fuel;
        if (site == Here) (pit, fuel) = (PitHere, PackWith(PileHere, withPack));
        else (pit, fuel) = (null, PackWithRemembered(memory.Place(world, site), withPack));
        bool lit = pit != null ? Fire.IsActive(pit) || pit.HasEmbers : OutlastsTheWalk(site);
        var ask = new FireAsk(pit, PitType.Open, fuel, Starter ?? (lit && pit == null ? Fire.Starters[0] : null), hoursWanted, Reckoned: true);
        // Fuel goes on a fire still lit: the strike's tinder the forecast asks of a new pit is never lacked.
        if (lit && pit == null && FireForecasts.GetValue(mind, _ => new()).Of(ask with { HoursWanted = 1 }).Missing.FirstOrDefault(n => n.Kind == FireNeedKind.Tinder) is { } tinder)
            Items.AddKg(fuel, tinder.AnyOf[0], tinder.Kg);
        // Tinder burns up in minutes and lights the next fire: flames are never fed it.
        if (pit != null && Fire.IsActive(pit)) DropAll(fuel, Fire.IsTinder);
        return forecasts[(site, hoursWanted, withPack)] = (FireForecasts.GetValue(mind, _ => new()).Of(ask), lit);
    }

    ToolType? starter;
    bool starterRead;
    ToolType? Starter
    {
        get
        {
            if (!starterRead) (starter, starterRead) = (Fire.BestStarter(world, agent, pack, pack.Gear) is { } g ? Items.Def(g).Tool : null, true);
            return starter;
        }
    }

    Inventory PackWith(Inventory? pile, bool withPack = true)
    {
        var all = Carried(withPack);
        if (pile != null) Items.AddAll(all, Items.CopyResources(pile));
        return all;
    }

    Inventory Carried(bool withPack)
    {
        var all = Items.CopyResources(pack);
        if (!withPack) DropAll(all, r => !Fire.IsTinder(r));
        return all;
    }

    static void DropAll(Inventory from, Func<Resource, bool> which)
    {
        foreach (var r in Items.KgByResource(from).Keys.Where(which).ToList())
        {
            from.Amounts.Remove(r);
            from.Pieces.Remove(r);
            from.AmountEffects?.Remove(r);
            from.PieceEffects?.Remove(r);
        }
    }

    /// The pack with a pile as remembered, its weights in the pieces they would be fetched in.
    Inventory PackWithRemembered(TileMemory? seen, bool withPack = true)
    {
        var all = Carried(withPack);
        foreach (var (r, kg) in seen?.Pile ?? new SortedDictionary<Resource, double>())
            Items.AddKg(all, r, kg, seen!.PileWet?.GetValueOrDefault(r) is double wet and > 0 ? [new HeldEffect(EffectKind.Wet, wet, false)] : null);
        return all;
    }

    double CoreAtCampF() => AtCamp ? Body.CoreTempF : CoreAfterF(WalkLegs(Here, Camp));

    double CoreAfterF(IEnumerable<(Hold, TileId, int)> legs) => Sim.CoreAfterF(world, Id, legs.ToList());

    /// A leg on each tile it leaves: from here by the routes out, from elsewhere by the routes in to where it goes.
    IEnumerable<(Hold, TileId, int)> WalkLegs(TileId from, TileId to)
    {
        if (from == to) yield break;
        var routes = from == Here ? FromHere() : ToSite(to);
        var end = from == Here ? to : from;
        if (!routes.Reaches(end)) yield break;
        var path = from == Here ? routes.RouteTo(end) : routes.RouteBack(end);
        var at = from;
        foreach (var next in path)
        {
            yield return (Activities.HoldOf<Travel>(), at, Trip.StepMinutes(world, Id, at, next));
            at = next;
        }
    }
}
