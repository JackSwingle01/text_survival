namespace Survival;

public enum PitType { Open, Mound, Stone }

/// Derived from FireState, never stored.
public enum FirePhase { Cold, Igniting, Building, Roaring, Steady, Low, Embers }

/// A class, not a struct: the reader builds a struct row from its parameterless constructor and would take a
/// missing field as 0.
public sealed record FuelProps(double PeakTempF, double BurnRateKgPerHour, double MinFireTempF, double IgnitionBonusPct);

/// Pit null: none yet, and NewPit is the type it would have.
/// Reckoned: a person's judgement, not a timing: the fire's start is stepped until what will catch has, the rest reckoned.
public sealed record FireAsk(FireState? Pit, PitType NewPit, Inventory Fuel, ToolType? Starter, double HoursWanted, int FirecraftLevel = 0, double DexterityPct = 1.0,
    bool Reckoned = false, double WindLevel = 0);

/// Bridge: fuel on offer never gets hot enough to catch. Hours: everything catches, and it is not enough.
public enum FireNeedKind { Starter, Tinder, Bridge, Hours }

/// What a fire forecast says must be added: any one of AnyOf, Kg of the first.
public sealed record FireNeed(FireNeedKind Kind, IReadOnlyList<Resource> AnyOf, double Kg);

public readonly record struct FuelToAdd(Resource Fuel, double Kg);

public sealed record FireStrike(Resource Tinder, double TinderKg, double KindlingKg);

/// StrikePct is 1 when the pit burns or glows. LeastHeatF is against 0 °F air.
/// Missing is empty when the hours reach those wanted or nothing could help.
public sealed record FireForecast(double StrikePct, double Hours, double LeastHeatF, IReadOnlyList<FireNeed> Missing, FuelToAdd? Next, FireStrike? Strike);

public sealed record PitProps(int Room, double MaxFuelKg, double WindProtectionLevel, double FuelEfficiencyFactor);

/// What flame does to an animal's resolve, read by Combat.FireDeterrence.
public sealed record DeterrenceProps(double FireFear, double TorchIntensityPct, double FullIntensityHeatF, double FullWithinM);

/// A fire pit on a tile, or a torch carried by an agent. A torch leaves the two-mass fields unused.
public sealed class FireState
{
    public required TileId Tile { get; set; }
    public PitType Pit { get; set; }
    // Sorted, so the sums add up in one order however the fuels came and went.
    public SortedDictionary<Resource, double> UnburnedKg { get; init; } = [];
    public SortedDictionary<Resource, double> BurningKg { get; init; } = [];
    /// Each fuel's wetness, waiting and burning alike, mixed by weight as it goes on; null while it is all dry.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SortedDictionary<Resource, double>? WetLevel { get; set; }
    public bool HasEmbers { get; set; }
    public double EmberDurationHours { get; set; }
    public double EmberHoursRemaining { get; set; }
    public double EmberStartTempF { get; set; }
    public double LastBurningTempF { get; set; }
    public double BurnedSinceLitKg { get; set; }
    public double CharcoalKg { get; set; }
    public AgentId? CarriedBy { get; set; }
    public double TorchMinutesLeft { get; set; }
    /// Who struck this fire, until it is sure to take a log or goes out; Fire.PayLighter pays their Firecraft then.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AgentId? LitBy { get; set; }
    /// A pit: who made it, by lighting the first fire in it or digging it. Null on a carried torch.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Cause? Cause { get; init; }
    internal BurnForecast? KnownBurn;
}

/// Fire.MinutesItWillBurn's last answer, never saved: true while the fuel stands as recorded, since Fire.Tick carries it down.
/// LightTiles: how far it lights each minute from when it was first forecast; the last Minutes of them are to come.
readonly record struct BurnForecast(int Minutes, double[] LightTiles, double UnburnedKg, double BurningKg, double BurnedSinceLitKg, double WetLevels, PitType Pit, double WindLevel)
{
    public static BurnForecast Of(FireState f, int minutes, double[] lightTiles, double windLevel) =>
        new(minutes, lightTiles, Fire.UnburnedKg(f), Fire.BurningKg(f), f.BurnedSinceLitKg, f.WetLevel?.Values.Sum() ?? 0, f.Pit, windLevel);
    public bool Holds(FireState f, double windLevel) => this == Of(f, Minutes, LightTiles, windLevel);
}

public static class Fire
{
    /// A fuel as a fire takes it: how long a kilo burns, how hot, and whether it catches a spark.
    public static IEnumerable<Fact> Facts(Resource r)
    {
        if (Tinders.Contains(r)) yield return new("Tinder", "catches a spark");
        if (!Props.TryGetValue(r, out var p)) yield break;
        yield return new("Burns", $"{Names.Hours(FuelHours(r, 1))} a kg, up to {p.PeakTempF:0}°F");
        if (p.MinFireTempF > 0) yield return new("Needs a fire of", $"{p.MinFireTempF:0}°F");
    }

    public static readonly IReadOnlyDictionary<Resource, FuelProps> Props = Content.Tables.Fuels;
    static readonly IReadOnlyDictionary<PitType, PitProps> Pits = Content.Tables.Pits;
    public static readonly DeterrenceProps Deterrence = Content.Tables.Deterrence;

    public static bool IsFuel(Resource r) => Props.ContainsKey(r) && !IsTinder(r);

    /// The most a pit takes at once. Tinder only starts a fire: a strike's worth onto embers, and none otherwise.
    public static double MostKg(FireState pit, Resource r) => IsFuel(r) ? MaxFuelKg(pit.Pit) : IsTinder(r) && pit.HasEmbers ? Verbs.TinderKg : 0;

    /// Catches only from a fire already burning: what a fire is kept going on, not what lights it.
    public static bool NeedsAFireGoing(Resource r) => Props.TryGetValue(r, out var p) && p.MinFireTempF > 0;

    const double BaseCatchRateKgPerMinute = 0.05;
    const double CharcoalYieldPct = 0.04;
    const double TorchFadeMinutes = 60;

    public static int Room(PitType pit) => Pits[pit].Room;
    public static double MaxFuelKg(PitType pit) => Pits[pit].MaxFuelKg;
    public static double WindProtectionLevel(PitType pit) => Pits[pit].WindProtectionLevel;
    /// Starting value.
    const double GaleFanDelta = 0.65;
    static double FanFactor(double windLevel) => 1 + windLevel * GaleFanDelta;

    public static double WindLevelAt(World world, TileId tile, PitType pit) =>
        Exposure.PitWindLevel(world, tile, WindProtectionLevel(pit));

    static double FuelEfficiencyFactor(PitType pit) => Pits[pit].FuelEfficiencyFactor;

    public static double UnburnedKg(FireState f) => f.UnburnedKg.Values.Sum();
    public static double BurningKg(FireState f) => f.BurningKg.Values.Sum();
    public static double TotalKg(FireState f) => UnburnedKg(f) + BurningKg(f);
    public static bool IsActive(FireState f) => f.CarriedBy != null ? f.TorchMinutesLeft > 0 : BurningKg(f) > 0;

    public static FirePhase Phase(FireState f)
    {
        double burning = BurningKg(f);
        if (f.HasEmbers) return FirePhase.Embers;
        if (burning <= 0) return FirePhase.Cold;
        if (burning < 0.5) return FirePhase.Igniting;
        if (UnburnedKg(f) > burning * 0.5) return FirePhase.Building;
        if (burning > 4.0) return FirePhase.Roaring;
        if (burning > 1.5) return FirePhase.Steady;
        return FirePhase.Low;
    }

    public static bool Burns(FirePhase? phase) => phase is not (null or FirePhase.Cold or FirePhase.Embers);

    /// Combustion temperature, not heat felt.
    public static double TemperatureF(FireState f)
    {
        if (f.HasEmbers) return EmberTemperatureF(f);
        return BurningKg(f) > 0 ? ActiveTemperatureF(f) : 0;
    }

    static double ActiveTemperatureF(FireState f)
    {
        double burning = BurningKg(f);
        return burning > 0 ? Weighted(f, fuel => PeakTempF(f, fuel), fallback: 450) * TempSizeFactor(burning) : 0;
    }

