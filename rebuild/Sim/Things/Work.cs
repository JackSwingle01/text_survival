namespace Survival;

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<WashedIn>))]
public enum WashedIn { Water, Snow, CarriedWater }

/// A focused search keeps what it looks for and drops about half of the rest.
public enum ForageFocus { General, Fuel, Food, Medicine, Materials }

/// One step of work in progress: what Begin worked out, and what the minutes have added up to.
/// An NPC's is saved with what it is doing; the player's lives for one Sim.Step, or across one activity's steps when held.
public sealed class WorkSession
{
    public required Activity Activity { get; init; }
    public int Minutes { get; set; }
    public Inventory Got { get; init; } = new();
    /// What did not fit in the pack and went on the tile's pile.
    public Inventory Dropped { get; init; } = new();
    public PoolId? Pool { get; init; }
    public double TargetMinutes { get; init; }
    /// Every find as it turned up, after focus and yield, for the forage screen; not saved, as the host saves no activity part-way.
    [System.Text.Json.Serialization.JsonIgnore] public List<Find> Finds { get; } = [];
}

/// One find of a forage, in the minute it turned up.
public readonly record struct Find(long Minute, Resource Resource, double Kg);

public static class Work
{
    public const double MaxDrinkLiters = 1.0;
    /// A meal of food that is not frozen; frozen food takes longer.
    public const int EatMinutes = 10, DrinkMinutes = 2;

    /// What the ice in food or a draught adds to the time of taking it.
    static int ThawMinutes(double frozenKg) => (int)Math.Ceiling(ItemEffects.Freezing.EatMinutesPerKg * frozenKg - 1e-9);

    /// Thawing and warming what was frozen takes the body's own heat.
    static void SpendOnThawing(BodyState body, Species species, double frozenKg) => Body.SpendKcal(body, species, ItemEffects.Freezing.EatKcalPerKg * frozenKg);

    public static int EatMinutesOf(Inventory eaten, Resource food) => EatMinutes + ThawMinutes(ItemEffects.FrozenKg(eaten, food));

    public static int DraughtMinutesFor(Inventory pack, Resource draught) => DraughtMinutes + ThawMinutes(Remedies.FrozenKgOfADose(pack, draught));

    /// A forecast of the meal's time, judged on the pieces eating would take from the pack.
    public static int EatMinutesFor(Inventory pack, Eat e)
    {
        if (!Items.SeveritiesOf(pack, e.Food, EffectKind.Frozen).Any(f => f > 0)) return EatMinutes;
        var eaten = new Inventory();
        Items.Move(Items.CopyResources(pack), eaten, e.Food, e.Kg, chosen: e.Pieces);
        return EatMinutesOf(eaten, e.Food);
    }
    public const int DressMinutes = 5;
    public const int DraughtMinutes = 1;
    public const int WashMinutes = 5;
    /// Going through a dead person's pack and clothes.
    public const int SearchBodyMinutes = 10;
    public const double WashLiters = 0.5;
    public const string NoWashingWater = "no water or snow here", WaterFrozen = "the water is frozen: thaw it by a fire";
    public const double ChopMinutesPerAxeUse = 60;

    /// Digging out what is buried: by the depth of snow over it, never quicker than the least.
    public const double DigMinutesPerMetre = 60;
    public const int MinDigMinutes = 10;
    public const string NothingBuried = "nothing buried here", NothingToDigWith = "you have nothing to dig with";

    public static int DigMinutes(World world, TileId tile) =>
        Math.Max(MinDigMinutes, (int)Math.Ceiling(Ground.SnowOverPlacementsM(world, tile) * DigMinutesPerMetre - 1e-9));

    public const string NotFrozenIn = "it is not frozen to the ground", NothingToBreakItFreeWith = "you have no stone or blade to break it free with";
    public const int MinBreakFreeMinutes = 5;

    /// Breaking a carcass free: by the cube root of what lies there, never quicker than the least.
    public static int BreakFreeMinutes(World world, TileId tile, int carcass) => BreakFreeMinutes(Carcasses.Find(world, tile, carcass)!);

    public static int BreakFreeMinutes(Carcass c) => Math.Max(MinBreakFreeMinutes, (int)Math.Ceiling(
        ItemEffects.Freezing.BreakFreeMinutes * Math.Cbrt(Carcasses.LyingKg(c) / ItemEffects.Freezing.BreakFreeAtKg) - 1e-9));

    public const string NothingToBury = "there is no body here to bury", NotThePlayersBody = "the player's body stays where it fell",
        FoughtOver = "there is a fight over it";
    public const int BuryBodyMinutes = 60, BuryBodyWithAShovelMinutes = 30;

    /// The ground, frozen or not, makes no difference: only a shovel does.
    public static int BuryBodyMinutesWith(Inventory pack) => Items.Tool(pack, ToolType.Shovel) != null ? BuryBodyWithAShovelMinutes : BuryBodyMinutes;

    /// Each opens a work session, lives it a minute at a time and settles it at the end, however it stopped.
    internal static readonly ActivityDef[] Activities =
    [
        Worked<Gather>("gather", "gather", Refusal, Begin, null, Chunking.HeldInChunks, (world, agent, g, v) => Pools.Def(world, new PoolId(agent.Tile, g.Pool)) switch
            {
                ForagePool => v with { Durations = Verbs.ForageDurations },
                StockPool stock when StingOdds(world, agent, stock) is { } stings => v with { Odds = stings },
                _ => v,
            },
            (world, tile, g) => GatherHold(world, new PoolId(tile, g.Pool))),
        Worked<Butcher>("butcher", "butcher", Refusal, Begin, Hold.Labouring, Chunking.HeldInChunks),
        Feeding.EatDef(offer: (world, agent, e, v) => e.From == null && Items.PackOf(agent) is { } pack ? v with
        {
            Resource = e.Food,
            Variants = Verbs.Ways(world, Verbs.PieceWays(pack, e.Food, c => e with { Kg = c.SumKg(), Pieces = c }), v.Minutes,
                a => EatMinutesFor(pack, (Eat)a)),
        } : v with { Resource = e.Food }),
        Worked<UseRemedy>("useremedy", "remedy", Refusal, Begin, Hold.Busy, offer: (_, agent, u, v) => v with { Remedy = Remedies.Would(agent.Body, u), Resource = u.Remedy }),
        Feeding.DrinkDef(),
        Worked<Wash>("wash", "wash", Refusal, Begin, Hold.Busy),
        Worked<WalkAbout>("walkabout", "walkabout", Refusal, Begin, Hold.Walking, Chunking.HeldInChunks),
        Worked<PutDown>("putdown", "putdown", Refusal, Begin, Hold.Busy, offer: (world, agent, p, v) => v with
        {
            Resource = p.Resource,
            Variants = Verbs.Ways(world, Verbs.AmountWays(Items.PackOf(agent)!, p.Resource, kg => p with { Kg = kg }, c => p with { Kg = c.SumKg(), Pieces = c }), v.Minutes),
        }),
        Worked<PickUp>("pickup", "take", Refusal, Begin, Hold.Busy, offer: (world, agent, u, v) => v with
        {
            Resource = u.Resource,
            Variants = Verbs.Ways(world, Verbs.AmountWays(u.From is CacheId c ? world.Caches[c].Contents : Items.PileAt(world, agent.Tile)!, u.Resource,
                kg => u with { Kg = kg }, c => u with { Kg = c.SumKg(), Pieces = c }), v.Minutes),
        }),
        Worked<Bury>("bury", "putdown", Refusal, Begin, Hold.Busy, offer: (world, agent, b, v) => v with
        {
            Resource = b.Resource,
            Variants = Verbs.Ways(world, Verbs.AmountWays(Items.PackOf(agent)!, b.Resource, kg => b with { Kg = kg }, c => b with { Kg = c.SumKg(), Pieces = c }), v.Minutes),
        }),
        Worked<RepairCache>("repaircache", "repair", Refusal, Begin, Hold.Busy),
        Worked<DigOut>("digout", "dig", Refusal, Begin, Hold.Labouring),
        Worked<BreakFree>("breakfree", "breakfree", Refusal, Begin, Hold.Labouring),
        Worked<SearchBody>("searchbody", "searchbody", Refusal, Begin, Hold.Busy),
        Worked<Wear>("wear", "wear", Refusal, Begin, Hold.Busy, offer: (_, _, w, v) => v with { Gear = w.Gear }),
        Worked<TakeOff>("takeoff", "takeoff", Refusal, Begin, Hold.Busy, offer: (_, _, t, v) => v with { Gear = t.Gear }),
        Worked<PutDownGear>("putdowngear", "putdown", Refusal, Begin, Hold.Busy, offer: (_, _, p, v) => v with { Gear = p.Gear }),
        Worked<PickUpGear>("pickupgear", "take", Refusal, Begin, Hold.Busy, offer: (_, _, u, v) => v with { Gear = u.Gear }),
        Worked<BuryBody>("burybody", "dig", Refusal, Begin, Hold.Labouring),
        Worked<PourOut>("pourout", "putdown", Refusal, Begin, Hold.Busy, offer: (_, _, _, v) => v with { Resource = Resource.Water }),
    ];

    public static Hold GatherHold(World world, PoolId pool) => Pools.Def(world, pool) switch
    {
        TreePool => Hold.Chopping,
        StockPool { Kind: StockKind.Detail } => Hold.Busy,
        _ => Hold.Labouring, // foraging, harvesting, salvaging
    };

