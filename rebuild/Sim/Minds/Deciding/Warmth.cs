using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    Pursuit ForWarmth(Priority priority)
    {
        if (priority == Priority.Want && CampToMake() is { } make) return make;
        var plan = FirePlan(FireSite, HoursWanted(priority));
        var step = AtFire(plan, priority) ?? NextLeaf(plan, end: StepVerb.Fire);
        if (step == null && priority >= Priority.Need && plan.Impossible is { } impossible) return Pursuit.Cannot($"a fire, without {impossible}");
        step ??= plan.Missing.Count > 0 ? Explore() : null;
        if (step is { } s) return s with { ForecastMinutes = plan.ForecastMinutes };
        return plan.Missing.Count > 0 ? Pursuit.Lacking($"{string.Join(", ", plan.Missing)}, with nowhere to look") : NoStep();
    }

    TileId? fireSite;

    /// The warmth plan's Fire step. Making the plan: camp, or here when the body cannot make it back warm (Critical, no
    /// way there, the walk's core forecast at or below ColdLineF). A fire lit here never makes this camp. A body whose warmth is not lived has its camp (a den) for one.
    TileId FireSite => fireSite ??= !Sim.LivesTheFullBody(Kind) ? Camp : mind.Plan?.Goal == Goal.Warmth && mind.Steps.LastOrDefault(s => s.Verb == StepVerb.Fire) is { } fire ? fire.At
        : !AtCamp && (CorePriority(Body.CoreTempF, false) == Priority.Critical || !ToSite(Camp).Reaches(Here) || CoreAtCampF() <= ColdLineF) ? Here : Camp;

    bool AtFireSite => Here == FireSite;

    double HoursWanted(Priority priority) => TonightHours() + (priority == Priority.Want ? SpareFireHours : 0);

    /// The all of a fire: what the fire forecast names missing (tinder for StrikesPerFire strikes), and a refused strike's lack.
    Tree FirePlan(TileId site, double hoursWanted)
    {
        // A site it cannot walk to has no fire for it: a lame body makes its fire where it lies.
        if (!ToSite(site).Reaches(Here)) return Impossible(site, "a way to the site");
        var (forecast, lit) = SiteForecast(site, hoursWanted);
        // A fire burning while it fetches by night: an hour out must bring more than an hour of fire.
        double shortHours = Math.Max(hoursWanted - RememberedLeftAt(site) - forecast.Hours, 1.0 / 60);
        bool burnsMeanwhile = lit && Weather.IsDarkOut(world, world.Minute);
        var reqs = new List<Req>();
        double shavingMinutes = 0;
        foreach (var need in forecast.Missing)
            switch (need.Kind)
            {
                case FireNeedKind.Starter or FireNeedKind.Tinder when lit: break;
                case FireNeedKind.Starter: return Impossible(site, "a fire starter");
                case FireNeedKind.Tinder when ShavesAt(site, need):
                    shavingMinutes = ShavingFor(need)!.Minutes;
                    break;
                case FireNeedKind.Tinder:
                    double odds = Math.Max(LeastStrikePct, Starter is ToolType tool ? Fire.StartOdds(world, agent, tool, Fire.TinderToStrike(pack)).TotalPct : 0);
                    reqs.Add(NeedReq(need, need.Kg * Math.Clamp(StrikesPerFire / odds, MinStrikes, MaxStrikes), 0));
                    break;
                default:
                    reqs.Add(NeedReq(need, need.Kg, burnsMeanwhile ? need.Kg / shortHours : 0));
                    break;
            }
        if (!lit && forecast.Strike != null && Here == site && StrikeHere(forecast) is { Refused: { } refused })
        {
            bool onPile = PileHere is { } pile && Items.Have(pile, forecast.Strike.Tinder) > DustKg;
            if (!(refused.Missing is MissingResource || onPile && TinderTooWet(refused))) return Impossible(site, "a strike it may make");
            if (!onPile && refused.Missing is MissingResource m) reqs.Add(Of(m));
        }
        if (!lit && forecast.Strike == null && forecast.Missing.Count == 0) return Impossible(site, "room to strike a fire");
        var plan = Build(site, reqs);
        plan.ForecastMinutes += shavingMinutes;
        return plan;
    }

    (StartFire Act, Refusal? Refused)? StrikeHere(FireForecast forecast) =>
        Starter is ToolType tool && forecast.Strike is { } s ? Pick<StartFire>(f => f.Tool == tool, f => Fire.StrikeFromPack(f, pack, s)) : null;

    /// The camp of the person it thinks best of (above LeadersCampOpinion) with a lower id than its own (the player's is lowest), kept as its own: a chain of them ends.
    TileId? LeadersCamp()
    {
        if (!Hands || mind.LearnedOpinions is not { } learned) return null;
        var best = learned.Keys.Where(k => k.CompareTo(Id) < 0).Select(world.Agents.GetValueOrDefault).OfType<Agent>().Where(a => Fauna.HasHands(a) && Sim.IsAlive(a))
            .Select(a => (Who: a, Opinion: Opinion.Of(agent, a))).Where(x => x.Opinion > LeadersCampOpinion)
            .OrderByDescending(x => x.Opinion).ThenBy(x => x.Who.Id).FirstOrDefault();
        return best.Who is { } kept ? Memories.CampOf(world, kept) : null;
    }

    Next? CampToMake() => NoCampTonight && Allowed<Make>(m => MakesIt(m, Recipes.MakeCamp.Id)) is { } make
        ? new(make, Verbs.UntilDoneMinutes, Recipes.MakeCamp.Minutes) : null;

    /// Tonight's warmth plan makes camp here first with no camp, or its camp out of reach before a cold night: no way home by day,
    /// or the walk home ends after dark with its core at or below ColdLineF. Not with a kept camp, a march or an asked goal.
    bool NoCampTonight => Hands && march == null && mind.AskedGoal == null && (mind.Camp == null || CampOutOfReachTonight());

    bool CampOutOfReachTonight()
    {
        if (AtCamp || LeadersCamp() != null) return false;
        int lightLeftMinutes = Weather.MinutesUntilDark(world, world.Minute);
        return lightLeftMinutes > 0 && (!ToSite(Camp).Reaches(Here) || ToSite(Camp).MinutesTo(Here, double.PositiveInfinity) > lightLeftMinutes && CoreAtCampF() <= ColdLineF);
    }

    Next? AtFire(Tree plan, Priority priority)
    {
        if (Here != plan.Site) return null;
        if (ShaveTinder(HoursWanted(priority)) is { } shave) return shave;
        bool wanted = Cold || Weather.IsDarkOut(world, world.Minute);
        if (wanted && Light(HoursWanted(priority)) is { } light) return light;
        if (wanted && Tend(HoursWanted(priority)) is { } tend) return tend;
        if (BurningHere && Cold) return RestHere();
        return plan.Leaves.FirstOrDefault(l => l.Tile == Here && l.Via == Via.PickUp) is { } makings ? Do(makings, plan.Wants) : null;
    }

    /// The recipe that makes a missing tinder from something else, which a blade and a stick give.
    static Recipe? ShavingFor(FireNeed tinder) => Recipes.All.FirstOrDefault(r =>
        r.Result.Resource is Resource made && tinder.AnyOf.Contains(made) && r.Materials.All(m => !m.AnyOf.Any(tinder.AnyOf.Contains)));

    /// Whether it can make the tinder a site lacks once there: from afar, by its blade and the wood it carries or remembers there.
    bool ShavesAt(TileId site, FireNeed tinder)
    {
        if (ShavingFor(tinder) is not { } r) return false;
        if (site == Here) return Allowed<Make>(m => MakesIt(m, r.Id)) != null;
        var place = memory.Place(world, site);
        return r.Tools.All(t => Capabilities.Of(pack).HasFlag(t)) && r.Materials.All(m => m.AnyOf.Any(x => Items.PiecesOf(pack, x).Any(p => !Conditions.Blocked(Wetness.WaterOf(p), ItemUse.Heart))
            || place?.Pile?.GetValueOrDefault(x) > DustKg && !Conditions.Blocked(new(place.PileWet?.GetValueOrDefault(x) ?? 0), ItemUse.Heart)));
    }

    Next? ShaveTinder(double hoursWanted) =>
        !LitHere && ForecastAt(Here, hoursWanted).Missing is var missing && missing.All(n => n.Kind != FireNeedKind.Starter)
            && missing.FirstOrDefault(n => n.Kind == FireNeedKind.Tinder) is { } need && ShavingFor(need) is { } r && Allowed<Make>(m => MakesIt(m, r.Id)) is { } make
            ? new(make, Verbs.UntilDoneMinutes, r.Minutes) : null;

    Next? Light(double hoursWanted) => AtFireSite ? ShaveTinder(hoursWanted) ?? Strike(hoursWanted) : null;

    /// No fire lit here: struck when the forecast lacks nothing, or, cold, gives any hours; tinder on the pile taken first.
    Next? Strike(double hoursWanted)
    {
        if (LitHere) return null;
        var forecast = ForecastAt(Here, hoursWanted);
        if (!(forecast.Missing.Count == 0 || Cold && forecast.Hours > 0) || StrikeHere(forecast) is not var (strike, refused)) return null;
        if (refused == null) return new(strike, 1, 1);
        var tinder = forecast.Strike!.Tinder;
        return (refused.Missing is MissingResource || TinderTooWet(refused)) && PileHere is { } pile && Items.Have(pile, tinder) > DustKg ? Take(tinder, Items.Have(pile, tinder), []) : null;
    }

    /// The forecast judged the tinder mixed with the pile's, and the pile's taken into the pack wets or dries it by weight.
    static bool TinderTooWet(Refusal refused) => refused.Missing is MissingState { Lack: Lack.DryMaterial };

    /// A lit fire here short of the hours wanted: the fire forecast's Next goes on, from the pack or picked up off the pile.
    Next? Tend(double hoursWanted)
    {
        if (!LitHere || FireHereHours >= hoursWanted || ForecastAt(Here, 0).Next is not { } next) return null;
        if (Items.Have(pack, next.Fuel) > DustKg
            && Allowed<AddFuel>(f => f.Fuel == next.Fuel, f => f with { Kg = Math.Min(next.Kg, Items.Have(pack, next.Fuel)) }) is { } add)
            return new(add, 1, 1);
        if (PileHere is not { } pile || Items.Have(pile, next.Fuel) <= DustKg) return null;
        return Take(next.Fuel, Math.Min(Items.Have(pile, next.Fuel), Math.Max(next.Kg, Math.Min(RoomKg, PickUpFuelKg))), []);
    }

    double RememberedLitHours(TileId site) => memory.Place(world, site)?.LitHoursLeftAt(world.Minute) ?? 0;

    bool OutlastsTheWalk(TileId site) => RememberedLitHours(site) is > 0 and var hours && hours * 60 > ToSite(site).MinutesTo(Here, double.PositiveInfinity);

    double RememberedLeftAt(TileId site) => site != Here && OutlastsTheWalk(site) ? RememberedLitHours(site) : 0;

    Next? LightOrTend(double hoursWanted) => Light(hoursWanted) ?? Tend(hoursWanted);
}
