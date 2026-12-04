namespace Survival;

/// What a source gives off to an animal's nose (GLOSSARY "Scent"), uncapped, and how far the wind carries it.
public static class Scent
{
    /// A full scent to a nose of 1 in calm air, in tiles: a wolf (2.5) smells a fresh carcass 24 tiles (2.4 km)
    /// straight downwind, as Isle Royale wolves scented moose (Mech 1966, R).
    public const double FullReachTiles = 6;
    public const double FullLevel = 1, BleedingLevel = 0.9, BloodyLevel = 0.8, ScentSourceLevel = 0.5, DirtyLevel = 0.2;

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

    public static double FarthestAnimalReachTiles(World world, double smellFactor) => ReachTiles(StrongestHerd(world), smellFactor, 2);

    /// The strongest herd's scent in the world, read once a minute: how far an animal's scan for others must reach.
    public static double StrongestHerd(World world)
    {
        if (world.StrongestScentCache is { } c && c.Minute == world.Minute) return c.Level;
        var read = new HashSet<(TileId, Species)>();
        double strongest = 0;
        foreach (var a in world.Agents.Values)
            if (read.Add((a.Tile, a.Species))) strongest = Math.Max(strongest, OfHerd(world, a.Tile, a.Species));
        world.StrongestScentCache = (world.Minute, strongest);
        return strongest;
    }

    /// A herd (GLOSSARY): the members of one species on a tile in the world give off their amounts together, root-sum-square.
    public static double OfHerd(World world, TileId tile, Species species)
    {
        double sum = 0;
        foreach (var a in Nearby.At(world, tile))
            if (a.Species == species && Sim.InTheWorld(world, a)) sum += Square(Of(world, a));
        return Math.Sqrt(sum);
    }

    public static double OfFood(Resource r) => Items.Resources[r].ScentLevel ?? 0;

    public static double SpoilingFactor(double spoiling) =>
        Math.Sqrt(1 + Content.Tables.Effects[EffectKind.Spoiling].ScentPerSpoiling * spoiling);

    public static double FarthestFoodReachTiles(double smellFactor) => ReachTiles(SpoilingFactor(1), smellFactor, 2);

    public static double OfStack(Inventory inv, Resource r) =>
        OfFood(r) is > 0 and var level ? level * SpoilingFactor(Effects.Severity(Items.MixedEffects(inv, r), EffectKind.Spoiling)) : 0;

    /// A 400 kg moose, scented 2.4 km downwind (Mech 1966, R); reach goes as √(given off), and that as mass^0.75.
    public const double ReferenceBodyKg = 400, ReferenceBodyLevel = 0.46, BodyScentExponent = 0.375;

    public static double OfBody(double weightKg, Species species) =>
        ReferenceBodyLevel * Math.Pow(weightKg / ReferenceBodyKg, BodyScentExponent) * SpeciesTable.Of(species).BaseScent;

    public const double ReferenceBleedMlPerHour = 0.5 * Bleeding.FullBleedMlPerHour;
    public static double OfBleeding(BodyState body) => BleedingLevel * Math.Sqrt(Bleeding.MlPerHour(body) / ReferenceBleedMlPerHour);

    /// Body, blood (√ of the bleed rate), Dirty and a person's strongest food (x its kilos up to one) add as amounts: root-sum-square.
    public static double Of(World world, Agent agent)
    {
        double sum = Square(OfBody(agent.Body.WeightKg, agent.Species));
        sum += Square(OfBleeding(agent.Body));
        sum += Square(BloodyLevel * Effects.Severity(agent.Body, EffectKind.Bloody));
        sum += Square(DirtyLevel * Effects.Severity(agent.Body, EffectKind.Dirty));
        if (agent.Mind is PersonMind person) sum += Square(OfFoodIn(person.Pack));
        return Math.Sqrt(sum);
    }

    static double Square(double x) => x * x;

    public static double OfCache(CacheState c) => OfFoodIn(c.Contents) * Caches.Row(c.Kind).ScentPct;

    public static double OfFoodIn(Inventory inv)
    {
        double food = 0;
        foreach (var (r, kg) in Items.Totals(inv))
            if (kg > 0) food = Math.Max(food, OfStack(inv, r) * Math.Min(1, kg));
        return food;
    }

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

/// The one sensing function (spec "Scent"): what an animal makes out from where it stands, by sight or by scent.
/// Every sense reaches in a straight line from tile centre to tile centre, as a person's view does (Sight).
public readonly record struct Senses(TileId From, double SightBudgetTiles, double SmellFactor, WindDirection Wind, double Vision = 1)
{
    public static Senses Now(World world, Agent animal)
    {
        var row = SpeciesTable.Of(animal.Species);
        double vision = Body.Vision(animal.Body);
        double sight = Sight.BudgetTiles(world, animal.Tile, vision) * row.PerceptionFactor;
        return new Senses(animal.Tile, sight, row.SmellFactor, Weather.At(world, world.Minute).WindDirection, vision);
    }

    /// At vision zero, blind or out cold, nothing is seen, the tile underfoot included (Sight.Visible).
    public bool Sees(World world, TileId tile) => Vision > 0 && Sight.Sees(world, From, tile, SightBudgetTiles);

    public bool Smells(TileId source, double scentLevel) =>
        scentLevel > 0 && MapGen.StraightLine(source, From) <= Scent.ReachTiles(scentLevel, SmellFactor, Scent.WindFactor(Wind, source, From));

    public bool Finds(World world, TileId tile, double scentLevel) => Smells(tile, scentLevel) || Sees(world, tile);

    /// How far, in a straight line, a scan for other animals must reach to find every one these senses could.
    public double AnimalScanTiles(World world) => Math.Max(SightBudgetTiles, Scent.FarthestAnimalReachTiles(world, SmellFactor));
}