    /// hold: the same wherever it is done; holdWhere, where the place decides it.
    static ActivityDef<T> Worked<T>(string save, string page, Func<World, T, Refusal?> refuse, Func<World, T, List<WorldEvent>, WorkSession> begin, Hold? hold, Chunking chunking = Chunking.Whole, Func<World, Agent, T, Verb, Verb>? offer = null,
        Func<World, TileId, T, Hold>? holdWhere = null) where T : Activity => new(save)
        {
            Refuse = refuse,
            Begin = (world, a, events) => new Begun(Work: begin(world, a, events)),
            Minute = (world, agent, d, events) => d.Work is { } s ? Minute(world, agent, s, events) : null,
            End = (world, agent, d, events) => { if (d.Work is { } s) End(world, agent, s, events); },
            Holds = hold,
            HoldWhere = holdWhere,
            Chunking = chunking,
            Page = _ => page,
            Offer = offer,
        };
    // ---- stings ----

    /// A sting a cycle while the bees are awake, unless a flame is held or burns on the tile: its smoke calms them.
    static Odds? StingOdds(World world, Agent agent, StockPool stock) => stock.Stings != null && !Pools.IsDormant(world, stock)
        ? new("Stings", 1, Odds.Moving(OddsTerm.Scale("Smoke", Fire.HasLight(world, agent.Id) ? 0 : 1)))
        : null;

    static StopReason? Sting(World world, Agent agent, StockPool stock, List<WorldEvent> events)
    {
        if (StingOdds(world, agent, stock) is not { TotalPct: > 0 }) return null;
        var stings = stock.Stings!;
        var hit = world.Rng("stings", agent.Id).Pick(stings.Hits, h => h.Weight);
        return Body.Injure(world, agent, agent.Tile, hit, new Cause(null, stings.By), events);
    }

    /// Keep Walking: five minutes walking the ground, searching it for what lies hidden there.
    public const int WalkAboutMinutes = 5;

    // ---- light and ability ----

    public const string TooDark = "too dark to work";

    public static readonly StopReason WalkedAbout = StopReason.Finished("walked about");

    public static readonly StopReason Ate = StopReason.Finished("ate"), Dressed = StopReason.Finished("dressed"), Chewed = StopReason.Finished("chewed"),
        Drank = StopReason.Finished("drank"), WashedReason = StopReason.Finished("washed"), TreeCutUp = StopReason.Finished("tree cut up"),
        ButcheredReason = StopReason.Finished("butchered"), DugOut = StopReason.Finished("dug out"),
        BrokeFree = StopReason.Finished("broken free"), BuriedBody = StopReason.Finished("buried"), Searched = StopReason.Finished("searched");

    /// Work's refusals, met part-way: the work stops on them.
    public static readonly StopReason TooDarkStop = StopReason.Stopped(TooDark), PackFullStop = StopReason.Stopped(PackFull),
        NeedsABladeStop = StopReason.Stopped(NeedsABlade), NoWashingWaterStop = StopReason.Stopped(NoWashingWater);

    /// Whether the agent is searching the ground of its tile this minute: foraging, which raises its attention there.
    public static bool Searches(World world, Agent agent) =>
        Sim.ActivityOf(agent) is Gather g && Pools.At(world, agent.Tile) is var pools && g.Pool < pools.Count && pools[g.Pool] is ForagePool;

    public static bool TooDarkToWork(World world, Agent agent) => Weather.IsDark(Weather.LightLevel(world, agent.Tile));

    /// A forecast: minutes until TooDarkToWork here, if nobody tends the light.
    public static int MinutesUntilTooDark(World world, Agent agent) =>
        LightLeft(world, agent.Tile, Fire.MinutesOfLightLeft(world, agent.Id), 0);

    /// The same elsewhere, starting there in startInMinutes: by the light it carries and the sky, with no fire there.
    public static int MinutesUntilTooDarkAt(World world, Agent agent, TileId tile, int startInMinutes)
    {
        int carried = world.Fires.Values.Where(f => f.CarriedBy == agent.Id && Fire.IsActive(f)).Select(f => (int)Math.Ceiling(f.TorchMinutesLeft)).DefaultIfEmpty(0).Max();
        return LightLeft(world, tile, Math.Max(0, carried - startInMinutes), startInMinutes);
    }

    static int LightLeft(World world, TileId tile, int litMinutes, int startInMinutes) =>
        Map.IsDark(Map.Of(world), tile) ? litMinutes : litMinutes + Weather.MinutesUntilDark(world, world.Minute + startInMinutes + litMinutes);

    public static IReadOnlyDictionary<Resource, double> ExpectedGather(World world, Agent agent, PoolId pool, ForageFocus focus, int minutes) =>
        pool.Tile == agent.Tile ? ExpectedGather(world, agent, new Gather(agent.Id, pool.Index, focus), minutes)
            : throw new ArgumentException($"{agent.Id} is not at {pool.Tile}: forecast a gather away with ExpectedGatherAt", nameof(pool));

    /// A forecast of what the minutes bring in, stopping for the dark; a tree only if it comes down, a harvest by whole cycles.
    public static IReadOnlyDictionary<Resource, double> ExpectedGather(World world, Agent agent, Gather g, int minutes)
    {
        if (Refusal(world, g) != null) return new SortedDictionary<Resource, double>();
        var id = new PoolId(agent.Tile, g.Pool);
        if (NeedsLight(Pools.Def(world, id))) minutes = Math.Min(minutes, MinutesUntilTooDark(world, agent));
        return Expected(world, agent, id, g, minutes, ForageYield(world, agent).TotalPct, rememberedDensity: null);
    }

    /// A forecast: minutes until a stock's every unit this agent can take is taken, or null for other work; dark or pack may stop it sooner.
    public static int? StockMinutesLeft(World world, Agent agent, Gather g)
    {
        var id = new PoolId(agent.Tile, g.Pool);
        if (Pools.Def(world, id) is not StockPool stock) return null;
        var units = Pools.UnitsNow(world, id);
        var pack = Items.PackOf(agent);
        int cycles = Enumerable.Range(0, units.Length).Where(i => Pools.CanWork(stock.Items[i], pack)).Select(i => Takeable(stock.Items[i], units[i], pack)).DefaultIfEmpty(0).Max();
        if (cycles == 0) return 0;
        double worked = (Pools.StateOf(world, id) as StockState)?.MinutesWorked ?? 0;
        return (int)Math.Ceiling(Math.Max(0, cycles * stock.MinutesPerUnit - worked) * ImpairmentFactor(world, agent, g) - 1e-9);
    }

    /// Water's units only as far as the water containers' room.
    static int Takeable(StockItem item, int units, Inventory? pack) => Items.InContainers(item.Resource) && pack != null
        ? Math.Min(units, (int)Math.Ceiling(Math.Max(0, Items.WaterRoomKg(pack)) / item.KgPerUnit - 1e-9)) : units;

    /// The same for a pool elsewhere, starting there in startInMinutes, on the ground as remembered, or as it is when nothing is remembered.
    /// What only being there can refuse is the caller's to know; the tool and the pack's
    /// room for a trunk's next piece refuse it here as there, so a place does not look better from a step away.
    public static IReadOnlyDictionary<Resource, double> ExpectedGatherAt(World world, Agent agent, PoolId id, ForageFocus focus, int minutes,
        int startInMinutes, double? rememberedDensity)
    {
        var def = Pools.Def(world, id);
        var g = new Gather(agent.Id, id.Index, focus);
        if (Items.PackOf(agent) is not { } pack || ToolRefusal(def, pack) != null || PieceRefusal(world, id, pack) != null)
            return new SortedDictionary<Resource, double>();
        if (NeedsLight(def)) minutes = Math.Min(minutes, MinutesUntilTooDarkAt(world, agent, id.Tile, startInMinutes));
        double perception = Body.Perception(agent.Body, new AbilityContext(Items.EncumbrancePct(agent), 1 - Weather.SeeingPct(Weather.SkyLightLevel(world, id.Tile, world.Minute + startInMinutes))));
        return Expected(world, agent, id, g, minutes, ForageYield(agent, pack, perception).TotalPct, rememberedDensity);
    }

    static SortedDictionary<Resource, double> Expected(World world, Agent agent, PoolId id, Gather g, int minutes, double yieldPct, double? rememberedDensity)
    {
        var kg = new SortedDictionary<Resource, double>();
        double effectivePct = 1 / ImpairmentFactor(world, agent, id.Tile, g), workMinutes = minutes * effectivePct;
        switch (Pools.Def(world, id))
        {
            case ForagePool:
                foreach (var (r, found) in Pools.ExpectedForage(world, id, minutes, effectivePct, rememberedDensity, g.Focus))
                    kg[r] = found * yieldPct * FocusFactor(r, g.Focus);
                break;
            case TreePool:
                // The axe felling would pick up, at its rate.
                double chopFactor = Items.PackOf(agent) is { } axePack ? Items.ChopFactor(Items.Axe(axePack)) : 1;
                foreach (var (r, got) in Pools.ExpectedChop(world, id, workMinutes * chopFactor)) kg[r] = got;
                break;
            case StockPool stock:
                int cycles = (int)Math.Floor(((Pools.StateOf(world, id) as StockState)?.MinutesWorked ?? 0) / stock.MinutesPerUnit + workMinutes / stock.MinutesPerUnit + 1e-9);
                var units = Pools.UnitsNow(world, id);
                var pack = Items.PackOf(agent);
                for (int i = 0; i < units.Length; i++)
                    if (Pools.CanWork(stock.Items[i], pack))
                        kg[stock.Items[i].Resource] = kg.GetValueOrDefault(stock.Items[i].Resource) + Math.Min(Takeable(stock.Items[i], units[i], pack), cycles) * stock.Items[i].KgPerUnit;
                break;
        }
        return kg;
    }

    static double FocusFactor(Resource r, ForageFocus focus) =>
        focus == ForageFocus.General || InFocus(r, focus) ? 1 : OffFocusKeepPct + OffFocusKeepSpreadPct / 2;

    public static bool InFocus(Resource r, ForageFocus focus) => focus != ForageFocus.General && Items.Resources[r].Category == FocusCategory(focus);

    const double OffFocusKeepPct = 0.4, OffFocusKeepSpreadPct = 0.2;
    /// A focused search turns up its category this many times as often as a general one; search and forecast read it.
    public const double InFocusFindsFactor = 1.5;

