using System.Text;
using static System.FormattableString;

namespace Survival;

public enum FindCategory { DeadMatter, Resource, Structure, Sign, Agent }

/// One thing a player could find in the world today. Cause is the sign's (Signs.At), null where none is kept.
public sealed record FindRow(TileId Tile, int RegionX, int RegionY, string Kind, FindCategory Category, long? AgeMinutes, string? Cause, string Text);

/// FuelFireHours is what bare hands gather (the floor reads it); FelledFireHours what an axe adds.
public sealed record RegionRow(int X, int Y, int PassableTiles, int[] Counts, bool Water, bool Fuel, bool Shelter, double FuelFireHours, double FelledFireHours)
{
    public int Total => Counts.Sum();
}

public sealed record DistributionReport(IReadOnlyList<RegionRow> Regions, int[] Totals, double MedianFinds)
{
    public int Total => Totals.Sum();
    public double Pct(FindCategory c) => Total == 0 ? 0 : (double)Totals[(int)c] / Total;
    public bool DeadMatterOk => Pct(FindCategory.DeadMatter) <= Report.MaxDeadMatterPct;
    public bool ResourceOk => Pct(FindCategory.Resource) >= Report.MinResourcePct;
    public bool TooFew(RegionRow r) => r.Total < MedianFinds * Report.MinRegionFactor;
    public bool TooMany(RegionRow r) => r.Total > MedianFinds * Report.MaxRegionFactor;
}

/// Ground: a terrain, or CaveEntrance or CaveFloor (Report.HaulGrounds).
public sealed record HaulTarget(Resource Resource, string Ground, double Kg);

public sealed record HaulRow(string Ground, Resource Resource, double HourKg, double SampledHourKg, double DayKg, double? TargetKg)
{
    /// On target in the forecast and in the seed's own sample both.
    public bool Ok => TargetKg is not double t
        || Math.Abs(HourKg - t) <= t * Report.HaulTolerancePct && Math.Abs(SampledHourKg - t) <= t * Report.HaulTolerancePct;
}

/// Kg of a continuous resource, or Count pieces of a discrete one.
public sealed record HaulInput(Resource Resource, double Kg, int Count);
/// Source: "recipe" from recipes.json, or "spec" for a recipe not in the game yet.
public sealed record HaulNeed(string Name, string Source, IReadOnlyList<HaulInput> Inputs, double BudgetHours);

/// A fresh forest hour's food in kcal, and a day of HaulFoodHours food-focused fresh hours against the day's burn.
public sealed record FoodHaul(double GeneralHourKcal, double FocusedHourKcal, double SampledFocusedHourKcal, double BurnKcal)
{
    public double DayKcal => FocusedHourKcal * Report.HaulFoodHours;
    public double SampledDayKcal => SampledFocusedHourKcal * Report.HaulFoodHours;
    public bool Ok => Math.Abs(DayKcal - BurnKcal) <= BurnKcal * Report.HaulTolerancePct
        && Math.Abs(SampledDayKcal - BurnKcal) <= BurnKcal * Report.HaulTolerancePct;
}

public sealed record HaulNeedRow(HaulNeed Need, double Hours, string Ground, IReadOnlyList<string> Others)
{
    public bool Ok => Hours <= Need.BudgetHours * (1 + Report.HaulTolerancePct);
}

public sealed record PopulationRow(Species Species, int Herds, int Animals);
public sealed record CurvePoint(int Day, IReadOnlyList<PopulationRow> Populations);

/// QA instruments over a world (emergent-world-design §8). Reads only; Curve is the one thing here that runs the sim,
/// and the haul's sample searches a scratch world of its own.
/// Ambient forage and standing timber are on nearly every tile, so they are the survivable
/// skeleton (the floors), not finds: they appear as rows only once something has worked them.
public static class Report
{
    public const int RegionTiles = 10;
    public const double MaxDeadMatterPct = 0.35, MinResourcePct = 0.25;
    /// A region with finds outside [median x Min, median x Max] fails. The doc gives only the 3x ceiling;
    /// a third of the median as the floor is a starting guess.
    public const double MinRegionFactor = 1.0 / 3, MaxRegionFactor = 3.0;