    static double TempSizeFactor(double burningKg) =>
        burningKg < 0.5 ? 0.5 : burningKg < 1.0 ? 0.7 : burningKg < 2.0 ? 0.85 : burningKg < 4.0 ? 1.0 : 1.1;

    /// The hottest flame, not the mass-weighted mean: new fuel catches off the burning oak beside it, so
    /// tinder thrown on a hot fire never stops it taking bone.
    public static double CatchTemperatureF(FireState f)
    {
        if (f.HasEmbers) return EmberTemperatureF(f);
        double burning = BurningKg(f);
        return burning > 0 ? f.BurningKg.Where(x => x.Value > 0).Max(x => Props[x.Key].PeakTempF) * TempSizeFactor(burning) : 0;
    }

    static double PeakTempF(FireState f, Resource fuel) => Props[fuel].PeakTempF * Wetness.HeatFactor(WetLevel(f, fuel));

    public static double WetLevel(FireState f, Resource fuel) => f.WetLevel?.GetValueOrDefault(fuel) ?? 0;

    static double EmberTemperatureF(FireState f)
    {
        if (f.EmberDurationHours <= 0) return Math.Max(200, f.EmberStartTempF * 0.3);
        return f.EmberStartTempF * Math.Sqrt(f.EmberHoursRemaining / f.EmberDurationHours);
    }

    /// From the lowest fuel up, so equal values average exactly: an ulp can tip a whole ember minute.
    static double Weighted(FireState f, Func<Resource, double> prop, double fallback)
    {
        if (f.BurningKg.Count == 0) return fallback;
        double lowest = f.BurningKg.Keys.Min(prop);
        double mass = 0, sum = 0;
        foreach (var (fuel, kg) in f.BurningKg) { sum += (prop(fuel) - lowest) * kg; mass += kg; }
        return mass > 0 ? lowest + sum / mass : fallback;
    }

    static readonly (double FromKg, double Factor)[] BurnSizeBands = [(7.0, 1.2), (4.0, 1.1), (1.5, 1.0), (0, 0.9)];

    static double BurnSizeFactor(double burningKg) => BurnSizeBands.First(b => burningKg >= b.FromKg).Factor;

    /// Kg an hour before the stone pit's efficiency: mass-weighted mean table rate at the fire's size.
    public static double BurnRateKgPerHour(FireState f)
    {
        double burning = BurningKg(f);
        return burning > 0 ? Weighted(f, fuel => Props[fuel].BurnRateKgPerHour, fallback: 1.0) * BurnSizeFactor(burning) : 0;
    }

    /// What someone judging how long wood will last reckons with, inside BurnSizeFactor's range.
    public const double ReckonedBurnSizeFactor = 1.1;

    public static double EmberHoursLeft(FireState f) => f.HasEmbers ? f.EmberHoursRemaining : 0;

    // Reckoned as a woodpile is judged: ignores a stone pit's efficiency and a small fire's slower burn; both under 15%.
    public static double FuelHours(Resource fuel, double kg) => TableHours(fuel, kg) / ReckonedBurnSizeFactor;

    public static double KgFor(Resource fuel, double hours) => hours * ReckonedBurnSizeFactor * Props[fuel].BurnRateKgPerHour;

    /// Hours kg of fuel lasts at its table rate, before the fire's size and pit: what a report compares fuel by.
    public static double TableHours(Resource fuel, double kg) => kg / Props[fuel].BurnRateKgPerHour;

    /// Radiant heat in °F added to the ambient temperature. Embers radiate too.
    public static double HeatOutputF(FireState f, double ambientF)
    {
        if (f.CarriedBy != null)
            return f.TorchMinutesLeft > 0 ? 3.0 + 2.0 * Math.Min(1, f.TorchMinutesLeft / TorchFadeMinutes) : 0;
        double differentialF = TemperatureF(f) - ambientF;
        if (differentialF <= 0) return 0;
        return differentialF / 50.0 * Math.Sqrt(Math.Max(BurningKg(f), 0.5));
    }

    /// For what fears flame: measured against 0 °F air, so it is the flame's own, not the weather's. Embers give none.
    public static double IntensityPct(FireState f) =>
        !IsActive(f) || f.HasEmbers ? 0
        : f.CarriedBy != null ? Deterrence.TorchIntensityPct
        : Math.Min(1, HeatOutputF(f, ambientF: 0) / Deterrence.FullIntensityHeatF);

    public readonly record struct Flame(AgentId? Holder, double IntensityPct);

    public static List<Flame> FlamesOn(World world, TileId tile)
    {
        var flames = new List<Flame>();
        foreach (var f in world.Fires.Values)
        {
            if (!OnTile(world, f, tile)) continue;
            if (IntensityPct(f) is double pct and > 0) flames.Add(new Flame(f.CarriedBy, pct));
        }
        return flames;
    }

    static bool OnTile(World world, FireState f, TileId tile) => PlaceOf(world, f) == tile;

    /// A torch's own Tile is set at the start of each minute it burns, so it is placed by its living carrier, and nowhere without one.
    static TileId? PlaceOf(World world, FireState f) =>
        f.CarriedBy is not AgentId carrier ? f.Tile
        : world.Agents.TryGetValue(carrier, out var a) && Sim.IsAlive(a) ? a.Tile : null;

    /// PitHeatF is flames' radiant heat, before activity proximity; TorchHeatF warms only the carrier. ShelterHeatF,
    /// the heat a shelter holds in beyond the open air's share, is withheld with the radiant heat as someone warms to a
    /// sweat, since they can step out of hot air.
    public readonly record struct Warmth(double AirHeatF, double PitHeatF, double TorchHeatF, double WindProtectionLevel, double ShelterHeatF = 0);

    const double OpenAirHeatPct = 0.4;

    /// Walls keep wind off only while the pit burns.
    internal readonly record struct FiresAround(List<FireState> Pits, double TorchHeatF, double WallsLevel);

    internal static FiresAround Around(World world, TileId tile, AgentId? holder)
    {
        double torchHeatF = 0;
        var pits = new List<FireState>();
        foreach (var f in world.Fires.Values)
        {
            if (holder != null && f.CarriedBy == holder) torchHeatF += HeatOutputF(f, 0);
            else if (f.CarriedBy == null && f.Tile == tile) pits.Add(f);
        }
        return Of(pits, torchHeatF);
    }

    internal static FiresAround Beside(FireState? pit) => Of(pit == null ? [] : [pit], 0);

    static FiresAround Of(List<FireState> pits, double torchHeatF)
    {
        var burning = pits.Where(IsActive).ToList();
        return new FiresAround(pits, torchHeatF, burning.Count == 0 ? 0 : burning.Max(f => WindProtectionLevel(f.Pit)));
    }

    internal static Warmth WarmthAgainst(FiresAround fires, double ambientF, double insulation)
    {
        // Open air carries 60% of the heat away; a shelter's insulation keeps more of it in.
        double heldPct = Math.Clamp(insulation + OpenAirHeatPct, OpenAirHeatPct, 1.0);
        double heatF = fires.Pits.Sum(f => HeatOutputF(f, ambientF));
        double airHeatF = heatF * OpenAirHeatPct, shelterHeatF = heatF * heldPct - airHeatF;
        double pitHeatF = fires.Pits.Where(IsActive).Sum(f => HeatOutputF(f, ambientF + airHeatF + shelterHeatF));
        return new Warmth(airHeatF, pitHeatF, fires.TorchHeatF, fires.WallsLevel, shelterHeatF);
    }

    const double CampfireLightTiles = 4, CampfireHeatF = 30, TorchReachTiles = 2;
    /// No finer, so what a steady fire lights holds still.
    const double LightStepTiles = 0.5;

    /// Light spreads over the square of the distance, so its reach goes by the root of the heat.
    public static double LightTiles(FireState f) =>
        !IsActive(f) || f.HasEmbers ? 0
        : f.CarriedBy != null ? TorchReachTiles
        : Math.Max(LightStepTiles, LightStepTiles * Math.Round(CampfireLightTiles * Math.Sqrt(HeatOutputF(f, ambientF: 0) / CampfireHeatF) / LightStepTiles));

