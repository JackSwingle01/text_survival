using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    static Tree Impossible(TileId site, string what)
    {
        var plan = new Tree(site) { Impossible = what };
        plan.Lacking.Add(what);
        return plan;
    }

    /// Each requirement from the pack, then the site's pile, then the quickest sources, as much as one trip carries.
    Tree Build(TileId site, IReadOnlyList<Req> reqs)
    {
        var plan = new Tree(site);
        var packLeft = new Dictionary<Resource, double>(Items.KgByResource(pack));
        var pileLeft = new Dictionary<Resource, double>((Here == site ? (PileHere is { } p0 ? Items.KgByResource(p0) : null) : memory.Place(world, site)?.Pile) ?? new SortedDictionary<Resource, double>());
        // The forecast counts every fuel carried, so making room keeps them all.
        plan.Wants.UnionWith(reqs.SelectMany(r => r.AnyOf).Concat(Items.KgByResource(pack).Keys.Where(Fire.IsFuel)));
        // What lies above the kit is room: put down at the site before a trip, but for what the plan takes from the pack;
        // away from it, made room for, but for what the plan wants (the forecast counts carried fuel as at the site).
        var kept = Here == site ? reqs.Where(r => !r.Counted).SelectMany(r => r.AnyOf).ToHashSet() : plan.Wants;
        double freeKg = plan.FreeKg = RoomKg + Items.KgByResource(pack).Keys.Where(r => !kept.Contains(r) && !Items.InContainers(r)).Sum(SpareKg);
        if (!double.IsFinite(freeKg)) throw new InvalidOperationException($"{Id}: the pack's free room is {freeKg} kg");
        double tripMinutes = 0, awayWanted = 0, awayPlanned = 0;
        foreach (var req in reqs)
        {
            double left = req.Amount;
            if (!req.Counted)
                foreach (var (source, piled) in new[] { (packLeft, false), (pileLeft, true) })
                    foreach (var r in req.AnyOf.OrderByDescending(req.PerKg).ThenBy(r => r))
                    {
                        double kg = Math.Min(source.GetValueOrDefault(r), left / req.PerKg(r));
                        if (left <= 1e-6 || kg <= 0) continue;
                        source[r] -= kg;
                        left -= kg * req.PerKg(r);
                        if (piled) plan.Leaves.Add(new Leaf(Via.PickUp, site, (int)r, req, kg * req.PerKg(r), kg, 1, PileLightestKg(site, r) ?? LightestPieceKg(r)));
                    }
            awayWanted += Math.Max(0, left);
            while (left > 1e-6)
            {
                double roomKg = freeKg - plan.Leaves.Where(l => l.Tile != site).Sum(l => l.Kg);
                if (Quickest(req, left, site, plan, roomKg, out bool skippedForRoom) is not { } found)
                {
                    (skippedForRoom ? plan.NoRoom : plan.Lacking).Add(skippedForRoom ? $"room in the pack for {req.Name}" : req.Name);
                    break;
                }
                var (leaf, travel) = found;
                var taken = Fitted(leaf, roomKg);
                int same = plan.Leaves.FindIndex(l => l.Tile == taken.Tile && l.Via == taken.Via && l.Index == taken.Index);
                if (same >= 0) plan.Leaves[same] = plan.Leaves[same] with { Units = plan.Leaves[same].Units + taken.Units, Kg = plan.Leaves[same].Kg + taken.Kg };
                else
                {
                    plan.Leaves.Add(taken);
                    tripMinutes += travel;
                }
                left -= taken.Units;
                awayPlanned += taken.Units;
                if (taken.Kg < leaf.Kg) break;
            }
        }
        // This trip, as many times over as it takes to bring what is wanted: later trips look alike.
        double trips = awayPlanned > 1e-6 ? Math.Max(1, awayWanted / awayPlanned) : 1;
        plan.ForecastMinutes = (plan.Leaves.Sum(l => l.WorkMinutes) + tripMinutes) * trips;
        return plan;
    }

    /// The one of: fewest minutes a unit that fits, walks and work counted, among sources the survival forecast passes.
    (Leaf Leaf, double Travel)? Quickest(Req req, double want, TileId site, Tree plan, double roomKg, out bool skippedForRoom)
    {
        skippedForRoom = false;
        var here = FromHere();
        var back = ToSite(site);
        if (!back.Reaches(Here)) return null;
        double legHome = back.Minutes[Here], best = double.PositiveInfinity;
        var offers = new List<(Leaf Leaf, double Travel, double PerUnit)>();
        foreach (var (t, outMinutes) in here.Minutes.OrderBy(x => x.Value).ThenBy(x => x.Key))
        {
            if ((outMinutes - legHome) / want >= best) break;
            double travel = t == site || plan.Leaves.Any(l => l.Tile == t) ? 0 : outMinutes + back.MinutesTo(t, outMinutes) - legHome;
            foreach (var leaf in Offers(t, req, want, (int)outMinutes, site))
            {
                if (!Fits(leaf, roomKg))
                {
                    skippedForRoom = true;
                    continue;
                }
                var fitted = Fitted(leaf, roomKg);
                double net = fitted.Units - req.UsedPerHour * (travel + fitted.WorkMinutes) / 60;
                if (net <= 1e-6) continue;
                double perUnit = (travel + fitted.WorkMinutes) / net;
                offers.Add((leaf, travel, perUnit));
                best = Math.Min(best, perUnit);
            }
        }
        foreach (var o in offers.OrderBy(o => o.PerUnit).ThenBy(o => o.Leaf.Tile))
            if (Survives(o.Leaf.Tile, o.Leaf.WorkMinutes, HoldFor(o.Leaf), site)) return (o.Leaf, o.Travel);
        return null;
    }

    static bool Fits(Leaf leaf, double roomKg) => leaf.LightestPieceKg <= roomKg + 1e-9;

    double? PileLightestKg(TileId t, Resource r) =>
        t == Here ? (PileHere is { } pile ? Items.LightestKg(pile, r) : null) : memory.Place(world, t)?.PileLightestKg?.GetValueOrDefault(r) is double kg and > 0 ? kg : null;

    static double LightestPieceKg(Resource r) => Items.IsDiscrete(r) ? Items.Resources[r].MinPieceKg : DustKg;

    /// The part of the leaf that fits in the room; a stint is cut to it, a tree comes down whole.
    Leaf Fitted(Leaf leaf, double roomKg)
    {
        if (leaf.Kg <= roomKg) return leaf;
        double part = roomKg / leaf.Kg;
        bool stint = leaf.Via == Via.Gather && Pools.Def(world, new PoolId(leaf.Tile, leaf.Index)) is not TreePool;
        return leaf with { Units = leaf.Units * part, Kg = roomKg, WorkMinutes = stint ? CutStint(leaf.WorkMinutes, part) : leaf.WorkMinutes };
    }

    static int CutStint(int minutes, double part) => (int)Math.Max(MinStintMinutes, Math.Ceiling(minutes * part));

    // What the body refuses here it refuses on any tile: no leaf it would walk to and be refused.
    bool? forages, gathers, butchers, hunts;
    bool Able(Faculty[] needs) => Crippled.Refusal(world, world.Agent(Id), needs) == null;
    bool Gathers(PoolDef pool) => pool is ForagePool ? forages ??= Able(Work.GatherNeeds(pool)) : gathers ??= Able(Work.GatherNeeds(pool));
    bool Butchers => butchers ??= Able(Work.ButcherNeeds);

    /// Who stands at a place it is not at is for its threat memory, not its plan.
    bool Barred(LocationFeature f) => f.Tile == Here ? Conditions.Blocked(world, Id, f) : Conditions.BlockedFromAfar(world, Id, f);

    IEnumerable<Leaf> Offers(TileId t, Req req, double want, int startIn, TileId? site)
    {
        var seen = memory.Place(world, t);
        double unsure = t == Here ? 0 : Memories.PilePrecisionKg / 2;
        var pile = t == Here ? (PileHere is { } p1 ? Items.KgByResource(p1) : null) : seen?.Pile;
        bool Soaked(Resource r) => req.Dry && Wetness.TooWetToLight(t == Here ? Wetness.Of(PileHere!, r) : seen?.PileWet?.GetValueOrDefault(r) ?? 0);
        if (t != site && pile != null && !(LocationFeatures.PileAt(world, t) is { } heap && Barred(heap)))
            foreach (var r in req.AnyOf.Where(r => pile.GetValueOrDefault(r) - unsure > DustKg && !Soaked(r) && !Failed(Via.PickUp, t, (int)r)))
            {
                double kg = Math.Min(pile[r] - unsure, want / req.PerKg(r));
                yield return new Leaf(Via.PickUp, t, (int)r, req, kg * req.PerKg(r), kg, 1, PileLightestKg(t, r) ?? LightestPieceKg(r));
            }
        var pools = Pools.At(world, t);
        for (int i = 0; i < pools.Count; i++)
        {
            if (!Gathers(pools[i]) || Failed(Via.Gather, t, i)) continue;
            var id = new PoolId(t, i);
            if (!Pools.Knows(world, Id, id)) continue;
            // Buried under the snow: no plan here digs it out yet.
            if (Barred(new LocationFeature(LocationFeatureKind.Pool, t, i))) continue;
            int minutes = pools[i] switch
            {
                ForagePool => MaxStintMinutes,
                TreePool tree when (t == Here ? Pools.HasTrees(world, id) : seen?.Trees == true) => (int)Math.Ceiling(tree.MinutesToFell * (1 - Pools.ChopProgressPct(world, id)) / Items.ChopFactor(Items.Axe(pack))
                    * Work.GatherTimeFactor(world, agent, id)) + 1,
                StockPool s when (t != Here || Pools.HasStock(world, id, pack)) && s.Items.Any(x => req.AnyOf.Contains(x.Resource) && Pools.CanWork(x, pack)) => MaxStintMinutes,
                _ => 0,
            };
            if (minutes <= 0) continue;
            var kg = Expected(id, req.Focus, minutes, startIn, seen);
            double units = req.AnyOf.Sum(r => kg.GetValueOrDefault(r) * req.PerKg(r)), wantedKg = req.AnyOf.Sum(r => kg.GetValueOrDefault(r));
            if (units <= 1e-6) continue;
            // A tree comes down whole: what it brings past the want is still brought.
            if (pools[i] is not TreePool && units > want)
            {
                double part = want / units;
                (minutes, units, wantedKg) = (CutStint(minutes, part), want, wantedKg * part);
            }
            double pieceKg = req.AnyOf.Where(r => kg.GetValueOrDefault(r) > 0).Min(LightestPieceKg);
            yield return new Leaf(Via.Gather, t, i, req, units, wantedKg, minutes, pieceKg);
        }
        if (req.AnyOf.Contains(Resource.RawMeat) && Butchers)
            foreach (var seenCarcass in seen?.Carcasses ?? [])
                if (!Failed(Via.Butcher, t, seenCarcass.Id) && Carcasses.Find(world, t, seenCarcass.Id) is { } c && !Carcasses.IsButchered(c) && Carcasses.MeatKg(c) > 0
                    && FrozenInCost(new LocationFeature(LocationFeatureKind.Carcass, t, c.Id), c) is int freeing)
                    yield return new Leaf(Via.Butcher, t, c.Id, req, Math.Min(want, Carcasses.MeatKg(c) * req.PerKg(Resource.RawMeat)),
                        Math.Min(Carcasses.MeatKg(c), want / req.PerKg(Resource.RawMeat)),
                        freeing + (int)Math.Ceiling(Carcasses.RemainingMinutes(c, ButcherMode.QuickStrip, Items.HasCuttingTool(pack))
                            * Work.ButcherTimeFactor(agent) * Carcasses.FrozenTimeFactor(c)), LightestPieceKg(Resource.RawMeat));
    }

    /// Null: something in the way it cannot clear.
    int? FrozenInCost(LocationFeature carcass, Carcass c)
    {
        var blocking = Conditions.Of(world, Id, carcass).Where(x => x.Blocking && (carcass.Tile == Here || x.Kind != ConditionKind.Occupied)).ToList();
        if (blocking.Count == 0) return 0;
        return blocking.All(x => x.Kind == ConditionKind.FrozenIn && x.Missing == null) ? Work.BreakFreeMinutes(c) : null;
    }

    IReadOnlyDictionary<Resource, double> Expected(PoolId id, ForageFocus focus, int minutes, int startIn, TileMemory? seen)
    {
        if ((expected ??= []).TryGetValue((id, focus, minutes), out var kept)) return kept;
        double? density = Pools.Def(world, id) is ForagePool def ? seen?.ForageDensity ?? def.Density : null;
        return expected[(id, focus, minutes)] = id.Tile == Here
            ? Work.ExpectedGather(world, agent, id, focus, minutes)
            : Work.ExpectedGatherAt(world, agent, id, focus, minutes, startIn, density);
    }

    /// How the leaf's work holds the body where it is; a pick-up is a moment's work, forecast as a wait.
    Hold HoldFor(Leaf leaf) => leaf.Via switch
    {
        Via.Gather => Work.GatherHold(world, new PoolId(leaf.Tile, leaf.Index)),
        Via.Butcher => Activities.HoldOf<Butcher>(),
        Via.Hunt => Activities.HoldOf<HuntSmallGame>(),
        _ => Activities.HoldOf<Wait>(),
    };

    /// The survival filter: the trip ends above the Critical line, or no colder than staying here as long would. A body whose
    /// warmth is not lived (Sim.LivesTheFullBody) passes.
    bool Survives(TileId t, int workMinutes, Hold work, TileId site)
    {
        if (!Sim.LivesTheFullBody(agent.Species)) return true;
        var legs = WalkLegs(Here, t).Append((work, t, workMinutes)).Concat(WalkLegs(t, site)).ToList();
        double tripF = CoreAfterF(legs);
        return tripF > HypothermiaCoreF || tripF >= CoreAfterF([(Activities.HoldOf<Rest>(), Here, legs.Sum(l => l.Item3))]);
    }

    /// The leaves away whose pieces fit in the pack, nearest first and each next nearest the last, then the site (end:
    /// the fire's own step for a warmth plan): the steps of one trip. With none that fit, back to the site.
    Next? NextLeaf(Tree plan, bool toSite = true, StepVerb end = StepVerb.Go)
    {
        var away = plan.Leaves.Where(l => l.Tile != plan.Site).ToList();
        var fitting = away.Where(l => Fits(l, plan.FreeKg)).ToList();
        if (away.Count > 0 && Here != plan.Site && fitting.Count == 0) return GoTo(plan.Site, end);
        if (fitting.Count > 0)
        {
            var here = FromHere();
            var next = fitting.OrderBy(l => here.MinutesTo(l.Tile, double.PositiveInfinity)).ThenBy(l => l.Tile).First();
            if (next.Tile == Here) return Do(next, plan.Wants) is { } work ? work with { At = next.Tile, Trip = away } : null;
            var chain = new List<Leaf> { next };
            var rest = fitting.Where(l => !ReferenceEquals(l, next)).ToList();
            while (rest.Count > 0)
            {
                var last = chain[^1].Tile;
                var nearest = rest.OrderBy(l => MapGen.Manhattan(l.Tile, last)).ThenBy(l => l.Tile).First();
                chain.Add(nearest);
                rest.Remove(nearest);
            }
            var steps = chain.Select(l => StepOf(l, plan.Wants)).Append(new PlanStep(end, plan.Site)).ToList();
            return WalkTo(next.Tile) is { } step ? step with { At = next.Tile, Trip = away, Steps = steps } : null;
        }
        if (plan.Leaves.FirstOrDefault(l => l.Tile == Here) is { } atHand) return Do(atHand, plan.Wants);
        return toSite && (plan.Leaves.Count > 0 || plan.Lacking.Count == 0) ? GoTo(plan.Site, end) : null;
    }

    /// A full pack (room for less than dust) makes room first, by MakeRoom's rule.
    Next? Take(Resource r, double kg, IEnumerable<Resource> wanted)
    {
        if (Pick<PickUp>(p => p.Resource == r && p.From == null, p => p with { Kg = kg }) is not var (take, refused)) return null;
        return WantsRoom(r, refused) switch
        {
            true => MakeRoom(wanted.Append(r).ToHashSet()),
            false when refused == null => new(take, 1, 1),
            _ => null,
        };
    }

    /// Taking r: true when room is to be made first, false when there is room, null when the water containers are full.
    bool? WantsRoom(Resource r, Refusal? refused)
    {
        if (refused?.Missing is MissingState { Lack: Lack.WaterRoomKg } || Items.InContainers(r) && RoomFor(r) <= DustKg) return null;
        return refused?.Missing is MissingState { Lack: Lack.PackRoomKg } || RoomFor(r) <= DustKg;
    }

    /// What the pack keeps while it makes room for this leaf here; null when it has room, or putting down makes none.
    ISet<Resource>? RoomWanted(Leaf leaf, IEnumerable<Resource> keep)
    {
        if (leaf.Via == Via.PickUp)
            return (Resource)leaf.Index is var r && PileHere is { } s && Items.Have(s, r) > DustKg
                && Pick<PickUp>(p => p.Resource == r && p.From == null, p => p with { Kg = Math.Min(leaf.Kg, Items.Have(s, r)) }) is var (_, refused)
                && WantsRoom(r, refused) == true ? keep.Append(r).ToHashSet() : null;
        return OfferFor(leaf) is { } offer && FreeFirst(offer) == null && offer.Refused?.Missing is MissingState { Lack: Lack.PackRoomKg } ? keep.ToHashSet() : null;
    }

    /// The make-room detour: at its source step's tile, in time, with no room for what it fetches, it puts down what the plan
    /// does not want before the step is worked; once there is room, or nothing more to put down, the step goes on.
    PlanStep? RoomStep() => SourceHere() is { } source && world.Minute <= source.DueMinute && RoomWanted(LeafOf(source), source.Keeps ?? []) != null
        ? new PlanStep(StepVerb.MakeRoom, Here) : null;

    Move? RoomMade() => SourceHere() is { } source && RoomWanted(LeafOf(source), source.Keeps ?? []) is { } keep && MakeRoom(keep) is { } down ? AsMove(down) : null;

    PlanStep? SourceHere() => PlanHead is { } head && IsSource(head) && head.At == Here ? head : null;

    Next? MakeRoom(ISet<Resource> keep)
    {
        if (PutDownSpare(keep.Concat(Items.KgByResource(pack).Keys.Where(Items.InContainers)).ToHashSet()) is { } down) return down;
        packFull = true;
        return null;
    }

    bool packFull;

    /// No source it remembers: a Want is passed over; at Need or Critical it explores, or with nowhere to look, a body that
    /// lives where things lie waits on in force (WaitOn), and hands lack it.
    Pursuit LookFor(string what, Priority priority) =>
        priority < Priority.Need ? default : Explore() is { } look ? look : WhereItLies ? WaitOn() : Pursuit.Lacking($"{what}, with nowhere to look");

    Pursuit NoStep() => packFull ? Pursuit.Cannot("room in the pack, full of what it keeps") : default;

    Next? Do(Leaf leaf, IEnumerable<Resource>? keep = null)
    {
        keep ??= leaf.For.AnyOf;
        if (leaf.Via == Via.PickUp)
            return PileHere is { } s && Items.Have(s, (Resource)leaf.Index) > DustKg ? Take((Resource)leaf.Index, Math.Min(leaf.Kg, Items.Have(s, (Resource)leaf.Index)), keep) : null;
        if (OfferFor(leaf) is not { } offer) return null;
        if (FreeFirst(offer) is { } free) return new(free.Activity, Verbs.UntilDoneMinutes, free.Minutes);
        if (offer.Refused is { } refused) return refused.Missing is MissingState { Lack: Lack.PackRoomKg } ? MakeRoom(keep.ToHashSet()) : null;
        int minutes = offer.Activity is Butcher ? Verbs.UntilDoneMinutes : Math.Clamp(leaf.WorkMinutes, 1, StintMinutes);
        return new(offer.Activity, minutes, minutes);
    }

    /// A carcass frozen to the ground is broken free before it is butchered.
    Verb? FreeFirst(Verb offer) =>
        offer.Activity is Butcher b && !offer.Allowed && Offer<BreakFree>(f => f.Carcass == b.Carcass) is { Allowed: true } free ? free : null;

    /// Foci offers only what grows, and focus counts only in forage: else the pool's own gather. A begun carcass keeps its mode.
    Verb? OfferFor(Leaf leaf) => leaf.Via switch
    {
        Via.Gather => Offer<Gather>(g => g.Pool == leaf.Index && g.Focus == leaf.For.Focus) ?? Offer<Gather>(g => g.Pool == leaf.Index && g.Focus == ForageFocus.General),
        Via.Butcher => Offer<Butcher>(b => b.Carcass == leaf.Index && b.Mode == ButcherMode.QuickStrip) ?? Offer<Butcher>(b => b.Carcass == leaf.Index),
        Via.Hunt => Offer<HuntSmallGame>(),
        _ => throw new ArgumentOutOfRangeException(nameof(leaf), leaf.Via, "A pick-up is taken off the pile (Take)"),
    };

    static Recipe Sharpening => Recipes.Get("sharpen");

    Next? GoOnSharpening() => (pack.Projects ?? []).FirstOrDefault(p => p.Recipe == Sharpening.Id) is { Target: { } kind }
        ? SharpenNext(kind) : null;

    Next? BladeToSharpen()
    {
        var kinds = Sharpening.Result.Repair!.Kinds;
        return Making.Held(agent, pack).Where(g => kinds.Contains(g.Kind) && Items.ConditionPct(g) <= SharpenAtPct)
            .OrderBy(Items.ConditionPct).Select(g => g.Kind).Distinct().Select(k => SharpenNext(k)).FirstOrDefault(n => n != null);
    }

    Next? SharpenNext(string kind)
    {
        return Allowed<Make>(m => MakesIt(m, Sharpening.Id, kind)) is { } make ? new(make, Verbs.UntilDoneMinutes, Sharpening.Minutes) : null;
    }

    /// Hunger above which a mouth eats what lies on its tile with nothing due.
    const double SatedHunger = 0.1;

    /// What it does when nothing is wanted: a mouth eats what lies here while it has room; hands keep the camp going through
    /// the night, washing before they sleep; else it idles.
    Next NothingWanted()
    {
        if (WhereItLies && Fauna.Hunger(agent) > SatedHunger && FeedHere() is { } feed) return feed;
        return (Hands ? KeepCampGoing() : null) ?? LieUpOrWait();
    }

    Next? KeepCampGoing()
    {
        if (!AtFireSite) return (AtCamp ? null : TopUp()) ?? Home() ?? WashBeforeIdling();
        if (AtCamp && StopMelting() is { } stop) return stop;
        if (AtCamp && (Unload(WaterStock) ?? Unload(FoodStock)) is { } unload) return unload;
        if (Weather.IsDarkOut(world, world.Minute))
        {
            if (LightOrTend(HoursToDaylight()) is { } fire) return fire;
            if (WashBeforeIdling() is { } nightWash) return nightWash;
            if (SleepHere() is { } sleep) return sleep;
        }
        return WashBeforeIdling();
    }

    /// Up in its hours; out of them asleep where it is warm enough, else lying up (Fauna.ActiveNow). A body that cannot move
    /// (knocked out, its legs gone) lies still.
    Next LieUpOrWait() => !CanMove ? RestHere() : Fauna.ActiveNow(world, agent.Species) ? new(WaitHere, StintMinutes, StintMinutes) : SleepHere() ?? RestHere();
}