    public static IReadOnlyList<FindRow> Finds(World w)
    {
        var m = Map.Of(w);
        var rows = new List<FindRow>();
        void Add(TileId t, string kind, FindCategory cat, long? age, string text, Cause? cause = null) =>
            rows.Add(new FindRow(t, t.X / RegionTiles, t.Y / RegionTiles, kind, cat, age, cause?.ToString(), text));

        for (int x = 0; x < m.Width; x++)
            for (int y = 0; y < m.Height; y++)
            {
                var t = new TileId(x, y);
                if (m.SiteAt(t) is { } site) Add(t, "place", FindCategory.Structure, null, site.Name);
                var pools = Pools.At(w, t);
                for (int i = 0; i < pools.Count; i++)
                {
                    var id = new PoolId(t, i);
                    switch (pools[i])
                    {
                        case StockPool s:
                            var units = Pools.UnitsNow(w, id);
                            string left = string.Join(", ", s.Items.Zip(units).Select(p => Invariant($"{p.First.Resource} {p.Second}/{p.First.Units}")));
                            Add(t, "stock", FindCategory.Resource, null, $"{s.Name} ({s.Kind}{(Pools.IsHidden(s) ? ", hidden" : "")}): {left}");
                            break;
                        case ForagePool f when Pools.StateOf(w, id) is ForageState:
                            double grazed = ((ForageState)Pools.StateOf(w, id)!).Grazed.Keys.Select(g => Pools.GrazedLevel(w, id, g)).DefaultIfEmpty(0).Max();
                            Add(t, "worked forage", FindCategory.Resource, null,
                                Invariant($"forage density {Pools.ForageDensity(w, id):0.00} of {f.Density:0.00}, grazed {Names.Pct(grazed)}"));
                            break;
                        case TreePool tr when Pools.StateOf(w, id) is TreeState ts:
                            Add(t, "worked trees", FindCategory.Resource, null,
                                Invariant($"{tr.Name}: {ts.Felled} felled{(Pools.HasTrees(w, id) ? "" : ", cleared")}"));
                            break;
                        // By the find's pool, not its name: a find can be called what the shelter in its way is.
                        case ShelterFind sf when w.WaitingShelters.GetValueOrDefault(t, -1) == i && Shelters.At(w, t)?.FromFind != i:
                            Add(t, "shelter find", FindCategory.Structure, null, $"{sf.Name} ({sf.Shelter.Kind}), found, waiting for the tile");
                            break;
                        case ShelterFind sf when !FoundByAnyone(w, id):
                            Add(t, "shelter find", FindCategory.Structure, null, $"{sf.Name} ({sf.Shelter.Kind}), hidden");
                            break;
                        case ShelterFind sf when Shelters.At(w, t) is { } other && other.FromFind != i:
                            Add(t, "shelter find", FindCategory.Structure, null, $"{sf.Name} ({sf.Shelter.Kind}), found, the {other.Name} stands in its place");
                            break;
                        case ShelterFind: break; // found: standing, the shelter's own row says so
                        case CarcassFind cf when !FoundByAnyone(w, id):
                            Add(t, "carcass find", FindCategory.Resource, null, Invariant($"{cf.Name} ({cf.Animal}, {Names.Pct(cf.EatenPct)} eaten if killed), hidden"));
                            break;
                        case PileFind sf when !FoundByAnyone(w, id):
                            Add(t, "pile find", FindCategory.Resource, null, $"{sf.Name}, hidden");
                            break;
                        case CarcassFind or PileFind: break; // found: the carcass or pile's own row says so
                        case SmallGameFind sg:
                            Add(t, "small game find", FindCategory.Resource, null, Invariant($"{sg.Name} (small game x{sg.DensityFactor:0.##}){(FoundByAnyone(w, id) ? "" : ", hidden")}"));
                            break;
                        case SmallGameDen den:
                            Add(t, "small game den", FindCategory.Resource, null, $"{den.Name} ({string.Join(", ", den.Animals)}){(FoundByAnyone(w, id) ? "" : ", hidden")}");
                            break;
                        case ForagePool or TreePool: break; // the skeleton: see the class comment
                        default: throw new InvalidOperationException($"Report has no row for pool {pools[i].GetType().Name}");
                    }
                }
                foreach (var sign in Signs.At(w, t)) AddSign(t, sign);
            }

        string Circled(TileId t) => Fauna.RavensAt(w, t) != null ? ", ravens circling" : "";

        // The signs, as finds. What a pool shows of being worked is its pool row's business, above.
        void AddSign(TileId t, Sign sign)
        {
            long? age = sign.MadeMinute is long made ? w.Minute - made : null;
            switch (sign.Kind)
            {
                case SignKind.Body when sign.LocationFeature.Index != AgentId.Player.Value: // the player is not a find
                    var dead = w.Agent(new AgentId(sign.LocationFeature.Index));
                    Add(t, "body", FindCategory.DeadMatter, age,
                        $"dead {dead.Species} ({dead.Id}), {Remains.StageOf(w, dead).ToString().ToLowerInvariant()}{Circled(t)}", sign.Cause);
                    break;
                case SignKind.Carcass:
                    var c = Carcasses.Find(w, t, sign.LocationFeature.Index)!;
                    Add(t, "carcass", FindCategory.DeadMatter, age,
                        Invariant($"{c.Animal} carcass, {Carcasses.TotalRemainingKg(c):0.0} kg left, {Carcasses.Spoiling(c) * 100:0}% spoiled{Circled(t)}"), sign.Cause);
                    break;
                case SignKind.Bones:
                    var b = Carcasses.Find(w, t, sign.LocationFeature.Index)!;
                    Add(t, "bones", FindCategory.DeadMatter, age, Invariant($"{b.Animal} bones, {Carcasses.TotalRemainingKg(b):0.0} kg"), sign.Cause);
                    break;
                case SignKind.Pile:
                    var pile = w.Tiles[t].Pile!;
                    Add(t, "pile", FindCategory.Resource, age, "pile: " + Items.Describe(pile), sign.Cause);
                    break;
                case SignKind.FirePit:
                    var f = w.Fires[new FireId(sign.LocationFeature.Index)];
                    Add(t, "fire pit", FindCategory.Structure, age, Invariant($"{f.Pit} pit, {Fire.Phase(f)}, charcoal {f.CharcoalKg:0.0} kg"), sign.Cause);
                    break;
                case SignKind.Shelter:
                    var s = Shelters.At(w, t)!;
                    Add(t, "shelter", FindCategory.Structure, age, Invariant($"{s.Name} ({s.Kind}), quality {Names.Pct(Shelters.Quality(s))}"), sign.Cause);
                    break;
                case SignKind.Bedding:
                    Add(t, "bedding", FindCategory.Structure, age, Shelters.Bedding(w, sign.LocationFeature).Name, sign.Cause);
                    break;
                case SignKind.Prints:
                    var p = Tracks.Read(w, t).First(x => (int)x.Maker == sign.LocationFeature.Index);
                    Add(t, "tracks", FindCategory.Sign, age,
                        Invariant($"{Names.Of(p.Maker)} prints, traffic {p.Traffic}, {p.Pattern} {p.Heading}, {Names.Pct(p.FreshnessPct)} fresh"), sign.Cause);
                    break;
                // An edge's one ref is named from its first tile (EdgeId.A), whose other end is east or south.
                case SignKind.Trail:
                    var to = Map.Step(t, sign.LocationFeature.TrailDirection!.Value);
                    Add(t, "trail", FindCategory.Sign, age, $"{Tracks.TierOf(w, t, to)} to {TileIdConverter.Format(to)}", sign.Cause);
                    break;
                case SignKind.Trodden:
                    Add(t, "trodden", FindCategory.Sign, age, Invariant($"trodden ground, {Names.Pct(Ground.Within(w, t).TroddenLevel)}"), sign.Cause);
                    break;
                case SignKind.Grave:
                    Add(t, "grave", FindCategory.DeadMatter, age, $"grave of {Names.Person(w, new AgentId(sign.LocationFeature.Index))} ({sign.LocationFeature.Index})", sign.Cause);
                    break;
                case SignKind.Body: break; // the player
                case SignKind.WorkedGround or SignKind.Grazed or SignKind.Felled or SignKind.Picked: break; // the pool rows, above
                default: throw new InvalidOperationException($"Report has no row for sign {sign.Kind}");
            }
        }

        foreach (var group in Groups(w))
        {
            var a = group[0];
            if (a.Id == AgentId.Player || !Sim.IsAlive(a)) continue; // the dead are signs, above
            string state = a.Mind.Choice?.GetType().Name ?? "deciding";
            Add(a.Tile, Fauna.HasHands(a) ? "person" : "herd", FindCategory.Agent, null, $"{a.Species} x{group.Count}, {state} ({a.Id})");
        }

        rows.Sort((p, q) =>
            p.Tile.CompareTo(q.Tile) is int c and not 0 ? c
            : string.CompareOrdinal(p.Kind, q.Kind) is int k and not 0 ? k
            : string.CompareOrdinal(p.Text, q.Text));
        return rows;
    }