    internal static List<Firelight> Lights(World world)
    {
        var lights = new List<Firelight>();
        foreach (var f in world.Fires.Values)
            if (LightTiles(f) is double reach and > 0 && PlaceOf(world, f) is TileId tile) lights.Add(new(tile, reach));
        return lights;
    }

    /// A flame to light a torch from: flames on the tile, or a lit torch in hand.
    public static bool HasLight(World world, AgentId who)
    {
        var tile = world.Agent(who).Tile;
        bool lit = false;
        foreach (var f in world.Fires.Values)
        {
            if (f.CarriedBy != who && (f.CarriedBy != null || f.Tile != tile)) continue;
            lit |= IsActive(f);
        }
        return lit;
    }

    public static bool HoldsLitTorch(World world, AgentId who) => TorchLightTiles(world, who) > 0;

    public static double TorchLightTiles(World world, AgentId who)
    {
        foreach (var f in world.Fires.Values)
            if (f.CarriedBy == who && IsActive(f)) return LightTiles(f);
        return 0;
    }

    /// Here, so work and fire both read it without depending on each other.
    public static AbilityContext AbilityContextFor(World world, Agent agent) =>
        new(Items.EncumbrancePct(agent), 1 - Weather.SeeingPct(world, agent.Tile));

    public static FireId? PitAt(World world, TileId tile)
    {
        foreach (var (id, f) in world.Fires)
            if (f.CarriedBy == null && f.Tile == tile) return id;
        return null;
    }

    public static FireState? CurrentPitAt(World world, TileId tile) => PitAt(world, tile) is FireId id ? world.Fires[id] : null;

    public static bool CanAddFuel(FireState f, Resource fuel) =>
        TotalKg(f) < MaxFuelKg(f.Pit) && CatchTemperatureF(f) >= Props[fuel].MinFireTempF;

    /// Fuel catches over time; hot embers relight at once. Returns the kg added, no more than the pit has room for; 0 when refused.
    /// wetLevel: how wet it goes on, mixed by weight into the same fuel already there.
    public static double AddFuel(FireState f, Resource fuel, double kg, double wetLevel = 0)
    {
        if (kg <= 0) throw new ArgumentOutOfRangeException(nameof(kg), kg, "Fuel mass must be positive");
        if (!CanAddFuel(f, fuel)) return 0;
        double added = Math.Min(kg, MaxFuelKg(f.Pit) - TotalKg(f));
        double had = f.UnburnedKg.GetValueOrDefault(fuel) + f.BurningKg.GetValueOrDefault(fuel);
        SetWetLevel(f, fuel, (had * WetLevel(f, fuel) + added * wetLevel) / (had + added));
        f.UnburnedKg[fuel] = f.UnburnedKg.GetValueOrDefault(fuel) + added;

        if (f.HasEmbers && EmberTemperatureF(f) >= Props[fuel].MinFireTempF)
        {
            Transfer(f, fuel, added);
            f.HasEmbers = false;
            f.EmberHoursRemaining = 0;
            f.EmberDurationHours = 0;
        }
        return added;
    }

    static void SetWetLevel(FireState f, Resource fuel, double level)
    {
        if (level > 0) (f.WetLevel ??= [])[fuel] = Math.Min(1, level);
        else if (f.WetLevel != null && f.WetLevel.Remove(fuel) && f.WetLevel.Count == 0) f.WetLevel = null;
    }

    /// Fuel in the pit dries by the one rule in its own fire's heat, reckoned in freezing still
    /// air: the burn knows no weather, so a forecast of it is the minutes it will find. A fuel all gone takes its wetness.
    static void Dry(FireState f)
    {
        if (f.WetLevel == null) return;
        double perMinute = Wetness.DryingPerHour(HeatOutputF(f, ambientF: 32), airF: 32, windLevel: 0, falling: false) / 60;
        foreach (var (fuel, level) in f.WetLevel.ToList())
            SetWetLevel(f, fuel, f.UnburnedKg.ContainsKey(fuel) || f.BurningKg.ContainsKey(fuel) ? level - perMinute : 0);
    }

    public static void IgniteAll(FireState f)
    {
        foreach (var (fuel, kg) in f.UnburnedKg.ToList())
            if (Props[fuel].MinFireTempF == 0 && kg > 0) Transfer(f, fuel, kg);
    }

    /// Under this, a stack is dust: it goes with the rest of its fuel, never off the ledger.
    const double DustKg = 0.001;

    /// A last gram left waiting catches with it, never deleted.
    static void Transfer(FireState f, Resource fuel, double kg)
    {
        double left = f.UnburnedKg.GetValueOrDefault(fuel) - kg;
        if (left <= DustKg) { f.UnburnedKg.Remove(fuel); kg += Math.Max(0, left); }
        else f.UnburnedKg[fuel] = left;
        f.BurningKg[fuel] = f.BurningKg.GetValueOrDefault(fuel) + kg;
    }

    public static bool HasCharcoal(FireState f) => f.CharcoalKg >= Items.Resources[Resource.Charcoal].MinPieceKg;

    public static double CollectCharcoal(FireState f)
    {
        double kg = f.CharcoalKg;
        f.CharcoalKg = 0;
        return kg;
    }

    /// At the minute's start, before anyone reads a fire. Returns the pits whose last ember died this minute.
    public static HashSet<FireId> Minute(World world, List<WorldEvent> events)
    {
        var wentOut = new HashSet<FireId>();
        foreach (var (id, f) in world.Fires.ToList())
        {
            if (f.CarriedBy is AgentId carrier)
            {
                if (!world.Agents.TryGetValue(carrier, out var a) || !Sim.InTheWorld(world, a)) continue; // PutOutDroppedTorches' to remove
                f.Tile = a.Tile;
                Tick(f, id, world.Minute, events);
                if (f.TorchMinutesLeft <= 0) world.Fires.Remove(id);
            }
            else if (IsActive(f) || f.HasEmbers)
            {
                Tick(f, id, world.Minute, events, WindLevelAt(world, f.Tile, f.Pit));
                if (!IsActive(f) && !f.HasEmbers) wentOut.Add(id);
            }
        }
        return wentOut;
    }

    /// Torches whose carrier died or left go out where they fell; Minute skips them.
    internal static void PutOutDroppedTorches(World world)
    {
        foreach (var (id, f) in world.Fires.ToList())
            if (f.CarriedBy is AgentId carrier && !(world.Agents.TryGetValue(carrier, out var a) && Sim.IsAlive(a)))
                world.Fires.Remove(id);
    }

    public static void Tick(FireState f, FireId id, long minute, List<WorldEvent> events, double windLevel = 0)
    {
        if (f.CarriedBy != null)
        {
            f.TorchMinutesLeft = Math.Max(0, f.TorchMinutesLeft - 1);
            if (f.TorchMinutesLeft == 0) events.Add(new FireDied(minute, id, f.Tile));
            return;
        }
        if (BurningKg(f) > 0)
        {
            BurnForecast? foreseen = f.KnownBurn is { } known && known.Holds(f, windLevel) ? known : null;
            BurningMinute(f, windLevel);
            f.KnownBurn = foreseen is { } b ? BurnForecast.Of(f, b.Minutes - 1, b.LightTiles, windLevel) : null;
            if (BurningKg(f) <= 0) ToEmbers(f, id, minute, events);
        }
        else if (f.HasEmbers)
        {
            f.EmberHoursRemaining = Math.Max(0, f.EmberHoursRemaining - 1 / 60.0);
            if (f.EmberHoursRemaining <= 0)
            {
                if (f.BurnedSinceLitKg > 0.1)
                {
                    f.CharcoalKg += f.BurnedSinceLitKg * CharcoalYieldPct;
                    f.BurnedSinceLitKg = 0;
                }
                f.HasEmbers = false;
                f.EmberDurationHours = 0;
                f.EmberStartTempF = 0;
                events.Add(new FireDied(minute, id, f.Tile));
            }
        }
    }

