using System.Text.Json.Serialization;

namespace Survival;

/// What a layer is made of. Mud is Ground that is wet and unfrozen; slush is Snow holding
/// liquid; ice is the frozen fraction of whatever holds the water.
public enum SurfaceMaterial { Ground, Snow, Water }

/// One layer of a tile's ground, stored bottom-to-top. Saturation counts liquid and frozen pore water together, so freezing cannot conjure free space a thaw would un-conjure.
public sealed class SurfaceLayer
{
    public SurfaceMaterial Material { get; set; }
    public double ThicknessM { get; set; }
    public double CompactionPct { get; set; }
    public double WaterSaturationPct { get; set; }
    public double FrozenFractionPct { get; set; }
}

/// A ground class's snow, water and ice, never saved. Depths are metres of a one-square-metre
/// column. Water is conserved: WaterAddedM = held + drained + evaporated + overflowed, always.
public sealed class GroundState
{
    public List<SurfaceLayer> Layers { get; init; } = [];
    public double WaterAddedM { get; set; }
    public double WaterDrainedM { get; set; }
    public double WaterEvaporatedM { get; set; }
    public double WaterOverflowedM { get; set; }
    /// Fresh snow fallen since the history start, as deep as it landed. Only rises.
    public double SnowFallenM { get; set; }
    /// The top layer, outside the ledger above: evaporation leaves for it and dew comes back. Null before the first step.
    public double? AirWaterM { get; set; }
    /// How wet the wood lying loose on it is.
    public LitterWet Litter { get; set; }
    /// Always a multiple of Ground.StepMinutes.
    public long LastUpdatedMinute { get; set; }
}

/// Snow melted from one tile, as metres of water spread over the whole tile, as of the class's
/// SnowFallenM then: snow that falls after fills the hollow.
public sealed record SnowTaken(double WaterM, double SnowFallenM);

/// Everything besides the sky that a tile's ground history depends on: tiles sharing these share ground.
internal readonly record struct GroundClass(SubstrateProfile Substrate, double CoverLevel, double TemperatureDeltaF, double WindFactor);

/// The ground under a tile before anything falls on it. Derived from terrain, never saved.
public sealed record SubstrateProfile(
    double ThicknessM,
    double PoreCapacityPct,
    double PermeabilityMPerMinute,
    double DrainagePerMinute,
    double RetentionPct,
    double RunoffPerMinute,
    double InitialSaturationPct,
    double SoftnessLevel,
    bool HoldsStandingWater)
{
    public double PoreVolumeM => ThicknessM * PoreCapacityPct;

    public override int GetHashCode() => HashCode.Combine(ThicknessM, PoreCapacityPct); // two fields tell them apart, and every read of the ground hashes one

    public static SubstrateProfile Rock => Named("rock");
    public static SubstrateProfile Shore => Named("loam");

    static SubstrateProfile Named(string id) =>
        Content.Tables.Substrates.TryGetValue(id, out var s) ? s : throw new KeyNotFoundException($"No substrate '{id}'");

    public static SubstrateProfile For(Terrain terrain) => Named(terrain.Row().Substrate);
}

/// A tile's ground is its class's, caught up lazily, so when or how often it is looked at never changes what it holds.
public static class Ground
{
    public const int StepMinutes = 15;

    const double IceExpansion = 1000.0 / 917.0;
    public const double FreezingPointF = 32;
    /// Depths below this are rounding error, not state.
    const double NegligibleM = 1e-9;
    /// Fresh snow is about a tenth the density of ice; wind-packed old snow nearer 0.6.
    const double LooseSnowIceFraction = 0.109, DenseSnowIceFraction = 0.60;
    const double SnowRetentionPct = 0.05;
    const double SnowPermeabilityMPerMinute = 0.02;
    /// An e-fold of settling every two and a half days.
    const double SnowSettlingPerMinute = 0.00028;
    /// Degree-minute melt: about 3 mm water-equivalent per °C per day.
    const double PhaseChangeMPerFPerMinute = 1.16e-6;
    const double SunMeltMPerMinute = 3.3e-5;
    const double WindPhaseChangeFactor = 0.8;
    const double BaseEvaporationMPerMinute = 3.5e-7;
    const double SnowInsulationPerMetre = 12;
    /// Deepest liquid water modelled; the excess leaves through the overflow sink.
    public const double MaxStandingWaterDepthM = 0.3048;
    const int MaxSnowLayers = 3;
    const double MergeCompactionTolerance = 0.08;
    /// Per-call step bound, also the percolation window for arriving water.
    const int MaxStepMinutes = 15;

    public static SubstrateProfile Substrate(GeneratedMap m, TileId t) =>
        m.StageAt(t) != null || m.CaveAt(t) != Cave.None ? SubstrateProfile.Rock : SubstrateProfile.For(m.TerrainAt(t));

