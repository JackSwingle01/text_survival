namespace Survival;

public enum ConditionKind { Buried, Shut, Occupied, Effect, FrozenIn, Snared }

/// GLOSSARY: Condition. Effect: a modifying one ("40% spoiled"). Missing: what fetching would let the agent clear it.
public sealed record Condition(ConditionKind Kind, string Name, bool Blocking, string? Reason = null, Missing? Missing = null, Verb? Clear = null);

/// The one place a blocking condition is decided (decision record "Conditions are derived, never stored"). Reads only.
public static class Conditions
{
    public const string OutOfReach = "it is out of reach", BuriedReason = "it is buried under the snow",
        ShutReason = "it is shut in a cache it cannot get into",
        FrozenInReason = "it is frozen to the ground; a stone or a blade breaks it free",
        SnaredReason = "it is held in a snare; its setter frees it by checking the snare";

    public const Capability FreesIt = Capability.Striking | Capability.Cutting;

    /// Wherever the agent stands: a planner asks of a feature it is not beside.
    public static IReadOnlyList<Condition> Of(World world, AgentId who, LocationFeature t)
    {
        LocationFeatures.Require(world, t);
        var conditions = new List<Condition>();
        if (Occupied(world, who, t) is { } occupied) conditions.Add(occupied);
        if (Buried(world, who, t) is { } buried) conditions.Add(buried);
        if (Shut(world, who, t) is { } shut) conditions.Add(shut);
        if (FrozenIn(world, who, t) is { } frozenIn) conditions.Add(frozenIn);
        if (Snared(world, who, t) is { } snared) conditions.Add(snared);
        if (t.Kind == LocationFeatureKind.Carcass && Carcasses.Find(world, t.Tile, t.Index) is { } c && Carcasses.HasSoftTissue(c))
            conditions.AddRange(Names.EffectsOf(c.Effects).Select(name => new Condition(ConditionKind.Effect, name, Blocking: false)));
        return conditions;
    }

    public static Refusal? Refusal(World world, AgentId who, LocationFeature t)
    {
        LocationFeatures.Require(world, t);
        if (world.Agent(who).Tile != t.Tile) return new(OutOfReach);
        return Of(world, who, t).FirstOrDefault(c => c.Blocking) is { } b ? new(b.Reason!, b.Missing) : null;
    }

    public static bool Blocked(World world, AgentId who, LocationFeature t) => Of(world, who, t).Any(c => c.Blocking);

    /// What a planner can know of a place it is not at: not who stands there now.
    public static bool BlockedFromAfar(World world, AgentId who, LocationFeature t) =>
        Of(world, who, t).Any(c => c.Blocking && c.Kind != ConditionKind.Occupied);

    /// What is put down lies on top, so no condition of the pile bars adding to it.
    public static Refusal? PutDownRefusal(World world, AgentId who, TileId tile) => world.Agent(who).Tile != tile ? new(OutOfReach) : null;

    static Condition? Buried(World world, AgentId who, LocationFeature t)
    {
        if (PlacementHeightM(world, t) is not double h || Ground.SnowOverPlacementsM(world, t.Tile) <= h) return null;
        return new Condition(ConditionKind.Buried, "buried", Blocking: true, BuriedReason, CanDig(world.Agent(who)) ? null : new MissingCapability(Capability.Digging));
    }

    static double? PlacementHeightM(World world, LocationFeature t) => t.Kind switch
    {
        LocationFeatureKind.Pool => Pools.Def(world, new PoolId(t.Tile, t.Index)) switch
        {
            StockPool s when Pools.IsHidden(s) => s.PlacementHeightM,
            ShelterFind f => f.PlacementHeightM,
            _ => null,
        },
        LocationFeatureKind.Shelter => Shelters.At(world, t.Tile)?.FromFind is int find && Pools.At(world, t.Tile)[find] is ShelterFind f ? f.PlacementHeightM : null,
        // The snow under and over a pile, a carcass or a body is one depth: no placement height to bury.
        LocationFeatureKind.Agent or LocationFeatureKind.Body or LocationFeatureKind.Carcass or LocationFeatureKind.Pile or LocationFeatureKind.Fire
            or LocationFeatureKind.Rack or LocationFeatureKind.Cache or LocationFeatureKind.Track or LocationFeatureKind.Trodden
            or LocationFeatureKind.Bedding or LocationFeatureKind.Snare => null,
    };

    public static bool AnyBuriedAt(World world, AgentId who, TileId tile) =>
        LocationFeatures.At(world, tile).Any(t => Buried(world, who, t) != null);

    public static bool CanDig(Agent a) =>
        Items.PackOf(a) is { } pack && Capabilities.Of(pack).HasFlag(Capability.Digging) || AbilitiesOf(a).HasFlag(Ability.Digs);

    static Condition? Shut(World world, AgentId who, LocationFeature t)
    {
        if (t.Kind != LocationFeatureKind.Cache) return null;
        var c = world.Caches[new CacheId(t.Index)];
        if (Caches.Open(world, c) || (Caches.Row(c.Kind).LetsIn & AbilitiesOf(world.Agent(who))) != 0) return null;
        return new Condition(ConditionKind.Shut, "shut", Blocking: true, ShutReason);
    }

    /// It bars lifting and turning it, which is what hands do: an animal gnaws it where it lies.
    static Condition? FrozenIn(World world, AgentId who, LocationFeature t)
    {
        if (t.Kind != LocationFeatureKind.Carcass || Carcasses.Find(world, t.Tile, t.Index) is not { } c) return null;
        var agent = world.Agent(who);
        var freezing = ItemEffects.Freezing;
        if (!AbilitiesOf(agent).HasFlag(Ability.Hands) || Carcasses.Frozen(c) < freezing.FrozenInAt
            || world.Minute - (c.LooseMinute ?? c.DiedMinute) < freezing.FreezeOnHours * 60) return null;
        bool canFree = Items.PackOf(agent) is { } pack && (Capabilities.Of(pack) & FreesIt) != 0;
        return new Condition(ConditionKind.FrozenIn, "frozen in", Blocking: true, FrozenInReason, canFree ? null : new MissingCapability(FreesIt));
    }

    /// Held in a snare: out of people's hands until its setter checks it. An animal takes it as it lies, and breaks the snare (Snares.Taken).
    static Condition? Snared(World world, AgentId who, LocationFeature t)
    {
        if (t.Kind != LocationFeatureKind.Carcass || Snares.Holding(world, t.Tile, t.Index) == null) return null;
        if (!AbilitiesOf(world.Agent(who)).HasFlag(Ability.Hands)) return null;
        return new Condition(ConditionKind.Snared, "in a snare", Blocking: true, SnaredReason);
    }

    internal static Ability AbilitiesOf(Agent a) => SpeciesTable.Of(a.Species).Abilities;

    /// Cleared by their leaving, their fright, or an encounter; never against a predator, who meets another in a fight.
    public static Condition? Occupied(World world, AgentId who, LocationFeature t)
    {
        LocationFeatures.Require(world, t);
        if (world.Agent(who) is { Mind: AnimalMind } animal && Fauna.IsPredator(animal.Species)) return null;
        var occupants = Fauna.Occupants(world, t, who);
        return occupants.Count == 0 ? null
            : new Condition(ConditionKind.Occupied, "occupied", Blocking: true, $"{Cause.Describe(world, occupants.Min())} occupies it");
    }
}