    static bool FoundByAnyone(World w, PoolId id) =>
        w.Agents.Values.Any(a => (a.Mind.Memory as Memory)?.Discovered.Contains(id) == true);

    public static string DumpText(World w) => DumpText(w, Finds(w));

    public static string DumpText(World w, IReadOnlyList<FindRow> finds)
    {
        var sb = new StringBuilder();
        sb.Append(Invariant($"# finds, seed {w.Seed}, minute {w.Minute} (day {w.Minute / 1440}), {finds.Count} rows\n"));
        sb.Append("# tile\tregion\tcategory\tkind\tage_min\tcause\ttext\n");
        foreach (var f in finds)
            sb.Append(Invariant($"{TileIdConverter.Format(f.Tile)}\t{f.RegionX},{f.RegionY}\t{f.Category}\t{f.Kind}\t{(f.AgeMinutes is long a ? a.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-")}\t{f.Cause ?? "-"}\t{f.Text}\n"));
        return sb.ToString();
    }

    /// Reads only: a snow shelter is melted and a carcass decayed on copies.
    public static IReadOnlyList<string> Look(World w, AgentId who)
    {
        var p = w.Agent(who);
        var m = Map.Of(w);
        var lines = new List<string> { Map.Describe(m, p.Tile, w.Minute) + (Map.DiscoveryText(w, p.Tile) is { } text ? $": {text}" : "") };
        foreach (var f in Map.SiteFeatures(w.Seed, m, p.Tile))
            if (f.RevealAtHours == 0 && f is SiteWater { Frozen: true } or SiteSmallGame or SiteCache) // open water is a pool, below
                lines.Add(f switch
                {
                    SiteWater x => Invariant($"water: {x.Name}{(x.Frozen ? Invariant($", ice {x.Ice:0.0}") : "")}"),
                    SiteSmallGame x => $"small game: {string.Join(", ", x.Animals.Select(a => a.Animal))}",
                    SiteCache x => Invariant($"cache: {x.Name}, holds {Caches.Row(x.Cache).CapacityKg:0} kg"),
                    _ => throw new InvalidOperationException($"Look has no line for {f.GetType().Name}"),
                });
        if (Shelters.At(w, p.Tile) is { } shelter) lines.Add($"shelter: {shelter.Name}");
        var pools = Pools.At(w, p.Tile);
        for (int i = 0; i < pools.Count; i++)
        {
            var id = new PoolId(p.Tile, i);
            if (!Pools.Knows(w, who, id)) continue; // what you have not found, you cannot see
            lines.Add(pools[i] switch
            {
                ForagePool => Invariant($"[{i}] forage, density {Pools.ForageDensity(w, id):0.00}"),
                TreePool t => Invariant($"[{i}] {t.Name} ({(Pools.HasTrees(w, id) ? Invariant($"{Names.Pct(Pools.ChopProgressPct(w, id))} cut") : "cleared")})"),
                StockPool s => $"[{i}] {s.Name}: " + string.Join(", ", s.Items.Zip(Pools.UnitsNow(w, id)).Select(x => Invariant($"{x.First.Resource} {x.Second}/{x.First.Units}"))),
                _ => $"[{i}] {pools[i].Name}",
            });
        }
        var tile = w.Tiles.GetValueOrDefault(p.Tile);
        foreach (var c in tile?.Carcasses ?? [])
            lines.Add(Invariant($"carcass {c.Id}: {c.Animal}, {Carcasses.Spoiling(c) * 100:0}% spoiled, {Carcasses.TotalRemainingKg(c):0.0} kg left"));
        if (tile?.Pile is { } pile && !Items.IsEmpty(pile)) lines.Add($"pile: {Items.Describe(pile)}");
        if (Work.HasOpenWater(w, p.Tile)) lines.Add("open water");
        return lines;
    }