    /// The fire's minute and every forecast's. True when stopOnceCaught holds between catching and burning, which it skips.
    static bool BurningMinute(FireState f, double windLevel, Func<FireState, bool>? stopOnceCaught = null)
    {
        Dry(f);
        Catch(f);
        if (stopOnceCaught?.Invoke(f) == true) return true;
        Consume(f, windLevel);
        return false;
    }

    static void Catch(FireState f)
    {
        double burning = BurningKg(f);
        if (f.UnburnedKg.Count == 0 || burning <= 0) return;
        double tempFactor = Math.Max(0.5, TemperatureF(f) / 400.0);
        double catchF = CatchTemperatureF(f);
        double massFactor = 1.0 + burning * 0.15;
        foreach (var (fuel, kg) in f.UnburnedKg.ToList())
        {
            var p = Props[fuel];
            if (kg <= 0 || catchF < p.MinFireTempF) continue;
            double catching = Math.Min(kg, BaseCatchRateKgPerMinute * tempFactor * massFactor * p.BurnRateKgPerHour * Wetness.CatchFactor(WetLevel(f, fuel)));
            if (catching > 0) Transfer(f, fuel, catching);
        }
    }

    /// Shared by table rate times mass, so a fast fuel goes first and tinder does not drag an oak log down with it.
    static void Consume(FireState f, double windLevel)
    {
        double burning = BurningKg(f);
        f.LastBurningTempF = ActiveTemperatureF(f); // before consumption: the embers start from it
        double consumed = MinuteBurnKg(burning, Weighted(f, fuel => Props[fuel].BurnRateKgPerHour, fallback: 1.0) * FanFactor(windLevel), FuelEfficiencyFactor(f.Pit));
        double weight = f.BurningKg.Sum(x => Props[x.Key].BurnRateKgPerHour * x.Value);
        var shares = f.BurningKg.ToDictionary(x => x.Key, x => consumed * (Props[x.Key].BurnRateKgPerHour * x.Value / weight));
        foreach (var (fuel, share) in shares)
        {
            double kg = f.BurningKg[fuel];
            double burned = Math.Min(kg, share);
            double left = kg * (1.0 - burned / kg); // a fraction of the stack, not kg - burned: one fuel alone burns bit for bit as a fraction rule
            if (left < DustKg) { burned = kg; f.BurningKg.Remove(fuel); }
            else f.BurningKg[fuel] = left;
            f.BurnedSinceLitKg += burned;
        }
    }

    /// Billed band by band across a size edge, so a gram more fuel never puts a fire out a minute sooner.
    static double MinuteBurnKg(double burningKg, double meanRateKgPerHour, double efficiency)
    {
        double kg = burningKg, minutes = 1.0, burned = 0;
        int band = Array.FindIndex(BurnSizeBands, b => kg >= b.FromKg);
        while (true)
        {
            double perMinuteKg = meanRateKgPerHour * BurnSizeBands[band].Factor / efficiency / 60.0;
            double toEdgeKg = kg - BurnSizeBands[band].FromKg;
            if (band == BurnSizeBands.Length - 1 || perMinuteKg * minutes <= toEdgeKg)
                return Math.Min(burningKg, burned + perMinuteKg * minutes);
            burned += toEdgeKg;
            minutes -= toEdgeKg / perMinuteKg;
            kg = BurnSizeBands[band].FromKg;
            band++;
        }
    }

    static void ToEmbers(FireState f, FireId id, long minute, List<WorldEvent> events)
    {
        f.LitBy = null; // out before it took a log: nothing more to learn from it
        f.EmberStartTempF = f.LastBurningTempF;
        f.HasEmbers = true;
        f.EmberDurationHours = Math.Max(0.25, f.EmberStartTempF / 600.0 * 0.5);
        f.EmberHoursRemaining = f.EmberDurationHours;
        f.BurningKg.Clear();
        foreach (var fuel in f.WetLevel?.Keys.ToList() ?? []) if (!f.UnburnedKg.ContainsKey(fuel)) SetWetLevel(f, fuel, 0);
        events.Add(new FireBurnedToEmbers(minute, id, f.Tile));
    }

    /// handsWhy names what is costing dexterity, for the sheet.
    public static Odds StartOdds(ToolType tool, Resource tinder, int skillLevel = 0, double dexterityPct = 1.0, string handsWhy = "")
    {
        double basePct = tool switch
        {
            ToolType.FireStriker => 0.90,
            ToolType.BowDrill => 0.50,
            ToolType.HandDrill => 0.35,
            ToolType.Axe or ToolType.Knife or ToolType.WaterContainer or ToolType.Spear or ToolType.Club or ToolType.Torch
                or ToolType.Needle or ToolType.Shovel or ToolType.Tent or ToolType.Snare
                => throw new ArgumentOutOfRangeException(nameof(tool), tool, "Not a fire starter"),
        };
        return new Odds(Names.Title(tool), basePct, Odds.Moving(
            OddsTerm.Add("Firecraft", Skills.FirecraftPct(skillLevel)),
            OddsTerm.Add(Names.Title(tinder), Props[tinder].IgnitionBonusPct),
            OddsTerm.Add(handsWhy.Length > 0 ? $"Hands ({handsWhy})" : "Hands", -(1.0 - dexterityPct) * 0.5)), MinPct: 0.05, MaxPct: 0.95);
    }

    /// Read in the light they work by.
    public static Odds StartOdds(World world, Agent agent, ToolType tool, Resource tinder)
    {
        var body = agent.Body;
        var context = AbilityContextFor(world, agent);
        return StartOdds(tool, tinder, Skills.Level(agent, Skill.Firecraft),
            dexterityPct: Body.Dexterity(body, context), handsWhy: string.Join(", ", Body.DexterityCosts(body, context)));
    }