    /// Frozen through by default, with the starting water entered in the ledger.
    public static GroundState Baseline(SubstrateProfile sub, double initialFrozenFractionPct = 1.0)
    {
        var ground = new SurfaceLayer { Material = SurfaceMaterial.Ground, ThicknessM = sub.ThicknessM };
        SetStoredWaterM(ground, sub, sub.PoreVolumeM * sub.InitialSaturationPct,
            sub.PoreVolumeM * sub.InitialSaturationPct * initialFrozenFractionPct);
        var state = new GroundState { Layers = [ground] };
        state.WaterAddedM = StoredWaterM(state, sub);
        return state;
    }

    /// A copy the caller may change without changing the world. Nothing per tile is stored: trodden and melted snow are read over it.
    public static GroundState At(World world, TileId tile) =>
        OfClass(world, tile, Substrate(Map.Of(world), tile), world.Minute / StepMinutes * StepMinutes);

    /// Test seam, unsaved and never called in play: puts the tile's ground class in this state from its LastUpdatedMinute on.
    internal static void SetClassState(World world, TileId tile, GroundState state)
    {
        var m = Map.Of(world);
        (world.GroundCache ??= [])[ClassOf(m, tile, Substrate(m, tile))] = Copy(state);
        world.SurfaceCache = null;
    }

    /// The minute a step reads its sky at: fronts hold for longer, and the middle is the moving sun's average to first order.
    internal static long MidStepMinute(long start) => start + StepMinutes / 2 + 1;

    static void StepTo(World world, TileId tile, GroundState state, SubstrateProfile sub, long target)
    {
        var column = new Column(state, sub);
        for (long start = state.LastUpdatedMinute; start < target; start += StepMinutes)
        {
            long middle = MidStepMinute(start);
            column.Step(StepMinutes, Exposure.Surface(world, tile, middle));
            state.Litter = state.Litter.Next(column.Surface, Exposure.OpenAir(world, tile, middle, state.AirWaterM), StepMinutes);
        }
        state.LastUpdatedMinute = Math.Max(state.LastUpdatedMinute, target);
    }

    /// Every tile of a GroundClass shares ground, so a whole-map pass pays once per class, with the result the long
    /// way gives. A minute before the cache's is lived again from the history start.
    static GroundState OfClass(World world, TileId tile, SubstrateProfile sub, long target)
    {
        var m = Map.Of(world);
        var key = ClassOf(m, tile, sub);
        var cache = world.GroundCache ??= [];
        GroundState state;
        if (cache.TryGetValue(key, out var known) && known.LastUpdatedMinute <= target) state = Copy(known);
        else
        {
            state = Baseline(sub);
            state.LastUpdatedMinute = HistoryStartMinute(world);
        }
        StepTo(world, tile, state, sub, target);
        if (known == null || known.LastUpdatedMinute < state.LastUpdatedMinute) cache[key] = Copy(state);
        return state;
    }

    /// The water in a thing found lying loose here: as if it had lain here through all the weather this ground has had.
    public static ItemWater FoundWater(World world, TileId tile, Resource r, double kg) =>
        Items.Resources[r].Freezes ? new(0, At(world, tile).Litter.FoodFrozenLevel)
        : !Items.Resources[r].GetsWet ? default : At(world, tile).Litter.Found(Wetness.PaceFactor(r, kg), Ashore(world, tile));

    static GroundClass ClassOf(GeneratedMap m, TileId tile, SubstrateProfile sub) =>
        new(sub, Map.OverheadCover(m, tile), Map.TemperatureDeltaF(m, tile), Map.WindFactor(m, tile));

    static GroundState Copy(GroundState s) => new()
    {
        Layers = [.. s.Layers.Select(l => new SurfaceLayer
        {
            Material = l.Material, ThicknessM = l.ThicknessM, CompactionPct = l.CompactionPct,
            WaterSaturationPct = l.WaterSaturationPct, FrozenFractionPct = l.FrozenFractionPct,
        })],
        WaterAddedM = s.WaterAddedM,
        WaterDrainedM = s.WaterDrainedM,
        WaterEvaporatedM = s.WaterEvaporatedM,
        WaterOverflowedM = s.WaterOverflowedM,
        SnowFallenM = s.SnowFallenM,
        AirWaterM = s.AirWaterM,
        Litter = s.Litter,
        LastUpdatedMinute = s.LastUpdatedMinute,
    };

    /// A pinned test sky has no past, so its ground starts at minute 0. A seeded one starts a calendar month back, frozen, and
    /// lives June: the weather's longer pre-roll reaches back into spring's frost on the slow clock.
    public static long HistoryStartMinute(World world) => world.FixedWeather == null ? -HistoryMinutes : 0;

    static readonly long HistoryMinutes = (long)Math.Ceiling(30 / SlowClock.Factor) * 1440L;

    // ---- the one read: looking and crossing write nothing, so they read the same ground ----