    public static DistributionReport Distribution(World w) => Distribution(w, Finds(w));

    /// Regions with no passable ground (the mountain wall) are left out: nothing can be there.
    public static DistributionReport Distribution(World w, IReadOnlyList<FindRow> finds)
    {
        var m = Map.Of(w);
        int rw = (m.Width + RegionTiles - 1) / RegionTiles, rh = (m.Height + RegionTiles - 1) / RegionTiles;
        int cats = Enum.GetValues<FindCategory>().Length;
        var counts = new int[rw, rh, cats];
        foreach (var f in finds) counts[f.RegionX, f.RegionY, (int)f.Category]++;

        var regions = new List<RegionRow>();
        for (int ry = 0; ry < rh; ry++)
            for (int rx = 0; rx < rw; rx++)
            {
                int passable = 0;
                double fuelHours = 0, felledHours = 0;
                bool water = false, shelter = false;
                for (int x = rx * RegionTiles; x < Math.Min(m.Width, (rx + 1) * RegionTiles); x++)
                    for (int y = ry * RegionTiles; y < Math.Min(m.Height, (ry + 1) * RegionTiles); y++)
                    {
                        var t = new TileId(x, y);
                        if (!m.TerrainAt(t).IsPassable()) continue;
                        passable++;
                        var pools = Pools.At(w, t);
                        water |= Work.HasOpenWater(w, t) || pools.Any(p => p is StockPool s && s.Items.Any(i => i.Resource == Resource.Water));
                        var fuel = WorkHourTableHours(w, t);
                        fuelHours += fuel.ByHand;
                        felledHours += fuel.WithAxe;
                        shelter |= Shelters.At(w, t) != null || m.CaveAt(t) != Cave.None || pools.Any(p => p is ShelterFind);
                    }
                if (passable == 0) continue;
                regions.Add(new RegionRow(rx, ry, passable, Enumerable.Range(0, cats).Select(c => counts[rx, ry, c]).ToArray(), water,
                    fuelHours >= MinFuelFireHours, shelter, fuelHours, felledHours));
            }
        var totals = Enumerable.Range(0, cats).Select(c => regions.Sum(r => r.Counts[c])).ToArray();
        if (totals.Sum() != finds.Count) throw new InvalidOperationException($"Distribution counted {totals.Sum()} of {finds.Count} finds");
        return new DistributionReport(regions, totals, Median(regions.Select(r => (double)r.Total)));
    }