    /// Checked before any time passes, so a refusal costs nothing.
    public static Refusal? Refusal(World world, Activity activity)
    {
        var tile = world.Agent(activity.Who).Tile;
        var pack = Items.Pack(world, activity.Who);
        var pitId = PitAt(world, tile);
        var pit = pitId is FireId id ? world.Fires[id] : null;
        // The pit is the thing reached: asked first, once it is there.
        Refusal? Reach() => Conditions.Refusal(world, activity.Who, new LocationFeature(LocationFeatureKind.Fire, tile, pitId!.Value.Value));
        if (activity is Survival.AddFuel or LightTorch or GatherCharcoal && Crippled.Refusal(world, world.Agent(activity.Who), Faculty.Dexterity) is { } handless) return handless;
        switch (activity)
        {
            case StartFire a:
                if (!Props.TryGetValue(a.Tinder, out var tinderProps) || tinderProps.MinFireTempF != 0) throw new ArgumentException($"{a.Tinder} cannot light from cold", nameof(activity));
                if (a.TinderKg <= 0 || a.KindlingKg < 0) throw new ArgumentOutOfRangeException(nameof(activity), "Tinder must be positive and kindling not negative");
                if (Crippled.Refusal(world, world.Agent(a.Who), Faculty.Dexterity) is { } crippled) return crippled;
                if (pit != null)
                {
                    if (Reach() is { } barred) return barred;
                    if (!CanAddFuel(pit, a.Tinder)) return Full(pit, a.TinderKg);
                    if ((a.Pieces?.Pieces[0] ?? StrikePiece(pack, a.Tinder))?.Kg is double tinderPieceKg && tinderPieceKg > RoomKg(pit) + 1e-9)
                        return new($"the fire has no room for a whole {Names.PieceWord(a.Tinder)}", new MissingState(Lack.FireRoomKg, tinderPieceKg, RoomKg(pit)));
                    if (IsActive(pit)) return new("the fire is already burning");
                }
                if (Items.Tool(pack, a.Tool) == null) return new($"no working {Names.Of(a.Tool)}", new MissingTool(a.Tool));
                if (StrikePiece(pack, a.Tinder) is not { } driest) return new($"no {Names.Of(a.Tinder)}", new MissingResource(a.Tinder, a.TinderKg));
                if (NotHeld(pack, a.Tinder, a.Pieces) is { } tinderGone) return tinderGone;
                var tinderWater = a.Pieces != null ? Wetness.WaterOf(pack, a.Tinder, a.Pieces) : Wetness.WaterOf(driest);
                if (tinderWater.Stiff)
                    return new($"the {Names.Of(a.Tinder)} is frozen: thaw it or dry it", new MissingState(Lack.DryMaterial, ItemEffects.Freezing.StiffFromLevel, tinderWater.FrozenLevel));
                if (Wetness.TooWetToLight(tinderWater.WetLevel))
                    return new($"the {Names.Of(a.Tinder)} is too wet to take a spark: let it dry", new MissingState(Lack.DryMaterial, Wetness.Def.TinderLightsBelowLevel, tinderWater.WetLevel));
                if (Items.Have(pack, Resource.Stick) < a.KindlingKg - 1e-9)
                    return new("not enough sticks", new MissingResource(Resource.Stick, a.KindlingKg - Items.Have(pack, Resource.Stick)));
                return null;
            case AddFuel a:
                if (!Props.ContainsKey(a.Fuel)) return new($"{Names.Cap(Names.Of(a.Fuel))} does not burn");
                if (a.Kg <= 0) throw new ArgumentOutOfRangeException(nameof(activity), a.Kg, "Fuel mass must be positive");
                if (pit == null) return new("no fire here", new MissingState(Lack.BurningFire));
                if (Reach() is { } fuelBarred) return fuelBarred;
                if (MostKg(pit, a.Fuel) <= 0) return new($"{Names.Cap(Names.Of(a.Fuel))} lights a fire{(IsActive(pit) ? " and is no use on a burning one" : ": strike it")}");
                if (Items.Have(pack, a.Fuel) <= 0) return new($"no {Names.Of(a.Fuel)} to add", new MissingResource(a.Fuel, a.Kg));
                if (NotHeld(pack, a.Fuel, a.Pieces) is { } fuelGone) return fuelGone;
                // A piece goes on whole or not at all: a nearly full fire refuses one that won't fit.
                if (Items.LightestKg(pack, a.Fuel, a.Pieces) is double pieceKg && pieceKg > RoomKg(pit) + 1e-9)
                    return new($"the fire has no room for a whole {Names.PieceWord(a.Fuel)}", new MissingState(Lack.FireRoomKg, pieceKg, RoomKg(pit)));
                if (CanAddFuel(pit, a.Fuel)) return null;
                return new($"the fire is not hot enough for {Names.Of(a.Fuel)}",
                    new MissingState(Lack.FireHeatF, Props[a.Fuel].MinFireTempF, CatchTemperatureF(pit)));
            case LightTorch a:
                if (!HasLight(world, a.Who)) return new("no flame to light a torch from", new MissingState(Lack.Light));
                return Items.Tool(pack, ToolType.Torch) == null ? new("no torch to light", new MissingTool(ToolType.Torch)) : null;
            case GatherCharcoal:
                if (pit == null) return new("no charcoal here");
                return Reach() ?? (HasCharcoal(pit) ? null : new("no charcoal here"));
            default:
                throw new NotSupportedException($"{activity.GetType().Name} is not a fire activity");
        }
    }

    /// A piece a person named that the pack no longer holds.
    static Refusal? NotHeld(Inventory pack, Resource r, ChosenPieces? chosen) =>
        Items.Holds(pack, r, chosen) ? null : new($"that {Names.PieceWord(r)} is no longer in your pack");

    static double RoomKg(FireState f) => Math.Max(0, MaxFuelKg(f.Pit) - TotalKg(f));

    static Refusal Full(FireState pit, double needKg) => new("the fire is full", new MissingState(Lack.FireRoomKg, needKg, RoomKg(pit)));

    internal static readonly ActivityDef[] Activities =
    [
        Tended<StartFire>("startfire", "fire", (world, agent, s, v) => v with
        {
            Odds = Items.PackOf(agent) is { } pack && Items.Tool(pack, s.Tool) != null ? StartOdds(world, agent, s.Tool, s.Tinder) : null,
            Variants = Verbs.Ways(world, Verbs.PieceWays(Items.PackOf(agent)!, s.Tinder, c => s with { TinderKg = c.SumKg(), Pieces = c }), v.Minutes),
        }),
        Tended<AddFuel>("addfuel", "fuel", (world, agent, f, v) => v with
        {
            Resource = f.Fuel,
            Variants = Verbs.Ways(world, Verbs.PieceWays(Items.PackOf(agent)!, f.Fuel, c => f with { Kg = c.SumKg(), Pieces = c }), v.Minutes),
        }),
        Tended<LightTorch>("lighttorch", "torch"),
        Tended<GatherCharcoal>("gathercharcoal", "charcoal"),
    ];

    static ActivityDef<T> Tended<T>(string save, string page, Func<World, Agent, T, Verb, Verb>? offer = null) where T : Activity => new(save)
    {
        Refuse = Refusal,
        Begin = (world, a, events) => new Begun(Acted: Act(world, a, events)),
        Holds = Hold.Busy,
        Page = _ => page,
        Offer = offer,
    };

    /// A strike made and failed: the attempt is over, and cost its minute.
    public static readonly StopReason DidNotCatch = StopReason.Finished("fire did not catch");

    /// Returns DidNotCatch when the ignition roll fails: the attempt still happened and cost its minute.
    public static StopReason? Act(World world, Activity activity, List<WorldEvent> events)
    {
        if (Refusal(world, activity) is { } refused) throw new InvalidOperationException($"Fire.Act on a refused activity: {refused}");
        return activity switch
        {
            StartFire a => Start(world, a, events),
            AddFuel a => Feed(world, a, events),
            LightTorch a => Torch(world, a, events),
            GatherCharcoal a => Collect(world, a, events),
            _ => throw new NotSupportedException($"{activity.GetType().Name} is not a fire activity"),
        };
    }

    /// The tinder is spent on every attempt, the kindling only when it catches.
    static StopReason? Start(World world, StartFire a, List<WorldEvent> events)
    {
        var agent = world.Agent(a.Who);
        var tile = agent.Tile;
        var pack = Items.Pack(world, a.Who);
        double chance = StartOdds(world, agent, a.Tool, a.Tinder).TotalPct;
        double roomKg = PitAt(world, tile) is FireId there ? RoomKg(world.Fires[there]) : MaxFuelKg(a.Pit);
        var tinder = TakeTinder(pack, a.Tinder, a.TinderKg, roomKg, a.Pieces);
        var tool = Items.Tool(pack, a.Tool)!;
        Items.Use(tool);
        if (world.Rng("fire", a.Who).NextDouble() >= chance)
        {
            events.Add(new FireStartFailed(world.Minute, a.Who, tile, chance));
            Skills.Award(world, agent, Skill.Firecraft, Skills.FireFailureXp, events);
            return DidNotCatch;
        }
        var id = PitAt(world, tile) ?? NewFire(world, new FireState
        {
            Tile = tile,
            Pit = a.Pit,
            Cause = new Cause(a.Who, $"lit by {Cause.Describe(world, a.Who)} with a {Items.Def(tool).Name.ToLowerInvariant()}"),
        });
        var f = world.Fires[id];
        Kindle(f, pack, a.Tinder, tinder, a.KindlingKg);
        events.Add(new FireLit(world.Minute, id, tile, a.Who));
        // A catching strike pays a miss's worth now, the rest when the fire takes wood, so tinder with no fuel to follow cannot farm levels.
        Skills.Award(world, agent, Skill.Firecraft, Skills.FireFailureXp, events);
        f.LitBy = a.Who;
        PayLighter(world, f, events); // struck onto logs already in the pit
        return null;
    }

    /// The tinder is already out of the pack.
    static void Kindle(FireState f, Inventory pack, Resource tinder, TakenTinder taken, double kindlingKg)
    {
        double tinderIn = AddFuel(f, tinder, taken.Kg, taken.WetLevel);
        f.UnburnedKg[tinder] = f.UnburnedKg.GetValueOrDefault(tinder) + taken.Kg - tinderIn; // rounding at the brim
        if (kindlingKg > 0) PutOn(f, pack, Resource.Stick, kindlingKg);
        IgniteAll(f);
    }