    /// An open lake's tile reads as the deepest water the ground holds, so a crossing pays its time going round the
    /// water and the ground's own rules apply; a body on it stands Ashore. Snow on the lake's ice waits, unread, for the freeze.
    public static Surface Underfoot(World world, TileId tile)
    {
        var m = Map.Of(world);
        var sub = Substrate(m, tile);
        return Map.IsOpenWater(m, tile, world.Minute) ? OpenWaterSurfaces.GetOrAdd(sub, OpenWaterOver) : OfLand(world, m, tile, sub);
    }

    static Surface OfLand(World world, GeneratedMap m, TileId tile, SubstrateProfile sub)
    {
        long target = world.Minute / StepMinutes * StepMinutes;
        var key = ClassOf(m, tile, sub);
        var surfaces = SurfacesNow(world);
        if (surfaces.TryGetValue(key, out var kept)) return kept;
        var state = world.GroundCache?.GetValueOrDefault(key) is { } known && known.LastUpdatedMinute == target ? known : OfClass(world, tile, sub, target);
        return surfaces[key] = new Column(state, sub).Surface;
    }

    /// This step's surfaces by class: one object until the step ends or a test seam sets a class's state.
    internal static Dictionary<GroundClass, Surface> SurfacesNow(World world)
    {
        long target = world.Minute / StepMinutes * StepMinutes;
        if (world.SurfaceCache is not { } cache || cache.Minute != target) world.SurfaceCache = cache = (target, []);
        return cache.ByClass;
    }

    /// The open water over each substrate, which nothing else changes: a route search over a lake asks it of every tile.
    static readonly System.Collections.Concurrent.ConcurrentDictionary<SubstrateProfile, Surface> OpenWaterSurfaces =
        new(ReferenceEqualityComparer.Instance);