    /// The fuel floor (§8): hours of fire an hour's work by hand on each tile of a region must bring in.
    /// The player starts with no axe, so standing trees (and stock that needs one) count apart as
    /// felled fuel and do not hold a region up. Open plain gives about 0.02 an hour, rock less.
    // 12 is a night: a fire kept through twelve dark hours at about a kilo an hour.
    public const double MinFuelFireHours = 12;

    /// Hours of fire an hour's work here brings in now. By hand: forage and stock anyone can take;
    /// with an axe: the trees, and stock that needs a tool (content's only one is an axe).
    public static (double ByHand, double WithAxe) WorkHourTableHours(World w, TileId t)
    {
        var pools = Pools.At(w, t);
        double hours = 0, felled = 0;
        for (int i = 0; i < pools.Count; i++)
        {
            var id = new PoolId(t, i);
            switch (pools[i])
            {
                case ForagePool f:
                    hours += Pools.ForageDensity(w, id) * TableHoursPerDensity(f);
                    break;
                case TreePool tree when Pools.HasTrees(w, id):
                    felled += TreeTableHours(tree.Wood) / (tree.MinutesToFell / 60.0);
                    break;
                case StockPool s when s.Items.Any(x => Fire.IsFuel(x.Resource)):
                    var units = Pools.UnitsNow(w, id);
                    double byHand = 0, withAxe = 0;
                    for (int k = 0; k < s.Items.Count; k++)
                        if (Fire.IsFuel(s.Items[k].Resource))
                        {
                            double fire = Fire.TableHours(s.Items[k].Resource, units[k] * s.Items[k].KgPerUnit);
                            if (s.Items[k].RequiresTool == null) byHand += fire;
                            else withAxe += fire;
                        }
                    double stockHours = Math.Max(1, s.Items.Max(x => x.Units) * s.MinutesPerUnit / 60.0); // a small stock gives all it has
                    hours += byHand / stockHours;
                    felled += withAxe / stockHours;
                    break;
            }
        }
        return (hours, felled);
    }

    static double TableHoursPerDensity(ForagePool f) =>
        FireFactors.GetValue(f, p => new(p.Items.Where(x => Fire.IsFuel(x.Resource))
            .Sum(item => item.Abundance * Fire.TableHours(item.Resource, (item.MinKg + item.MaxKg) / 2)))).Value;

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ForagePool, System.Runtime.CompilerServices.StrongBox<double>> FireFactors = new();

    /// One felled tree's fire: Pools.Chop's yield at the middle of each of its draws (Pools.Felled).
    internal static double TreeTableHours(Resource? wood)
    {
        var f = Pools.Felled;
        IReadOnlyList<(Resource Wood, double Share)> woods = wood is Resource r ? [(r, 1.0)] : f.MixedWood;
        double firewood = woods.Sum(m => m.Share * f.Firewood.MiddleCount() * Fire.TableHours(m.Wood, f.FirewoodKg[m.Wood]));
        return firewood + f.Sticks.MiddleCount() * Fire.TableHours(Resource.Stick, f.Sticks.MiddleKg())
            + f.Tinder.MiddleCount() * Fire.TableHours(Resource.Tinder, f.Tinder.MiddleKg());
    }

    static double Median(IEnumerable<double> values)
    {
        var v = values.OrderBy(x => x).ToList();
        if (v.Count == 0) return 0;
        return v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2;
    }

    public static string DistributionText(World w, DistributionReport d)
    {
        var sb = new StringBuilder();
        var cats = Enum.GetValues<FindCategory>();
        sb.Append(Invariant($"# distribution, seed {w.Seed}, day {w.Minute / 1440}, {d.Total} finds in {d.Regions.Count} regions of {RegionTiles}x{RegionTiles}\n"));
        foreach (var c in cats) sb.Append(Invariant($"{c,-11} {d.Totals[(int)c],6}  {d.Pct(c) * 100,5:0.0}%\n"));
        sb.Append(Invariant($"dead matter <= {Names.Pct(MaxDeadMatterPct)}: {(d.DeadMatterOk ? "PASS" : "FAIL")}\n"));
        sb.Append(Invariant($"resources >= {Names.Pct(MinResourcePct)}: {(d.ResourceOk ? "PASS" : "FAIL")}\n"));
        int few = d.Regions.Count(d.TooFew), many = d.Regions.Count(d.TooMany);
        sb.Append(Invariant($"median finds/region {d.MedianFinds:0.#}: {few} below {MinRegionFactor:0.##}x, {many} above {MaxRegionFactor:0.#}x\n"));
        sb.Append(Invariant($"floors failing: water {d.Regions.Count(r => !r.Water)}, fuel (under {MinFuelFireHours:0} h of fire by hand) {d.Regions.Count(r => !r.Fuel)}, shelter {d.Regions.Count(r => !r.Shelter)} of {d.Regions.Count}\n"));
        sb.Append(Invariant($"populations: {string.Join(", ", Populations(w).Select(p => $"{p.Species} {p.Animals} in {p.Herds}"))}\n"));
        sb.Append("\nregion  tiles " + string.Join(" ", cats.Select(c => Invariant($"{Short(c),5}"))) + " total  floors(water fuel shelter) fuel_h felled_h count\n");
        foreach (var r in d.Regions)
            sb.Append(Invariant($"{r.X,2},{r.Y,-2}  {r.PassableTiles,5} ") + string.Join(" ", r.Counts.Select(n => Invariant($"{n,5}")))
                + Invariant($" {r.Total,5}  {Flag(r.Water)} {Flag(r.Fuel)} {Flag(r.Shelter)} {r.FuelFireHours,7:0.0} {r.FelledFireHours,8:0.0}  {(d.TooFew(r) ? "LOW" : d.TooMany(r) ? "HIGH" : "ok")}\n"));
        return sb.ToString();
    }

