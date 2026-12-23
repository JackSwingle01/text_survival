namespace Survival;

/// What a source gives off to a nose (GLOSSARY "Scent"), uncapped, and how far the wind carries it; who smells it is Noticing's.
public static class Scent
{
    /// A full scent to a nose of 1 in calm air, in tiles: a wolf (2.5) smells a carcass 2.4 km downwind (Mech 1966, R).
    public const double FullReachTiles = 6;
    public const double FullLevel = 1, BleedingLevel = 0.9, BloodyLevel = 0.8, DirtyLevel = 0.2;

    /// x2 straight downwind, x0.5 upwind, x1 across and in calm air; a wind is named for where it comes from.
    public static double WindFactor(WindDirection wind, TileId source, TileId nose)
    {
        if (wind == WindDirection.Calm || source == nose) return 1;
        var (fromX, fromY) = Offset(wind);
        double dx = nose.X - source.X, dy = nose.Y - source.Y;
        double cos = (-fromX * dx - fromY * dy) / (Math.Sqrt(fromX * fromX + fromY * fromY) * Math.Sqrt(dx * dx + dy * dy));
        return Math.Pow(2, cos);
    }

    public static double ReachTiles(double scentLevel, double smellFactor, double windFactor) => FullReachTiles * scentLevel * smellFactor * windFactor;

    /// A herd (GLOSSARY): the members of one species on a tile in the world give off their amounts together, root-sum-square.
    public static double OfHerd(World world, TileId tile, Species species)
    {
        double sum = 0;
        foreach (var a in Nearby.At(world, tile))
            if (a.Species == species && Sim.InTheWorld(world, a)) sum += Square(Of(a));
        return Math.Sqrt(sum);
    }

    /// The strongest herd's in the world, each herd's members added as OfHerd adds them, in id order.
    public static double OfStrongestHerd(World world)
    {
        var sums = new Dictionary<(TileId, Species), double>();
        double strongest = 0;
        foreach (var a in world.Agents.Values)
        {
            if (!Sim.InTheWorld(world, a)) continue;
            double sum = sums.GetValueOrDefault((a.Tile, a.Species)) + Square(Of(a));
            sums[(a.Tile, a.Species)] = sum;
            strongest = Math.Max(strongest, sum);
        }
        return Math.Sqrt(strongest);
    }

    public static double OfFood(Resource r) => Items.Resources[r].ScentLevel ?? 0;

    public static double SpoilingFactor(double spoiling) =>
        Math.Sqrt(1 + Content.Tables.Effects[EffectKind.Spoiling].ScentPerSpoiling * spoiling);

    public static double OfStack(Inventory inv, Resource r) =>
        OfFood(r) is > 0 and var level ? level * SpoilingFactor(Effects.Severity(Items.MixedEffects(inv, r), EffectKind.Spoiling)) : 0;

    /// A 400 kg moose, scented 2.4 km downwind (Mech 1966, R); reach goes as √(given off), and that as mass^0.75.
    public const double ReferenceBodyKg = 400, ReferenceBodyLevel = 0.46, BodyScentExponent = 0.375;

    public static double OfBody(double weightKg, Species species) =>
        ReferenceBodyLevel * Math.Pow(weightKg / ReferenceBodyKg, BodyScentExponent) * SpeciesTable.Of(species).BaseScent;

    public const double ReferenceBleedMlPerHour = 0.5 * Bleeding.FullBleedMlPerHour;
    public static double OfBleeding(BodyState body) => BleedingLevel * Math.Sqrt(Bleeding.MlPerHour(body) / ReferenceBleedMlPerHour);

    /// Body, blood (√ of the bleed rate), Dirty and a person's strongest food (x its kilos up to one) add as amounts: root-sum-square.
    public static double Of(Agent agent)
    {
        double sum = Square(OfBody(agent.Body.WeightKg, agent.Species));
        sum += Square(OfBleeding(agent.Body));
        sum += Square(BloodyLevel * Effects.Severity(agent.Body, EffectKind.Bloody));
        sum += Square(DirtyLevel * Effects.Severity(agent.Body, EffectKind.Dirty));
        sum += Square(OfFoodIn(agent.Mind.Pack));
        return Math.Sqrt(sum);
    }

    static double Square(double x) => x * x;

    public static double OfCache(CacheState c) => OfFoodIn(c.Contents) * Caches.Row(c.Kind).ScentPct;

    /// The strongest stack, so the order they are read in is no matter: read in place, as every herd's scent asks it of every member's pack.
    public static double OfFoodIn(Inventory inv)
    {
        double food = 0;
        if (inv.Amounts.Count == 0 && inv.Pieces.Count == 0) return food;
        foreach (var (r, kg) in inv.Amounts) food = Stronger(food, inv, r, kg);
        foreach (var (r, pieces) in inv.Pieces) food = Stronger(food, inv, r, pieces.Sum());
        return food;
    }

    static double Stronger(double food, Inventory inv, Resource r, double kg) => kg > 0 ? Math.Max(food, OfStack(inv, r) * Math.Min(1, kg)) : food;

    static (int X, int Y) Offset(WindDirection d) => d switch
    {
        WindDirection.North => (0, -1),
        WindDirection.Northeast => (1, -1),
        WindDirection.East => (1, 0),
        WindDirection.Southeast => (1, 1),
        WindDirection.South => (0, 1),
        WindDirection.Southwest => (-1, 1),
        WindDirection.West => (-1, 0),
        WindDirection.Northwest => (-1, -1),
        _ => (0, 0),
    };
}
