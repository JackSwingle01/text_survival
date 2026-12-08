namespace Survival;

/// What food, water and rest pay a body where they lie: the forecasts a mind weighs its sources by (Deciding), read off the body,
/// its memory and the world.
public static partial class Fauna
{
    /// Asleep away from its den, a denning animal sleeps lighter (D).
    internal const double OpenSleepFactor = 0.75;

    public static Source? WaterHere(World world, Agent animal) => Work.WaterAt(new WorldView(world, animal.Mind.Memory), animal.Tile, animal.Body);

    public static double RestPerMinute(Agent animal, TileId tile) =>
        SleepDebt.RepayPerMinute(SpeciesTable.Of(animal.Species), animal.Body.SleepDebtMinutes) * SleepFactor(animal, tile);

    internal static double SleepFactor(Agent animal, TileId tile) => animal.Mind.Camp is TileId den && den != tile ? OpenSleepFactor : 1;

    internal static bool EatsMeat(Species s) => Eats(s).Contains(Resource.RawMeat);

    /// A forecast: the meat of a catch it has room for, over the minutes to take one (SmallGame.HuntRate) and eat it.
    internal static double SmallGameHere(World world, Agent animal)
    {
        if (!EatsMeat(animal.Species) || (animal.Mind.Offered ??= Verbs.At(world, animal.Id)).Tile.Pick(a => a is HuntSmallGame) is not { Refused: null }) return 0;
        var (catches, kcal) = SmallGame.HuntRate(world, animal);
        if (catches <= 0) return 0;
        double eaten = Math.Min(kcal, Math.Max(1, RoomKcal(animal)));
        return eaten / (1 / catches + eaten / FeedKcalPerMinute);
    }

    /// Minutes to fill its room at a rate after a setup: the planner's weighing of sources on one tile (Planner.Choose).
    internal static double FillMinutes(Agent animal, double kcalPerMinute, int setupMinutes = 0) =>
        kcalPerMinute > 0 ? Math.Max(1, RoomKcal(animal)) / kcalPerMinute + setupMinutes : double.PositiveInfinity;

    internal static double FeedKcalPerMinute => FeedKgPerMinute * MeatKcalPerKg;

    /// A forecast: the kcal a minute a carcass pays a meat-eater on the tile, here from what it can reach, elsewhere from what it has sensed.
    internal static double MeatAt(World world, Agent animal, Mind mind, TileId tile)
    {
        if (IsPrey(animal.Species)) return 0;
        if (tile == animal.Tile) return CanFeed(world, animal) && !HeldKill(world, animal) ? FeedKcalPerMinute : 0;
        return !WalkerKeepsOff(world, animal, tile) && mind.Memory.KnowsCarcass(tile) ? FeedKcalPerMinute : 0;
    }

    /// A forecast: what the pile or cache it would feed at on the tile pays it (StoreAt), its break-in the source's setup.
    public static Source? PileOrCacheSource(World world, Agent animal, TileId tile) =>
        StoreAt(world, animal, animal.Mind, tile) is { } s ? new Source(s.KcalPerMinute, SetupMinutes: s.BreakInLeft) : null;

    internal readonly record struct Store(CacheId? Cache, double KcalPerMinute, int BreakInLeft);

    /// The pile or cache on the tile that fills it soonest (FillMinutes), the pile on a tie: here what it reaches, elsewhere what it sensed and gets into.
    internal static Store? StoreAt(World world, Agent animal, Mind mind, TileId tile)
    {
        bool here = tile == animal.Tile;
        if (here ? StoreRefusal(world, animal) != null : !mind.Memory.KnowsStore(tile)) return null;
        Store? best = null;
        foreach (var (feature, cache) in StoresOn(world, animal, tile))
        {
            if (here ? Conditions.Refusal(world, animal.Id, feature) != null : !(cache is CacheId id ? mind.Memory.KnowsCache(tile, id) : mind.Memory.KnowsPile(tile)) || Conditions.Blocked(world, animal.Id, feature)) continue;
            double kcal = 0;
            foreach (var (r, kg) in Bite(StoreContents(world, tile, cache)!, animal, double.PositiveInfinity)) kcal += kg * Items.Resources[r].KcalPerKg;
            int breakIn = cache is CacheId c ? Caches.BreakInLeft(world, world.Caches[c], animal) : 0;
            if (kcal > 0 && (best is not { } b || FillMinutes(animal, kcal, breakIn) < FillMinutes(animal, b.KcalPerMinute, b.BreakInLeft)))
                best = new Store(cache, kcal, breakIn);
        }
        return best != null && !here && !WouldFeedAmong(world, animal, tile) ? null : best;
    }

    internal static double RichestBiteKcal(Species s) => Eats(s) is [var richest, ..] ? FeedKgPerMinute * Items.Resources[richest].KcalPerKg : 0;

    internal static Source? FoodAt(World world, Agent animal, Mind mind, TileId tile, HuntingParty? hunting = null, bool smallGame = true,
        Func<FoodKind, bool>? failed = null) => BestFoodAt(world, animal, mind, tile, hunting, smallGame, failed).Source;