    static readonly string[] ShortNames = ["dead", "res", "struc", "sign", "agent"]; // FindCategory order
    static string Short(FindCategory c) => ShortNames[(int)c];

    static string Flag(bool ok) => ok ? "y" : "N";

    /// A first hour on fresh good ground should bring in about this much of these (the recipes spec's Foraging).
    public static readonly IReadOnlyList<HaulTarget> HaulTargets =
    [
        new(Resource.PlantFiber, "Forest", 0.300), new(Resource.BirchBark, "Forest", 0.200), new(Resource.WillowBark, "Marsh", 0.100),
        new(Resource.PineResin, "Forest", 0.030), new(Resource.Flint, "Rock", 0.050),
    ];

    public const double HaulTolerancePct = 0.2;
    public const int HaulDayHours = 8;
    public const int HaulSampleHours = 1000;
    /// An everyday item's foraged inputs should take about an hour, a camp comfort's about half a day.
    public const double EverydayHours = 1, ComfortHours = HaulDayHours / 2.0;

    /// Every ground a person forages unaided: each passable terrain's table at its base density, and the caves'.
    public static IReadOnlyList<(string Ground, ForagePool Pool)> HaulGrounds() =>
    [
        .. Enum.GetValues<Terrain>().Where(t => t.IsPassable() && t.Row().Forage != null)
            .Select(t => (t.ToString(), Pool(t.Row().Forage!))),
        .. new[] { Cave.Entrance, Cave.Floor }.Select(c => ($"Cave{c}", Pool(c.Row().Forage))),
    ];

    static ForagePool Pool(ForageRef f)
    {
        var table = Content.Tables.Forage[f.Table];
        return new("forage", f.Density, table.Items, table.Pasture);
    }

    /// What a first hour and a day bring in of each thing on each ground, fresh, General focus, a healthy unskilled
    /// searcher: the forecast (Pools.ExpectedForageByMinute) and a sample of hours on the seed's own draws.
    public static IReadOnlyList<HaulRow> Haul(int seed)
    {
        var rows = new List<HaulRow>();
        foreach (var (ground, pool) in HaulGrounds())
        {
            Dictionary<Resource, double> hour = [], day = [];
            int minute = 0;
            foreach (var kg in Pools.ExpectedForageByMinute(pool, pool.Density))
            {
                if (++minute == 60) hour = new(kg);
                if (minute == HaulDayHours * 60) { day = new(kg); break; }
            }
            var sampled = SampledHour(pool, seed, ground);
            foreach (var r in pool.Items.Select(i => i.Resource).Distinct())
                rows.Add(new HaulRow(ground, r, hour[r], sampled.GetValueOrDefault(r), day[r],
                    HaulTargets.FirstOrDefault(t => t.Resource == r && t.Ground == ground)?.Kg));
        }
        return rows;
    }

    /// The mean of HaulSampleHours fresh first hours through Pools.Forage, one luck each, as a search rolls it.
    static Dictionary<Resource, double> SampledHour(ForagePool pool, int seed, string ground, ForageFocus focus = ForageFocus.General)
    {
        var (w, id) = HaulWorld(pool, seed);
        var rng = Rng.ForSystem(seed, "haul " + ground + (focus == ForageFocus.General ? "" : " " + focus));
        var kg = new Dictionary<Resource, double>();
        for (int h = 0; h < HaulSampleHours; h++)
        {
            w.Tiles.Clear();
            double luck = Pools.RollLuck(rng);
            for (int m = 0; m < 60; m++, w.Minute++)
                foreach (var (r, found) in Pools.Forage(w, id, 1 / 60.0, rng, luck, focus)) kg[r] = kg.GetValueOrDefault(r) + found / HaulSampleHours;
        }
        return kg;
    }

