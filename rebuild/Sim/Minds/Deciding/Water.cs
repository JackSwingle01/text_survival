using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    /// Water here first; then, with hands, snow melted on a fire at camp or the camp's pile, or, to drink now, a walk to water
    /// it remembers (the planner's choice).
    Pursuit ForWater(Priority priority)
    {
        if ((InHand(Goal.Water) ?? AskHere(Stat.Water, priority)) is { } quick) return quick;
        var fire = Hands ? FirePlan(Camp, MeltFireHours) : null;
        double meltMinutes = fire != null ? MeltTripMinutes(fire) : double.PositiveInfinity;
        var (water, waterMinutes) = priority == Priority.Want ? (null, 0) : WaterSource(priority);
        double pileMinutes = Hands && priority > Priority.Want && !AtCamp && memory.Place(world, Camp)?.Pile?.GetValueOrDefault(Resource.Water) > DustKg
            ? FromHere().MinutesTo(Camp, double.PositiveInfinity) : double.PositiveInfinity;
        double trip = water is TileId to ? Hands ? RoundTripMinutes(to) : waterMinutes : double.PositiveInfinity;
        if (water is TileId w && trip < Math.Min(meltMinutes, pileMinutes)) return WalkTo(w) is { } go ? go with { ForecastMinutes = trip, At = w, Steps = [DrinkStep(w)] } : null;
        if (pileMinutes < meltMinutes) return WalkTo(Camp) is { } back ? back with { ForecastMinutes = pileMinutes, At = Camp } : null;
        if (fire != null && meltMinutes < double.PositiveInfinity) return (Light(MeltFireHours) ?? NextLeaf(fire)) is { } step ? step with { ForecastMinutes = meltMinutes } : NoStep();
        if (DrinkHere() is { } snow) return new Next(snow, DrinkMinutes(snow), DrinkMinutes(snow), Here, Steps: [DrinkStep(Here)]);
        return LookFor("water", priority);
    }

    /// Still water waits for its thirst to reach Nausea.StagnantDrunkFrom, as raw meat waits for eatenRawFrom; an animal drinks it as it comes.
    bool DrinksStillNow => !Hands || PrioritiesNow[Goal.Water] >= Nausea.StagnantDrunkFrom;

    Drink? DrinkHere() => Allowed<Drink>() is { } drink && (DrinksStillNow || Work.DrinkStagnant(world, agent, pack) <= 0) ? drink : null;

    int DrinkMinutes(Drink drink) => Work.DrinkMinutesFor(world, agent, drink);

    static bool Stagnant(Inventory held) => Effects.Severity(Items.AmountEffectsOf(held, Resource.Water), EffectKind.Stagnant) > 0;

    IReadOnlyDictionary<Resource, double> StockableKg() =>
        Items.KgByResource(pack).Where(x => x.Key != Resource.Water || !Stagnant(pack)).ToDictionary(x => x.Key, x => x.Value);

    static PlanStep DrinkStep(TileId at) => new(StepVerb.Drink, at, WorkMinutes: Work.DrinkMinutes);

    double MeltTripMinutes(Tree fire) => fire.Missing.Count > 0 || !SnowAt(Camp) ? double.PositiveInfinity
        : FromHere().MinutesTo(Camp, double.PositiveInfinity) + fire.ForecastMinutes + MeltMinutes();

    /// What is carried goes on the camp pile, the shortfall is fetched (water melted at camp too), and what it carries goes home.
    Pursuit StockCamp(Req stock, Goal goal)
    {
        if (AtCamp && Unload(stock) is { } put) return put;
        Next? home = Units(stock, StockableKg()) > 1e-6 ? Home() : null;
        double shortUnits = StockShort(stock);
        if (shortUnits <= 1e-6 || Weather.IsDarkOut(world, world.Minute)) return home;
        var fire = stock.AnyOf.Contains(Resource.Water) ? FirePlan(Camp, MeltFireHours) : null;
        double meltMinutes = fire != null ? MeltTripMinutes(fire) : double.PositiveInfinity;
        // Water comes away only in the water containers: with none to fill, or Stagnant water in them that would make the fill Stagnant, it is melted at camp.
        double roomKg = stock.AnyOf.Max(r => r == Resource.Water && Stagnant(pack) ? 0 : RoomFor(r));
        bool inContainers = stock.AnyOf.All(Items.InContainers);
        if ((!inContainers || roomKg > DustKg) && GatherSite(stock with { Amount = shortUnits }, goal, Priority.Want, site: Camp) is var (tile, leaf)
            && RoundTripMinutes(tile) + leaf.WorkMinutes is var tripMinutes && tripMinutes < meltMinutes)
        {
            if (Fits(leaf, roomKg))
            {
                var fitted = Fitted(leaf, roomKg);
                return (tile == Here ? Do(fitted) : WalkTo(tile)) is { } s ? s with { ForecastMinutes = tripMinutes, At = tile, Trip = [fitted] } : home;
            }
            if (!AtCamp) return home;
            return MakeRoom(stock.AnyOf.ToHashSet()) is { } room ? room : NoStep();
        }
        if (fire != null && meltMinutes < double.PositiveInfinity)
            return ((AtCamp ? MeltHere() : null) ?? Light(MeltFireHours) ?? NextLeaf(fire)) is { } m ? m with { ForecastMinutes = meltMinutes } : NoStep();
        return home ?? LookFor(stock.Name, Priority.Want);
    }

    double RoundTripMinutes(TileId t) => FromHere().Minutes[t] + ToSite(Camp).MinutesTo(t, FromHere().Minutes[t]);

    Next? Unload(Req stock) => StockableKg().Where(x => x.Value > DustKg && stock.AnyOf.Contains(x.Key))
        .Select(x => Allowed<PutDown>(p => p.Resource == x.Key && p.Into == null)).FirstOrDefault(p => p != null) is { } down ? new(down, 1, 1) : null;

    Next? Home() => GoTo(Camp);

    Next? GoTo(TileId site, StepVerb verb = StepVerb.Go) => Here != site && WalkTo(site) is { } go
        ? go with { At = site, ForecastMinutes = ToSite(site).MinutesTo(Here, double.PositiveInfinity), Steps = [new PlanStep(verb, site)] } : null;

    /// The camp's shortfalls in ladder order (warmth's fuel while warmth or the fuel store wants it, water, food); CampShort leaves out what is carried.
    IEnumerable<(Goal Goal, Req Req, double ShortUnits, double CampShortUnits)> CampShortfalls()
    {
        var carried = Items.KgByResource(pack);
        var fuel = PrioritiesNow[Goal.Warmth] > Priority.None || PrioritiesNow[Goal.FuelStore] > Priority.None ? ForecastAt(Camp, HoursWanted(Priority.Want)).Missing : [];
        foreach (var need in fuel.Where(n => n.Kind != FireNeedKind.Starter))
        {
            var req = NeedReq(need, need.Kg, 0);
            yield return (Goal.Warmth, req, need.Kg, need.Kg + Units(req, carried));
        }
        yield return (Goal.Water, WaterStock, StockShort(WaterStock), CampShort(WaterStock));
        yield return (Goal.Food, FoodStock, StockShort(FoodStock), CampShort(FoodStock));
    }

    /// Walking home with nothing at Need: the room left filled from the pile underfoot, the camp's shortfalls in ladder
    /// order; something carried goes down only for what ranks a whole rung above it (strike makings and the trip kit never), so nothing swaps back.
    Next? TopUp()
    {
        if (PileHere is not { } pile) return null;
        var shortfalls = CampShortfalls().ToList();
        int RungOf(Resource r) => shortfalls.Where(x => x.CampShortUnits > 1e-6 && x.Req.AnyOf.Contains(r)).Select(x => Array.IndexOf(Survival.Priorities.Ladder, x.Goal.Kind)).DefaultIfEmpty(int.MaxValue).Min();
        foreach (var (goal, req, shortUnits, _) in shortfalls.Where(x => x.ShortUnits > 1e-6))
            foreach (var r in req.AnyOf.Where(r => Items.Have(pile, r) > DustKg).OrderByDescending(req.PerKg).ThenBy(r => r))
            {
                double kg = Math.Min(Items.Have(pile, r), shortUnits / req.PerKg(r));
                if (Items.InContainers(r) && MixesStagnant(pile))
                {
                    if (PourStagnantFor(pile) is { } pour) return pour;
                    continue;
                }
                if (Pick<PickUp>(p => p.Resource == r && p.From == null, p => p with { Kg = kg }) is not var (take, refused)) continue;
                if (refused == null && RoomFor(r) > DustKg) return new(take, 1, 1);
                if ((refused != null && refused.Missing is not MissingState { Lack: Lack.PackRoomKg }) || Items.InContainers(r)) continue;
                int rung = Array.IndexOf(Survival.Priorities.Ladder, goal.Kind);
                var lower = StockableKg().Where(x => SpareKg(x.Key) > DustKg && !Fire.IsStrikeMaking(x.Key) && RungOf(x.Key) > rung)
                    .OrderByDescending(x => RungOf(x.Key)).ThenByDescending(x => x.Value).ThenBy(x => x.Key).Select(x => x.Key).Cast<Resource?>().FirstOrDefault();
                if (lower is not Resource down) continue;
                double spareKg = SpareKg(down), freeKg = Math.Min(spareKg, kg - RoomKg);
                if (freeKg <= 0 || Items.WouldMoveKg(pack, down, freeKg) <= 0) freeKg = spareKg;
                if (Allowed<PutDown>(p => p.Resource == down && p.Into == null, p => p with { Kg = freeKg }) is { } put) return new(put, 1, 1);
            }
        return null;
    }

    /// Water as remembered (Work.WaterAt): snow too where it drinks where water lies; hands melt it at camp. The planner's choice.
    (TileId? At, double Minutes) WaterSource(Priority priority)
    {
        Source? At(TileId t) => !Runner.Failed(StepVerb.Drink, t, 0) && Work.WaterAt(View, t, Body) is { } s
            && (WhereItLies || s.KcalPerUnit == 0) && (DrinksStillNow || s.KcalPerUnit > 0 || !Work.StillWaterAt(map, t)) ? s : null;
        bool Passes(TileId t) => Survives(t, Work.DrinkMinutes, Activities.HoldOf<Drink>(), Camp);
        if (Sim.LivesTheFullBody(Kind)) ToSite(Camp);
        var ask = Ask(Goal.Water, priority, (WaterAgainPct - Body.HydrationPct) * Survival.Body.MaxHydrationMlOf(Body));
        var plan = Planner.Choose(world, Id, View, ask, At, routeAway: CanMove, accept: Passes);
        return plan.At is TileId t && t != Here ? (t, plan.Minutes) : (null, 0);
    }

    /// For a plan away from water: its time limit's water, at least a draught, from camp or a fire already burning.
    Next? WaterForTrip()
    {
        if (mind.Plan is not { } plan || plan.Goal.Kind == GoalKind.Water || plan.Goal.Store == StoreKind.Water || mind.Steps.Skip(1).FirstOrDefault() is { } to && memory.Place(world, to.At)?.Water == true) return null;
        double shortL = TripWaterL(plan) - (Stagnant(pack) ? 0 : Items.Have(pack, Resource.Water));
        if (shortL <= DustKg) return null;
        if (PileHere is { } s && Items.Have(s, Resource.Water) > DustKg) return Take(Resource.Water, Math.Min(shortL, Items.Have(s, Resource.Water)), []);
        if (StationHere is { } st && TakeWater(st) is { } take) return take;
        return BurningHere && PrioritiesNow.Worst < Priority.Critical ? MeltHere() : null;
    }

    double TripWaterL(Plan plan) => Math.Min(KitWaterL, Math.Max(Work.MaxDrinkLiters, Survival.Body.WaterLossMlPerMinute(Body, sleeping: false) * plan.TimeLimitMinutes / 1000));

    /// Its minutes, and the kcal its walk burns paid at what it earns (EarnKcalPerMinute); away from its company dearer by its
    /// cohesion: those it travels with, its kin on the march, else its kind's company. Build FromHere and ToSite(Camp) first:
    /// a route search inside the planner's callbacks would take a fresh scratch.
    Asking Ask(Goal goal, Priority priority, double amount)
    {
        if (march == null && Travelling.Companions(world, agent).Count > 0)
            return new(goal, priority, Math.Max(1, amount), EarnKcalPerMinute, Travelling.Cohesion, CompanyAt: t => Company.CompanyAt(world, agent, t));
        if (march != null)
        {
            var kin = CompanyNear();
            return new(goal, priority, Math.Max(1, amount), EarnKcalPerMinute, Cohesion: kin.Count > 0 ? Travelling.Cohesion : 0,
                CompanyAt: t => kin.Count == 0 || kin.Exists(k => MapGen.Manhattan(k.Tile, t) <= 1));
        }
        return new(goal, priority, Math.Max(1, amount), EarnKcalPerMinute, Stats.Cohesion, t => Company.CompanyAt(world, agent, t));
    }

    /// A grazer earns what it grazes, a mouth no more than it burns; hands bring food home by the kilo, so it is not weighed.
    double EarnKcalPerMinute => Stats.GrazeKcalPerMinute > 0 ? Stats.GrazeKcalPerMinute
        : WhereItLies ? Fauna.BurnKcalPerMinute(Body) : double.PositiveInfinity;
}