    public static double FocusAbundanceFactor(Resource r, ForageFocus focus) => InFocus(r, focus) ? InFocusFindsFactor : 1;

    static ResourceCategory FocusCategory(ForageFocus focus) => focus switch
    {
        ForageFocus.Fuel => ResourceCategory.Fuel,
        ForageFocus.Food => ResourceCategory.Food,
        ForageFocus.Medicine => ResourceCategory.Medicine,
        _ => ResourceCategory.Material,
    };

    /// Work that needs to see: everything but foraging, which can be done by feel.
    static bool NeedsLight(World world, TileId tile, Activity activity) => activity switch
    {
        Butcher => true,
        Gather g => NeedsLight(Pools.Def(world, new PoolId(tile, g.Pool))),
        _ => false,
    };

    static bool NeedsLight(PoolDef def) => def is not ForagePool;

    /// The body's slowing, dim light's on work that needs to see, and a frozen carcass's: read every minute,
    /// so splitting the work cannot change it.
    static double ImpairmentFactor(World world, Agent agent, Activity activity) => ImpairmentFactor(world, agent, agent.Tile, activity);

    static double ImpairmentFactor(World world, Agent agent, TileId tile, Activity activity) =>
        BodyTimeFactor(world, agent, tile, activity)
        * (NeedsLight(world, tile, activity) ? LightTimeFactor(world, tile) : 1.0)
        * (activity is Butcher b ? Carcasses.FrozenTimeFactor(Carcasses.Find(world, agent.Tile, b.Carcass)!) : 1.0);

    /// Times the whole-body time, one to two; the body alone, so a forecast of work elsewhere can read it.
    public static double BodyTimeFactor(World world, Agent agent, TileId tile, Activity activity) => activity switch
    {
        Gather g => GatherTimeFactor(world, agent, new PoolId(tile, g.Pool)),
        Butcher => ButcherTimeFactor(agent),
        ImproveShelter => BuildTimeFactor(agent),
        _ => 1.0,
    };

    public static double GatherTimeFactor(World world, Agent agent, PoolId pool) => Pools.Def(world, pool) switch
    {
        ForagePool => TimeFactor(agent, Faculty.Speed),
        TreePool => TimeFactor(agent, Faculty.Speed, Faculty.Dexterity),
        StockPool { Kind: StockKind.Salvage } => TimeFactor(agent, Faculty.Speed),
        _ => 1.0,
    };

    public static double ButcherTimeFactor(Agent agent) => TimeFactor(agent, Faculty.Dexterity);

    /// Dim light slows work that needs to see by the body's own curve, what is seen standing for the share:
    /// nearly twice as long at the edge of dark. A modifying condition; only the dark refuses.
    public static double LightTimeFactor(World world, TileId tile) => TimeFactor(Weather.SeeingPct(Weather.LightLevel(world, tile)));

    public static double BuildTimeFactor(Agent agent) => TimeFactor(agent, Faculty.Speed, Faculty.Dexterity);

    public static double TimeFactor(Agent agent, params Faculty[] slowedBy)
    {
        double share = 1;
        foreach (var f in slowedBy) share = Math.Min(share, Body.Share(agent.Body, agent.Species, f));
        return TimeFactor(share);
    }

    /// The whole-body time over a half plus half the share: twice at none, four thirds at a half, once whole.
    public static double TimeFactor(double share) => 1 / (0.5 + 0.5 * share);

    // ---- refusal: before any time passes ----

    static Refusal? BodyRefusal(World world, Agent agent, Activity activity)
    {
        PoolDef? pool = activity is Gather g && Pools.At(world, agent.Tile) is var pools && g.Pool >= 0 && g.Pool < pools.Count ? pools[g.Pool] : null;
        return Crippled.Refusal(world, agent, Needs(activity, pool, agent.Species));
    }

    /// The faculties each verb needs above zero, for a gather the pool it works. A forage is a search too: at zero perception it would find nothing.
    public static Faculty[] Needs(Activity activity, PoolDef? pool, Species species) => activity switch
    {
        Gather => GatherNeeds(pool),
        Butcher => ButcherNeeds,
        WalkAbout => [Faculty.Speed, Faculty.Perception],
        Eat or Drink => [Crippled.ToEat(species)],
        UseRemedy or Wash or PourOut or PickUp or PutDown or PickUpGear or PutDownGear or BuryBody or SearchBody => [Faculty.Dexterity],
        _ => [],
    };

    static readonly Faculty[] ForageNeeds = [Faculty.Speed, Faculty.Dexterity, Faculty.Perception], HarvestNeeds = [Faculty.Speed, Faculty.Dexterity];

    public static Faculty[] GatherNeeds(PoolDef? pool) => pool is ForagePool ? ForageNeeds : HarvestNeeds;

    public static readonly Faculty[] ButcherNeeds = [Faculty.Dexterity];

    /// What bars any work before its own refusal: nothing to work with, or a body that can't do it.
    static Refusal? Unfit(World world, Activity activity, out Agent agent, out Inventory pack)
    {
        agent = world.Agent(activity.Who);
        pack = Items.PackOf(agent)!;
        if (pack == null) return new("carries nothing to work with");
        return BodyRefusal(world, agent, activity);
    }

    public static Refusal? Refusal(World world, Gather g)
    {
        if (Unfit(world, g, out var agent, out var pack) is { } unfit) return unfit;
        var pools = Pools.At(world, agent.Tile);
        if (g.Pool < 0 || g.Pool >= pools.Count) return new("nothing like that here");
        var id = new PoolId(agent.Tile, g.Pool);
        if (!Pools.Knows(world, agent.Id, id)) return new("nothing like that here"); // a hidden pool names nothing yet
        if (Conditions.Refusal(world, agent.Id, new LocationFeature(LocationFeatureKind.Pool, agent.Tile, g.Pool)) is { } barred) return barred;
        var def = pools[g.Pool];
        if (NeedsLight(world, agent.Tile, g) && TooDarkToWork(world, agent)) return Dark;
        return def switch
        {
            TreePool when !Pools.HasTrees(world, id) => new("all the trees here have been felled"),
            ShelterFind f => new($"the {f.Name} is shelter, not something to gather"),
            CarcassFind or PileFind => new("nothing like that here"), // found, it lies on the tile as itself
            SmallGameFind or SmallGameDen => new("nothing like that here"),
            StockPool when Pools.IsShut(world, id) => new("the water here is ice"),
            StockPool when !Pools.HasStock(world, id) => new(NothingLeft(world, id)),
            StockPool when Pools.MissingTool(world, id, pack) is ToolType t => new($"you need {Names.A(Names.Of(t))}", new MissingTool(t)),
            StockPool when Pools.WaterFull(world, id, pack) => WaterFull(pack),
            TreePool when ToolRefusal(def, pack) is { } noAxe => noAxe,
            TreePool when PieceRefusal(world, id, pack) is { } noRoom => noRoom,
            _ => ToolRefusal(def, pack),
        };
    }

    public static Refusal? Refusal(World world, Butcher b)
    {
        if (Unfit(world, b, out var agent, out var pack) is { } unfit) return unfit;
        var c = Carcasses.Find(world, agent.Tile, b.Carcass);
        if (c == null) return new("no such carcass here");
        if (Remains.IsAPersons(c) && Remains.IsPerson(agent)) return Remains.NoOneButchersAPerson;
        if (Conditions.Refusal(world, agent.Id, new LocationFeature(LocationFeatureKind.Carcass, agent.Tile, c.Id)) is { } barred) return barred;
        if (Carcasses.IsButchered(c)) return new("there's nothing left to butcher");
        if (b.Mode is ButcherMode asked && c.Mode is ButcherMode started && asked != started)
            return new($"this carcass is being butchered {Names.Of(started)}, not {Names.Of(asked)}");
        bool blade = Items.HasCuttingTool(pack);
        if (Carcasses.AllCut(c, blade) && c.Pending.Count == 0) return new(NeedsABlade, new MissingCapability(Capability.Cutting));
        if (Carcasses.AllCut(c, blade) && Items.PackRoomKg(pack) <= 0)
            return new(PackFull, new MissingState(Lack.PackRoomKg, Have: Items.PackRoomKg(pack)));
        return NeedsLight(world, agent.Tile, b) && TooDarkToWork(world, agent) ? Dark : null;
    }

    public static Refusal? Refusal(World world, WalkAbout w)
    {
        if (Unfit(world, w, out var agent, out _) is { } unfit) return unfit;
        return Pools.ForageAt(world, agent.Tile) == null ? new("nothing to forage here") : null;
    }

    public static Refusal? Refusal(World world, Eat e)
    {
        if (Unfit(world, e, out var agent, out var pack) is { } unfit) return unfit;
        if (e.Kg <= 0) throw new ArgumentOutOfRangeException(nameof(e), e.Kg, "Eat a positive amount");
        if (Items.Resources[e.Food].Category != ResourceCategory.Food) return new($"{Names.Cap(Names.Of(e.Food))} is not food");
        if (Nausea.TooSickToEat(agent.Body)) return new(Nausea.TooSick);
        if (Items.Have(pack, e.Food) <= 0) return new($"no {Names.Of(e.Food)} to eat", new MissingResource(e.Food, e.Kg));
        return NotHeld(pack, e.Food, e.Pieces, "your pack");
    }

    public static Refusal? Refusal(World world, UseRemedy u)
    {
        if (Unfit(world, u, out var agent, out var pack) is { } unfit) return unfit;
        return Remedies.Refusal(agent.Body, pack, u);
    }