    static (World World, PoolId Id) HaulWorld(ForagePool pool, int seed)
    {
        var tile = new TileId(0, 0);
        return (new World { Seed = seed, PoolCache = new() { [tile] = [pool] } }, new PoolId(tile, 0));
    }

    /// A day's foraging for food: this many hours of it, the rest of the day resting.
    public const int HaulFoodHours = 7;

    /// The day's burn is a healthy person's at the sim's factors for foraging and resting. In-focus finds are all kept.
    public static FoodHaul HaulFood(int seed)
    {
        var pool = HaulGrounds().Single(g => g.Ground == nameof(Terrain.Forest)).Pool;
        static double Kcal(IReadOnlyDictionary<Resource, double> kg) =>
            kg.Where(k => Items.Resources[k.Key].Category == ResourceCategory.Food).Sum(k => k.Value * Items.Resources[k.Key].KcalPerKg);
        double ForecastHour(ForageFocus focus) => Kcal(Pools.ExpectedForageByMinute(pool, pool.Density, focus: focus).Skip(59).First());
        var (w, id) = HaulWorld(pool, seed);
        var body = BodyState.BaselineHuman();
        double forageFactor = Sim.ActivityFactor(w, id.Tile, new Gather(AgentId.Player, id.Index, ForageFocus.Food));
        double restFactor = Sim.ActivityFactor(w, id.Tile, new Rest(AgentId.Player));
        double burnKcal = (Body.MetabolismKcalPerDay(body, forageFactor) * HaulFoodHours + Body.MetabolismKcalPerDay(body, restFactor) * (24 - HaulFoodHours)) / 24;
        return new FoodHaul(ForecastHour(ForageFocus.General), ForecastHour(ForageFocus.Food),
            Kcal(SampledHour(pool, seed, nameof(Terrain.Forest), ForageFocus.Food)), burnKcal);
    }

    /// Everyday things and camp comforts: recipe inputs (first alternatives), or the spec's where no recipe is yet.
    public static IReadOnlyList<HaulNeed> HaulNeeds()
    {
        HaulNeed FromRecipe(string id, double budget)
        {
            var recipe = Recipes.All.Single(r => r.Id == id);
            return new(recipe.Name, "recipe", [.. recipe.Materials.Select(m => new HaulInput(m.AnyOf[0], m.Kg, m.Count))], budget);
        }
        HaulNeed FromSpec(string name, double budget, params HaulInput[] inputs) => new(name, "spec", inputs, budget);
        return
        [
            FromRecipe("cordage", EverydayHours),
            FromRecipe("torch", EverydayHours), FromRecipe("resin_torch", EverydayHours),
            FromRecipe("small_pouch", EverydayHours),
            FromSpec("Simple snare", EverydayHours, new(Resource.Stick, 0, 1), new(Resource.PlantFiber, 0.030, 0)),
            FromSpec("Net", ComfortHours, new(Resource.PlantFiber, 0.200, 0), new(Resource.Stick, 0, 2)),
            FromRecipe("padded_bedding", ComfortHours), FromRecipe("moss_bedding", ComfortHours),
        ];
    }

    /// On the one ground giving all soonest, else each input on its best in turn; infinite past a day. A hide is left out.
    public static HaulNeedRow HaulHours(HaulNeed need)
    {
        var grounds = HaulGrounds();
        var foraged = need.Inputs.Where(i => grounds.Any(g => Row(g.Pool, i.Resource) != null)).ToList();
        var others = need.Inputs.Except(foraged).Select(i => i.Resource.ToString()).ToList();
        var best = grounds.Select(g => (g.Ground, Minutes: MinutesFor(g.Pool, foraged))).MinBy(g => g.Minutes);
        if (best.Minutes < int.MaxValue) return new HaulNeedRow(need, best.Minutes / 60.0, best.Ground, others);
        double minutes = 0;
        var where = new List<string>();
        foreach (var input in foraged)
        {
            var b = grounds.Select(g => (g.Ground, Minutes: MinutesFor(g.Pool, [input]))).MinBy(g => g.Minutes);
            minutes += b.Minutes == int.MaxValue ? double.PositiveInfinity : b.Minutes;
            where.Add(b.Ground);
        }
        return new HaulNeedRow(need, minutes / 60.0, string.Join("+", where.Distinct()), others);
    }

    static ForageItem? Row(ForagePool pool, Resource r) => pool.Items.FirstOrDefault(i => i.Resource == r);

