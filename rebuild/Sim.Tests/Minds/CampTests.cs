using Survival;
using Survival.Tests.Verification;
using static TestKit;

/// A person's camp is made on purpose (#748): Make camp sets it, a fire's site never does, and an NPC makes camp only with
/// none, or with its camp out of reach before a cold night.
public class CampTests
{
    static readonly AgentId P = AgentId.Player;
    /// The first noon of the run.
    static readonly long Noon = ((12 * 60 - Weather.MinuteOfDay(0)) % 1440 + 1440) % 1440;

    static (World World, Agent Npc) Alone(double tempC, TileId at, TileId camp)
    {
        var w = ConservationWorlds.Bare(tempC);
        w.Agents.Remove(P);
        var npc = w.Agent(Npc.Spawn(w, at, camp));
        ClearResources(MindOf(npc).Pack);
        return (w, npc);
    }

    static void NoForage(World w, TileId around)
    {
        w.PoolCache = [];
        for (int dx = -13; dx <= 13; dx++)
            for (int dy = -13; dy <= 13; dy++)
                if (Map.Of(w).InBounds(new TileId(around.X + dx, around.Y + dy))) w.PoolCache[new TileId(around.X + dx, around.Y + dy)] = [];
    }

    static TileId East(World w, TileId from, int tiles)
    {
        var at = new TileId(from.X + tiles, from.Y);
        Assert.True(Map.Of(w).TerrainAt(at).IsPassable(), $"{at} is not passable");
        return at;
    }

    static void Firewood(Inventory pile)
    {
        Give(pile, Resource.BirchBranch, 40);
        Give(pile, Resource.Stick, 5);
        Give(pile, Resource.Tinder, 0.5);
    }

    /// A tile minTiles to maxTiles out from camp in a straight line of open, passable ground.
    static TileId StraightWalk(World w, TileId camp, int minTiles, int maxTiles)
    {
        var m = Map.Of(w);
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            for (int d = minTiles; d <= maxTiles; d++)
            {
                var line = Line(camp, new TileId(camp.X + dx * d, camp.Y + dy * d));
                if (line.All(t => m.InBounds(t) && m.TerrainAt(t).IsPassable()) && line.Zip(line.Skip(1)).All(p => Map.Blocked(m, p.First, p.Second) == null))
                    return line[^1];
            }
        throw new InvalidOperationException("no straight walk out of camp");
    }

    static List<TileId> Line(TileId from, TileId to)
    {
        int d = MapGen.Manhattan(from, to), dx = Math.Sign(to.X - from.X), dy = Math.Sign(to.Y - from.Y);
        return [.. Enumerable.Range(0, d + 1).Select(i => new TileId(from.X + dx * i, from.Y + dy * i))];
    }

    static List<WorldEvent> Live(World w, int minutes)
    {
        var log = new List<WorldEvent>();
        for (int i = 0; i < minutes; i++) log.AddRange(Sim.Advance(w, 1));
        return log;
    }

    static string? RecipeOf(Activity a) => a is Make m ? m.Recipe : null;

    static string Why(Agent npc, Activity a) => $"{a} serving {MindOf(npc).LastDecision?.Serves} [{string.Join(",", MindOf(npc).LastDecision?.Ranked ?? [])}]";

    // ---- the player ----

    /// Make camp lays a makeshift bed and makes the tile the player's camp, in the old game's 45 minutes.
    [Fact]
    public void ThePlayersMakeCamp_SetsTheirCamp()
    {
        var w = ConservationWorlds.Bare(5);
        var tile = East(w, Map.Of(w).Camp, 2);
        w.Agent(P).Tile = tile;
        var r = Sim.Step(w, new Make(P, Recipes.MakeCamp.Id), 60);
        Assert.Equal(tile, Memories.CampOf(w, w.Agent(P)));
        Assert.Equal(BeddingKind.Makeshift, w.Beddings[tile].Kind);
        Assert.InRange(r.MinutesElapsed, 40, 50);
    }