    public static Refusal? Refusal(World world, Drink d)
    {
        if (Unfit(world, d, out var agent, out var pack) is { } unfit) return unfit;
        if (d.Liters <= 0) throw new ArgumentOutOfRangeException(nameof(d), d.Liters, "Drink a positive amount");
        if (Items.Have(pack, Resource.Water) <= 0 && !CanDrinkHere(world, agent.Tile) && Stations.WaterHereKg(world, agent) <= Items.SliverKg)
            return new("no water here", new MissingResource(Resource.Water, d.Liters));
        return (Body.MaxHydrationMl - agent.Body.HydrationMl) / 1000 < 0.01 ? new("not thirsty") : null;
    }

    public static Refusal? Refusal(World world, Wash w)
    {
        if (Unfit(world, w, out var agent, out var pack) is { } unfit) return unfit;
        return WashingWater(world, agent, pack) == null
            ? new(Items.Have(pack, Resource.Water) >= WashLiters ? WaterFrozen : NoWashingWater, new MissingResource(Resource.Water, WashLiters - ItemEffects.LiquidWaterKg(pack)))
            : null;
    }

    public static Refusal? Refusal(World world, PourOut p)
    {
        if (Unfit(world, p, out _, out var pack) is { } unfit) return unfit;
        if (p.Liters <= 0) throw new ArgumentOutOfRangeException(nameof(p), p.Liters, "Pour out a positive amount");
        return ItemEffects.LiquidWaterKg(pack) > Items.SliverKg ? null
            : new(Items.Have(pack, Resource.Water) > Items.SliverKg ? WaterFrozen : "no water to pour out", new MissingResource(Resource.Water, p.Liters));
    }

    public static Refusal? Refusal(World world, PutDown s)
    {
        if (Unfit(world, s, out var agent, out var pack) is { } unfit) return unfit;
        if (s.Into is CacheId into)
        {
            if (s.Kg <= 0) throw new ArgumentOutOfRangeException(nameof(s), s.Kg, "Put in a positive amount");
            if (CacheHere(world, agent, into) is not { } putIn) return new("no such cache here");
            if (Conditions.Refusal(world, agent.Id, putIn) is { } putInBarred) return putInBarred;
            if (Caches.RoomKg(world.Caches[into]) <= 0) return new($"the {Names.Of(world.Caches[into].Kind)} is full");
            if (Items.Have(pack, s.Resource) <= 0) return new($"no {Names.Of(s.Resource)} to put in", new MissingResource(s.Resource, s.Kg));
            return NotHeld(pack, s.Resource, s.Pieces, "your pack")
                ?? CacheRoomRefusal(pack, s.Resource, s.Pieces, Caches.RoomKg(world.Caches[into]), $"the {Names.Of(world.Caches[into].Kind)}");
        }
        if (s.Kg <= 0) throw new ArgumentOutOfRangeException(nameof(s), s.Kg, "Put down a positive amount");
        // Putting down, on a pile already here or the first thing that makes one: one gate.
        if (Conditions.PutDownRefusal(world, agent.Id, agent.Tile) is { } pileBarred) return pileBarred;
        if (Items.Have(pack, s.Resource) <= 0) return new($"no {Names.Of(s.Resource)} to put down", new MissingResource(s.Resource, s.Kg));
        return NotHeld(pack, s.Resource, s.Pieces, "your pack");
    }

    public static Refusal? Refusal(World world, Bury b)
    {
        if (Unfit(world, b, out var agent, out var pack) is { } unfit) return unfit;
        if (b.Kg <= 0) throw new ArgumentOutOfRangeException(nameof(b), b.Kg, "Bury a positive amount");
        if (Items.Resources[b.Resource].Category != ResourceCategory.Food) return new("only food is buried in the snow");
        if (Ground.Underfoot(world, agent.Tile).SnowDepthM < Caches.Row(CacheKind.BuriedInSnow).BuryDepthM)
            return new("the snow here is too thin to bury anything in");
        double snowRoom = Caches.BuriedAt(world, agent.Tile) is CacheId buried
            ? Caches.RoomKg(world.Caches[buried])
            : Caches.Row(CacheKind.BuriedInSnow).CapacityKg;
        if (snowRoom <= 0) return new("the snow cache here is full");
        if (Items.Have(pack, b.Resource) <= 0) return new($"no {Names.Of(b.Resource)} to bury", new MissingResource(b.Resource, b.Kg));
        return NotHeld(pack, b.Resource, b.Pieces, "your pack") ?? CacheRoomRefusal(pack, b.Resource, b.Pieces, snowRoom, "the snow cache here");
    }

    public static Refusal? Refusal(World world, DigOut d)
    {
        if (Unfit(world, d, out var agent, out _) is { } unfit) return unfit;
        if (!Conditions.AnyBuriedAt(world, agent.Id, agent.Tile)) return new(NothingBuried);
        return Conditions.CanDig(agent) ? null : new(NothingToDigWith, new MissingCapability(Capability.Digging));
    }

    public static Refusal? Refusal(World world, BreakFree f)
    {
        if (Unfit(world, f, out var agent, out _) is { } unfit) return unfit;
        if (Carcasses.Find(world, agent.Tile, f.Carcass) is null) return new("no such carcass here");
        var carcass = new LocationFeature(LocationFeatureKind.Carcass, agent.Tile, f.Carcass);
        var conditions = Conditions.Of(world, agent.Id, carcass);
        if (conditions.FirstOrDefault(c => c.Kind == ConditionKind.FrozenIn) is not { } frozenIn) return new(NotFrozenIn);
        // Anything else in the way bars breaking it free as it bars butchering.
        if (conditions.FirstOrDefault(c => c.Blocking && c.Kind != ConditionKind.FrozenIn) is { } other) return new(other.Reason!, other.Missing);
        return frozenIn.Missing is { } missing ? new(NothingToBreakItFreeWith, missing) : null;
    }

    public static Refusal? Refusal(World world, BuryBody b)
    {
        if (Unfit(world, b, out var agent, out _) is { } unfit) return unfit;
        if (!Remains.IsHumanBody(world, b.Body)) return new(NothingToBury);
        // The run's outcome reads the player's body; a body fought over is left alone, as Remains.Hour leaves it.
        if (Remains.PersonOf(b.Body) == AgentId.Player) return new(NotThePlayersBody, Never: true);
        if (Remains.PersonOf(b.Body) is { } person && Combat.EncounterOf(world, person) != null) return new(FoughtOver);
        if (agent.Tile != b.Body.Tile) return new(Conditions.OutOfReach);
        // A grave is dug around bones frozen to the ground as on any other ground.
        return Conditions.Of(world, agent.Id, b.Body).FirstOrDefault(c => c.Blocking && c.Kind != ConditionKind.FrozenIn) is { } barred
            ? new(barred.Reason!, barred.Missing) : null;
    }

    public static Refusal? Refusal(World world, SearchBody sb)
    {
        if (Unfit(world, sb, out var agent, out _) is { } unfit) return unfit;
        if (Remains.SearchableBody(world, sb.Body) is not { } dead) return new("no body to search");
        if (Conditions.Refusal(world, agent.Id, LocationFeatures.OfAgent(world, dead.Id)) is { } barred) return barred;
        return Remains.CarriesAnything(dead) ? null : new(Remains.NothingOnIt);
    }

    public static Refusal? Refusal(World world, RepairCache r)
    {
        if (Unfit(world, r, out var agent, out _) is { } unfit) return unfit;
        if (CacheHere(world, agent, r.Cache) is not { } mend) return new("no such cache here");
        if (!world.Caches[r.Cache].TornOpen) return new("it is not torn open");
        return Conditions.Refusal(world, agent.Id, mend);
    }

    public static Refusal? Refusal(World world, PickUp u)
    {
        if (Unfit(world, u, out var agent, out var pack) is { } unfit) return unfit;
        if (u.From is CacheId from)
        {
            if (u.Kg <= 0) throw new ArgumentOutOfRangeException(nameof(u), u.Kg, "Take a positive amount");
            if (CacheHere(world, agent, from) is not { } takeFrom) return new("no such cache here");
            if (Items.Have(world.Caches[from].Contents, u.Resource) <= 0) return new($"no {Names.Of(u.Resource)} in the {Names.Of(world.Caches[from].Kind)}");
            return Conditions.Refusal(world, agent.Id, takeFrom) ?? NotHeld(world.Caches[from].Contents, u.Resource, u.Pieces, $"the {Names.Of(world.Caches[from].Kind)}")
                ?? PackRoomRefusal(world.Caches[from].Contents, u.Resource, u.Pieces, pack);
        }
        if (u.Kg <= 0) throw new ArgumentOutOfRangeException(nameof(u), u.Kg, "Take a positive amount");
        var pile = world.Tiles.GetValueOrDefault(agent.Tile)?.Pile;
        if (pile == null || Items.Have(pile, u.Resource) <= 0) return new($"no {Names.Of(u.Resource)} in the pile here");
        return Conditions.Refusal(world, agent.Id, LocationFeatures.PileAt(world, agent.Tile)!.Value) ?? NotHeld(pile, u.Resource, u.Pieces, "the pile here")
            ?? PackRoomRefusal(pile, u.Resource, u.Pieces, pack);
    }

    public static Refusal? Refusal(World world, Wear w)
    {
        if (Unfit(world, w, out _, out var pack) is { } unfit) return unfit;
        var gear = pack.Gear.FirstOrDefault(x => x.Kind == w.Gear);
        if (gear == null) return new($"no {GearWords(w.Gear)} in your pack", new MissingGear(w.Gear));
        return Items.Def(gear).Slot == null ? new($"{Items.Def(gear).Name} is not something to wear") : null;
    }

    public static Refusal? Refusal(World world, TakeOff t)
    {
        if (Unfit(world, t, out var agent, out _) is { } unfit) return unfit;
        return agent.Body.Worn.Any(x => x.Kind == t.Gear) ? null : new($"you are not wearing {Names.GearWords(t.Gear)}");
    }