    /// The piece a strike spends, whether or not it catches: the driest unless named, if the pit has room for it.
    static TakenTinder TakeTinder(Inventory pack, Resource tinder, double kg, double roomKg, ChosenPieces? chosen = null)
    {
        var taken = new Inventory();
        double moved = Items.Move(pack, taken, tinder, kg, roomKg, order: Wetness.DriestFirst, chosen: chosen);
        return new(moved, Wetness.Of(taken, tinder));
    }

    readonly record struct TakenTinder(double Kg, double WetLevel);

    /// At most what the pack holds goes on, and what the pit has no room for stays in the pack.
    static StopReason? Feed(World world, AddFuel a, List<WorldEvent> events)
    {
        var tile = world.Agent(a.Who).Tile;
        var pack = Items.Pack(world, a.Who);
        var id = PitAt(world, tile)!.Value;
        var f = world.Fires[id];
        bool wasEmbers = f.HasEmbers;
        int had = Items.Count(pack, a.Fuel);
        double added = PutOn(f, pack, a.Fuel, Math.Min(a.Kg, MostKg(f, a.Fuel)), a.Pieces);
        events.Add(new FuelAdded(world.Minute, id, tile, a.Who, a.Fuel, added, had - Items.Count(pack, a.Fuel)));
        if (added > 0) PayLighter(world, f, events);
        if (wasEmbers && !f.HasEmbers) events.Add(new FireLit(world.Minute, id, tile, a.Who));
        return null;
    }

    /// Returns what left the pack: whole pieces, tinder the driest first.
    static double PutOn(FireState f, Inventory pack, Resource fuel, double kg, ChosenPieces? chosen = null)
    {
        if (!CanAddFuel(f, fuel)) return 0;
        var goingOn = new Inventory();
        double moved = Items.Move(pack, goingOn, fuel, kg, RoomKg(f), order: IsTinder(fuel) ? Wetness.DriestFirst : null, chosen: chosen);
        if (moved <= 0) return 0;
        double inPit = AddFuel(f, fuel, moved, Wetness.FuelLevel(Wetness.WaterOf(goingOn, fuel)));
        f.UnburnedKg[fuel] = f.UnburnedKg.GetValueOrDefault(fuel) + moved - inPit; // rounding at the brim
        return moved;
    }

    /// Decided at the action that makes the fire sure to take a log, never by the minute that sees the log take.
    static void PayLighter(World world, FireState f, List<WorldEvent> events)
    {
        if (f.LitBy is not AgentId lighter || !SureToTakeFuelNeedingHeat(f, WindLevelAt(world, f.Tile, f.Pit))) return;
        f.LitBy = null;
        if (world.Agents.TryGetValue(lighter, out var who))
            Skills.Award(world, who, Skill.Firecraft, Skills.FireSuccessXp - Skills.FireFailureXp, events);
    }

    static bool SureToTakeFuelNeedingHeat(FireState f, double windLevel)
    {
        static bool LogBurning(FireState x) => x.BurningKg.Keys.Any(NeedsAFireGoing);
        if (LogBurning(f)) return true;
        if (!f.UnburnedKg.Keys.Any(NeedsAFireGoing)) return false;
        var copy = BurnCopy(f);
        while (BurningKg(copy) > 0)
            if (BurningMinute(copy, windLevel, LogBurning)) return true;
        return false;
    }

    /// Counts the pit's fuel efficiency, and logs on a fire too cool to take them count for nothing.
    public static double HoursItWillBurn(World world, FireState f) => MinutesItWillBurn(f, WindLevelAt(world, f.Tile, f.Pit)) / 60.0;

    public static int MinutesItWillBurn(FireState f, double windLevel = 0) => BurnAhead(f, windLevel).Minutes;

    static BurnForecast BurnAhead(FireState f, double windLevel)
    {
        if (f.KnownBurn is { } known && known.Holds(f, windLevel)) return known;
        var copy = BurnCopy(f);
        var lightTiles = new List<double>();
        while (BurningKg(copy) > 0)
        {
            lightTiles.Add(LightTiles(copy));
            BurningMinute(copy, windLevel);
        }
        var burn = BurnForecast.Of(f, lightTiles.Count, [.. lightTiles], windLevel);
        f.KnownBurn = burn;
        return burn;
    }

    static int MinutesItWillLight(FireState f, double tiles, double windLevel)
    {
        var burn = BurnAhead(f, windLevel);
        int from = burn.LightTiles.Length - burn.Minutes, minutes = 0;
        while (minutes < burn.Minutes && !Weather.IsDark(Weather.FlameLevel(burn.LightTiles[from + minutes], tiles))) minutes++;
        return minutes;
    }

    /// A forecast of its burn untended: one copy, yielded after each minute's tick until cold; read it before the next.
    public static IEnumerable<FireState> Ahead(FireState f, double windLevel = 0)
    {
        if (f.CarriedBy != null) throw new ArgumentException("A carried torch has no burn to forecast here", nameof(f));
        var copy = BurnCopy(f);
        while (IsActive(copy) || copy.HasEmbers)
        {
            Tick(copy, default, 0, [], windLevel);
            yield return copy;
        }
    }

    /// A forecast: the minutes a flame lights the work here, from a pit near or a torch in hand, if nobody tends it, another's torch left out.
    public static int MinutesOfLightLeft(World world, AgentId who)
    {
        var tile = world.Agent(who).Tile;
        int minutes = 0;
        foreach (var f in world.Fires.Values)
        {
            if (f.CarriedBy == who) minutes = Math.Max(minutes, (int)Math.Ceiling(f.TorchMinutesLeft));
            if (f.CarriedBy != null || MapGen.StraightLine(f.Tile, tile) is var tiles && tiles >= LightTiles(f)) continue;
            if (Sight.NoWallBetween(Map.Of(world), f.Tile, tile)) minutes = Math.Max(minutes, MinutesItWillLight(f, tiles, WindLevelAt(world, f.Tile, f.Pit)));
        }
        return minutes;
    }

    public static readonly IReadOnlyList<ToolType> Starters = [ToolType.FireStriker, ToolType.BowDrill, ToolType.HandDrill];

    public static readonly IReadOnlyList<Resource> Tinders =
        [.. new[] { Resource.ResinTinder, Resource.Amadou, Resource.BirchBark, Resource.Usnea, Resource.Tinder, Resource.Chaga }.OrderByDescending(r => Props[r].IgnitionBonusPct)];

    public static bool IsStrikeMaking(Resource r) => r == Resource.Stick || IsTinder(r);

    public static bool IsTinder(Resource r) => Tinders.Contains(r);

    /// The working spark gear with the surest strike for this person with this pack's tinder; of equal odds, the first of Starters.
    public static Gear? BestStarter(World world, Agent agent, Inventory pack, IEnumerable<Gear> gear)
    {
        var tinder = TinderToStrike(pack);
        return gear.Where(g => Items.Works(g) && Items.Def(g).Capabilities.Contains(Capability.Spark) && Items.Def(g).Tool is ToolType t && Starters.Contains(t))
            .OrderByDescending(g => StartOdds(world, agent, Items.Def(g).Tool!.Value, tinder).TotalPct)
            .ThenBy(g => Starters.TakeWhile(t => t != Items.Def(g).Tool).Count()).FirstOrDefault();
    }

    /// An offered strike at a forecast's amounts, from the pack alone: its tinder if the pack's lights, else the pack's surest, and whatever sticks it holds.
    public static StartFire StrikeFromPack(StartFire offered, Inventory pack, FireStrike s)
    {
        var tinder = Lights(pack, s.Tinder) ? s.Tinder : TinderToStrike(pack);
        return offered with
        {
            Tinder = tinder,
            TinderKg = StrikePiece(pack, tinder)?.Kg ?? s.TinderKg,
            KindlingKg = Items.WouldMoveKg(pack, Resource.Stick, s.KindlingKg)
        };
    }

    /// The surest catch the pack holds dry enough to light; plain tinder, the one a person plans to find, if none.
    public static Resource TinderToStrike(Inventory pack) => Tinders.FirstOrDefault(r => Lights(pack, r), Resource.Tinder);