    /// A shovel halves it, as in the old game (22 minutes).
    [Fact]
    public void MakeCamp_WithAShovel_TakesHalfTheTime()
    {
        var w = ConservationWorlds.Bare(5);
        var tile = East(w, Map.Of(w).Camp, 2);
        w.Agent(P).Tile = tile;
        Items.Pack(w, P).Gear.Add(Items.Make("bone_shovel"));
        var r = Sim.Step(w, new Make(P, Recipes.MakeCamp.Id), 60);
        Assert.Equal(tile, Memories.CampOf(w, w.Agent(P)));
        Assert.InRange(r.MinutesElapsed, 20, 26);
    }

    /// Where a better bed already lies, Make camp keeps it; where the tile is already the maker's camp, it is refused.
    [Fact]
    public void MakeCamp_KeepsABetterBed_AndIsRefusedAtTheMakersOwnCamp()
    {
        var w = ConservationWorlds.Bare(5);
        var camp = Map.Of(w).Camp;
        var refused = Sim.Step(w, new Make(P, Recipes.MakeCamp.Id), 60);
        Assert.Equal(0, refused.MinutesElapsed);
        Assert.Contains("already your camp", refused.Reason);

        var tile = East(w, camp, 2);
        Shelters.PlaceBedding(w, tile, BeddingKind.Camp, new Cause(null, "test"));
        w.Agent(P).Tile = tile;
        Sim.Step(w, new Make(P, Recipes.MakeCamp.Id), 60);
        Assert.Equal(tile, Memories.CampOf(w, w.Agent(P)));
        Assert.Equal(BeddingKind.Camp, w.Beddings[tile].Kind);
    }

    // ---- an NPC's fire is not its camp ----

    /// Forage overflow left a pile of firewood three tiles out, under the NPC's feet: the fire it plans is still at camp.
    [Fact]
    public void ForageOverflow_OnATile_DoesNotMoveCamp()
    {
        var w0 = ConservationWorlds.Bare(-10);
        var camp = Map.Of(w0).Camp;
        var (w, npc) = Alone(-10, East(w0, camp, 3), camp);
        NoForage(w, camp);
        ClearResources(Items.PileAt(w, camp));
        Firewood(Items.PileAt(w, npc.Tile));
        TestKit.Observe(w, npc);
        Live(w, 120);
        Assert.Equal(camp, MindOf(npc).Camp);
        Assert.Null(Fire.CurrentPitAt(w, East(w, camp, 3)));
    }

    /// Chilled near the line, far from camp in deep cold, with firewood underfoot: it lights its fire where it stands, and its camp stays.
    [Fact]
    public void ColdFarFromCamp_LightsAFireWhereItStands_AndCampStays()
    {
        var w0 = ConservationWorlds.Bare(-30);
        var camp = Map.Of(w0).Camp;
        var (w, npc) = Alone(-30, East(w0, camp, 8), camp);
        w.Minute = Noon;
        NoForage(w, camp);
        Firewood(Items.PileAt(w, npc.Tile));
        npc.Body.CoreTempF = 95.6;
        TestKit.Observe(w, npc);
        var lit = Live(w, 60).OfType<FireLit>().ToList();
        Assert.Contains(lit, l => l.Tile == npc.Tile);
        Assert.Equal(camp, MindOf(npc).Camp);
    }

    /// A companion familiar with the player, chilled on a stand of trees far out in deep cold with the player's camp bare:
    /// it makes its fire where it stands, and keeps the player's camp.
    [Fact]
    public void ACompanion_ChilledFarOut_MakesItsFireThere_AndKeepsThePlayersCamp()
    {
        var w = ConservationWorlds.Bare(-35);
        var camp = Map.Of(w).Camp;
        var stand = East(w, camp, 8);
        var companion = w.Agent(Npc.Spawn(w, stand, camp));
        Opinion.Set(companion, w.Agent(P), 0.8);
        ClearResources(Items.PileAt(w, camp));
        NoForage(w, camp);
        Firewood(Items.PileAt(w, stand));
        companion.Body.CoreTempF = 95.6;
        TestKit.Observe(w, companion);
        var (a, _) = Minds.Decide(w, companion, []);
        Assert.Equal(Goal.Warmth, MindOf(companion).LastDecision?.Serves);
        Assert.IsNotType<Travel>(a);
        Assert.Equal(camp, MindOf(companion).Camp);
    }

