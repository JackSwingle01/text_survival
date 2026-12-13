namespace Survival;

public enum RemainsStage { Flesh, Skeletal, Bones, Gone }

public enum DeathLook { Starved, Parched, Frozen }

/// Who left a wound, as its marks show: never who they were. No weapon: hands or a stone.
public readonly record struct WoundMaker(Species Species,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ToolType? Weapon = null);

/// What a survivor reads on remains with flesh on them. It holds no cause and no one's identity, so neither can reach the page.
public sealed record RemainsReading(IReadOnlyList<WoundMaker> Wounds,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DeathLook? Look,
    IReadOnlyList<Species> EatenBy)
{
    public bool Equals(RemainsReading? other) => other is not null && Look == other.Look
        && Wounds.SequenceEqual(other.Wounds) && EatenBy.SequenceEqual(other.EatenBy);

    public override int GetHashCode() => HashCode.Combine(Look, Wounds.Count, EatenBy.Count);
}

/// Where a person lies buried, since DugMinute, and who dug it.
public sealed record Grave(TileId Tile, long DugMinute, Cause Cause);

/// Stage reads hours stepped each minute; world changes settle only at the top of each clock hour (Hour),
/// so they happen at the same minute however the clock is stepped and whoever looks.
public static class Remains
{
    /// Effective hours to bones for a 70 kg body: ten days at a thaw. Three would leave scavengers nothing.
    public const double SkeletalHours70Kg = 240;
    public const double StrippedFloorPct = 0.1;
    public const double ScatterHours = 240;
    /// About sixty days at a thaw, two hundred and forty in a hard frost.
    public const double GoneHours = 1440;
    public static double SkeletalHours(double bodyKg) => SkeletalHours70Kg * Math.Cbrt(Math.Max(1, bodyKg) / 70);

    /// By Spoiling's air bands, so a carcass and the meat cut from it age alike.
    public static double HoursPerMinute(double airF) => Effects.AirFactor(ItemEffects.SpoilingGrowth, airF) / 60;

    /// A person's body at any stage: lying where they fell, or the bones it scattered to.
    public static bool IsHumanBody(World world, LocationFeature t) => t.Kind switch
    {
        LocationFeatureKind.Body => world.Agents.TryGetValue(new AgentId(t.Index), out var a) && a.Tile == t.Tile && LiesAsBody(a),
        LocationFeatureKind.Carcass => Carcasses.Find(world, t.Tile, t.Index)?.Animal == Human,
        LocationFeatureKind.Agent or LocationFeatureKind.Pool or LocationFeatureKind.Pile or LocationFeatureKind.Fire or LocationFeatureKind.Shelter
            or LocationFeatureKind.Track or LocationFeatureKind.Trodden or LocationFeatureKind.Rack or LocationFeatureKind.Cache
            or LocationFeatureKind.Bedding or LocationFeatureKind.Snare or LocationFeatureKind.Grave => false,
    };

    public static AgentId? PersonOf(LocationFeature t) => t.Kind == LocationFeatureKind.Body ? new AgentId(t.Index) : null;

    /// Whatever is still on them goes into the ground with them: a person's pack and what they wore, or the bones. The grave
    /// keeps who lies in it, so one who knew them can still find them.
    public static void Bury(World world, LocationFeature t, AgentId by)
    {
        AgentId person;
        if (PersonOf(t) is { } lying)
        {
            person = lying;
            Agents.Remove(world, lying);
        }
        else
        {
            var bones = Carcasses.Find(world, t.Tile, t.Index)!;
            person = bones.Person ?? throw new InvalidOperationException($"{t}: a person's bones that keep no one's id");
            Carcasses.Remove(world, t.Tile, bones);
        }
        world.Graves[person] = new Grave(t.Tile, world.Minute, new Cause(by, $"dug by {Cause.Describe(world, by)}"));
    }

