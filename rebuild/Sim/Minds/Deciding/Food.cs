using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    /// Hunger at which a grazer starts grazing with nothing due, and down to which it goes on once begun.
    const double StartsEatingHunger = 0.5, StopsEatingHunger = 0.2;

    /// At Want, hands eat a meal at camp when the body has room for one, else stock the camp: food gathered away is brought
    /// home; a grazer grazes above its hunger line. At Need, food to hand, else where it lies, a trip for what its raw food
    /// falls short of a meal, or that raw food taken to a fire; a mouth that finds none waits on, living on its state.
    Pursuit ForFood(Priority priority)
    {
        if (priority == Priority.Want)
        {
            if (Hands) return AtCamp && MealRoomKcal() >= Verbs.MealKcal && EatToHand() is { } meal ? meal : StockCamp(FoodStock, Stat.Food);
            bool eating = mind.Plan?.Stat == Stat.Food;
            return WhereItLies && Fauna.Grazes(agent.Species).Count > 0 && Fauna.Hunger(agent) > (eating ? StopsEatingHunger : StartsEatingHunger)
                ? FromWhereItLies(priority) : default;
        }
        if (WhereItLies) return FromWhereItLies(priority) ?? WaitOn();
        if (EatToHand() is { } eat) return eat;
        double forTheFireKcal = ForTheFireKcal(), shortKcal = MealKcal() - forTheFireKcal;
        if (shortKcal > 1e-6 && GatherSite(MealReq(shortKcal), Stat.Food, priority) is var (tile, leaf))
        {
            var step = tile == Here ? Do(leaf) : WalkTo(tile);
            double trip = FromHere().Minutes[tile] + (ToSite(Camp).Reaches(tile) ? ToSite(Camp).Minutes[tile] : 0) + leaf.WorkMinutes + CookMinutes(leaf);
            return step is { } s ? s with { ForecastMinutes = trip, At = tile, Trip = [leaf] } : NoStep();
        }
        if (forTheFireKcal > 1e-6 && ToCook(priority, forTheFireKcal) is { } cook) return cook;
        return LookFor("food", priority);
    }

    Req MealReq(double kcal) => FoodReq(kcal) with { PerKg = r => EatsRawNow(r) ? Items.Resources[r].KcalPerKg : KcalCookedPerKg(r), Cooks = true };

    /// Raw food an eater who cooks leaves for the fire below its eatenRawFrom; anyone else eats it as it comes.
    bool EatsRawNow(Resource r) => !Hands || Items.Resources[r].EatenRawFrom is not Priority from || PrioritiesNow[Stat.Food] >= from;

    double ForTheFireKcal() => Items.KgByResource(pack).Where(x => x.Value > DustKg && Cookable(x.Key) && !EatsRawNow(x.Key)).Sum(x => x.Value * KcalCookedPerKg(x.Key));

    /// Where its raw food is cooked, the planner's choice: a fire it remembers burning, the camp's, or one struck here, the strikes as setting up.
    Next? ToCook(Priority priority, double kcal)
    {
        var cook = Items.KgByResource(pack).Keys.Where(r => Cookable(r) && !EatsRawNow(r)).Select(r => CookFor(r)!).MaxBy(c => c.Minutes)!;
        double hours = cook.Minutes / 60.0, perMinute = kcal / cook.Minutes;
        var here = FromHere();
        ToSite(Camp);
        var fireHere = LitHere ? Tend(hours) : Strike(hours);
        Source? SetUp(FireForecast f) => f.Missing.Count == 0 ? new Source(perMinute, SetupMinutes: (int)Math.Ceiling(1 / Math.Max(LeastStrikePct, f.StrikePct))) : null;
        Source? hereSource = fireHere == null ? null : LitHere ? new Source(perMinute, SetupMinutes: 1) : SetUp(ForecastAt(Here, hours));
        Source? FireAt(TileId t)
        {
            if (t == Here) return hereSource;
            if (here.Reaches(t) && RememberedLitHours(t) * 60 >= here.Minutes[t] + cook.Minutes) return new Source(perMinute);
            return t == Camp && SiteForecast(Camp, hours).Forecast is { Strike: not null } camp ? SetUp(camp) : null;
        }
        var pick = Planner.Choose(world, Id, View, Ask(Stat.Food, priority, kcal), FireAt, routeAway: CanMove,
            accept: t => Survives(t, cook.Minutes, Activities.HoldOf<Wait>(), Camp));
        if (pick.At is not TileId at) return null;
        if (at == Here) return fireHere;
        return new Next(WaitHere, 1, pick.Minutes + cook.Minutes, at, Steps: [new PlanStep(StepVerb.Go, at)], Route: pick.Route, RouteMinutes: pick.Minutes);
    }

    /// The leaf that pays its units fastest over its work, on each tile: the planner's choice.
    (TileId Tile, Leaf Leaf)? GatherSite(Req req, Stat stat, Priority priority, TileId? site = null)
    {
        var here = FromHere();
        ToSite(Camp);
        var leaves = new Dictionary<TileId, Leaf?>();
        Leaf? LeafAt(TileId t)
        {
            if (leaves.TryGetValue(t, out var known)) return known;
            Leaf? found = null;
            if (here.Reaches(t))
            {
                foreach (var leaf in Offers(t, req, req.Amount, here.Minutes[t], site))
                    if (found == null || Rate(leaf) > Rate(found)) found = leaf;
                if (Hunt(t, req, (int)here.Minutes[t]) is { } hunt && (found == null || Rate(hunt) > Rate(found))) found = hunt;
            }
            return leaves[t] = found;
        }
        static double Rate(Leaf l) => l.Units / Math.Max(1, l.WorkMinutes);
        bool Passes(TileId t) => Survives(t, LeafAt(t)!.WorkMinutes, HoldFor(LeafAt(t)!), Camp);
        var plan = Planner.Choose(world, Id, View, Ask(stat, priority, req.Amount),
            t => LeafAt(t) is { } l ? new Source(Rate(l), SetupMinutes: req.Cooks && RawOf(l) is Resource raw && !EatsRawNow(raw) ? (int)Math.Ceiling(CookMinutes(l)) : 0) : null,
            accept: Passes);
        return plan.At is TileId at ? (at, LeafAt(at)!) : null;
    }

    /// Not in Build: a stint brings one catch at most. Away, the stock as it is, as nothing yet remembers ground hunted out.
    Leaf? Hunt(TileId t, Req req, int startIn)
    {
        if (!req.AnyOf.Contains(Resource.RawMeat) || !Butchers || !(hunts ??= Able(SmallGame.HuntNeeds)) || Failed(Via.Hunt, t, 0)) return null;
        var f = t == Here ? SmallGame.HuntForecast(world, agent, MaxStintMinutes)
            : SmallGame.HuntForecastAt(world, agent, t, MaxStintMinutes, startIn);
        if (f.Kcal <= 1e-6) return null;
        double units = Math.Min(req.Amount, f.Kcal / Items.Resources[Resource.RawMeat].KcalPerKg * req.PerKg(Resource.RawMeat));
        return new Leaf(Via.Hunt, t, 0, req, units, units / req.PerKg(Resource.RawMeat), MaxStintMinutes + (int)Math.Ceiling(f.ButcherMinutes), LightestPieceKg(Resource.RawMeat));
    }

    double MealKcal() => Math.Max(Verbs.MealKcal, MealRoomKcal());

    double MealRoomKcal() => Survival.Body.CaloriesCapacityKcal(Body) - Body.CaloriesKcal
        + Math.Clamp((mind.TargetFatKg - Body.FatKg) * Survival.Body.KcalPerKgFat, 0, Survival.Body.MaxCaloriesKcal);

    /// Raw food goes on a fire here that will finish it; while it cooks it eats what else it has, then waits. Raw is eaten only with nothing cooking.
    Next? EatToHand()
    {
        if (Nausea.TooSickToEat(Body)) return WaitFor(world.Minute + Nausea.MinutesUntilCanEat(Body));
        if (FireIdHere is FireId id && StationHere is { } st)
        {
            if (Items.KgByResource(st.Ready).Any(x => FoodResources.Contains(x.Key)) && TakeFinished() is { } take) return take;
            if (BurningHere)
                foreach (var r in CookRecipes.Where(r => Items.Count(pack, Stations.InputOf(r)) > 0 && Stations.FinishMinute(world, id, r, 0, Stations.WorkFactorIfPut(pack, r)) != null))
                {
                    if (PutOnFire(r) is not var (put, refused)) continue;
                    if (refused == null) return AtTheFire(put);
                    if (IsFull(refused) && PrioritiesNow[Stat.Water] < Priority.Need && MeltSet(st) && StopWork(MeltRecipe) is { } stop) return stop;
                }
        }
        if (ReadyFood(pack, raw: _ => false) is Resource food) return Eat(food);
        if (PileHere is { } s && ReadyFood(s, raw: _ => BurningHere) is Resource piled)
            return Take(piled, Math.Min(Items.Have(s, piled), MealKcal() / KcalCookedPerKg(piled)), []);
        if (FireIdHere is FireId pit && StationHere is { } here && here.Working.Where(t => CookRecipes.Any(r => r.Id == t.Recipe)).ToList() is { Count: > 0 } cooking)
        {
            if (WaitFor(EarliestFinish(pit, cooking)) is { } wait) return wait;
            double cookHours = CookRecipes.First(r => r.Id == cooking[0].Recipe).Minutes / 60.0;
            if ((Tend(cookHours) ?? (AtCamp ? NextLeaf(FirePlan(Camp, cookHours), toSite: false) : null)) is { } fire) return fire;
            if (Allowed<TakeBack>(t => t.Input == cooking[0].Input && t.Kg == cooking[0].InputKg && t.Rack == null) is { } back) return AtTheFire(back);
        }
        return ReadyFood(pack, raw: EatsRawNow) is Resource rawFood ? Eat(rawFood) : null;
    }

    Next? Eat(Resource food)
    {
        if (Offer<Eat>(e => e.Food == food && e.From == null)?.Activity is not Eat offered) return null;
        var eat = offered with { Kg = Math.Min(Items.Have(pack, food), MealKcal() / Items.Resources[food].KcalPerKg) };
        int minutes = Work.EatMinutesFor(pack, eat);
        return new(eat, minutes, minutes);
    }

    const int WaitStepMinutes = 45;

    /// Nothing to eat nor roam to: a wait in force for a while, so it is not weighed again each minute.
    Next WaitOn() => Idle() with { ForecastMinutes = WaitStepMinutes, Steps = [new PlanStep(StepVerb.Wait, Here, WorkMinutes: WaitStepMinutes)] };

    /// Its kin's food trip beside it joined; a herd's follower eats here or leaves the weighing to its lead; else the
    /// planner's choice of where food lies, or a roam for a meat-eater nothing it senses keeps.
    Next? FromWhereItLies(Priority priority)
    {
        var hunting = Combat.Hunts(agent.Species) ? Fauna.Hunting(world, agent) with { Together = PackReady(priority) } : default;
        Source? FoodAt(TileId t, bool smallGame = true) => Fauna.FoodAt(world, agent, mind, t, hunting, smallGame && priority >= Priority.Need,
            failed: k => Runner.Failed(StepVerb.Eat, t, (int)k));
        if (Stats.Cohesion > 0 && PackmatesTrip() is TileId joining && Planner.Toward(world, Id, View, Stat.Food, priority, joining) is { } join)
            return EatStep(join with { PerMinute = FoodAt(joining)?.PerMinute ?? 0 }, hunting);
        var lead = only;
        if (priority < Priority.Critical && Fauna.IsPrey(agent.Species) && Stats.Cohesion > 0 && lead == null && Led()) lead = Here;
        double best = Math.Max(Math.Max(Stats.GrazeKcalPerMinute, Fauna.IsPrey(agent.Species) ? 0 : Fauna.FeedKcalPerMinute), Fauna.RichestBiteKcal(agent.Species));
        var ask = Ask(Stat.Food, priority, Fauna.RoomKcal(agent)) with { BestPerMinute = best };
        bool routeAway = CanMove && (Stats.GrazeKcalPerMinute > 0 || Fauna.FoodKnown(memory).Any());
        var pick = Planner.Choose(world, Id, View, ask, t => FoodAt(t), routeAway, lead);
        if ((pick.At == null || pick.PerMinute < Fauna.BurnKcalPerMinute(Body)) && CanMove && Roams && hunting.Together)
            pick = Roam(priority) ?? pick;
        return EatStep(pick, hunting);
    }

    /// The pick as a step: eating there for the minutes it takes to fill, or a walk where it pays nothing there.
    Next? EatStep(Pick pick, Fauna.HuntingParty hunting)
    {
        if (pick.At is not TileId at) return null;
        PlanStep step;
        if (pick.PerMinute <= 0) step = new PlanStep(StepVerb.Go, at);
        else
        {
            var kind = Fauna.BestFoodAt(world, agent, mind, at, hunting, failed: k => Runner.Failed(StepVerb.Eat, at, (int)k)).Kind;
            int work = (int)Math.Min(int.MaxValue / 4, Math.Max(1, Fauna.RoomKcal(agent)) / pick.PerMinute);
            step = new PlanStep(StepVerb.Eat, at, Index: (int)kind, WorkMinutes: work, PerMinute: pick.PerMinute);
        }
        return new(WaitHere, 1, pick.Minutes + step.WorkMinutes, at, Steps: [step], Route: pick.Route, RouteMinutes: pick.Minutes);
    }

    /// At its source: the hunt if the quarry here pays best, else feeding if it fills it soonest, else grazing or small game.
    Next? Meal()
    {
        double graze = Fauna.GrazeHere(world, agent)?.PerMinute ?? 0, meat = Fauna.MeatAt(world, agent, mind, Here), small = Fauna.SmallGameHere(world, agent);
        var store = Fauna.StoreAt(world, agent, mind, Here);
        if ((Combat.Hunts(agent.Species) ? Fauna.HuntAt(world, agent, mind, Here, Fauna.Hunting(world, agent)) : 0) is var hunt
            && hunt > Math.Max(Math.Max(graze, small), Math.Max(meat, store?.KcalPerMinute ?? 0)))
            return Fauna.QuarryHere(world, agent) is Agent prey && !Fauna.SideFoughtThisMinute(world, agent) && HuntOf(prey.Id) is { } hunting ? hunting : null;
        double feed = Math.Min(Fauna.FillMinutes(agent, meat), store is { } s ? Fauna.FillMinutes(agent, s.KcalPerMinute, s.BreakInLeft) : double.PositiveInfinity);
        if (feed < Fauna.FillMinutes(agent, Math.Max(graze, small))) return FeedHere();
        if (small > graze) return Allowed<HuntSmallGame>() is { } catching ? new(catching, StintMinutes, StintMinutes) : null;
        return EatAt(LocationFeatureKind.Pool, _ => true);
    }

    /// Going on with a meal, it asks only whether it may still; else the first thing of the kind offered it here, or of any kind with none given.
    Next? EatAt(LocationFeatureKind? kind, Func<Eat, bool> which)
    {
        if (mind.Choice is Eat { From: { } at } last && at.Tile == Here && (kind == null || at.Kind == kind) && which(last) && Sim.Refusal(world, last) == null)
            return Eating(last);
        foreach (var f in Offered.LocationFeatures)
            if ((kind == null || f.LocationFeature.Kind == kind) && f.Menu.Pick(a => a is Eat e && which(e)) is { Refused: null } v) return Eating(v.Activity);
        return null;
    }

    /// Eaten until it is full at what this tile pays now, a stint at most: what thins or fills it is weighed again then.
    Next Eating(Activity eat)
    {
        int minutes = (int)Math.Clamp(Math.Ceiling(Fauna.FillMinutes(agent, Fauna.FoodAt(world, agent, mind, Here)?.PerMinute ?? 0)), 1, StintMinutes);
        return new(eat, minutes, minutes);
    }

    /// A herd is offered as one: the hunt goes at its side whichever of it is named.
    Next? HuntOf(AgentId prey)
    {
        foreach (var f in Offered.LocationFeatures)
            if (f.LocationFeature.Kind == LocationFeatureKind.Agent
                && f.Menu.Pick(a => a is Hunt h && (h.Prey == prey || Combat.Side(world, world.Agent(prey)).Exists(s => s.Id == h.Prey))) is { Refused: null } v)
                return new(v.Activity, 1, 1);
        return null;
    }

    /// A kill no predator holds, else a body, else the store Fauna.StoreAt picks.
    Next? FeedHere(bool stores = true)
    {
        if (!Fauna.HeldKill(world, agent) && Fauna.CanFeed(world, agent)
            && (EatAt(null, e => e.From is { Kind: LocationFeatureKind.Carcass }) ?? EatAt(LocationFeatureKind.Body, _ => true)) is { } meat)
            return meat;
        if (!stores || Fauna.StoreAt(world, agent, mind, Here) is not { } store) return null;
        foreach (var f in Offered.LocationFeatures)
            if (f.LocationFeature.Kind is LocationFeatureKind.Cache ? store.Cache?.Value == f.LocationFeature.Index : store.Cache == null)
                if (f.Menu.Pick(a => a is Eat { From.Kind: LocationFeatureKind.Pile or LocationFeatureKind.Fire or LocationFeatureKind.Rack or LocationFeatureKind.Cache }) is { Refused: null } bite)
                    return new(bite.Activity, 1, 1);
        return null;
    }

    /// A meat-eater that hunts and grazes nothing roams when nothing it senses would keep it.
    bool Roams => Combat.Hunts(agent.Species) && Stats.GrazeKcalPerMinute <= 0;

    static int RoamTiles(Species s) => Math.Max(1, (int)(Sight.OpenGroundTiles * SpeciesTable.Of(s).PerceptionFactor));

    /// A pack sets out for food as one: every one beside it wants food and sees to nothing else, none is on its way to it; starving, it goes.
    bool PackReady(Priority priority)
    {
        if (priority == Priority.Critical || !Fauna.ShunsStrangers(agent.Species)) return true;
        foreach (var k in KinBeside())
            if (!Fauna.FoodDue(k) || k.Mind.Plan is { Stat: not Stat.Food }) return false;
        return !KinComing();
    }

    /// Its kin standing on its tile or the 8 around it, in id order: a pack spread over a few tiles is together.
    List<Agent> KinBeside()
    {
        var kin = new List<Agent>();
        foreach (var k in Nearby.Within(world, Here, 2))
            if (Company.IsKin(agent, k) && MapGen.Chebyshev(k.Tile, Here) <= 1 && !Sim.Held(world, k.Id)) kin.Add(k);
        return kin;
    }

    bool KinComing()
    {
        foreach (var k in Nearby.Within(world, Here, RoamTiles(agent.Species)))
            if (Company.KeepsWith(agent, k) && k.Tile != Here && Company.Destination(k) == Here) return true;
        return false;
    }

    /// Where a packmate beside it is making for on a food plan, the first in id order.
    TileId? PackmatesTrip()
    {
        foreach (var k in KinBeside())
            if (k.Mind.Plan is { Stat: Stat.Food } && Company.Destination(k) is TileId at && at != Here) return at;
        return null;
    }

    /// A roam: where a packmate beside it goes, else beside what a scavenger shadows, else an open tile. A scavenger
    /// already beside what it shadows waits.
    Pick? Roam(Priority priority)
    {
        TileId? target = PackmatesTrip();
        // The first of its pack beside it in id order leads a roam; the rest follow it rather than pick their own.
        if (target == null && Fauna.ShunsStrangers(agent.Species) && KinBeside().Exists(k => k.Id.CompareTo(Id) < 0)) return null;
        if (target == null && Fauna.BehaviorOf(agent.Species) == SpeciesBehavior.Scavenger && Fauna.Shadowed(world, agent) is TileId shadowed)
        {
            if (Fauna.BesideShadowed(world, agent, shadowed) is not { } beside) return null;
            target = Fauna.Nearest(Here, beside);
        }
        if (target == null)
        {
            var rng = world.Rng("animal", Id);
            int r = RoamTiles(agent.Species);
            for (int i = 0; i < 8 && target == null; i++)
            {
                int dx = rng.NextInt(2 * r + 1) - r, dy = (r - Math.Abs(dx)) * (rng.NextInt(2) == 0 ? 1 : -1);
                var t = new TileId(Here.X + dx, Here.Y + dy);
                if (map.InBounds(t) && map.TerrainAt(t).IsPassable() && map.CaveAt(t) == Cave.None && !View.Threat(t)) target = t;
            }
        }
        return target is TileId to ? Planner.Toward(world, Id, View, Stat.Food, priority, to) : null;
    }

    /// The wolf of a big hungry pack with the highest id on its side leaves it when its kill chance alone for the whole
    /// kill, cut by its cohesion, beats its pack's for its share; it and they are strangers from then on. A pair stays a pack.
    void Disperse()
    {
        if (!Fauna.ShunsStrangers(agent.Species) || !Combat.Hunts(agent.Species)) return;
        double roomKcal = Math.Max(1, Fauna.RoomKcal(agent, Body));
        var side = Combat.Side(world, agent);
        if (side.Count < 3 || side.MaxBy(a => a.Id)!.Id != Id || !side.TrueForAll(Fauna.FoodDue)) return;
        int pack = Math.Min(Fauna.MaxHunters, side.Count);
        foreach (var (_, s) in memory.Sightings)
        {
            if (!Fauna.IsQuarrySighting(s)) continue;
            double meat = Carcasses.MeatKcalOf(s.Species);
            double with = Fauna.GatedKillChance(agent, pack, s.Species, s.Count) * Math.Min(1, meat / (pack * roomKcal));
            double alone = Fauna.GatedKillChance(agent, 1, s.Species, s.Count) * Math.Min(1, meat / roomKcal) / (1 + Stats.Cohesion);
            if (alone <= with) continue;
            Opinion.Part(world, Id, side.Skip(1).Select(a => a.Id));
            return;
        }
    }

    /// A herd's follower: kin on its tile, lower in id order, already seeing to food.
    bool Led()
    {
        foreach (var k in Nearby.At(world, Here))
            if (k.Id.CompareTo(Id) < 0 && k.Mind.Plan is { Stat: Stat.Food } && Company.IsKin(agent, k)) return true;
        return false;
    }

    /// Food sensed off its tile that pays more than its plan: a carcass its holders have left, a herd come near, while it takes small game.
    bool BetterSensed(double perMinute)
    {
        foreach (var tile in Fauna.FoodKnown(memory))
            if (tile != Here && (Fauna.FoodAt(world, agent, mind, tile)?.PerMinute ?? 0) > perMinute * Planner.StayFactor) return true;
        return false;
    }

    /// Grazing, a tile beside it pays more than its own by StayFactor, its herd counted; a herd's follower leaves the weighing to its lead.
    bool BetterGroundBeside()
    {
        if (Fauna.Grazes(agent.Species).Count == 0 || Fauna.IsPrey(agent.Species) && Led()) return false;
        double stay = (Fauna.FoodAt(world, agent, mind, Here)?.PerMinute ?? 0) * Planner.StayFactor;
        foreach (var n in MapGen.Neighbors(Here))
            if (map.InBounds(n) && (Fauna.FoodAt(world, agent, mind, n)?.PerMinute ?? 0) > stay) return true;
        return false;
    }

    Resource? ReadyFood(Inventory inv, Func<Resource, bool> raw) => Items.KgByResource(inv).Where(x => x.Value > DustKg && FoodResources.Contains(x.Key) && (!Cookable(x.Key) || raw(x.Key)))
        .Select(x => x.Key).OrderByDescending(r => Items.Resources[r].KcalPerKg).ThenBy(r => r).Cast<Resource?>().FirstOrDefault();
}