    public static Refusal? Refusal(World world, PutDownGear p)
    {
        if (Unfit(world, p, out var agent, out var pack) is { } unfit) return unfit;
        if (p.Into is CacheId into)
        {
            if (CacheHere(world, agent, into) is not { } gearIn) return new("no such cache here");
            if (Conditions.Refusal(world, agent.Id, gearIn) is { } gearInBarred) return gearInBarred;
            if (!pack.Gear.Any(x => x.Kind == p.Gear)) return new($"no {GearWords(p.Gear)} in your pack", new MissingGear(p.Gear));
            // The water the containers left can't hold goes in with it.
            var down = MostWorn(pack, p.Gear);
            double held = Items.Works(down) ? Items.Def(down).WaterLiters : 0;
            double spill = Math.Max(0, Items.Have(pack, Resource.Water) - (Items.WaterCapacityL(pack) - held));
            return Items.WeightKg(down) + spill > Caches.RoomKg(world.Caches[into]) + 1e-9
                ? new($"no room in the {Names.Of(world.Caches[into].Kind)} for {GearWords(p.Gear)}") : null;
        }
        if (Conditions.PutDownRefusal(world, agent.Id, agent.Tile) is { } gearPileBarred) return gearPileBarred;
        return pack.Gear.Any(x => x.Kind == p.Gear) ? null : new($"no {GearWords(p.Gear)} in your pack", new MissingGear(p.Gear));
    }

    public static Refusal? Refusal(World world, PickUpGear u)
    {
        if (Unfit(world, u, out var agent, out var pack) is { } unfit) return unfit;
        if (u.From is CacheId from)
        {
            if (CacheHere(world, agent, from) is not { } gearFrom) return new("no such cache here");
            if (LeastWorn(world.Caches[from].Contents, u.Gear) is not { } cached) return new($"no {GearWords(u.Gear)} in the {Names.Of(world.Caches[from].Kind)}");
            return Conditions.Refusal(world, agent.Id, gearFrom) ?? GearRoomRefusal(pack, cached);
        }
        if (world.Tiles.GetValueOrDefault(agent.Tile)?.Pile is not { } gearPile || LeastWorn(gearPile, u.Gear) is not { } piled)
            return new($"no {GearWords(u.Gear)} in the pile here");
        if (Conditions.Refusal(world, agent.Id, LocationFeatures.PileAt(world, agent.Tile)!.Value) is { } takeBarred) return takeBarred;
        return GearRoomRefusal(pack, piled);
    }

    /// True of any stock run out: a picked bush, a worked-out outcrop, a fallen tree broken up.
    static string NothingLeft(World world, PoolId id) => $"nothing is left to take from the {Pools.NameOf(world, id)}";

    static Refusal? GearRoomRefusal(Inventory pack, Gear gear)
    {
        double room = Items.PackRoomKg(pack);
        return Items.WeightKg(gear) > room + 1e-9
            ? new($"no room in your pack for {GearWords(gear.Kind)}", new MissingState(Lack.PackRoomKg, Items.WeightKg(gear), room))
            : null;
    }

    /// A felled tree's next piece the pack has no room for.
    static Refusal? PieceRefusal(World world, PoolId id, Inventory pack) =>
        Pools.NextPieceKg(world, id) is double kg && kg > Items.PackRoomKg(pack) + 1e-9 ? new(PackFull, new MissingState(Lack.PackRoomKg, kg, Items.PackRoomKg(pack))) : null;

    public static readonly Refusal Dark = new(TooDark, new MissingState(Lack.Light));

    static LocationFeature? CacheHere(World world, Agent agent, CacheId id) =>
        Caches.Find(world, id)?.Tile == agent.Tile ? new LocationFeature(LocationFeatureKind.Cache, agent.Tile, id.Value) : null;

    /// A take from a pile or cache into the pack: a full pack, or a least piece too big for what room is left, refuses.
    static Refusal? PackRoomRefusal(Inventory from, Resource r, ChosenPieces? chosen, Inventory pack)
    {
        if (Items.InContainers(r)) return Items.WaterIsFull(pack) ? WaterFull(pack) : null;
        double room = Items.PackRoomKg(pack);
        if (room <= 0) return new("your pack is full", new MissingState(Lack.PackRoomKg, Have: room));
        return Items.LightestKg(from, r, chosen) is double pieceKg && pieceKg > room + 1e-9
            ? new($"no room in your pack for a whole {Names.PieceWord(r)}", new MissingState(Lack.PackRoomKg, pieceKg, room))
            : null;
    }

    /// No room left in the water containers, or none to carry water in.
    public static Refusal WaterFull(Inventory pack) =>
        new(Names.WaterFull(Items.WaterContainers(pack)), new MissingState(Lack.WaterRoomKg, Have: Math.Max(0, Items.WaterRoomKg(pack))));

    /// A put-in or bury moves whole pieces only, so a least piece too big for the cache's room refuses.
    static Refusal? CacheRoomRefusal(Inventory pack, Resource r, ChosenPieces? chosen, double roomKg, string cache) =>
        Items.LightestKg(pack, r, chosen) is double pieceKg && pieceKg > roomKg + 1e-9 ? new($"no room in {cache} for a whole {Names.PieceWord(r)}") : null;

    static string GearWords(string kind) => Items.GearKinds.ContainsKey(kind) ? Names.GearWords(kind) : kind;

    /// Of two of a kind, the more worn goes down and the less worn is taken.
    static Gear? LeastWorn(Inventory inv, string kind) => inv.Gear.Where(x => x.Kind == kind).OrderByDescending(Items.ConditionPct).FirstOrDefault();

    static Gear MostWorn(Inventory inv, string kind) => inv.Gear.Where(x => x.Kind == kind).OrderBy(Items.ConditionPct).First();

    /// A piece a person named that is not where they would take it from: eaten, moved or never there.
    static Refusal? NotHeld(Inventory inv, Resource r, ChosenPieces? chosen, string where) =>
        Items.Holds(inv, r, chosen) ? null : new($"that {Names.PieceWord(r)} is no longer in {where}");

    /// Up to the cache's room; what does not fit stays in the pack.
    static void PutIn(World world, Agent agent, Inventory pack, Resource r, double kg, ChosenPieces? chosen, CacheId id, List<WorldEvent> events)
    {
        var c = world.Caches[id];
        int had = Items.Count(pack, r);
        double moved = Items.Move(pack, c.Contents, r, kg, Caches.RoomKg(c), chosen: chosen);
        if (moved > 0) events.Add(new PutOnPile(world.Minute, agent.Id, agent.Tile, r, moved, had - Items.Count(pack, r)));
    }

    /// The tool a pool's work needs whatever is there: an axe for trees. A stock's items each say their own.
    static Refusal? ToolRefusal(PoolDef def, Inventory pack) => def switch
    {
        TreePool => Items.Tool(pack, ToolType.Axe) == null ? new("you need an axe to fell trees", new MissingTool(ToolType.Axe)) : null,
        _ => null,
    };

    /// Water to drink here: a river or a lake underfoot, ice or not, a site's water while it is not ice, or an
    /// open lake a step away; null with none. Ice should need a hole cut; that needs ice thickness, which Ground does not model yet.
    static OpenWater? OpenWaterAt(World world, TileId tile)
    {
        var m = Map.Of(world);
        if (m.BesideRiver(tile)) return new(tile, River: true);
        if (m.TerrainAt(tile) == Terrain.Water || m.SiteAt(tile)?.Water != null && !Map.IsFrozen(m, tile, world.Minute)) return new(tile, River: false);
        foreach (var n in MapGen.Neighbors(tile))
            if (m.InBounds(n) && m.TerrainAt(n) == Terrain.Water && !Map.IsFrozen(m, n, world.Minute) && Map.Blocked(m, tile, n) == null) return new(n, River: false);
        return null;
    }

    readonly record struct OpenWater(TileId Tile, bool River);

    public static bool HasOpenWater(World world, TileId tile) => OpenWaterAt(world, tile) != null;

    /// Only a site's stagnant water, while it is not ice, is still: a river, a lake and what stands on the ground are not.
    static bool StagnantHere(World world, TileId tile)
    {
        var m = Map.Of(world);
        return OpenWaterAt(world, tile) is { River: false, Tile: var t } && m.SiteAt(t)?.Water is { Stagnant: true } && !Map.IsFrozen(m, t, world.Minute);
    }

    public enum DrinksFrom { Pack, Here, Fire }

    /// What a drink here takes: where from, how much, how Stagnant it is and how much of it is ice.
    public readonly record struct DrinkTaken(DrinksFrom From, double Liters, double Stagnant, double IceKg);

    /// A drink stops at the ice while this much is liquid; with less, it goes on into the ice.
    const double LeastLiquidDrinkLiters = 0.25;

    /// The freshest water here, then what takes no ice, then the pack's, the tile's and the fire's melted snow. Null with none.
    public static DrinkTaken? DrinkTakes(World world, Agent agent, Inventory pack, double liters)
    {
        double wanted = Math.Round(Math.Min(Math.Min(liters, MaxDrinkLiters), (Body.MaxHydrationMl - agent.Body.HydrationMl) / 1000), 2);
        DrinkTaken Of(DrinksFrom from, double have, double liquid, double stagnant)
        {
            double taken = Math.Min(wanted, liquid >= Math.Min(wanted, LeastLiquidDrinkLiters) ? liquid : have);
            return new(from, taken, stagnant, Math.Max(0, taken - liquid));
        }
        var found = new List<DrinkTaken>(3);
        if (Items.Have(pack, Resource.Water) is > 0 and var carried)
            found.Add(Of(DrinksFrom.Pack, carried, ItemEffects.LiquidWaterKg(pack), Effects.Severity(Items.AmountEffectsOf(pack, Resource.Water), EffectKind.Stagnant)));
        if (CanDrinkHere(world, agent.Tile)) found.Add(new(DrinksFrom.Here, wanted, StagnantHere(world, agent.Tile) ? 1 : 0, 0));
        if (Stations.WaterHereKg(world, agent) is > Items.SliverKg and var melted)
            found.Add(Of(DrinksFrom.Fire, melted, Stations.LiquidWaterHereKg(world, agent), 0));
        return found.Count == 0 ? null : found.OrderBy(d => d.Stagnant).ThenBy(d => d.IceKg > 0).ThenBy(d => d.From).First();
    }