    /// What is left of a person as the sign a finder reads: their body where it lies, the bones it scattered to, or their grave.
    public static Sign? SignOf(World world, AgentId person)
    {
        if (world.Agents.TryGetValue(person, out var a)) return LiesAsBody(a) ? Signs.BodyOf(a) : null;
        if (world.Graves.TryGetValue(person, out var grave)) return Signs.GraveOf(person, grave);
        return Carcasses.BonesOf(world, person) is var (tile, bones) ? Signs.Of(world, new(LocationFeatureKind.Carcass, tile, bones.Id), bones) : null;
    }

    public const string Human = nameof(Species.Human);
    public const string NothingOnIt = "there is nothing on it";
    public static readonly Refusal NoOneEatsAPerson = new("no one eats a person", Never: true),
        NoOneButchersAPerson = new("no one butchers a person", Never: true);

    public static bool IsPerson(Agent a) => SpeciesTable.Of(a.Species).Body == BodyKind.Human;

    public static bool LiesAsBody(Agent a) => IsPerson(a) && !Sim.IsAlive(a);

    public static bool IsAPersons(Carcass c) => c.Animal == Human;

    /// Until it scatters: a skeleton still wears what it wore. The player's body is left whole for the run's end, as Fauna.Pickable leaves it.
    public static bool Searchable(World world, Agent dead) =>
        dead.Id != AgentId.Player && LiesAsBody(dead) && StageOf(world, dead) is RemainsStage.Flesh or RemainsStage.Skeletal;

    public static Agent? SearchableBody(World world, AgentId id) =>
        world.Agents.TryGetValue(id, out var dead) && Searchable(world, dead) ? dead : null;

    public static bool CarriesAnything(Agent dead) =>
        dead.Body.Worn.Count > 0 || Items.PackOf(dead) is { } pack && !Items.IsEmpty(pack);

    public static void LayOutKit(World world, Agent dead, Cause pileCause)
    {
        var kit = Items.PackOf(dead) is { } pack ? Items.TakeEverything(pack) : new Inventory();
        kit.Gear.AddRange(dead.Body.Worn);
        dead.Body.Worn.Clear();
        if (!Items.IsEmpty(kit)) Items.AddAll(Items.PileAt(world, dead.Tile, pileCause), kit);
    }

    internal static void Minute(World world)
    {
        foreach (var dead in world.Agents.Values)
            if (dead.Body.DiedMinute != null && LiesAsBody(dead))
                dead.Body.EffectiveHoursDead += HoursPerMinute(ItemEffects.StandingAirF(world, dead.Tile));
    }

    /// Eating speeds the rot; cutting does not, because the flesh left rots no faster for what a butcher took.
    public static double FleshLeftPct(Carcass c)
    {
        double uneaten = Carcasses.FleshKg(c) + Carcasses.CutFleshKg(c);
        return c.FleshAtDeathKg <= 0 ? (uneaten > 0 ? 1 : 0) : Math.Clamp(uneaten / c.FleshAtDeathKg, 0, 1);
    }

    public static RemainsStage StageOf(World world, TileId tile, Carcass c)
    {
        double hours = c.EffectiveHours;
        if (hours >= GoneHours) return RemainsStage.Gone;
        double left = FleshLeftPct(c);
        if (left <= 0 || !Carcasses.HasSoftTissue(c) || hours >= SkeletalHours(c.BodyWeightKg) * Math.Max(StrippedFloorPct, left))
            return RemainsStage.Bones;
        return RemainsStage.Flesh;
    }

    public static WoundMaker[]? WoundsOf(BodyState body)
    {
        var makers = body.Regions.SelectMany(r => r.Injuries).Select(i => i.Maker).OfType<WoundMaker>().Distinct().ToArray();
        return makers.Length > 0 ? makers : null;
    }

    public static DeathLook? LookOf(Cause? cause) =>
        cause == Body.TheCold ? DeathLook.Frozen : cause == Body.Starvation ? DeathLook.Starved : cause == Body.Thirst ? DeathLook.Parched : null;