    /// What a strike takes unless told otherwise: one piece, the driest. Null with none held.
    public static Piece? StrikePiece(Inventory held, Resource tinder) => Wetness.DriestFirst(Items.PiecesOf(held, tinder)).Cast<Piece?>().FirstOrDefault();

    static bool Lights(Inventory held, Resource tinder) => StrikePiece(held, tinder) is { } p && Wetness.TakesASpark(Wetness.WaterOf(p));

    /// The one fire forecast: what fire can be had, if whoever asks strikes a cold pit, or lays tinder on embers too cool
    /// for wood, and then puts on NextFuel each minute. Needs no body and no mind: a strike's odds are read from the level and dexterity given.
    public static FireForecast Forecast(FireAsk ask)
    {
        bool burns = ask.Pit is { } pit && (IsActive(pit) || pit.HasEmbers);
        if (!burns && ask.Starter == null) return new(0, 0, 0, [new FireNeed(FireNeedKind.Starter, [], 0)], null, null);
        if (!burns && ask.Pit != null && TotalKg(ask.Pit) >= MaxFuelKg(ask.Pit.Pit)) return new(0, 0, 0, [], null, null); // no room to strike in
        double roomKg = ask.Pit != null ? RoomKg(ask.Pit) : MaxFuelKg(ask.NewPit);
        var struck = burns ? null : StrikeFrom(ask.Fuel, roomKg);
        var strike = struck;
        var burned = burns || strike != null ? Burn(ask.Pit, ask.NewPit, ask.WindLevel, ask.Fuel, strike, reckoned: ask.Reckoned) : Burned.None;
        double strikePct = burns ? 1 : strike != null ? StartOdds(ask.Starter!.Value, strike.Tinder, ask.FirecraftLevel, ask.DexterityPct).TotalPct : 0;
        var missing = new List<FireNeed>();
        if (burned.Hours < ask.HoursWanted - HoursSlack)
        {
            var offer = ask.Fuel;
            var toSearch = burned;
            if (!burns && strike == null)
            {
                offer = Items.CopyResources(ask.Fuel);
                Items.AddKg(offer, Tinders[0], Verbs.TinderKg);
                missing.Add(new FireNeed(FireNeedKind.Tinder, Tinders, Verbs.TinderKg));
                strike = StrikeFrom(offer, roomKg);
                toSearch = Burn(ask.Pit, ask.NewPit, ask.WindLevel, offer, strike, reckoned: ask.Reckoned);
            }
            if (toSearch.Hours < ask.HoursWanted - HoursSlack && FuelNeed(ask, offer, strike, toSearch) is { } need) missing.Add(need);
        }
        return new FireForecast(strikePct, burned.Hours, burned.LeastHeatF, missing, burns ? burned.First : null, struck);
    }

    const double MostFuelSearchedKg = 200;
    const double HoursSlack = 1e-9;

    /// The surest tinder on offer whose driest piece lights and fits the pit, and a strike's kindling. Null without one.
    static FireStrike? StrikeFrom(Inventory fuel, double roomKg)
    {
        foreach (var tinder in Tinders)
            if (Lights(fuel, tinder) && StrikePiece(fuel, tinder)!.Value.Kg is var kg && kg <= roomKg + 1e-9)
                return new FireStrike(tinder, kg, Items.WouldMoveKg(fuel, Resource.Stick, Verbs.KindlingKg));
        return null;
    }

    /// One entry at most, weighed so that adding it alone reaches the hours wanted.
    static FireNeed? FuelNeed(FireAsk ask, Inventory offer, FireStrike? strike, Burned burned)
    {
        if (burned.Stranded.Count > 0)
        {
            var target = burned.Stranded.OrderBy(r => Props[r].MinFireTempF).ThenBy(r => r).First();
            var bridges = ByHoursPerKg(r => !burned.Stranded.Contains(r) && Props[r].MinFireTempF <= burned.HeatReachedF && Props[r].PeakTempF >= Props[target].MinFireTempF);
            if (Weighed(ask, offer, strike, burned, bridges, FireNeedKind.Bridge, target) is { } bridge) return bridge;
        }
        var more = ByHoursPerKg(r => !burned.Stranded.Contains(r) && Props[r].MinFireTempF <= burned.HeatReachedF);
        return Weighed(ask, offer, strike, burned, more, FireNeedKind.Hours, mustTake: null);
    }

    static List<Resource> ByHoursPerKg(Func<Resource, bool> which) =>
        [.. Props.Keys.Where(IsFuel).Where(which).OrderBy(r => Props[r].BurnRateKgPerHour).ThenBy(r => r)];

    static FireNeed? Weighed(FireAsk ask, Inventory offer, FireStrike? strike, Burned burned, List<Resource> candidates, FireNeedKind kind, Resource? mustTake)
    {
        double shortHours = Math.Max(ask.HoursWanted - burned.Hours, 1.0 / 60);
        foreach (var fuel in candidates)
        {
            double kg = Math.Max(Items.Resources[fuel].MinPieceKg, shortHours * Props[fuel].BurnRateKgPerHour * ReckonedBurnSizeFactor);
            for (; kg <= MostFuelSearchedKg; kg *= 1.5)
            {
                var more = Items.CopyResources(offer);
                double added = Items.AddKg(more, fuel, kg);
                var tried = Burn(ask.Pit, ask.NewPit, ask.WindLevel, more, strike, ask.HoursWanted, mustTake, ask.Reckoned);
                if (tried.Hours >= ask.HoursWanted - HoursSlack && (mustTake is not Resource m || !tried.Stranded.Contains(m)))
                    return new FireNeed(kind, [fuel, .. candidates.Where(c => c != fuel)], added);
            }
        }
        return null;
    }

    /// One burn of a copy. Stranded: fuel on offer or in the pit that never caught. First: put on before the first minute.
    sealed record Burned(double Hours, double LeastHeatF, double HeatReachedF, IReadOnlySet<Resource> Stranded, FuelToAdd? First)
    {
        public static readonly Burned None = new(0, 0, 0, new HashSet<Resource>(), null);
    }

    /// Reckoned: stepped until every fuel left has caught or the flame has held to it for HoldMinutes, or neither the flame
    /// nor the burning mass under it has grown for SettleMinutes; then ReckonedCatch burns on, and the rest is stranded.
    static Burned Burn(FireState? pit, PitType newPit, double windLevel, Inventory fuel, FireStrike? strike, double stopAtHours = double.PositiveInfinity, Resource? mustTake = null,
        bool reckoned = false)
    {
        var offer = Items.CopyResources(fuel);
        var f = pit != null ? BurnCopy(pit) : new FireState { Tile = default, Pit = newPit };
        FuelToAdd? first = null;
        if (strike != null) Kindle(f, offer, strike.Tinder, TakeTinder(offer, strike.Tinder, strike.TinderKg, RoomKg(f)), strike.KindlingKg);
        else first = Tend(f, offer) ?? Revive(f, offer, windLevel);
        int minutes = 0, risenAt = 0, heldSince = 0;
        double least = double.PositiveInfinity, reached = CatchTemperatureF(f), mostBurningKg = BurningKg(f);
        while (IsActive(f))
        {
            if (minutes >= stopAtHours * 60 && (mustTake is not Resource m || Items.Have(offer, m) <= DustKg && !f.UnburnedKg.ContainsKey(m))) break;
            if (!reckoned || !EverythingLeftCatches(f, offer)) heldSince = minutes;
            if (reckoned && (minutes - risenAt >= SettleMinutes || minutes - heldSince >= HoldMinutes)) break;
            minutes++;
            least = Math.Min(least, HeatOutputF(f, ambientF: 0));
            Tick(f, default, 0, [], windLevel);
            if (CatchTemperatureF(f) > reached) (reached, risenAt) = (CatchTemperatureF(f), minutes);
            if (BurningKg(f) > mostBurningKg + SettleGrowthKg) (mostBurningKg, risenAt) = (BurningKg(f), minutes);
            Tend(f, offer);
        }
        var caught = reckoned && IsActive(f) ? ReckonedCatch(f, offer) : null;
        double reckonedHours = caught != null ? ReckonedHours(f.Pit, caught) / FanFactor(windLevel) : 0;
        var stranded = Items.Totals(offer).Where(x => IsFuel(x.Resource) && x.Kg > DustKg).Select(x => x.Resource)
            .Concat(f.UnburnedKg.Where(x => x.Value > DustKg).Select(x => x.Key))
            .Where(r => caught == null || Props[r].MinFireTempF > 0 && !caught.ContainsKey(r)).ToHashSet();
        return new Burned(minutes / 60.0 + reckonedHours, minutes > 0 ? least : 0, reached, stranded, first);
    }