    /// How Stagnant the water a drink here would take is.
    public static double DrinkStagnant(World world, Agent agent, Inventory pack) => DrinkTakes(world, agent, pack, MaxDrinkLiters)?.Stagnant ?? 0;

    /// A forecast of the drink's time: longer by the ice in it.
    public static int DrinkMinutesFor(World world, Agent agent, Drink d) =>
        DrinkMinutes + (Items.PackOf(agent) is { } pack && DrinkTakes(world, agent, pack, d.Liters) is { } taken ? ThawMinutes(taken.IceKg) : 0);

    /// A plan's test: the water a drink on this tile takes is a still site's, ice aside; a river beside it comes first.
    public static bool StillWaterAt(GeneratedMap m, TileId tile) => !m.BesideRiver(tile) && m.SiteAt(tile)?.Water is { Stagnant: true };

    /// A wash takes off dirt and blood: it helps only while there is some.
    public static bool WashWouldHelp(BodyState body) => Effects.Severity(body, EffectKind.Dirty) > 0 || Effects.Severity(body, EffectKind.Bloody) > 0;

    /// Water a person can drink here: open water or an unfrozen pond standing on the tile.
    public static bool CanDrinkHere(World world, TileId tile) =>
        HasOpenWater(world, tile) || Ground.Underfoot(world, tile).DrinkableWaterM >= MinStandingWaterM;

    /// HasOpenWater without the ice, for an animal, which cuts no hole.
    public static bool HasUnfrozenWater(World world, TileId tile)
    {
        var m = Map.Of(world);
        bool Open(TileId t) => Map.HoldsWater(m, t) && m.TerrainAt(t) != Terrain.DeepWater && !Map.IsFrozen(m, t, world.Minute);
        if (Open(tile)) return true;
        foreach (var d in Map.Directions)
        {
            var n = Map.Step(tile, d);
            if (m.InBounds(n) && m.TerrainAt(n) == Terrain.Water && Open(n) && Map.Blocked(m, tile, n) == null) return true;
        }
        return false;
    }

    /// Melting snow takes 80 kcal a litre, and warming it to the body's 37 °C another 37.
    public const double SnowKcalPerMl = 0.117;
    public const double OpenWaterDrinkPctPerMinute = 0.05, SnowDrinkPctPerMinute = 0.01, MinStandingWaterM = 0.02, MinSnowM = 0.02;

    /// A forecast: the ml a body drinks a minute here as the view knows it; open water or a pond first, else snow at its kcal.
    public static Source? WaterAt(WorldView view, TileId tile, BodyState body)
    {
        double capacityMl = Body.MaxHydrationMlOf(body);
        var ground = view.Ground(tile);
        if (view.OpenWater(tile) || ground.PondLiquidM >= MinStandingWaterM) return new Source(OpenWaterDrinkPctPerMinute * capacityMl);
        return ground.SnowDepthM >= MinSnowM ? new Source(SnowDrinkPctPerMinute * capacityMl, SnowKcalPerMl) : null;
    }

    public static void DrinkFrom(BodyState body, Species species, Source water)
    {
        double ml = Math.Min(water.PerMinute, Math.Max(0, Body.MaxHydrationMlOf(body) - body.HydrationMl));
        Body.Drink(body, ml);
        if (water.KcalPerUnit > 0) Body.SpendKcal(body, species, ml * water.KcalPerUnit);
    }

    /// A forecast of WashingWater on a tile as the view knows it, carried water aside: open water, a pond or snow.
    public static bool WashingWaterAt(WorldView view, TileId tile)
    {
        var ground = view.Ground(tile);
        return view.OpenWater(tile) || ground.PondLiquidM >= MinStandingWaterM || ground.SnowDepthM >= MinSnowM;
    }

    /// What a wash here would use: open water or a pond first, then snow underfoot, then carried water; null with none of them.
    static WashedIn? WashingWater(World world, Agent agent, Inventory pack)
    {
        if (CanDrinkHere(world, agent.Tile)) return WashedIn.Water;
        if (Ground.Underfoot(world, agent.Tile).SnowDepthM >= MinSnowM) return WashedIn.Snow;
        return ItemEffects.LiquidWaterKg(pack) >= WashLiters ? WashedIn.CarriedWater : null;
    }

    // ---- the session ----

    /// What every Begin checks first: work starts only where its Refusal allowed it. Instant work happens in its Begin.
    static Agent Starting(World world, Activity activity)
    {
        if (Survival.Activities.Of(activity).Refuses(world, activity) is { } refused) throw new InvalidOperationException($"Work.Begin on a refused activity: {refused}");
        return world.Agent(activity.Who);
    }

    public static WorkSession Begin(World world, Gather g, List<WorldEvent> events) =>
        new() { Activity = g, Pool = new PoolId(Starting(world, g).Tile, g.Pool) };

    public static WorkSession Begin(World world, WalkAbout w, List<WorldEvent> events)
    {
        Starting(world, w);
        return new WorkSession { Activity = w, TargetMinutes = WalkAboutMinutes };
    }

    public static WorkSession Begin(World world, Butcher b, List<WorldEvent> events)
    {
        var agent = Starting(world, b);
        var c = Carcasses.Find(world, agent.Tile, b.Carcass)!;
        c.Mode ??= b.Mode ?? ButcherMode.Careful;
        return new WorkSession { Activity = b };
    }

    public static WorkSession Begin(World world, Eat e, List<WorldEvent> events)
    {
        var agent = Starting(world, e);
        var pack = Items.PackOf(agent)!;
        var body = agent.Body;
        var eaten = new Inventory();
        // A cut of meat is eaten whole; the player's pieces are theirs to choose, anyone else's follow the eating order.
        double kg = Items.Move(pack, eaten, e.Food, e.Kg, order: agent.Id == AgentId.Player ? null : Nausea.EatingOrder, chosen: e.Pieces);
        var def = Items.Resources[e.Food];
        double kcal = kg * def.KcalPerKg;
        Body.Eat(body, agent.Species, kcal);
        SpendOnThawing(body, agent.Species, ItemEffects.FrozenKg(eaten, e.Food));
        body.HydrationMl = Math.Clamp(body.HydrationMl + kg * def.HydrationMlPerKg, 0, Body.MaxHydrationMl);
        events.Add(new Ate(world.Minute, agent.Id, agent.Tile, e.Food, kg, kcal, Items.Count(eaten, e.Food)));
        if (Nausea.AfterMeal(body, e.Food, eaten, world.Rng("eat", agent.Id)))
            events.Add(new EffectStarted(world.Minute, agent.Id, agent.Tile, EffectKind.Nauseous));
        return new WorkSession { Activity = e, TargetMinutes = EatMinutesOf(eaten, e.Food) };
    }

    public static WorkSession Begin(World world, UseRemedy u, List<WorldEvent> events)
    {
        var agent = Starting(world, u);
        var pack = Items.PackOf(agent)!;
        bool drunk = Remedies.DraughtOf(u.Remedy) != null;
        double frozenKg = drunk ? Remedies.FrozenKgOfADose(pack, u.Remedy) : 0;
        SpendOnThawing(agent.Body, agent.Species, frozenKg);
        var (effect, wound) = Remedies.Use(agent.Body, pack, u);
        events.Add(new UsedRemedy(world.Minute, agent.Id, agent.Tile, u.Remedy, wound, effect));
        return new WorkSession { Activity = u, TargetMinutes = drunk ? DraughtMinutes + ThawMinutes(frozenKg) : DressMinutes };
    }

    public static WorkSession Begin(World world, Drink d, List<WorldEvent> events)
    {
        var agent = Starting(world, d);
        var pack = Items.PackOf(agent)!;
        var body = agent.Body;
        var (from, liters, stagnant, iceKg) = DrinkTakes(world, agent, pack, d.Liters)!.Value;
        if (from == DrinksFrom.Pack) liters = ItemEffects.TakeWater(pack, liters).Kg;
        else if (from == DrinksFrom.Fire) liters = Stations.DrinkWater(world, agent, liters);
        Body.Drink(body, liters * 1000);
        SpendOnThawing(body, agent.Species, iceKg);
        // Cold water takes the edge off overheating.
        if (Effects.Has(body, EffectKind.Hyperthermia))
            Effects.Set(body, EffectKind.Hyperthermia, Effects.Severity(body, EffectKind.Hyperthermia) - 0.15 * (liters / 0.25));
        events.Add(new Drank(world.Minute, agent.Id, agent.Tile, liters));
        if (Nausea.AfterDrink(body, stagnant, liters, world.Rng("drink", agent.Id)))
            events.Add(new EffectStarted(world.Minute, agent.Id, agent.Tile, EffectKind.Nauseous));
        return new WorkSession { Activity = d, TargetMinutes = DrinkMinutes + ThawMinutes(iceKg) };
    }

    public static WorkSession Begin(World world, PourOut p, List<WorldEvent> events)
    {
        var agent = Starting(world, p);
        var pack = Items.PackOf(agent)!;
        events.Add(new PouredOut(world.Minute, agent.Id, agent.Tile, ItemEffects.TakeWater(pack, Math.Min(p.Liters, ItemEffects.LiquidWaterKg(pack))).Kg));
        return new WorkSession { Activity = p };
    }

    public static WorkSession Begin(World world, PutDown s, List<WorldEvent> events)
    {
        var agent = Starting(world, s);
        var pack = Items.PackOf(agent)!;
        if (s.Into is CacheId into) PutIn(world, agent, pack, s.Resource, s.Kg, s.Pieces, into, events);
        else
        {
            int had = Items.Count(pack, s.Resource);
            double kg = Items.Move(pack, Items.PileAt(world, agent.Tile, new Cause(agent.Id, $"put down by {Cause.Describe(world, agent.Id)}")), s.Resource, s.Kg, chosen: s.Pieces);
            events.Add(new PutOnPile(world.Minute, agent.Id, agent.Tile, s.Resource, kg, had - Items.Count(pack, s.Resource)));
        }
        return new WorkSession { Activity = s };
    }