    public static RemainsReading? ReadingOf(World world, TileId tile, Carcass c) =>
        StageOf(world, tile, c) == RemainsStage.Flesh ? new([.. c.Wounds ?? []], c.Look, [.. c.EatenBy ?? []]) : null;

    public static RemainsReading? ReadingOf(World world, Agent dead) =>
        StageOf(world, dead) == RemainsStage.Flesh ? new(WoundsOf(dead.Body) ?? [], LookOf(dead.Body.DeathCause), [.. dead.Body.EatenBy ?? []]) : null;

    internal static List<Species> WithEater(List<Species>? eaters, Species eater) =>
        eaters?.Contains(eater) == true ? eaters : [.. eaters ?? [], eater];

    public static double MeatKg(World world, TileId tile, Carcass c) =>
        StageOf(world, tile, c) == RemainsStage.Flesh ? Carcasses.MeatKg(c) : 0;

    public static double FleshKg(BodyState body) => body.MuscleKg * 0.65 + body.FatKg * 0.6;

    public static RemainsStage StageOf(World world, Agent dead)
    {
        double hours = dead.Body.EffectiveHoursDead;
        double skeletal = SkeletalHours(dead.Body.WeightKg) * Math.Max(StrippedFloorPct, 1 - dead.Body.PickedKg / Math.Max(1e-9, FleshKg(dead.Body)));
        if (hours >= skeletal + ScatterHours) return RemainsStage.Bones;
        return hours >= skeletal ? RemainsStage.Skeletal : RemainsStage.Flesh;
    }

    public static double Pick(World world, AgentId deadId, Species eater, double kg)
    {
        if (kg < 0) throw new ArgumentOutOfRangeException(nameof(kg), kg, "Cannot pick a negative amount");
        var dead = world.Agent(deadId);
        if (!LiesAsBody(dead)) throw new InvalidOperationException($"{deadId} is not a body");
        if (StageOf(world, dead) != RemainsStage.Flesh) return 0;
        double bite = Math.Min(kg, Math.Max(0, FleshKg(dead.Body) - dead.Body.PickedKg));
        dead.Body.PickedKg += bite;
        if (bite > 0) dead.Body.EatenBy = WithEater(dead.Body.EatenBy, eater);
        return bite;
    }

    /// The player's body stays when scattered (Map.Outcome reads it).
    public static void Hour(World world)
    {
        if (world.Minute % 60 != 0) return;
        foreach (var tile in Carcasses.TilesWith(world).ToList())
            foreach (var c in world.Tiles[tile].Carcasses!.ToList())
                switch (StageOf(world, tile, c))
                {
                    case RemainsStage.Gone: Carcasses.Remove(world, tile, c); break;
                    case RemainsStage.Bones when Carcasses.HasUncutSoftTissue(c): Carcasses.RotAway(c); break;
                }
        foreach (var dead in world.Agents.Values.Where(a => a.Id != AgentId.Player && LiesAsBody(a)).ToList())
            if (Combat.EncounterOf(world, dead.Id) == null && StageOf(world, dead) == RemainsStage.Bones) Scatter(world, dead);
        Fire.PutOutDroppedTorches(world);
    }

    static void Scatter(World world, Agent dead)
    {
        var body = dead.Body;
        var cause = body.DeathCause ?? new Cause(null, "its injuries");
        var bones = Carcasses.Bones(world, dead.Tile, Human, body.WeightKg, (body.WeightKg - body.MuscleKg - body.FatKg) * 0.25,
            body.DiedMinute ?? world.Minute, cause, body.EffectiveHoursDead, dead.Id);
        LayOutKit(world, dead, new Cause(dead.Id, $"what {Cause.Describe(world, dead.Id)} carried, beside {bones.Animal.ToLowerInvariant()} bones"));
        Agents.Remove(world, dead.Id);
    }
}