    internal static (Source? Source, FoodKind Kind) BestFoodAt(World world, Agent animal, Mind mind, TileId tile, HuntingParty? hunting = null,
        bool smallGame = true, Func<FoodKind, bool>? failed = null)
    {
        (Source? Source, FoodKind Kind) best = default;
        void Weigh(FoodKind kind, double rate, int setup = 0)
        {
            if (rate > 0 && failed?.Invoke(kind) != true
                && (best.Source is not { } b || FillMinutes(animal, rate, setup) < FillMinutes(animal, b.PerMinute, b.SetupMinutes)))
                best = (new Source(rate, SetupMinutes: setup), kind);
        }
        Weigh(FoodKind.Meat, MeatAt(world, animal, mind, tile));
        if (StoreAt(world, animal, mind, tile) is { } store) Weigh(FoodKind.Store, store.KcalPerMinute, store.BreakInLeft);
        Weigh(FoodKind.Graze, GrazeAt(world, animal, tile)?.PerMinute ?? 0);
        // Weighed where it stands only: it draws no one across the valley, nor costs a search of it.
        if (smallGame && tile == animal.Tile) Weigh(FoodKind.Quarry, SmallGameHere(world, animal));
        // Quarry away from its tile is a source only when its pack is ready to go together.
        if (Combat.Hunts(animal.Species) && (hunting ?? Hunting(world, animal)) is var party && (party.Together || tile == animal.Tile))
            Weigh(FoodKind.Quarry, HuntAt(world, animal, mind, tile, party));
        return best;
    }

    /// An Eat step's Index. Only grazing and a store are marked failed: a carcass eaten out is gone of itself, quarry moves.
    public enum FoodKind { Quarry, Meat, Store, Graze }

    internal static bool Marks(FoodKind kind) => kind is FoodKind.Store or FoodKind.Graze;

    /// Who would hunt with it (Hunters), the room it has to eat into a kill, and whether its pack would set out with it (PackReady).
    internal readonly record struct HuntingParty(int Hunters, double RoomKcal, bool Together = true);

    /// The gate on a hunt (HuntPays): a kill chance floor at any hunger, and the injury chance it risks, fed to starving (Desperation).
    internal const double KillChanceFloor = 0.10, CalmInjuryTolerance = 0.15, DesperateInjuryTolerance = 0.75;

    internal static HuntingParty Hunting(World world, Agent animal) => new(Hunters(world, animal).Count, Math.Max(1, RoomKcal(animal, animal.Body)));

    /// 0 at or below its species' hungryAt to 1 at or above its starvingAt (temperament), from its own hunger; read, never kept.
    public static double Desperation(Agent animal)
    {
        var t = SpeciesTable.Of(animal.Species).Temperament;
        double hunger = Hunger(animal);
        if (hunger <= t.HungryAt) return 0;
        return hunger >= t.StarvingAt ? 1 : (hunger - t.HungryAt) / (t.StarvingAt - t.HungryAt);
    }

    public static bool HuntPays(Agent animal, double killChance, double injuryChance) =>
        killChance >= KillChanceFloor
        && injuryChance <= CalmInjuryTolerance + (DesperateInjuryTolerance - CalmInjuryTolerance) * Desperation(animal);

    internal static double GatedKillChance(Agent animal, int hunters, Species quarry, int herd) =>
        Combat.KillChance(animal.Species, hunters, quarry, herd) is var kill
        && HuntPays(animal, kill, Combat.InjuryChance(animal.Species, hunters, quarry, herd)) ? kill : 0;

    /// A forecast: the kcal a minute a hunt on the tile pays it, from the herds it has sensed there (HuntAt, its hunters as they are).
    public static double HuntSource(World world, Agent animal, TileId tile) => HuntAt(world, animal, animal.Mind, tile, Hunting(world, animal));

    /// A forecast: the best gated kill chance (GatedKillChance) of the herds sensed there x the feeding rate x its share; none while afraid.
    internal static double HuntAt(World world, Agent animal, Mind mind, TileId tile, HuntingParty hunting)
    {
        if (mind.Fear > AfraidLevel) return 0;
        double best = 0;
        foreach (var (_, s) in mind.Memory.Sightings)
        {
            if (s.Tile != tile || !IsQuarrySighting(s)) continue;
            var quarry = s.Species;
            double chance = GatedKillChance(animal, hunting.Hunters, quarry, s.Count);
            best = Math.Max(best, chance * FeedKcalPerMinute * Math.Min(1, Carcasses.MeatKcalOf(quarry) / (hunting.Hunters * hunting.RoomKcal)));
        }
        return best;
    }

    /// The quarry on its tile it has the best kill chance against of those that pass the gate (HuntPays), the first in id order on a tie.
    internal static Agent? QuarryHere(World world, Agent predator)
    {
        int hunters = Hunters(world, predator).Count;
        Agent? best = null;
        double bestChance = 0;
        foreach (var a in Nearby.At(world, predator.Tile))
        {
            if (HasHands(a) || !IsQuarry(a.Species) || !Sim.IsAlive(a) || Combat.EncounterOf(world, a.Id) != null) continue;
            double chance = GatedKillChance(predator, hunters, a.Species, Combat.Side(world, a).Count);
            if (chance > bestChance) (best, bestChance) = (a, chance);
        }
        return best;
    }

    internal static IEnumerable<TileId> FoodKnown(IMemory memory)
    {
        foreach (var t in memory.FoodTiles) yield return t;
        foreach (var (_, s) in memory.Sightings)
            if (IsQuarrySighting(s)) yield return s.Tile;
    }

    internal static bool IsQuarrySighting(Sighting s) => !s.Threat && IsQuarry(s.Species);
}