    public static WorkSession Begin(World world, PickUp u, List<WorldEvent> events)
    {
        var agent = Starting(world, u);
        var pack = Items.PackOf(agent)!;
        Items.TakeFrom(world, agent.Id, u.From, u.Resource, u.Kg, events, pack, Items.RoomKg(pack, u.Resource), u.Pieces);
        return new WorkSession { Activity = u };
    }

    public static WorkSession Begin(World world, Bury b, List<WorldEvent> events)
    {
        var agent = Starting(world, b);
        var id = Caches.BuriedAt(world, agent.Tile) ?? Caches.Place(world, agent.Tile, CacheKind.BuriedInSnow, new Cause(agent.Id, $"buried by {Cause.Describe(world, agent.Id)}"));
        PutIn(world, agent, Items.PackOf(agent)!, b.Resource, b.Kg, b.Pieces, id, events);
        return new WorkSession { Activity = b };
    }

    public static WorkSession Begin(World world, RepairCache r, List<WorldEvent> events)
    {
        Starting(world, r);
        Caches.Repair(world.Caches[r.Cache]);
        return new WorkSession { Activity = r };
    }

    public static WorkSession Begin(World world, Wear w, List<WorldEvent> events)
    {
        var agent = Starting(world, w);
        var pack = Items.PackOf(agent)!;
        var body = agent.Body;
        var gear = pack.Gear.First(x => x.Kind == w.Gear);
        var slot = Items.Def(gear).Slot!.Value;
        pack.Gear.Remove(gear);
        foreach (var off in body.Worn.Where(x => Items.Def(x).Slot == slot).ToList())
        {
            body.Worn.Remove(off);
            pack.Gear.Add(off);
        }
        body.Worn.Add(gear);
        return new WorkSession { Activity = w };
    }

    public static WorkSession Begin(World world, TakeOff t, List<WorldEvent> events)
    {
        var agent = Starting(world, t);
        var off = agent.Body.Worn.First(x => x.Kind == t.Gear);
        agent.Body.Worn.Remove(off);
        Items.Receive(world, agent, new Inventory { Gear = [off] }, events);
        return new WorkSession { Activity = t };
    }

    public static WorkSession Begin(World world, PutDownGear p, List<WorldEvent> events)
    {
        var agent = Starting(world, p);
        var pack = Items.PackOf(agent)!;
        var down = MostWorn(pack, p.Gear);
        pack.Gear.Remove(down);
        var into = p.Into is CacheId c ? world.Caches[c].Contents
            : Items.PileAt(world, agent.Tile, new Cause(agent.Id, $"put down by {Cause.Describe(world, agent.Id)}"));
        into.Gear.Add(down);
        // Water the containers left can't hold goes down with it.
        Items.Move(pack, into, Resource.Water, Math.Max(0, -Items.WaterRoomKg(pack)));
        return new WorkSession { Activity = p };
    }

    public static WorkSession Begin(World world, PickUpGear u, List<WorldEvent> events)
    {
        var agent = Starting(world, u);
        var pack = Items.PackOf(agent)!;
        if (u.From is CacheId from)
        {
            var cached = world.Caches[from].Contents;
            var taken = LeastWorn(cached, u.Gear)!;
            cached.Gear.Remove(taken);
            pack.Gear.Add(taken);
            Caches.Tidy(world, from);
        }
        else
        {
            var pile = world.Tiles[agent.Tile].Pile!;
            var taken = LeastWorn(pile, u.Gear)!;
            pile.Gear.Remove(taken);
            pack.Gear.Add(taken);
            Items.TidyPile(world, agent.Tile);
        }
        return new WorkSession { Activity = u };
    }

    public static WorkSession Begin(World world, Wash w, List<WorldEvent> events)
    {
        Starting(world, w);
        return new WorkSession { Activity = w, TargetMinutes = WashMinutes };
    }

    public static WorkSession Begin(World world, DigOut d, List<WorldEvent> events) =>
        new() { Activity = d, TargetMinutes = DigMinutes(world, Starting(world, d).Tile) };

    public static WorkSession Begin(World world, BreakFree f, List<WorldEvent> events) =>
        new() { Activity = f, TargetMinutes = BreakFreeMinutes(world, Starting(world, f).Tile, f.Carcass) };

    public static WorkSession Begin(World world, BuryBody b, List<WorldEvent> events) =>
        new() { Activity = b, TargetMinutes = BuryBodyMinutesWith(Items.PackOf(Starting(world, b))!) };

    public static WorkSession Begin(World world, SearchBody s, List<WorldEvent> events)
    {
        Starting(world, s);
        return new WorkSession { Activity = s, TargetMinutes = SearchBodyMinutes };
    }

    /// One minute of work lived. Returns why to stop, if anything: done, nothing left, a body that can no longer do it, or too dark for the next minute -
    /// the same check Refusal makes, so a run split into steps stops where an unbroken one does.
    public static StopReason? Minute(World world, Agent agent, WorkSession s, List<WorldEvent> events)
    {
        s.Minutes++;
        if (WorkMinute(world, agent, s, events) is { } done) return done;
        if (BodyRefusal(world, agent, s.Activity) is { } crippled) return StopReason.Stopped(crippled.Reason);
        return NeedsLight(world, agent.Tile, s.Activity) && TooDarkToWork(world, agent) ? TooDarkStop : null;
    }

    static StopReason? WorkMinute(World world, Agent agent, WorkSession s, List<WorldEvent> events)
    {
        if (s.Activity is Butcher b) return CutMinute(world, agent, b, s, events);
        double effective = 1.0 / ImpairmentFactor(world, agent, s.Activity);
        var pack = Items.PackOf(agent)!;
        switch (s.Activity)
        {
            case Gather g:
                {
                    var id = s.Pool!.Value;
                    switch (Pools.Def(world, id))
                    {
                        case ForagePool:
                            {
                                // This minute's eyes, light, tools and skill, as impairment is: not fixed when the step began.
                                double perception = Body.Perception(agent.Body, Fire.AbilityContextFor(world, agent));
                                double yieldFactor = ForageYield(agent, pack, perception).TotalPct;
                                var rng = world.Rng("work", agent.Id);
                                var finds = Pools.Forage(world, id, effective / 60.0, rng, g.Focus);
                                var got = new Inventory();
                                var pieceRng = world.Rng("yield", agent.Id);
                                foreach (var (r, kg) in Focus(finds, g.Focus, world.Rng("focus", agent.Id)))
                                {
                                    if (!Items.IsDiscrete(r))
                                    {
                                        Items.Add(got, r, kg * yieldFactor, Wetness.HeldEffectsOf(Ground.FoundWater(world, agent.Tile, r, kg)));
                                        s.Finds.Add(new Find(world.Minute, r, kg * yieldFactor));
                                        continue;
                                    }
                                    foreach (double pieceKg in Items.Split(r, kg))
                                    {
                                        int pieces = (int)Math.Floor(yieldFactor); // the factor counts pieces, never sizes them
                                        if (pieceRng.NextDouble() < yieldFactor - pieces) pieces++;
                                        for (int i = 0; i < pieces; i++)
                                        {
                                            Items.AddPiece(got, r, pieceKg, Wetness.HeldEffectsOf(Ground.FoundWater(world, agent.Tile, r, pieceKg)));
                                            s.Finds.Add(new Find(world.Minute, r, pieceKg));
                                        }
                                    }
                                }
                                Keep(world, agent, s, got, events);
                                Pools.Search(world, agent, perception / 60.0, events);
                                if (agent.Mind.Memory is Memory memory && memory.Places.TryGetValue(agent.Tile, out var place)) place.Foraged = true;
                                Skills.Award(world, agent, Skill.Foraging, Skills.ForageXpPerHour / 60, events);
                                return null;
                            }
                        case TreePool:
                            {
                                if (Items.Axe(pack) is not { } axe) return StopReason.Stopped("your axe is broken");
                                Items.UseFor(axe, 1, ChopMinutesPerAxeUse);
                                var chop = Pools.Chop(world, id, effective * Items.ChopFactor(axe), world.Rng("work", agent.Id), Items.PackRoomKg(pack));
                                Keep(world, agent, s, chop.Got, events);
                                if (chop.CameDown) events.Add(new TreeFelled(world.Minute, agent.Id, id));
                                if (chop.CutUp) return TreeCutUp;
                                // After the minute, as PieceRefusal asks before the next: a piece the pack can't take stays on the trunk.
                                return PieceRefusal(world, id, pack) != null ? PackFullStop : null;
                            }
                        case StockPool:
                            if (Pools.WorksWith(world, id, pack, ToolType.Axe)) Items.UseFor(Items.Axe(pack)!, 1, ChopMinutesPerAxeUse);
                            {
                                var drawn = Pools.WorkStock(world, id, effective, pack);
                                if (!Items.IsEmpty(drawn) && Sting(world, agent, (StockPool)Pools.Def(world, id), events) is { } died) return died;
                                // What the water containers can't take is spilled.
                                Items.Take(drawn, Resource.Water, Math.Max(0, Items.Have(drawn, Resource.Water) - Math.Max(0, Items.WaterRoomKg(pack))));
                                Keep(world, agent, s, drawn, events);
                                if (!Pools.HasStock(world, id, pack))
                                    return StopReason.Stopped(Pools.MissingTool(world, id, pack) is ToolType t ? $"you need {Names.A(Names.Of(t))}" : NothingLeft(world, id));
                                return Pools.WaterFull(world, id, pack) ? StopReason.Stopped(WaterFull(pack).Reason) : null;
                            }
                        default:
                            throw new NotSupportedException("Unknown pool kind");
                    }
                }
            case Eat:
                return s.Minutes >= s.TargetMinutes ? Ate : null;
            case UseRemedy u:
                return s.Minutes < s.TargetMinutes ? null : Remedies.DraughtOf(u.Remedy) == null ? Dressed : Remedies.IsDrunk(u.Remedy) ? Drank : Chewed;
            case Drink:
                return s.Minutes >= s.TargetMinutes ? Drank : null;
            case Wash:
                {
                    if (s.Minutes < s.TargetMinutes) return null;
                    if (WashingWater(world, agent, pack) is not WashedIn source) return NoWashingWaterStop;
                    if (source == WashedIn.CarriedWater) ItemEffects.TakeWater(pack, WashLiters);
                    Body.Wash(agent.Body);
                    events.Add(new Washed(world.Minute, agent.Id, agent.Tile, source));
                    return WashedReason;
                }
            case DigOut:
                if (s.Minutes < s.TargetMinutes) return null;
                Ground.DigOut(world, agent.Tile);
                return DugOut;
            case BreakFree f:
                if (s.Minutes < s.TargetMinutes) return null;
                if (Carcasses.Find(world, agent.Tile, f.Carcass) is not { } freed) return StopReason.Stopped("there's nothing left to break free");
                freed.LooseMinute = world.Minute;
                return BrokeFree;
            case BuryBody grave:
                if (!Remains.IsHumanBody(world, grave.Body)) return StopReason.Stopped(NothingToBury);
                if (s.Minutes < s.TargetMinutes) return null;
                Remains.Bury(world, grave.Body, agent.Id);
                return BuriedBody;
            case SearchBody sb:
                {
                    if (s.Minutes < s.TargetMinutes) return null;
                    if (Remains.SearchableBody(world, sb.Body) is not { } dead) return StopReason.Stopped("the body is gone");
                    Remains.LayOutKit(world, dead, new Cause(dead.Id, $"what {Cause.Describe(world, dead.Id)} carried, searched from their body"));
                    return Searched;
                }
            case PourOut or PutDown or PickUp or Bury or RepairCache or Wear or TakeOff or PutDownGear or PickUpGear:
                return null; // done on the first minute; the agent waits out the rest
            case WalkAbout:
                Pools.Search(world, agent, Traversal.TravelSearchPct * Body.Perception(agent.Body, Fire.AbilityContextFor(world, agent)) / 60.0, events);
                return s.Minutes >= s.TargetMinutes ? WalkedAbout : null;
            default:
                throw new NotSupportedException($"{s.Activity.GetType().Name} is not work");
        }
    }