    const int SettleMinutes = 15, HoldMinutes = 5;
    const double SettleGrowthKg = 0.05;

    static bool EverythingLeftCatches(FireState f, Inventory offer)
    {
        double flameF = CatchTemperatureF(f);
        foreach (var r in offer.Amounts.Keys.Concat(offer.Pieces.Keys).Concat(f.UnburnedKg.Keys))
            if (IsFuel(r) && !f.BurningKg.ContainsKey(r) && Props[r].MinFireTempF > flameF) return false;
        return true;
    }

    /// The kg of each fuel left that the fire will burn: what is alight, all of what the flame holds to, then what that
    /// catches in turn, the flame read as CatchTemperatureF reads it, at all the caught fuel up to a full pit.
    static Dictionary<Resource, double> ReckonedCatch(FireState f, Inventory offer)
    {
        var left = new Dictionary<Resource, double>();
        foreach (var r in HottestFirst)
            if ((IsFuel(r) ? Items.Have(offer, r) : 0) + f.UnburnedKg.GetValueOrDefault(r) + f.BurningKg.GetValueOrDefault(r) is var kg && kg > DustKg) left[r] = kg;
        double flameF = CatchTemperatureF(f);
        var caught = new Dictionary<Resource, double>();
        for (bool grew = true; grew;)
        {
            grew = false;
            foreach (var (r, kg) in left)
            {
                double takenKg = Props[r].MinFireTempF <= flameF ? kg : f.BurningKg.GetValueOrDefault(r);
                if (takenKg <= caught.GetValueOrDefault(r)) continue;
                caught[r] = takenKg;
                grew = true;
            }
            if (caught.Count > 0)
                flameF = Math.Max(flameF, caught.Keys.Max(r => Props[r].PeakTempF) * TempSizeFactor(Math.Min(caught.Values.Sum(), MaxFuelKg(f.Pit))));
        }
        return caught;
    }

    /// The fuel burned down at its table rates, the pit kept full by tending until what is left fits in it.
    static double ReckonedHours(PitType pit, Dictionary<Resource, double> kgs)
    {
        double massKg = kgs.Values.Sum(), tableHours = kgs.Sum(x => x.Value / Props[x.Key].BurnRateKgPerHour);
        const int Steps = 32;
        double hours = 0;
        for (int i = 0; i < Steps; i++)
        {
            double leftKg = massKg * (1 - (i + 0.5) / Steps);
            hours += tableHours / Steps * FuelEfficiencyFactor(pit) / BurnSizeFactor(Math.Min(leftKg, MaxFuelKg(pit)));
        }
        return hours;
    }

    static FuelToAdd? Tend(FireState f, Inventory offer)
    {
        if (NextFuel(f, offer) is not { } next) return null;
        PutOn(f, offer, next.Fuel, next.Kg);
        return next;
    }

    static readonly Resource[] HottestFirst =
        [.. Props.Keys.OrderByDescending(r => Props[r].PeakTempF).ThenBy(r => Props[r].BurnRateKgPerHour).ThenBy(r => r)];

    /// The tending a forecast assumes: of the fuel on offer that the fire takes now and has room for, the
    /// hottest, ties to the slowest burning, as much as fits. Null for a cold pit.
    internal static FuelToAdd? NextFuel(FireState f, Inventory fuel)
    {
        if (!IsActive(f) && !f.HasEmbers) return null;
        foreach (var r in HottestFirst)
        {
            double kg = Items.Have(fuel, r);
            if (kg <= DustKg || !IsFuel(r) || !CanAddFuel(f, r)) continue;
            double room = RoomKg(f);
            if (Items.LightestKg(fuel, r) > room + 1e-9) continue;
            double put = Items.WouldMoveKg(fuel, r, kg, room);
            if (put > 0) return new FuelToAdd(r, put);
        }
        return null;
    }

    /// A strike's worth of tinder laid on embers, where some wood then burns on after it.
    static FuelToAdd? Revive(FireState f, Inventory offer, double windLevel)
    {
        if (!f.HasEmbers) return null;
        foreach (var tinder in Tinders)
        {
            double kg = Items.WouldMoveKg(offer, tinder, MostKg(f, tinder), RoomKg(f));
            if (kg <= DustKg || !WoodOutlasts(tinder, kg)) continue;
            PutOn(f, offer, tinder, kg);
            return new FuelToAdd(tinder, kg);
        }
        return null;

        bool WoodOutlasts(Resource tinder, double kg)
        {
            var trial = BurnCopy(f);
            var left = Items.CopyResources(offer);
            PutOn(trial, left, tinder, kg);
            while (trial.BurningKg.ContainsKey(tinder))
            {
                Tend(trial, left);
                Tick(trial, default, 0, [], windLevel);
            }
            return trial.BurningKg.Keys.Any(IsFuel);
        }
    }

    static FireState BurnCopy(FireState f) => new()
    {
        Tile = f.Tile,
        Pit = f.Pit,
        UnburnedKg = new(f.UnburnedKg),
        BurningKg = new(f.BurningKg),
        WetLevel = f.WetLevel is { } wet ? new(wet) : null,
        HasEmbers = f.HasEmbers,
        EmberDurationHours = f.EmberDurationHours,
        EmberHoursRemaining = f.EmberHoursRemaining,
        EmberStartTempF = f.EmberStartTempF,
    };

    /// Lit from flames on the tile or the torch already in hand; uses up the first torch in the pack.
    static StopReason? Torch(World world, LightTorch a, List<WorldEvent> events)
    {
        var tile = world.Agent(a.Who).Tile;
        var pack = Items.Pack(world, a.Who);
        var torch = Items.Tool(pack, ToolType.Torch)!;
        pack.Gear.Remove(torch);
        foreach (var (old, f) in world.Fires.ToList())
            if (f.CarriedBy == a.Who) world.Fires.Remove(old);
        var id = NewFire(world, new FireState { Tile = tile, CarriedBy = a.Who, TorchMinutesLeft = Items.Def(torch).BurnMinutes });
        events.Add(new FireLit(world.Minute, id, tile, a.Who));
        return null;
    }

    static StopReason? Collect(World world, GatherCharcoal a, List<WorldEvent> events)
    {
        var agent = world.Agent(a.Who);
        var gained = new Inventory();
        Items.AddKg(gained, Resource.Charcoal, CollectCharcoal(world.Fires[PitAt(world, agent.Tile)!.Value]));
        Items.ReceiveAndTell(world, agent, gained, events);
        return null;
    }

    /// Refused where the pit here is already as good, burns, or is someone else's.
    public static Refusal? PitRefusal(World world, Agent agent, PitType dug)
    {
        if (PitAt(world, agent.Tile) is not FireId id) return null;
        var pit = world.Fires[id];
        if (Conditions.Refusal(world, agent.Id, new LocationFeature(LocationFeatureKind.Fire, agent.Tile, id.Value)) is { } barred) return barred;
        if (pit.Pit >= dug) return new($"the fire pit here is already as good ({Names.Of(pit.Pit)})");
        return IsActive(pit) ? new("put the fire out first") : null;
    }

    internal static void Dig(World world, Agent agent, PitType dug)
    {
        if (PitAt(world, agent.Tile) is FireId id) world.Fires[id].Pit = dug;
        else NewFire(world, new FireState
        {
            Tile = agent.Tile,
            Pit = dug,
            Cause = new Cause(agent.Id, $"dug by {Cause.Describe(world, agent.Id)}"),
        });
    }

    static FireId NewFire(World world, FireState f)
    {
        var id = new FireId(world.NextFireId++);
        world.Fires[id] = f;
        return id;
    }
}