    /// A piece counts as its row's middle weight.
    static int MinutesFor(ForagePool pool, IReadOnlyList<HaulInput> inputs)
    {
        if (inputs.Count == 0) return 0;
        if (inputs.Any(i => Row(pool, i.Resource) == null)) return int.MaxValue;
        var needKg = inputs.GroupBy(i => i.Resource)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Count > 0 ? i.Count * (Row(pool, i.Resource)!.MinKg + Row(pool, i.Resource)!.MaxKg) / 2 : i.Kg));
        int minute = 0;
        foreach (var kg in Pools.ExpectedForageByMinute(pool, pool.Density))
        {
            minute++;
            if (needKg.All(n => kg[n.Key] >= n.Value)) return minute;
            if (minute >= 24 * 60) return int.MaxValue;
        }
        return int.MaxValue;
    }

    public static string HaulText(int seed)
    {
        var sb = new StringBuilder();
        sb.Append(Invariant($"# haul, seed {seed}: fresh ground at its terrain's base density, General focus, a healthy unskilled searcher\n"));
        sb.Append(Invariant($"# hour: the forecast's first hour; sampled: the mean of {HaulSampleHours} first hours on the seed's draws; day: {HaulDayHours} h on one tile, thinning\n"));
        sb.Append(Invariant($"# a target is met within {Names.Pct(HaulTolerancePct)}\n"));
        sb.Append("ground       resource          hour_g  sampled_g    day_g  target_g\n");
        foreach (var r in Haul(seed))
            sb.Append(Invariant($"{r.Ground,-12} {r.Resource,-16} {r.HourKg * 1000,7:0} {r.SampledHourKg * 1000,10:0} {r.DayKg * 1000,8:0}")
                + (r.TargetKg is double t ? Invariant($"  {t * 1000,8:0}  {(r.Ok ? "ok" : Math.Min(r.HourKg, r.SampledHourKg) < t ? "LOW" : "HIGH")}") : "") + "\n");
        sb.Append("\nneed                  from    hours  budget  ground           not foraged\n");
        foreach (var need in HaulNeeds())
        {
            var row = HaulHours(need);
            sb.Append(Invariant($"{need.Name,-22} {need.Source,-6} {(double.IsInfinity(row.Hours) ? " > 24" : Invariant($"{row.Hours,6:0.00}")),6} {need.BudgetHours,7:0.0}  {row.Ground,-16} {(row.Others.Count == 0 ? "-" : string.Join(", ", row.Others))}  {(row.Ok ? "ok" : "OVER")}\n"));
        }
        var food = HaulFood(seed);
        sb.Append(Invariant($"\n# food: a fresh Forest hour; the day is {HaulFoodHours} food-focused hours, each on a fresh tile, and {24 - HaulFoodHours} resting\n"));
        sb.Append("                       forecast  sampled\n");
        sb.Append(Invariant($"hour, general kcal     {food.GeneralHourKcal,8:0}\n"));
        sb.Append(Invariant($"hour, food focus kcal  {food.FocusedHourKcal,8:0} {food.SampledFocusedHourKcal,8:0}\n"));
        sb.Append(Invariant($"day, food focus kcal   {food.DayKcal,8:0} {food.SampledDayKcal,8:0}\n"));
        sb.Append(Invariant($"day's burn kcal        {food.BurnKcal,8:0}  {(food.Ok ? "ok" : Math.Min(food.DayKcal, food.SampledDayKcal) < food.BurnKcal ? "LOW" : "HIGH")}\n"));
        return sb.ToString();
    }

    public static IReadOnlyList<PopulationRow> Populations(World w) =>
        Groups(w).Where(g => g[0].Id != AgentId.Player && Sim.IsAlive(g[0]))
            .GroupBy(g => g[0].Species).OrderBy(s => s.Key)
            .Select(s => new PopulationRow(s.Key, s.Count(), s.Sum(g => g.Count)))
            .ToList();

    static IEnumerable<List<Agent>> Groups(World w) => w.Agents.Values.Select(a => a.Tile).Distinct().Order().SelectMany(t => Company.GroupsAt(w, t));

    public static IReadOnlyList<CurvePoint> Curve(World w, int days, int chunkDays)
    {
        if (chunkDays <= 0 || days <= 0 || days % chunkDays != 0)
            throw new ArgumentException($"Curve needs days ({days}) a positive multiple of chunkDays ({chunkDays})");
        var points = new List<CurvePoint>();
        int startDay = (int)(w.Minute / 1440);
        for (int d = chunkDays; d <= days; d += chunkDays)
        {
            Sim.Advance(w, chunkDays * 1440);
            points.Add(new CurvePoint(startDay + d, Populations(w)));
        }
        return points;
    }

    public static string CurveText(IReadOnlyList<CurvePoint> curve)
    {
        var species = curve.SelectMany(p => p.Populations.Select(r => r.Species)).Distinct().OrderBy(s => s).ToList();
        var sb = new StringBuilder("day  " + string.Join(" ", species.Select(s => $"{s,11}")) + "\n");
        foreach (var p in curve)
            sb.Append(Invariant($"{p.Day,4} ") + string.Join(" ", species.Select(s => Invariant($"{p.Populations.FirstOrDefault(r => r.Species == s)?.Animals ?? 0,11}"))) + "\n");
        return sb.ToString();
    }
}