    /// A minute of foraging against an unhindered search: eyes and light, never better than whole, then axe, shovel and practice.
    public static Odds ForageYield(Agent agent, Inventory pack, double perceptionPct, string eyesWhy = "") =>
        new("Search", 1.0, Odds.Moving(
            OddsTerm.Scale(eyesWhy.Length > 0 ? $"Eyes ({eyesWhy})" : "Eyes", Math.Min(perceptionPct, 1.0)),
            OddsTerm.Scale("Axe", Items.Tool(pack, ToolType.Axe) != null ? 1.10 : 1.0),
            OddsTerm.Scale("Shovel", Items.Tool(pack, ToolType.Shovel) != null ? 1.10 : 1.0),
            OddsTerm.Scale("Foraging", Skills.ForageYieldFactor(Skills.Level(agent, Skill.Foraging)))), MinPct: 0, MaxPct: double.MaxValue);

    public static Odds ForageYield(World world, Agent agent)
    {
        var context = Fire.AbilityContextFor(world, agent);
        return ForageYield(agent, Items.PackOf(agent) ?? throw new InvalidOperationException($"{agent.Id} carries nothing"),
            Body.Perception(agent.Body, context), string.Join(", ", Body.PerceptionCosts(agent.Body, context)));
    }

    public static bool IsForage(World world, WorkSession s) => s.Pool is PoolId p && Pools.Def(world, p) is ForagePool;

    public static void End(World world, Agent agent, WorkSession s, List<WorldEvent> events)
    {
        if (s.Activity is Butcher b) EndButcher(world, agent, b, s, events);
        bool foraged = s.Minutes > 0 && IsForage(world, s);
        if (foraged) EndForage(world, agent, s, events);
        double? density = foraged ? Pools.ForageDensity(world, s.Pool!.Value) : null;
        if (!Items.IsEmpty(s.Got))
            Items.TellReceived(world, agent, s.Got, s.Dropped, events, density);
        else if (foraged)
            events.Add(new Gathered(world.Minute, agent.Id, agent.Tile, "", density));
    }

    /// Cuts at the carcass's Spoiling and this minute's hands; what is ready goes in the pack now, the rest waits on the carcass.
    static StopReason? CutMinute(World world, Agent agent, Butcher b, WorkSession s, List<WorldEvent> events)
    {
        // Old bones can weather away under the knife, settled before this minute.
        if (Carcasses.Find(world, agent.Tile, b.Carcass) is not Carcass c) return StopReason.Stopped("there's nothing left to butcher");
        double effective = 1.0 / ImpairmentFactor(world, agent, b);
        var mode = c.Mode!.Value;
        var props = Carcasses.ModeProps(mode);
        c.LooseMinute = world.Minute; // worked on, it is not lying still to freeze to the ground
        bool handsImpaired = Body.Dexterity(agent.Body, Fire.AbilityContextFor(world, agent)) < 0.7;
        bool blade = Items.HasCuttingTool(Items.PackOf(agent)!);
        Carcasses.Cut(c, Carcasses.Prepare(c, effective, mode), blade, handsImpaired, mode,
            Skills.ButcherYieldFactor(Skills.Level(agent, Skill.Butchering)));
        Skills.Award(world, agent, Skill.Butchering, Skills.ButcherXpPerHour / 60, events);
        var ready = Carcasses.TakeReady(c);
        var leftovers = Items.Receive(world, agent, ready, events, dropExcess: false);
        Carcasses.PutBack(c, leftovers);
        Items.AddAll(s.Got, Items.Without(ready, leftovers));
        // Blood on you an hour, at most 0.5 from butchering; scent on the carcass an hour.
        double bloody = Effects.Severity(agent.Body, EffectKind.Bloody);
        if (bloody < 0.5) Effects.Set(agent.Body, EffectKind.Bloody, Math.Min(0.5, bloody + props.BloodySeverity / 60));
        c.ScentBonus += props.ScentIncrease / 60;
        Effects.Set(agent.Body, EffectKind.Dirty, Effects.Severity(agent.Body, EffectKind.Dirty) + DirtyPerButcheringHour / 60);
        if (!Carcasses.AllCut(c, blade)) return null;
        if (c.Pending.Count > 0) return PackFullStop; // all cut; what the pack could not take waits on the carcass
        if (!Carcasses.AllCut(c)) return NeedsABladeStop; // the tusks and the great hide wait on it for someone with one
        Carcasses.Remove(world, agent.Tile, c);
        return ButcheredReason;
    }

    public const string PackFull = "your pack is full";
    public const string NeedsABlade = "the rest needs a blade";

    /// One rate for every mode: the mode changes how much blood, not how long your hands are in the carcass.
    const double DirtyPerButcheringHour = 0.1;

    static void EndButcher(World world, Agent agent, Butcher b, WorkSession s, List<WorldEvent> events)
    {
        if (s.Minutes == 0) return;
        events.Add(new Butchered(world.Minute, agent.Id, agent.Tile, b.Carcass, Finished: Carcasses.Find(world, agent.Tile, b.Carcass) == null));
    }

    static void Keep(World world, Agent agent, WorkSession s, Inventory got, List<WorldEvent> events)
    {
        if (Items.IsEmpty(got)) return;
        Items.AddAll(s.Got, got);
        Items.AddAll(s.Dropped, Items.Receive(world, agent, got, events: null));
    }

    /// The focus is kept whole; each find outside it survives a 40-60% roll, on its own stream so the finds never depend on it.
    static IEnumerable<(Resource, double)> Focus(List<(Resource Resource, double Kg)> finds, ForageFocus focus, Rng rng)
    {
        if (focus == ForageFocus.General) return finds;
        var target = FocusCategory(focus);
        var kept = new List<(Resource, double)>();
        foreach (var group in finds.GroupBy(f => f.Resource))
        {
            if (Items.Resources[group.Key].Category == target)
            {
                kept.AddRange(group);
                continue;
            }
            double keepPct = OffFocusKeepPct + rng.NextDouble() * OffFocusKeepSpreadPct;
            foreach (var f in group) if (rng.NextDouble() < keepPct) kept.Add((f.Resource, f.Kg));
        }
        return kept;
    }

    /// A forage's end: tutorials come up.
    static void EndForage(World world, Agent agent, WorkSession s, List<WorldEvent> events)
    {
        if (agent.Id != AgentId.Player || Items.PackOf(agent) is not { } pack) return;
        if (Items.Tool(pack, ToolType.Axe) != null) Tutorials.Show(world, agent, Tutorial.Axe, events);
        if (Items.Tool(pack, ToolType.Shovel) != null) Tutorials.Show(world, agent, Tutorial.Shovel, events);
        double fuelFound = Items.Totals(s.Got).Where(x => Items.Resources[x.Resource].Category == ResourceCategory.Fuel).Sum(x => x.Kg);
        double fuelHeld = Items.Totals(pack).Where(x => Items.Resources[x.Resource].Category == ResourceCategory.Fuel).Sum(x => x.Kg);
        if (Weather.DayNumber(world.Minute) == Weather.DayNumber(world.PlayerBeganMinute) && fuelFound > 0 && fuelHeld < DayOneFuelKg)
            Tutorials.Show(world, agent, Tutorial.DayOneFuel, events, DayOneFuelKg - fuelHeld);
    }

    public const double DayOneFuelKg = 8.0;

}
