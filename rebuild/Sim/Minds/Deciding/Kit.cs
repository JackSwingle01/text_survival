using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    /// Setting out from camp: what lies above the kit goes on the camp pile, heaviest first, then the gear outside it;
    /// a kit piece the pack lacks is taken off the pile. Gear that carries (a bag, a waterskin) stays and is never taken.
    /// A food trip at Need keeps the raw food it carries for the fire: ForFood counted it towards the meal when it planned the trip.
    Next? PackKit(IReadOnlyList<Leaf> trip)
    {
        var keep = mind.Plan is { Goal.Kind: GoalKind.Food, Priority: >= Priority.Need } ? ForTheFire().ToHashSet() : [];
        if (PutDownSpare(keep) is { } spare) return spare;
        if (Starter != null && ReadyTinder() is { } ready) return ready;
        var kit = KitGear(trip);
        bool InKit(Gear g) => kit.Any(k => ReferenceEquals(k, g));
        foreach (var g in pack.Gear.Where(g => !InKit(g) && !Carries(g)).OrderBy(g => g.Kind))
            if (Allowed<PutDownGear>(p => p.Into == null && p.Gear == g.Kind) is { } down) return new(down, 1, 1);
        foreach (var g in kit.Where(g => !pack.Gear.Contains(g)))
            if (Allowed<PickUpGear>(u => u.From == null && u.Gear == g.Kind) is { } take) return new(take, 1, 1);
        return null;
    }

    static bool Carries(Gear g) => Items.Def(g).CapacityBonusKg > 0 || Items.Def(g).Capabilities.Contains(Capability.WaterContainer);

    /// The best weapon, the surest starter, the tools the trip's leaves need, one cutting tool and what clears the leaves' ways: each from the pack,
    /// or, at camp with none in the pack, off the camp pile. A trapper keeps the snares it carries.
    List<Gear> KitGear(IReadOnlyList<Leaf> trip)
    {
        var piled = AtCamp ? PileHere?.Gear ?? [] : [];
        var kit = new List<Gear>();
        void Fill(Func<IEnumerable<Gear>, Gear?> best)
        {
            if ((best(pack.Gear) ?? best(piled)) is { } g && !kit.Any(k => ReferenceEquals(k, g))) kit.Add(g);
        }
        Fill(Combat.BestWeapon);
        Fill(gear => Fire.BestStarter(world, agent, pack, gear));
        foreach (var tool in ToolsFor(trip))
            Fill(gear => gear.Where(g => Items.Def(g).Tool == tool && Items.Works(g)).OrderByDescending(Items.ChopFactor).FirstOrDefault());
        if (mind.Plan?.Goal.How == How.Snares) kit.AddRange(pack.Gear.Where(IsSnare));
        if (!kit.Any(Cuts)) Fill(gear => gear.Where(Cuts).OrderBy(Items.WeightKg).FirstOrDefault());
        foreach (var clears in trip.Select(SourceOf).OfType<LocationFeature>().Where(f => LocationFeatures.Exists(world, f)).SelectMany(f => Conditions.Of(world, Id, f)).Where(c => c.Blocking).Select(c => Conditions.ClearedWith(c.Kind)))
        {
            bool Does(Gear g) => Items.Works(g) && Items.Def(g).Capabilities.Any(c => (c & clears) != 0);
            if (!kit.Any(Does)) Fill(gear => gear.Where(Does).OrderBy(Items.WeightKg).FirstOrDefault());
        }
        return kit;
    }

    static bool Cuts(Gear g) => Items.Works(g) && Items.Def(g).Capabilities.Contains(Capability.Cutting);

    /// A tree is felled with an axe; a stock item that needs a tool is worked with it. Butchering's blade is the kit's cutting tool.
    IEnumerable<ToolType> ToolsFor(IEnumerable<Leaf> trip) => trip.Where(l => l.Via == Via.Gather)
        .SelectMany(l => Pools.Def(world, new PoolId(l.Tile, l.Index)) switch
        {
            TreePool => [ToolType.Axe],
            StockPool stock => stock.Items.Where(x => l.For.AnyOf.Contains(x.Resource)).Select(Pools.ToolOf).OfType<ToolType>(),
            _ => [],
        }).Distinct();

    IReadOnlyDictionary<Resource, double>? kitKg;

    /// Water, food densest first, the dressings it keeps, tinder for KitStrikes strikes surest first; nothing else.
    IReadOnlyDictionary<Resource, double> KitKg()
    {
        if (kitKg != null) return kitKg;
        var kg = new Dictionary<Resource, double> { [Resource.Water] = KitWaterL };
        double kcal = KitFoodKcal;
        foreach (var food in FoodResources.Where(r => Items.Resources[r].KcalPerKg > 0).OrderByDescending(r => Items.Resources[r].KcalPerKg).ThenBy(r => r))
        {
            kg[food] = Math.Min(Items.Have(pack, food), kcal / Items.Resources[food].KcalPerKg);
            kcal -= kg[food] * Items.Resources[food].KcalPerKg;
        }
        int dressings = DressingsKept;
        foreach (var remedy in DressingsInPack())
        {
            double have = Items.Have(pack, remedy);
            bool discrete = Items.IsDiscrete(remedy);
            double unitKg = discrete ? have / Items.Count(pack, remedy) : Remedies.DoseKg(remedy)!.Value;
            int units = Math.Min(dressings, discrete ? Items.Count(pack, remedy) : (int)((have + Items.SliverKg) / unitKg));
            kg[remedy] = Math.Min(have, units * unitKg);
            dressings -= units;
        }
        foreach (var kept in TinderIn(pack).Take(KitStrikes).GroupBy(x => x.Tinder)) kg[kept.Key] = kept.Sum(x => x.Piece.Kg);
        return kitKg = kg;
    }

    IEnumerable<(Resource Tinder, Piece Piece)> TinderIn(Inventory held) => Items.KgByResource(held).Keys.Where(Fire.IsTinder)
        .Select(r => (Tinder: r, Odds: Starter is ToolType t ? Fire.StartOdds(world, agent, t, r).TotalPct : 0)).OrderByDescending(x => x.Odds).ThenBy(x => x.Tinder)
        .SelectMany(x => Wetness.DriestFirst(Items.PiecesOf(held, x.Tinder)), (x, piece) => (x.Tinder, Piece: piece)).OrderBy(x => Conditions.Blocked(Wetness.WaterOf(x.Piece), ItemUse.Spark));

    /// Short of tinder a spark would take: some off the pile, or a wait for what is held to dry. A Critical goal goes with what there is.
    Next? ReadyTinder()
    {
        bool Lights((Resource, Piece Piece) x) => !Conditions.Blocked(Wetness.WaterOf(x.Piece), ItemUse.Spark);
        int lacking = KitStrikes - TinderIn(pack).Count(Lights);
        if (lacking <= 0) return null;
        if (PileHere is { } pile && TinderIn(pile).Where(Lights).Take(lacking).GroupBy(x => x.Tinder).FirstOrDefault() is { } dry && Take(dry.Key, dry.Sum(x => x.Piece.Kg), []) is { } take) return take;
        if (mind.Plan is { Priority: Priority.Critical }) return null;
        var here = Exposure.At(world, Here, Cover.Packed(Id)).Packed(Activities.HoldOf<Rest>().FireProximityFactor);
        var waits = TinderIn(pack).Where(x => !Lights(x)).Take(lacking)
            .Select(x => Conditions.ClearMinutes(x.Tinder, x.Piece.Kg, Wetness.WaterOf(x.Piece), ItemUse.Spark, here, MaxStintMinutes)).OfType<int>().ToList();
        return waits.Count > 0 ? RestHere() with { Minutes = waits.Max(), ForecastMinutes = waits.Max() } : null;
    }

    double SpareKg(Resource r) => Math.Max(0, Items.Have(pack, r) - KitKg().GetValueOrDefault(r));

    Next? PutDownSpare(ISet<Resource> keep)
    {
        var (r, kg) = StockableKg().Keys.Where(r => !keep.Contains(r) && SpareKg(r) > DustKg)
            .Select(r => (r, Kg: Items.WouldMoveKg(pack, r, SpareKg(r)))).OrderByDescending(x => x.Kg).ThenBy(x => x.r).FirstOrDefault();
        if (kg <= DustKg) return null;
        var pieces = Fire.IsTinder(r) ? Wettest(r, SpareKg(r)) : null;
        return Allowed<PutDown>(p => p.Resource == r && p.Into == null, p => p with { Kg = pieces?.SumKg() ?? kg, Pieces = pieces }) is { } put ? new(put, 1, 1) : null;
    }

    /// Up to kg of tinder and at least a piece, the wettest first: what is kept is what lights.
    ChosenPieces Wettest(Resource tinder, double kg)
    {
        var chosen = new List<Piece>();
        foreach (var p in Wetness.DriestFirst(Items.PiecesOf(pack, tinder)).Reverse())
            if (chosen.Count == 0 || chosen.Sum(c => c.Kg) + p.Kg <= kg + 1e-9) chosen.Add(p);
        return new(chosen);
    }

    const double SharpenAtPct = 0.5;

    /// A Want, never more, and first in the ladder: seen to before every Want and after every Need. A blade at or below
    /// SharpenAtPct, or a sharpen begun whose project holds the blade.
    bool UpkeepWanted() => (pack.Projects ?? []).Any(p => p.Recipe == Sharpening.Id) || DullBlades().Any();

    /// The Upkeep goal: a sharpen begun goes on, else the dullest blade is sharpened.
    Pursuit ForUpkeep() => GoOnSharpening() ?? BladeToSharpen();

    IEnumerable<string> DullBlades()
    {
        var kinds = Sharpening.Result.Repair!.Kinds;
        return Making.Held(agent, pack).Where(g => kinds.Contains(g.Kind) && Items.ConditionPct(g) <= SharpenAtPct)
            .OrderBy(Items.ConditionPct).Select(g => g.Kind).Distinct();
    }

    static Recipe Sharpening => Recipes.Get("sharpen");

    Next? GoOnSharpening() => (pack.Projects ?? []).FirstOrDefault(p => p.Recipe == Sharpening.Id) is { Target: { } kind }
        ? SharpenNext(kind) : null;

    Next? BladeToSharpen() => DullBlades().Select(k => SharpenNext(k)).FirstOrDefault(n => n != null);

    Next? SharpenNext(string kind) =>
        Allowed<Make>(m => MakesIt(m, Sharpening.Id, kind)) is { } make ? new(make, Verbs.UntilDoneMinutes, Sharpening.Minutes) : null;
}