    // ---- warmth reads the body ----

    /// Warm at noon, its camp short of tonight's fire with firewood two tiles off: tonight's fuel is a Want, and it gathers rather than idles.
    [Fact]
    public void WarmAtNoon_ShortOfTonightsFuel_WarmthIsAWant_AndItWorks()
    {
        var w0 = ConservationWorlds.Bare(-5);
        var camp = Map.Of(w0).Camp;
        var (w, npc) = Alone(-5, camp, camp);
        w.Minute = Noon;
        NoForage(w, camp);
        ClearResources(Items.PileAt(w, camp));
        var wood = East(w, camp, 2);
        Firewood(Items.PileAt(w, wood));
        Memory.Of(npc).Places[wood] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new(Items.KgByResource(Items.PileAt(w, wood))) };
        TestKit.Observe(w, npc);
        var (a, _) = Minds.Decide(w, npc, []);
        var warmth = MindOf(npc).LastDecision!.Ranked.Where(x => x.Goal == Goal.Warmth).Select(x => x.Priority).DefaultIfEmpty(Priority.None).Single();
        Assert.True(warmth < Priority.Need, $"warmth at {warmth}");
        Assert.False(a is Rest or Wait, Why(npc, a));
    }

    /// The same camp at dusk, with the firewood far enough off that gathering it takes longer than the light left: Need.
    [Fact]
    public void ShortOfTonightsFuel_WithLessLightLeftThanTheGathering_WarmthIsANeed()
    {
        var w0 = ConservationWorlds.Bare(-5);
        var camp = Map.Of(w0).Camp;
        var (w, npc) = Alone(-5, camp, camp);
        NoForage(w, camp);
        ClearResources(Items.PileAt(w, camp));
        var wood = East(w, camp, 2);
        Firewood(Items.PileAt(w, wood));
        Memory.Of(npc).Places[wood] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new(Items.KgByResource(Items.PileAt(w, wood))) };
        w.Minute = Noon;
        w.Minute = Noon + Weather.MinutesUntilDark(w, Noon) - 5;
        TestKit.Observe(w, npc);
        Minds.Decide(w, npc, []);
        Assert.Contains((Goal.Warmth, Priority.Need), MindOf(npc).LastDecision!.Ranked);
    }

    // ---- an NPC makes camp only on purpose ----

    /// Warm, by day, a short walk from camp, standing on the best tile there is (firewood, a bed, water near): no Make camp.
    [Fact]
    public void CampInReach_AndWarm_NoMakeCamp_HoweverGoodTheTile()
    {
        var w0 = ConservationWorlds.Bare(5);
        var camp = Map.Of(w0).Camp;
        var (w, npc) = Alone(5, East(w0, camp, 2), camp);
        w.Minute = Noon;
        Firewood(Items.PileAt(w, npc.Tile));
        Give(Items.PileAt(w, npc.Tile), Resource.Water, 10);
        Shelters.PlaceBedding(w, npc.Tile, BeddingKind.Camp, new Cause(null, "test"));
        TestKit.Observe(w, npc);
        var log = Live(w, 180);
        Assert.DoesNotContain(log, e => e is Built b && b.Recipe == Recipes.MakeCamp.Id);
        Assert.Equal(camp, MindOf(npc).Camp);
    }

    /// With no camp, its first act is to make one where it stands.
    [Fact]
    public void WithNoCamp_ItMakesCampWhereItStands()
    {
        var w0 = ConservationWorlds.Bare(5);
        var tile = East(w0, Map.Of(w0).Camp, 2);
        var (w, npc) = Alone(5, tile, tile);
        w.Minute = Noon;
        Firewood(Items.PileAt(w, tile));
        MindOf(npc).Camp = null;
        var (a, _) = Minds.Decide(w, npc, []);
        Assert.True(RecipeOf(a) == Recipes.MakeCamp.Id, Why(npc, a));
        Live(w, 60);
        Assert.Equal(tile, MindOf(npc).Camp);
    }

    /// The same, lonely and knowing none of its kind: company's Need, skipped, shuts no gate, and it still makes camp.
    [Fact]
    public void WithNoCamp_LonelyAndKnowingNoneOfItsKind_ItStillMakesCamp()
    {
        var w0 = ConservationWorlds.Bare(5);
        var tile = East(w0, Map.Of(w0).Camp, 2);
        var (w, npc) = Alone(5, tile, tile);
        w.Minute = Noon;
        Firewood(Items.PileAt(w, tile));
        MindOf(npc).Camp = null;
        npc.Body.CompanyPct = 0.1;
        var (a, _) = Minds.Decide(w, npc, []);
        Assert.Equal(Priority.Need, MindOf(npc).DecidedPriorities!.Value[Goal.Company]);
        Assert.True(RecipeOf(a) == Recipes.MakeCamp.Id, Why(npc, a));
    }

    /// Warm by day but with nothing on, far out on a pile of firewood, with dark coming before it could walk home, and the
    /// walk in that cold would chill it past the line: it makes camp where it stands.
    [Fact]
    public void CampOutOfReachBeforeAColdNight_ItMakesCampHere()
    {
        var w0 = ConservationWorlds.Bare(-40);
        var camp = Map.Of(w0).Camp;
        var far = StraightWalk(w0, camp, 11, 14);
        var (w, npc) = Alone(-40, far, camp);
        var explored = Memory.Of(npc).Explored ??= new GroundMemory(Map.Of(w).Width, Map.Of(w).Height);
        foreach (var t in Line(camp, far)) explored.Remember(t, SeenSurface.Of(Ground.Underfoot(w, t)), w.Minute);
        Firewood(Items.PileAt(w, far));
        npc.Body.Worn.Clear();
        w.Minute = Noon;
        w.Minute = Noon + Weather.MinutesUntilDark(w, Noon) - 30;
        TestKit.Observe(w, npc);
        var (a, _) = Minds.Decide(w, npc, []);
        Assert.True(RecipeOf(a) == Recipes.MakeCamp.Id, Why(npc, a));
    }

    /// Warm by day, far out with no way home it knows (the ground between unexplored): its camp is out of reach, and it makes camp here.
    [Fact]
    public void NoWayHomeItKnows_ItMakesCampHere()
    {
        var w0 = ConservationWorlds.Bare(5);
        var camp = Map.Of(w0).Camp;
        var far = StraightWalk(w0, camp, 11, 14);
        var (w, npc) = Alone(5, far, camp);
        Firewood(Items.PileAt(w, far));
        w.Minute = Noon;
        TestKit.Observe(w, npc);
        var (a, _) = Minds.Decide(w, npc, []);
        Assert.True(RecipeOf(a) == Recipes.MakeCamp.Id, Why(npc, a));
    }

    /// A companion keeps the player's camp: when the player makes camp elsewhere, its camp is the new one, and it makes none.
    [Fact]
    public void ACompanion_KeepsThePlayersCamp_WhereverThePlayerMakesIt()
    {
        var w = ConservationWorlds.Bare(5);
        w.Minute = Noon;
        var companion = w.Agent(Npc.Companion(w));
        var tile = East(w, Map.Of(w).Camp, 2);
        w.Agent(P).Tile = tile;
        Sim.Step(w, new Make(P, Recipes.MakeCamp.Id), 60);
        var (a, _) = Minds.Decide(w, companion, []);
        Assert.Equal(tile, MindOf(companion).Camp);
        Assert.Null(RecipeOf(a));
    }
}