    static Surface OpenWaterOver(SubstrateProfile sub)
    {
        var water = Baseline(sub);
        water.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Water, ThicknessM = MaxStandingWaterDepthM, WaterSaturationPct = 1 });
        return new Column(water, sub).Surface;
    }

    /// Read in place when the class is caught up to the minute.
    internal static double SnowFallenM(World world, TileId tile)
    {
        var m = Map.Of(world);
        var sub = Substrate(m, tile);
        long target = world.Minute / StepMinutes * StepMinutes;
        return world.GroundCache?.GetValueOrDefault(ClassOf(m, tile, sub)) is { } known && known.LastUpdatedMinute == target
            ? known.SnowFallenM : OfClass(world, tile, sub, target).SnowFallenM;
    }

    /// An edge's half of a tile: its top snow packed by the edge to other; the whole tile for no other.
    public static Surface Underfoot(World world, TileId tile, TileId? other)
    {
        var surface = Underfoot(world, tile);
        return other is { } o ? surface.Trodden(Tracks.TroddenLevel(world, tile, o, surface.SnowDepthM)) : surface;
    }

    /// Where people work and rest and animals graze and bed, packed by time spent on it, less the snow melted from it.
    /// A crossing never reads this.
    public static Surface Within(World world, TileId tile) => WithinOver(world, tile, Underfoot(world, tile));

    /// Where a body stands, sits or lies: Within, but on an open lake's tile its shore, for nobody wades the lake.
    public static Surface Ashore(World world, TileId tile)
    {
        var m = Map.Of(world);
        return Map.IsOpenWater(m, tile, world.Minute) ? WithinOver(world, tile, OfLand(world, m, tile, SubstrateProfile.Shore)) : Within(world, tile);
    }

    static Surface WithinOver(World world, TileId tile, Surface surface)
    {
        if (world.Tiles.GetValueOrDefault(tile) is not { } state) return surface;
        if (state.SnowTaken != null)
            surface = surface with { SnowDepthM = Math.Max(0, surface.SnowDepthM - SnowDepthOfWaterM(HollowWaterM(world, tile), surface.SnowPackingLevel)) };
        return state.Trodden == null ? surface : surface.Trodden(Tracks.TroddenLevel(world, tile, surface.SnowDepthM));
    }

    /// The water a tile's snow is short by from melting, less what has fallen on it since.
    static double HollowWaterM(World world, TileId tile) => world.Tiles.GetValueOrDefault(tile)?.SnowTaken is { } taken
        ? Math.Max(0, taken.WaterM - (SnowFallenM(world, tile) - taken.SnowFallenM) * LooseSnowIceFraction / IceExpansion) : 0;

    /// How deep snow at this packing lies that holds this much water.
    public static double SnowDepthOfWaterM(double waterEquivalentM, double packingLevel) => waterEquivalentM * IceExpansion / SnowIceFraction(packingLevel);

    /// Melting kilos of the tile's snow: they come off the whole tile, so the tile's depth falls by microns a litre.
    public static void TakeSnow(World world, TileId tile, double waterKg)
    {
        const double WaterKgPerM3 = 1000;
        double waterM = waterKg / WaterKgPerM3 / (Map.MetresPerTile * Map.MetresPerTile);
        double hollow = HollowWaterM(world, tile);
        if (!world.Tiles.TryGetValue(tile, out var state)) world.Tiles[tile] = state = new TileState();
        state.SnowTaken = new SnowTaken(hollow + waterM, SnowFallenM(world, tile));
    }

    /// The depth snow of this water equivalent lies when it has just fallen.
    public static double FreshSnowDepthM(double waterEquivalentM) => waterEquivalentM * IceExpansion / LooseSnowIceFraction;

    /// The snow over what stands on the tile's ground: the class's, or, where it was
    /// dug off, no more than what has fallen since. Melting lowers it with the class's; new snow fills the hole as it lands.
    public static double SnowOverPlacementsM(World world, TileId tile)
    {
        double depth = Underfoot(world, tile).SnowDepthM;
        return world.Tiles.GetValueOrDefault(tile)?.SnowFallenWhenDugM is double dug ? Math.Min(depth, Math.Max(0, SnowFallenM(world, tile) - dug)) : depth;
    }

    /// Digging the snow off the tile's placements: one hole for the tile, whatever stands in it.
    public static void DigOut(World world, TileId tile)
    {
        if (!world.Tiles.TryGetValue(tile, out var state)) world.Tiles[tile] = state = new TileState();
        state.SnowFallenWhenDugM = SnowFallenM(world, tile);
    }

    public static void Advance(GroundState s, SubstrateProfile sub, int minutes, SurfaceWeather weather)
    {
        var column = new Column(s, sub);
        for (int remaining = minutes; remaining > 0; remaining -= MaxStepMinutes)
            column.Step(Math.Min(remaining, MaxStepMinutes), weather);
    }

    public static double StoredWaterM(GroundState s, SubstrateProfile sub) => s.Layers.Sum(l => TotalWaterM(l, sub));

    static double SnowIceFraction(double compactionPct) =>
        LooseSnowIceFraction + Math.Clamp(compactionPct, 0, 1) * (DenseSnowIceFraction - LooseSnowIceFraction);

    static double PoreCapacityPct(SurfaceLayer l, SubstrateProfile sub) => l.Material switch
    {
        SurfaceMaterial.Snow => 1 - SnowIceFraction(l.CompactionPct),
        SurfaceMaterial.Ground => sub.PoreCapacityPct * (1 - 0.35 * l.CompactionPct),
        SurfaceMaterial.Water => 1,
    };

    static double PoreVolumeM(SurfaceLayer l, SubstrateProfile sub) => l.ThicknessM * PoreCapacityPct(l, sub);
    static double StoredLayerWaterM(SurfaceLayer l, SubstrateProfile sub) => PoreVolumeM(l, sub) * l.WaterSaturationPct;
    static double LiquidWaterM(SurfaceLayer l, SubstrateProfile sub) => StoredLayerWaterM(l, sub) * (1 - l.FrozenFractionPct);
    static double FrozenWaterM(SurfaceLayer l, SubstrateProfile sub) => StoredLayerWaterM(l, sub) * l.FrozenFractionPct;

    /// Water a snow layer is made of rather than holding: melting it releases water and shrinks the layer.
    static double SkeletonWaterEquivalentM(SurfaceLayer l, SubstrateProfile sub) =>
        l.Material == SurfaceMaterial.Snow ? l.ThicknessM * (1 - PoreCapacityPct(l, sub)) / IceExpansion : 0;

    static double TotalWaterM(SurfaceLayer l, SubstrateProfile sub) =>
        l.Material == SurfaceMaterial.Water ? l.ThicknessM : StoredLayerWaterM(l, sub) + SkeletonWaterEquivalentM(l, sub);

    /// How tall the layer stands; ice takes more room than the water it froze from.
    static double PhysicalThicknessM(SurfaceLayer l) => l.Material == SurfaceMaterial.Water
        ? l.ThicknessM * (1 - l.FrozenFractionPct) + IceThicknessM(l)
        : l.ThicknessM;

    static double IceThicknessM(SurfaceLayer pond) => pond.ThicknessM * pond.FrozenFractionPct * IceExpansion;

    /// Callers pass at most the layer's pore volume, and a layer with no room holds nothing: the few
    /// that can pass more take back the difference themselves.
    static void SetStoredWaterM(SurfaceLayer l, SubstrateProfile sub, double waterM, double frozenM)
    {
        double capacity = PoreVolumeM(l, sub);
        double stored = Math.Max(0, waterM);
        if (capacity <= NegligibleM || stored <= 0)
        {
            l.WaterSaturationPct = 0;
            l.FrozenFractionPct = 0;
            return;
        }
        l.WaterSaturationPct = Math.Clamp(stored / capacity, 0, 1);
        l.FrozenFractionPct = Math.Clamp(frozenM / stored, 0, 1);
    }

    /// Working view of one tile's state; holds nothing beyond water in transit within one operation.
    internal sealed class Column(GroundState state, SubstrateProfile sub)
    {
        readonly List<SurfaceLayer> _layers = state.Layers;
        double _displacedWaterM;

        SurfaceLayer GroundLayer => _layers[0];
        SurfaceLayer? Pond => _layers.Count > 1 && _layers[1].Material == SurfaceMaterial.Water ? _layers[1] : null;
        int SnowLayerCount => _layers.Count(l => l.Material == SurfaceMaterial.Snow);

        SurfaceLayer? TopSnow
        {
            get
            {
                for (int i = _layers.Count - 1; i >= 1; i--)
                    if (_layers[i].Material == SurfaceMaterial.Snow) return _layers[i];
                return null;
            }
        }

        double TopSnowCompaction => TopSnow?.CompactionPct ?? 0;

        double TopSnowLiquidFraction => TopSnowFraction(LiquidWaterM);
        double TopSnowFrozenLiquid => TopSnowFraction(FrozenWaterM);

        double TopSnowFraction(Func<SurfaceLayer, SubstrateProfile, double> water)
        {
            var snow = TopSnow;
            if (snow == null) return 0;
            double capacity = PoreVolumeM(snow, sub) * SnowRetentionPct;
            if (capacity <= NegligibleM) return 0;
            return Math.Clamp(water(snow, sub) / capacity, 0, 1);
        }

        double MudLevel
        {
            get
            {
                if (SnowDepthM > 0.02) return 0;
                var g = GroundLayer;
                return Math.Clamp(g.WaterSaturationPct * (1 - g.FrozenFractionPct) * sub.SoftnessLevel, 0, 1);
            }
        }

        public double SurfaceHeightM
        {
            get
            {
                double height = GroundLayer.ThicknessM - sub.ThicknessM;
                for (int i = 1; i < _layers.Count; i++) height += PhysicalThicknessM(_layers[i]);
                return height;
            }
        }

        public double SnowDepthM => _layers.Where(l => l.Material == SurfaceMaterial.Snow).Sum(l => l.ThicknessM);
        public double StandingWaterDepthM => Pond is { } p ? PhysicalThicknessM(p) : 0;
        public double StandingLiquidDepthM => Pond is { } p ? p.ThicknessM * (1 - p.FrozenFractionPct) : 0;

        public Surface Surface => new(SnowDepthM, TopSnowCompaction, TopSnowLiquidFraction, TopSnowFrozenLiquid, MudLevel,
            GroundLayer.WaterSaturationPct * (1 - GroundLayer.FrozenFractionPct), StandingLiquidDepthM, Pond is { } p ? IceThicknessM(p) : 0,
            Pond is { } q && q.FrozenFractionPct > 0.5, SurfaceHeightM, GroundFrozenLevel: GroundLayer.FrozenFractionPct, AirWaterM: state.AirWaterM);

        public void AddSnow(double waterEquivalentM)
        {
            if (waterEquivalentM <= NegligibleM) return;
            state.WaterAddedM += waterEquivalentM;
            double thickness = FreshSnowDepthM(waterEquivalentM);
            state.SnowFallenM += thickness;
            _layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Snow, ThicknessM = thickness });
            Consolidate();
        }

        public void AddWater(double waterDepthM)
        {
            if (waterDepthM <= NegligibleM) return;
            state.WaterAddedM += waterDepthM;
            Percolate(waterDepthM, MaxStepMinutes);
        }

        public void Compact(double pressureFactor)
        {
            double pressure = Math.Clamp(pressureFactor, 0, 1);
            if (pressure <= 0) return;
            for (int i = _layers.Count - 1; i >= 1; i--)
            {
                if (_layers[i].Material != SurfaceMaterial.Snow) continue;
                SetSnowCompaction(_layers[i], _layers[i].CompactionPct + (1 - _layers[i].CompactionPct) * pressure);
                break;
            }
            Consolidate();
        }

        public void Step(int minutes, SurfaceWeather weather)
        {
            if (weather.SnowfallWeMPerMinute > 0) AddSnow(weather.SnowfallWeMPerMinute * minutes);
            if (weather.RainfallMPerMinute > 0) AddWater(weather.RainfallMPerMinute * minutes);
            ChangePhase(minutes, weather);
            Settle(minutes);
            Infiltrate(minutes);
            Drain(minutes);
            RunOff(minutes);
            StirAir(minutes, weather);
            CapPonding();
            Consolidate();
        }

        void ChangePhase(int minutes, SurfaceWeather weather)
        {
            double degrees = weather.AirTemperatureF - FreezingPointF;
            if (Math.Abs(degrees) < 0.01) return;
            double windGain = 1 + weather.WindLevel * WindPhaseChangeFactor;
            double budget = Math.Abs(degrees) * PhaseChangeMPerFPerMinute * windGain * minutes;
            if (degrees > 0) Melt(budget + weather.SunlightLevel * SunMeltMPerMinute * minutes);
            else Freeze(budget);
        }

        void Melt(double budgetM)
        {
            double released = 0;
            for (int i = _layers.Count - 1; i >= 0 && budgetM > NegligibleM; i--)
            {
                var layer = _layers[i];
                double exposure = ExposureAt(i);
                double available = budgetM * exposure;
                if (available <= NegligibleM) continue;

                // Frozen pore water goes before the skeleton holding it.
                double frozenPore = FrozenWaterM(layer, sub);
                if (frozenPore > NegligibleM)
                {
                    double thawed = Math.Min(frozenPore, available);
                    SetStoredWaterM(layer, sub, StoredLayerWaterM(layer, sub), frozenPore - thawed);
                    available -= thawed;
                    budgetM -= thawed / exposure;
                }

                if (layer.Material != SurfaceMaterial.Snow || available <= NegligibleM) continue;

                double skeletonWe = SkeletonWaterEquivalentM(layer, sub);
                double melted = Math.Min(skeletonWe, available);
                if (melted <= NegligibleM) continue;
                ResizeSnow(layer, skeletonWe - melted, StoredLayerWaterM(layer, sub), FrozenWaterM(layer, sub));
                released += melted;
                budgetM -= melted / exposure;
            }
            if (released > NegligibleM) Percolate(released, MaxStepMinutes);
            FlushDisplacedWater();
        }

        /// Freezing moves water between ledger columns, never out.
        void Freeze(double budgetM)
        {
            for (int i = _layers.Count - 1; i >= 0 && budgetM > NegligibleM; i--)
            {
                var layer = _layers[i];
                double exposure = ExposureAt(i);
                double available = budgetM * exposure;
                if (available <= NegligibleM) continue;
                double liquid = LiquidWaterM(layer, sub);
                if (liquid <= NegligibleM) continue;
                double frozenNow = Math.Min(liquid, available);
                SetStoredWaterM(layer, sub, StoredLayerWaterM(layer, sub), FrozenWaterM(layer, sub) + frozenNow);
                budgetM -= frozenNow / exposure;
            }
        }

        /// How much of the weather reaches layer index: snow is a blanket.
        double ExposureAt(int index)
        {
            double snowAbove = 0;
            for (int i = index + 1; i < _layers.Count; i++)
                if (_layers[i].Material == SurfaceMaterial.Snow) snowAbove += _layers[i].ThicknessM;
            return 1 / (1 + snowAbove * SnowInsulationPerMetre);
        }

        void Percolate(double liquidM, int minutes)
        {
            double carried = liquidM;
            for (int i = _layers.Count - 1; i >= 1 && carried > NegligibleM; i--)
            {
                var layer = _layers[i];
                if (layer.Material != SurfaceMaterial.Snow) continue;
                double capacity = PoreVolumeM(layer, sub) * SnowRetentionPct;
                double held = StoredLayerWaterM(layer, sub);
                double room = Math.Max(0, capacity - held);
                double absorbed = Math.Min(carried, Math.Min(room, SnowPermeabilityMPerMinute * minutes));
                if (absorbed > NegligibleM)
                {
                    SetStoredWaterM(layer, sub, held + absorbed, FrozenWaterM(layer, sub));
                    carried -= absorbed;
                }
            }
            if (carried > 0) AddToPond(carried);
        }

        /// On lake ice water runs away, and so does a film too thin to stand as a pond.
        void AddToPond(double liquidM)
        {
            var pond = Pond;
            if (!sub.HoldsStandingWater || (pond == null && liquidM <= NegligibleM))
            {
                state.WaterOverflowedM += liquidM;
                return;
            }
            if (pond == null)
            {
                _layers.Insert(1, new SurfaceLayer { Material = SurfaceMaterial.Water, ThicknessM = liquidM, WaterSaturationPct = 1 });
                return;
            }
            double frozen = pond.ThicknessM * pond.FrozenFractionPct;
            pond.ThicknessM += liquidM;
            pond.WaterSaturationPct = 1;
            pond.FrozenFractionPct = pond.ThicknessM > 0 ? Math.Clamp(frozen / pond.ThicknessM, 0, 1) : 0;
        }

        static void DrawPond(SurfaceLayer pond, double lostM)
        {
            double frozen = pond.ThicknessM * pond.FrozenFractionPct;
            pond.ThicknessM -= lostM;
            pond.FrozenFractionPct = pond.ThicknessM > NegligibleM ? Math.Clamp(frozen / pond.ThicknessM, 0, 1) : 0;
        }

        void Infiltrate(int minutes)
        {
            var pond = Pond;
            if (pond == null) return;
            double liquid = pond.ThicknessM * (1 - pond.FrozenFractionPct);
            if (liquid <= NegligibleM) return;
            var g = GroundLayer;
            double room = Math.Max(0, PoreVolumeM(g, sub) - StoredLayerWaterM(g, sub));
            double soaked = Math.Min(liquid, Math.Min(room, sub.PermeabilityMPerMinute * minutes));
            if (soaked <= NegligibleM) return;
            SetStoredWaterM(g, sub, StoredLayerWaterM(g, sub) + soaked, FrozenWaterM(g, sub));
            DrawPond(pond, soaked);
        }

        void Drain(int minutes)
        {
            var g = GroundLayer;
            double capacity = PoreVolumeM(g, sub);
            if (capacity <= NegligibleM) return;
            double held = StoredLayerWaterM(g, sub);
            double frozen = FrozenWaterM(g, sub);
            double free = Math.Max(0, held - frozen - capacity * sub.RetentionPct);
            if (free <= NegligibleM) return;
            double lost = Math.Min(free, free * sub.DrainagePerMinute * minutes);
            SetStoredWaterM(g, sub, held - lost, frozen);
            state.WaterDrainedM += lost;
        }

        /// Ponded water finds a way off the tile. Rock sheds it; peat does not.
        void RunOff(int minutes)
        {
            var pond = Pond;
            if (pond == null) return;
            double liquid = pond.ThicknessM * (1 - pond.FrozenFractionPct);
            if (liquid <= NegligibleM) return;
            double lost = Math.Min(liquid, liquid * sub.RunoffPerMinute * minutes);
            if (lost <= NegligibleM) return;
            DrawPond(pond, lost);
            state.WaterOverflowedM += lost;
        }

        void StirAir(int minutes, SurfaceWeather weather)
        {
            double airF = weather.AirTemperatureF, capacityM = GroundAir.CapacityM(airF);
            double widerM = weather.WiderAirWaterM;
            double airWaterM = state.AirWaterM ?? widerM;
            double evaporated = state.WaterEvaporatedM;
            Evaporate(minutes, weather, GroundAir.EvaporationFactor(airWaterM, airF), Math.Max(0, capacityM - airWaterM));
            airWaterM = GroundAir.Mixed(airWaterM + state.WaterEvaporatedM - evaporated, widerM, weather.WindLevel, minutes);
            state.AirWaterM = Math.Min(airWaterM, capacityM);
            AddDew(airWaterM - capacityM);
        }

        void AddDew(double dewM)
        {
            if (dewM <= NegligibleM) return;
            state.WaterAddedM += dewM;
            var g = GroundLayer;
            double soaked = _layers.Count > 1 ? 0 : Math.Min(dewM, Math.Max(0, PoreVolumeM(g, sub) - StoredLayerWaterM(g, sub)));
            if (soaked > 0) SetStoredWaterM(g, sub, StoredLayerWaterM(g, sub) + soaked, FrozenWaterM(g, sub));
            if (dewM > soaked) Percolate(dewM - soaked, MaxStepMinutes);
        }

        void Evaporate(int minutes, SurfaceWeather weather, double airFactor, double roomM)
        {
            double rate = Math.Min(roomM, BaseEvaporationMPerMinute * (1 + weather.WindLevel * 2) * (1 + weather.SunlightLevel * 3) * airFactor * minutes);
            if (rate <= NegligibleM) return;

            var top = _layers[^1];
            double liquid = top.Material == SurfaceMaterial.Water
                ? top.ThicknessM * (1 - top.FrozenFractionPct)
                : LiquidWaterM(top, sub);
            double lost = Math.Min(rate, liquid);
            if (lost <= NegligibleM)
            {
                if (top.Material != SurfaceMaterial.Snow) return; // dry snow still sublimates
                double skeletonWe = SkeletonWaterEquivalentM(top, sub);
                double sublimated = Math.Min(rate, skeletonWe);
                if (sublimated <= NegligibleM) return;
                ResizeSnow(top, skeletonWe - sublimated, StoredLayerWaterM(top, sub), FrozenWaterM(top, sub));
                state.WaterEvaporatedM += sublimated;
                return;
            }
            if (top.Material == SurfaceMaterial.Water) DrawPond(top, lost);
            else SetStoredWaterM(top, sub, StoredLayerWaterM(top, sub) - lost, FrozenWaterM(top, sub));
            state.WaterEvaporatedM += lost;
        }

        void CapPonding()
        {
            var pond = Pond;
            if (pond == null) return;
            double excess = pond.ThicknessM * (1 - pond.FrozenFractionPct) - MaxStandingWaterDepthM;
            if (excess <= NegligibleM) return;
            DrawPond(pond, excess);
            state.WaterOverflowedM += excess;
        }

        void Settle(int minutes)
        {
            for (int i = 1; i < _layers.Count; i++)
            {
                var layer = _layers[i];
                if (layer.Material != SurfaceMaterial.Snow) continue;
                SetSnowCompaction(layer, layer.CompactionPct + (1 - layer.CompactionPct) * SnowSettlingPerMinute * minutes);
            }
            FlushDisplacedWater();
        }

        /// Compact a snow layer, conserving its ice. Water squeezed out is displaced downward, not deleted.
        void SetSnowCompaction(SurfaceLayer layer, double compaction)
        {
            double skeletonWe = SkeletonWaterEquivalentM(layer, sub);
            double water = StoredLayerWaterM(layer, sub);
            double frozen = FrozenWaterM(layer, sub);

            double skeletonM = skeletonWe * IceExpansion;
            double target = Math.Clamp(compaction, layer.CompactionPct, 1);
            // Frozen pore water is a solid: stop compacting where the ice fraction reaches
            // the skeleton's share of skeleton and frozen together, or the skeleton grows out of nothing and breaks the water ledger.
            if (frozen > NegligibleM && skeletonM > NegligibleM)
            {
                double maxCompaction = (skeletonM / (skeletonM + frozen) - LooseSnowIceFraction) / (DenseSnowIceFraction - LooseSnowIceFraction);
                target = Math.Max(layer.CompactionPct, Math.Min(target, maxCompaction));
            }
            layer.CompactionPct = target;
            layer.ThicknessM = skeletonM / SnowIceFraction(target);
            SetStoredWaterM(layer, sub, Math.Min(water, PoreVolumeM(layer, sub)), frozen);
            Displace(water - StoredLayerWaterM(layer, sub));
        }

        /// A crumb of skeleton too small to keep as a layer melts into the water it leaves behind.
        void ResizeSnow(SurfaceLayer layer, double skeletonWeM, double waterM, double frozenM)
        {
            bool crumb = skeletonWeM <= NegligibleM;
            layer.ThicknessM = crumb ? 0 : skeletonWeM * IceExpansion / SnowIceFraction(layer.CompactionPct);
            double kept = Math.Min(waterM, PoreVolumeM(layer, sub));
            SetStoredWaterM(layer, sub, kept, Math.Min(frozenM, kept));
            Displace(waterM - StoredLayerWaterM(layer, sub) + (crumb ? Math.Max(0, skeletonWeM) : 0));
        }

        /// Water a layer could no longer hold, in transit down. However little, it is never dropped:
        /// settling saturated snow squeezes out a sub-nanometre every sub-step, which would break the ledger.
        void Displace(double waterM)
        {
            if (waterM > 0) _displacedWaterM += waterM;
        }

        void FlushDisplacedWater()
        {
            if (_displacedWaterM <= 0) return;
            double displaced = _displacedWaterM;
            _displacedWaterM = 0;
            Percolate(displaced, MaxStepMinutes);
        }

        /// Coarsens an over-full stack, never by discarding material.
        void Consolidate()
        {
            FlushDisplacedWater();
            for (int i = _layers.Count - 1; i >= 1; i--)
            {
                var layer = _layers[i];
                bool empty = layer.Material == SurfaceMaterial.Water
                    ? layer.ThicknessM <= NegligibleM
                    : layer.ThicknessM <= NegligibleM && StoredLayerWaterM(layer, sub) <= NegligibleM;
                if (!empty) continue;
                double stranded = TotalWaterM(layer, sub);
                _layers.RemoveAt(i);
                if (stranded > NegligibleM) Percolate(stranded, MaxStepMinutes);
                else if (stranded > 0) state.WaterOverflowedM += stranded; // too little to stand anywhere
            }

            for (int i = _layers.Count - 1; i >= 2; i--)
            {
                if (_layers[i].Material != SurfaceMaterial.Snow || _layers[i - 1].Material != SurfaceMaterial.Snow) continue;
                if (Math.Abs(_layers[i].CompactionPct - _layers[i - 1].CompactionPct) > MergeCompactionTolerance) continue;
                MergeSnow(i - 1, i);
            }

            while (SnowLayerCount > MaxSnowLayers) MergeClosestSnow();
            FlushDisplacedWater();
        }

        void MergeClosestSnow()
        {
            int best = -1;
            double closest = double.MaxValue;
            for (int i = 1; i < _layers.Count - 1; i++)
            {
                if (_layers[i].Material != SurfaceMaterial.Snow || _layers[i + 1].Material != SurfaceMaterial.Snow) continue;
                double gap = Math.Abs(_layers[i].CompactionPct - _layers[i + 1].CompactionPct);
                if (gap >= closest) continue;
                closest = gap;
                best = i;
            }
            // Snow layers lie in one unbroken run above the ground and any pond, so a pair always exists.
            if (best < 0) throw new InvalidOperationException("More than three snow layers but no adjacent pair to merge");
            MergeSnow(best, best + 1);
        }

        void MergeSnow(int lower, int upper)
        {
            var a = _layers[lower];
            var b = _layers[upper];
            double skeletonA = SkeletonWaterEquivalentM(a, sub);
            double skeletonB = SkeletonWaterEquivalentM(b, sub);
            double skeleton = skeletonA + skeletonB;
            double water = StoredLayerWaterM(a, sub) + StoredLayerWaterM(b, sub);
            double frozen = FrozenWaterM(a, sub) + FrozenWaterM(b, sub);
            if (skeleton > NegligibleM) a.CompactionPct = (a.CompactionPct * skeletonA + b.CompactionPct * skeletonB) / skeleton;
            ResizeSnow(a, skeleton, water, frozen);
            _layers.RemoveAt(upper);
        }
    }
}
