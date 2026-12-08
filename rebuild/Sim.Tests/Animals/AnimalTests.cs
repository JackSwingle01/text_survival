using Survival;
using Survival.Tests.Verification;
using Xunit;
using Xunit.Abstractions;

/// Phase 3b: the scheduler, animal minds, the populated valley and the player's hunt. Every animal is
/// its own agent; a herd is the animals of one species on one tile.
public class AnimalTests(ITestOutputHelper output)
{
    static readonly AgentId P = AgentId.Player;

    static Mind MindOf(World w, AgentId id) => w.Agent(id).Mind;
    static IEnumerable<Agent> AnimalsIn(World w) => w.Agents.Values.Where(a => TestKit.IsAnimal(a));
    /// The herds standing in the world: its animals grouped by species and tile, each in id order.
    static List<List<Agent>> DerivedHerds(World w) => [.. AnimalsIn(w).GroupBy(a => (a.Species, a.Tile)).Select(g => g.ToList())];

    /// An open tile far from camp and a few tiles off every populated animal, so a test's own herds meet
    /// nobody else's.
    static TileId Quiet(World w, Terrain terrain = Terrain.Plain, Func<TileId, bool>? also = null)
    {
        var m = Map.Of(w);
        var claimed = AnimalsIn(w).SelectMany(h => Enumerable.Range(-4, 9).SelectMany(dx => Enumerable.Range(-4, 9).Select(dy => new TileId(h.Tile.X + dx, h.Tile.Y + dy)))).ToHashSet();
        return Enumerable.Range(3, m.Width - 6).SelectMany(x => Enumerable.Range(3, m.Height - 6).Select(y => new TileId(x, y)))
            .First(t => m.TerrainAt(t) == terrain && m.CaveAt(t) == Cave.None && !claimed.Contains(t)
                && MapGen.Manhattan(t, m.Camp) > 30 && MapGen.Neighbors(t).All(n => Map.Blocked(m, t, n) == null && !claimed.Contains(n)) && also?.Invoke(t) != false);
    }

    /// A hungry pack and a caribou herd on one tile, both left to their own minds.
    static (Animals Wolves, Animals Caribou, TileId Tile) PackAndPrey(World w, int wolves = 5, int caribou = 3)
    {
        var tile = Quiet(w);
        var prey = Animals.Spawn(w, Species.Caribou, tile, caribou);
        var pack = Animals.Spawn(w, Species.Wolf, tile, wolves);
        foreach (var wolf in pack.In(w)) TestKit.SetHunger(wolf, 0.9);
        return (pack, prey, tile);
    }

    /// Keeps the player alive and idle at camp while the world runs: the player is not involved.
    static List<WorldEvent> Idle(World w, int minutes)
    {
        var events = new List<WorldEvent>();
        for (int done = 0; done < minutes; done += 60)
        {
            var me = w.Agent(P).Body;
            Body.Eat(me, 3000);
            me.HydrationMl = Body.MaxHydrationMl;
            me.SleepDebtMinutes = 0;
            events.AddRange(Sim.Step(w, new Rest(P), Math.Min(60, minutes - done)).Events);
        }
        return events;
    }

    // ---- gate: a pack hunt resolves headless in the running world ----

    [Fact]
    public void Gate_WolvesKillACaribouInScheduledTime_AndFeedOnTheCarcass()
    {
        int kills = 0;
        for (int seed = 1; seed <= 6; seed++)
        {
            var w = TestWorlds.New(seed);
            var (wolves, caribou, tile) = PackAndPrey(w);
            var events = Idle(w, 120);
            var kill = events.OfType<Killed>().FirstOrDefault(k => k.Species == Species.Caribou && k.By is AgentId by && wolves.Ids.Contains(by));
            if (kill == null) continue;
            kills++;
            tile = kill.Tile; // where the chase ended, if the caribou ran
            Assert.NotEqual(tile, w.Agent(P).Tile); // the player was at camp throughout
            Assert.Contains(events.OfType<EncounterEnded>(), f => wolves.Ids.Contains(f.Agent));
            // The carcass is on the tile and the pack has eaten into it.
            Assert.True(wolves.Living(w) > 0);
            Assert.Contains(events.OfType<Killed>(), k => caribou.Ids.Contains(k.Agent));
            var fed = wolves.In(w).MinBy(Fauna.Hunger)!;
            // Meat starts at 65% of the muscle, and a caribou is 60% muscle: the eaten one has less.
            var eaten = w.Tiles[tile].Carcasses!.Where(c => c.Animal == "Caribou")
                .MinBy(c => c.Remaining[Resource.RawMeat] / (c.BodyWeightKg * 0.60 * 0.65))!;
            double meatLeft = eaten.Remaining[Resource.RawMeat], whole = eaten.BodyWeightKg;
            output.WriteLine($"seed {seed}: kill at minute {kill.Minute}, meat left {meatLeft:F1} kg of {whole:F0} kg, best fed wolf {fed.Mind.Choice} hunger {Fauna.Hunger(fed):F2}");
            Assert.True(meatLeft < whole * 0.60 * 0.65 - 0.5, "the pack never ate");
            Assert.True(Fauna.Hunger(fed) < 0.9, "feeding did not ease the pack's hunger");
        }
        Assert.True(kills >= 3, $"only {kills} of 6 packs made a kill in two hours beside the prey");
    }

    [Fact]
    public void AFrightenedPack_LeavesPreyAlone()
    {
        var w = TestWorlds.New(1);
        var (wolves, _, _) = PackAndPrey(w);
        foreach (var wolf in wolves.In(w)) wolf.Mind.Fear = 1.0; // fades at 0.015 a minute: still frightened for half an hour
        var events = Idle(w, 30);
        Assert.DoesNotContain(events.OfType<EncounterEnded>(), f => wolves.Ids.Contains(f.Agent));
    }

    // ---- gate: a wounded animal that gets away is tracked ----

    [Fact]
    public void Gate_AWoundedAnimalThatGetsAway_RunsOnItsOwn_AndLeavesPrints()
    {
        var w = TestWorlds.New(1);
        var tile = Quiet(w);
        w.Agent(P).Tile = tile;
        var herd = Animals.Spawn(w, Species.Caribou, tile, 5);
        var e = Combat.Create(w, [new Fighter(P)], [new Fighter(herd[1])], tile, 5, Awareness.Engaged, Awareness.Engaged);
        var unit = e.Units.Single(u => u.Team == 1);
        var wounded = Combat.BodyOf(w, unit);
        Body.SetCondition(wounded, wounded.Regions[2].Muscle, 0.6);
        Bleeding.Add(wounded, 0.3);
        Assert.Null(Combat.Apply(w, e, unit, CombatAction.Flee, []).Refused); // nobody presses it: it gets away
        var r = Sim.Step(w, new Fight(P, CombatAction.Wait), 1);
        var got = r.Events.OfType<WoundedEscaped>().Single();
        var escaped = got.Agent;

        var split = w.Agent(escaped);
        Assert.Equal(herd[1], escaped);
        Assert.True(Fauna.Fleeing(MindOf(w, escaped)));
        Assert.All(herd.Ids.Where(id => id != escaped), id => Assert.Equal(tile, w.Agent(id).Tile)); // the rest were not in the fight

        // It ran on the way it fled, a tile for every 100 m, and its trail runs that way.
        Assert.NotNull(got.Heading);
        Assert.NotEqual(tile, split.Tile);
        Assert.InRange(MapGen.Manhattan(tile, split.Tile), 1, 5);
        Assert.True(MapGen.Manhattan(Map.Step(tile, got.Heading!.Value), split.Tile) < MapGen.Manhattan(tile, split.Tile), "it ran the other way");
        Assert.Contains(Tracks.Read(w, split.Tile), s => s.Maker == Species.Caribou);

        // It lives on its own mind, through the shared travel: it bolts on.
        var events = Idle(w, 30);
        Assert.Contains(events.OfType<Moved>(), m => m.Who == escaped);
    }

    [Fact]
    public void ABleedingAnimal_DiesWhereItFalls_AsACarcass()
    {
        var w = TestWorlds.New(1);
        var tile = Quiet(w);
        var lone = Agents.Spawn(w, Species.Caribou, tile);
        w.Agent(lone).Members[0].BloodPct = 0.52;
        Bleeding.Add(w.Agent(lone).Members[0], 1.0);
        var events = Sim.Advance(w, 240);
        var death = events.OfType<Killed>().Single(k => k.Agent == lone);
        Assert.Null(death.By);
        Assert.False(w.Agents.ContainsKey(lone));
        Assert.NotNull(w.Tiles[death.Tile].Carcasses);
    }

    /// An agent's own streams, by exact name: "body:1" is agent 1's, "body:10" is not.
    static List<string> StreamsOf(World w, AgentId id) =>
        w.Rngs.Keys.Select(k => k.Value).Where(k => k.Split(':') is [_, var who] && who == id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList();

    /// An animal that is gone takes its streams with it, so they do not stay in every save for good,
    /// both ways an animal goes: bleeding out (Fauna) and falling in a fight
    /// (the aftermath). Its id is never made again, so nothing could roll on them.
    [Fact]
    public void AGoneAnimal_TakesItsStreamsWithIt()
    {
        var w = TestWorlds.New(1);
        var tile = Quiet(w);
        var lone = Agents.Spawn(w, Species.Caribou, tile);
        w.Agent(lone).Members[0].BloodPct = 0.52;
        Bleeding.Add(w.Agent(lone).Members[0], 1.0);
        Sim.Advance(w, 1);
        Assert.True(w.Agents.ContainsKey(lone));
        Assert.NotEmpty(StreamsOf(w, lone)); // its wounds roll on its own body stream
        Sim.Advance(w, 239);
        Assert.False(w.Agents.ContainsKey(lone));
        Assert.Empty(StreamsOf(w, lone));
        Assert.True(Agents.Spawn(w, Species.Caribou, tile).Value > lone.Value, "a gone animal's id was made again");

        int pulledDown = 0;
        for (int seed = 1; seed <= 6; seed++)
        {
            var v = TestWorlds.New(seed);
            var (_, caribou, _) = PackAndPrey(v, caribou: 1);
            var events = Idle(v, 120);
            if (!events.OfType<Killed>().Any(k => k.Agent == caribou)) continue;
            pulledDown++;
            Assert.False(v.Agents.ContainsKey(caribou));
            Assert.Empty(StreamsOf(v, caribou));
            Assert.Throws<InvalidOperationException>(() => v.Rng("combat", caribou));
        }
        Assert.True(pulledDown > 0, "no pack pulled its lone caribou down: the aftermath's removal is untested");
    }

    [Fact]
    public void AStreamName_IsForExactlyOneAgent()
    {
        Assert.True(StreamName.Of("travel", new AgentId(1)).IsFor(new AgentId(1)));
        Assert.False(StreamName.Of("travel", new AgentId(10)).IsFor(new AgentId(1)));
        Assert.False(StreamName.Of("travel", new AgentId(1)).IsFor(new AgentId(10)));
        Assert.False(new StreamName("herds").IsFor(new AgentId(0)));
    }

    // ---- gate: the scheduler is independent of step granularity and of saving ----

    static World Planted(int seed)
    {
        var w = TestWorlds.New(seed);
        PackAndPrey(w);
        return w;
    }

    /// The player keeps resting, in steps of the given length; when that is impossible (dead), the clock runs on.
    static World RunPlayer(int seed, int totalMinutes, int stepMinutes, int saveEverySteps = 0)
    {
        var w = Planted(seed);
        int steps = 0;
        while (w.Minute < totalMinutes)
        {
            if (saveEverySteps > 0 && ++steps % saveEverySteps == 0) w = TestWorlds.Load(Save.ToJson(w));
            int n = (int)Math.Min(stepMinutes, totalMinutes - w.Minute);
            if (Body.IsAlive(w.Agent(P).Body)) Sim.Step(w, new Wait(P), n);
            else Sim.Advance(w, n);
        }
        return w;
    }

    [Fact]
    public void Gate_OneLongStep_ManyShortOnes_AndSaveLoad_GiveTheSameWorld()
    {
        string one = Save.ToJson(RunPlayer(3, 300, 300));
        Assert.Equal(one, Save.ToJson(RunPlayer(3, 300, 1)));
        Assert.Equal(one, Save.ToJson(RunPlayer(3, 300, 7, saveEverySteps: 5)));
    }

    /// Planted worlds, each with the same baseline player, run straight and in 97-minute chunks with a
    /// save and load after each: the planted hunt happens, and both runs end in the same world.
    static void AssertIndependentOfChunkingAndSaves(Func<World> planted, int minutes)
    {
        World Make()
        {
            var w = planted();
            w.Agent(P).Members[0] = BodyState.BaselineHuman(); // the same player in both
            return w;
        }
        var a = Make();
        var events = Sim.Advance(a, minutes);
        Assert.Contains(events, e => e is EncounterEnded); // the planted hunt, at least
        string straight = Save.ToJson(a);

        var b = Make();
        while (b.Minute < minutes)
        {
            Sim.Advance(b, (int)Math.Min(97, minutes - b.Minute));
            b = TestWorlds.Load(Save.ToJson(b));
        }
        Assert.Equal(straight, Save.ToJson(b));
    }

    /// The rule of Gate_ThreePopulatedDays_AreIndependentOfChunkingAndSaves, fast: a day of the planted
    /// pack and prey in a world with nobody else in it.
    [Fact]
    public void Gate_APlantedHuntsDay_IsIndependentOfChunkingAndSaves() =>
        AssertIndependentOfChunkingAndSaves(() =>
        {
            var w = ConservationWorlds.Seeded();
            PackAndPrey(w);
            return w;
        }, 1440);

    [Fact]
    [Trait("Category", TestCategories.Slow)]
    public void Gate_ThreePopulatedDays_AreIndependentOfChunkingAndSaves() =>
        AssertIndependentOfChunkingAndSaves(() => Planted(5), 3 * 1440);

    [Fact]
    public void HerdsAreNotTickedForMinutesAHeadlessFightAlreadyLived()
    {
        var w = TestWorlds.New(1);
        var tile = Quiet(w);
        var wolves = Animals.Spawn(w, Species.Wolf, tile, 3);
        var caribou = Animals.Spawn(w, Species.Caribou, tile, 2);
        var fight = Combat.Create(w, [new Fighter(wolves[0]), new Fighter(wolves[1])], [new Fighter(caribou[0])], tile, 5, Awareness.Engaged, Awareness.Unaware);
        var survivor = w.Agent(caribou[0]).Body;
        Bleeding.Add(survivor, 0.5);
        Combat.ResolveHeadless(w, fight, []);
        if (!Body.IsAlive(survivor) || fight.Rounds == 0) return;
        Assert.Equal(w.Minute + fight.Rounds, survivor.WoundsLivedThroughMinute);
        // The fight's rounds were its next minutes: living them again draws no more blood.
        double blood = survivor.BloodPct;
        Sim.Advance(w, fight.Rounds);
        Assert.Equal(blood, survivor.BloodPct);
        Sim.Advance(w, 1);
        Assert.True(survivor.BloodPct < blood, "and after them it bleeds again");
    }

    [Fact]
    public void APersonInAHeadlessFight_DoesNotBleedItsRoundsTwice()
    {
        var w = TestWorlds.New(1);
        var tile = Quiet(w);
        w.Agent(P).Tile = tile;
        var me = w.Agent(P).Body;
        Bleeding.Add(me, 0.5);
        var wolf = Agents.Spawn(w, Species.Wolf, tile);
        var fight = Combat.Create(w, [new Fighter(P)], [new Fighter(wolf)], tile, 20, Awareness.Engaged, Awareness.Engaged);
        fight.Units[0].InField = false; // as if the player had just fled: the rest is fought headless
        Combat.ResolveHeadless(w, fight, []);
        Assert.Equal(0, me.WoundsLivedThroughMinute); // never in the field for those rounds
    }

    // ---- gate: herds move, graze and wear trails ----

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void Gate_HerdsMoveGrazeAndWearTrails()
    {
        var w = TestWorlds.New(17);
        var events = Sim.Advance(w, 4 * 1440);
        var animalIds = AnimalsIn(w).Select(h => h.Id).ToHashSet();
        var moves = events.OfType<Moved>().Where(m => animalIds.Contains(m.Who)).ToList();
        output.WriteLine($"4 days: {moves.Count} animal moves by {moves.Select(m => m.Who).Distinct().Count()} animals, {w.Trails.Count} worn edges");
        Assert.True(moves.Select(m => m.Who).Distinct().Count() >= animalIds.Count / 2, "most animals never moved");
        var grazed = w.Tiles.Where(t => t.Value.Pools?.Values.OfType<ForageState>().Any(s => s.Grazed.Values.Any(g => g.Level > 0)) == true).ToList();
        Assert.NotEmpty(grazed);
        var camp = Map.Of(w).Camp;
        Assert.Contains(w.Trails.Keys, e => MapGen.Manhattan(e.A, camp) > Population.SafeZoneTiles && Tracks.TierOf(w, e.A, e.B) >= TrailTier.Trace);
        var species = AnimalsIn(w).Select(h => h.Species).ToHashSet();
        Assert.Contains(moves, m => Tracks.Read(w, m.To).Any(s => species.Contains(s.Maker)));
    }

    [Fact]
    public void GrazingThinsWhatThisDietEats_AndNotTheRest()
    {
        // The strip, all pasture, with no kin anywhere to draw them off it (FoodTests).
        var w = FoodTests.Pasture();
        var tile = new TileId(20, 1);
        var bison = Animals.Spawn(w, Species.Bison, tile, 1);
        var deer = Animals.Spawn(w, Species.Caribou, tile, 1);
        foreach (var a in bison.In(w).Concat(deer.In(w))) TestKit.SetHunger(a, 1.0);
        Sim.Advance(w, 30);
        var pool = new PoolId(tile, 0);
        Assert.True(Pools.GrazedLevel(w, pool, Resource.Tinder) > 0);   // bison: grass
        Assert.True(Pools.GrazedLevel(w, pool, Resource.Usnea) > 0);    // caribou: lichen
        Assert.Equal(0, Pools.GrazedLevel(w, pool, Resource.Berries));  // nobody here eats berries
    }

    // ---- old bugs fixed ----

    /// What the herd's animals hold in their calorie stores, and burn a minute.
    static double Held(World w, Animals herd) => herd.In(w).Sum(a => a.Body.CaloriesKcal);
    static double Burn(World w, Animals herd) => herd.In(w).Sum(a => Fauna.BurnKcalPerMinute(a.Body));

    [Fact]
    public void AHerdOnTheMove_StillGetsHungrier()
    {
        // old game: hunger stood still while a herd was walking (bug, fixed).
        var w = TestWorlds.New(1);
        var tile = Quiet(w);
        var herd = Animals.Spawn(w, Species.Caribou, tile, 3);
        var wolf = w.Agent(Animals.Spawn(w, Species.Wolf, tile, 1));
        foreach (var a in herd.In(w)) TestKit.SetFleeing(w, a, wolf);
        double before = Held(w, herd), burn = Burn(w, herd);
        Sim.Advance(w, 1);
        Assert.NotNull(w.Agent(herd).Crossing);
        Sim.Advance(w, 2);
        Assert.NotNull(w.Agent(herd).Crossing); // still on the way
        Assert.Equal(before - 3 * burn, Held(w, herd), 9);
    }

    /// A person that lost a fight is afraid and runs from what it fought, as an animal does; the player is afraid too, but its
    /// choices are its own: nothing sets it running.
    [Fact]
    public void AfterALostFight_APersonRunsFromItsFoe_ThePlayerIsNotMoved()
    {
        var w = TestWorlds.Bare(1);
        var me = w.Agent(P);
        var npc = w.Agent(Npc.Spawn(w, me.Tile));
        var wolf = w.Agent(Animals.Spawn(w, Species.Wolf, me.Tile, 1));
        Fauna.AfterEncounter(w, npc.Id, CombatResult.Defeat, [wolf]);
        Fauna.AfterEncounter(w, P, CombatResult.Defeat, [wolf]);
        Assert.True(Fauna.Fleeing(npc.Mind));
        Assert.Equal(wolf.Id, npc.Mind.FledFrom);
        Assert.False(Fauna.Fleeing(me.Mind));
        Assert.All([npc, me], a => Assert.Equal(Combat.FearAfter(CombatResult.Defeat), a.Mind.Fear));
    }

    /// Fear fades for every body, the player's too, at the one rate.
    [Fact]
    public void Fear_FadesForAPerson()
    {
        var w = TestWorlds.Bare(1);
        var me = w.Agent(P);
        me.Mind.Fear = 0.9;
        Sim.Advance(w, 10);
        Assert.Equal(0.9 - 10 * Fauna.FearDecayPerMinute, me.Mind.Fear, 9);
    }

    /// Whatever a fighter was at when the fight found it is over when it ends, by its activity's own ending.
    [Fact]
    public void AFightsEnd_EndsWhatEachFighterWasAt()
    {
        var (w, t) = Survival.Tests.CombatTests.Field();
        var wolf = Survival.Tests.CombatTests.Group(w, Species.Wolf, 1, t);
        var npc = Npc.Spawn(w, t);
        var enc = Combat.Create(w, [new Fighter(npc)], [new Fighter(wolf)], t, 25, Awareness.Engaged, Awareness.Engaged);
        Assert.Null(Sim.Start(w, new Wait(wolf), 30, [], out var waiting));
        w.Agent(wolf).Doing = waiting;
        Combat.ResolveHeadless(w, enc, []);
        Assert.Null(w.Agent(wolf).Doing);
    }

    [Fact]
    public void AFleeingPack_RunsOutOfReachTogether_ThenSettles()
    {
        // old game: a fleeing pack fled from the player's tile every minute until the map stopped it (bug, fixed).
        // Each wolf flees on its own mind, to the nearest tile out of the fight's reach, and stops there.
        var w = TestWorlds.New(1);
        var tile = Quiet(w);
        var pack = Animals.Spawn(w, Species.Wolf, tile, 4);
        var foe = w.Agent(P);
        foe.Tile = tile;
        foreach (var id in pack.Ids) Fauna.AfterEncounter(w, id, CombatResult.Fled, [foe]);
        Assert.True(Fauna.Fleeing(MindOf(w, pack)));
        var events = Sim.Advance(w, 120);
        Assert.All(pack.Ids, id => Assert.InRange(events.OfType<Moved>().Count(m => m.Who == id), 2, 3));
        Assert.Single(pack.In(w).Select(a => a.Tile).Distinct());
        Assert.Equal(2, MapGen.Manhattan(w.Agent(pack).Tile, tile));
        Assert.All(pack.In(w), a => Assert.False(Fauna.Fleeing(a.Mind)));
    }

    // ---- the populated valley ----

    /// A giant deer is not a gregarious species: a lone stag is ordinary, and so is a group of three (#292). Seed 17's
    /// land populated by 200 seeds' placing streams; a group is the megaloceros put on one tile one after another.
    [Fact]
    public void Megaloceros_StartOneToThreeStrong()
    {
        var sizes = new HashSet<int>();
        for (int seed = 1; seed <= 200; seed++)
        {
            var w = TestWorlds.Bare(17);
            w.Rngs["populate"] = Rng.ForSystem(seed, "populate");
            Population.Populate(w);
            var deer = w.Agents.Values.Where(a => a.Species == Species.Megaloceros).OrderBy(a => a.Id.Value).ToList();
            for (int i = 0; i < deer.Count;)
            {
                int size = 1;
                while (i + size < deer.Count && deer[i + size].Tile == deer[i].Tile) size++;
                sizes.Add(size);
                i += size;
            }
        }
        Assert.Equal([1, 2, 3], sizes.Order());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(17)]
    [InlineData(42)]
    public void TheValley_IsPopulatedLikeTheOldGame(int seed)
    {
        var w = World.New(seed);
        var m = Map.Of(w);
        // Every animal is its own agent, and the herds are where they were put together.
        Assert.All(AnimalsIn(w), a => Assert.Single(a.Members));
        var groups = DerivedHerds(w);
        var animals = groups.Select(g => g[0]).ToList();
        int Count(params Species[] s) => animals.Count(h => s.Contains(h.Species));
        output.WriteLine(string.Join(", ", groups.GroupBy(g => g[0].Species).Select(g => $"{g.Key} {g.Count()}x{string.Join("/", g.Select(h => h.Count))}")));
        Assert.InRange(Count(Species.Wolf), 1, 2);
        Assert.InRange(Count(Species.Caribou), 2, 3);
        Assert.InRange(Count(Species.Megaloceros) + Count(Species.Bison), 8, 15);
        Assert.InRange(Count(Species.SaberTooth), 1, 2);
        Assert.InRange(Count(Species.Hyena), 1, 2 + m.Width * m.Height); // the old 1-2 packs, plus cave clans
        Assert.InRange(animals.Count(h => h.Species is Species.Bear or Species.CaveBear && m.CaveAt(h.Tile) == Cave.None), 3, 5);
        var wolfDens = SitesOf(m, "wolf_den");
        foreach (var h in animals)
        {
            Assert.True(m.TerrainAt(h.Tile).IsPassable());
            // A predator dens where it was put; nothing else has a den.
            Assert.Equal(Fauna.IsPredator(h.Species) ? h.Tile : null, (h.Mind).Camp);
            if (m.CaveAt(h.Tile) != Cave.None || wolfDens.Contains(h.Tile)) continue;
            Assert.True(MapGen.Manhattan(h.Tile, m.Camp) > Population.SafeZoneTiles, $"{h.Species} starts {MapGen.Manhattan(h.Tile, m.Camp)} tiles from camp");
        }
        Assert.All(groups, g => Assert.InRange(g.Count, 1, 15));
        // Packs are put apart: one put off a den keeps clear of every other's.
        var packDens = animals.Where(h => h.Species == Species.Wolf).Select(h => h.Tile).ToList();
        Assert.Equal(packDens.Count, packDens.Distinct().Count());
        Assert.All(packDens.Where(d => !wolfDens.Contains(d)), d => Assert.All(packDens.Where(o => o != d),
            o => Assert.True(MapGen.Manhattan(d, o) > Population.SpacingTiles, $"packs denned at {d} and {o}")));
        Assert.Equal(Save.ToJson(World.New(seed)), Save.ToJson(w)); // same seed, same herds
    }

    static List<TileId> SitesOf(GeneratedMap m, string id) => [.. m.Sites.Where(s => s.Value.Id == id).Select(s => s.Key)];

    // ---- the player's hunt ----

    /// Old RunHunt took the sighting's DetectionModifier as every stalked animal's DetectionFactor:
    /// 0.45-0.9 for wounded, grazing or resting prey, 2.0-2.5 for alert prey (old HuntRunner.Run,
    /// HuntingSightings). One sighting of the behaviour's pool was picked at random.
    [Trait("Category", TestCategories.Slow)]
    [Theory]
    [InlineData("grazing", 0.7, 0.75, 0.65)]
    [InlineData("feeding", 0.7, 0.75, 0.65)]
    [InlineData("resting", 0.9, 0.85)]
    [InlineData("wounded", 0.5, 0.45)]
    [InlineData("fleeing", 2.0, 2.5, 2.2)]
    [InlineData("fearful", 2.0, 2.5, 2.2)]
    [InlineData("patrolling", 1.2, 1.3)]
    public void Hunt_StalkedAnimalsWatchAsTheOldSightingsDid(string doing, params double[] oldPool)
    {
        var seen = new HashSet<double>();
        for (int seed = 1; seed <= 24; seed++)
        {
            var w = World.New(seed);
            var tile = Quiet(w);
            w.Agent(P).Tile = tile;
            var herd = Animals.Spawn(w, doing == "patrolling" ? Species.Wolf : Species.Caribou, tile, 4);
            foreach (var a in herd.In(w))
            {
                // What it was doing is what it chose last, or its running; on the move it last chose to wait.
                a.Mind.Choice = doing switch
                {
                    "grazing" => TestKit.Grazing(a.Id, a.Tile),
                    "feeding" => TestKit.Feeding(a.Id, a.Tile),
                    "patrolling" => new Wait(a.Id),
                    _ => new Rest(a.Id),
                };
                if (doing == "fleeing") TestKit.SetFleeing(w, a, w.Agent(P));
                if (doing == "fearful") a.Mind.Fear = 0.8;
            }
            if (doing == "wounded") w.Agent(herd).Body.BloodPct = 0.9;
            var enc = Fauna.BeginHunt(w, P, herd);
            var animals = enc.Units.Where(u => herd.Ids.Contains(u.Agent)).ToList();
            Assert.NotEmpty(animals);
            Assert.All(animals, u => Assert.Equal(animals[0].DetectionFactor, u.DetectionFactor));
            Assert.Contains(animals[0].DetectionFactor, oldPool);
            Assert.Equal(1.0, Combat.UnitOf(enc, P).DetectionFactor);
            seen.Add(animals[0].DetectionFactor);
        }
        Assert.Equal(oldPool.Length, seen.Count); // every sighting of the pool turns up
    }

    [Trait("Category", TestCategories.Slow)]
    [Fact]
    // The naive stalk below (advance to throwing range on open plain) kills about one hunt in fifty, so
    // this walks seeds until one does: seed 3 did with shared streams, seed 43 once each agent rolled
    // on its own, seed 15 since resting prey watches as the old sightings did (re-pinned 2026-11-21).
    // The stalk's odds are a balance question, not this test's.
    public void ThePlayer_CanHuntAHerdMember_ButcherItAndEat()
    {
        // Kills are rare (#59; the first one comes at seed 80 today), so this looks
        // until one comes: a fixed handful of seeds broke whenever anything else shifted an agent id or a
        // tile. How rare is the combat balance's (Tools/Tune).
        for (int seed = 1; seed <= 200; seed++)
        {
            var w = World.New(seed);
            var tile = Quiet(w);
            w.Agent(P).Tile = tile;
            var pack = Items.Pack(w, P);
            var spear = Items.Make("wooden_spear");
            pack.Gear.Add(spear);
            pack.Gear.Add(Items.Make("flint_knife"));
            var herd = Animals.Spawn(w, Species.Caribou, tile, 4);
            Fauna.BeginHunt(w, P, herd, spear);
            CombatResult? result = null;
            for (int round = 0; round < 200 && result == null; round++)
            {
                var enc = Combat.EncounterOf(w, P)!;
                var me = Combat.UnitOf(enc, P);
                var acts = Combat.Actions(w, enc, me);
                var target = Combat.NearestEnemy(enc, me);
                // Advance to throwing range, throw, then close and strike.
                double gap = target == null ? 0 : me.Position.DistanceTo(target.Position);
                var act = acts.Contains(CombatAction.Attack) ? CombatAction.Attack
                    : gap <= 10 && acts.Contains(CombatAction.Throw) ? CombatAction.Throw
                    : acts.Contains(CombatAction.Advance) ? CombatAction.Advance : CombatAction.Wait;
                var r = Sim.Step(w, new Fight(P, act, target == null ? null : enc.Units.IndexOf(target)), 1);
                result = r.Events.OfType<EncounterEnded>().FirstOrDefault(f => f.Agent == P)?.Result;
            }
            output.WriteLine($"seed {seed}: {result}");
            // A kill is a carcass, even when the rest of the herd ran (AnimalFled).
            if (w.Tiles.GetValueOrDefault(tile)?.Carcasses is not [var carcass, ..]) continue;

            var butchered = Sim.Step(w, new Butcher(P, carcass.Id), 240);
            double meat = Items.Have(pack, Resource.RawMeat);
            Assert.True(meat > 1, $"butchering a caribou gave {meat:F2} kg of meat ({butchered.InterruptedReason})");
            var ate = Sim.Step(w, new Eat(P, Resource.RawMeat, 0.5), 10).Events.OfType<Ate>().Single();
            Assert.True(ate.Kcal > 0);
            output.WriteLine($"seed {seed}: killed, butchered {meat:F1} kg of meat, ate {ate.Kcal:F0} kcal");
            return;
        }
        Assert.Fail("two hundred stalks with a spear and never a kill");
    }

    /// A well-placed stalk of a resting caribou with a wooden spear can kill it: the odds are the combat
    /// balance's (Tools/Tune), this only holds that a careful hunt is not hopeless.
    [Fact]
    public void AWellPlacedStalk_CanKillACaribou()
    {
        var w = TestWorlds.New(17);
        var tile = Quiet(w);
        w.Agent(P).Tile = tile;
        for (int stalk = 1; stalk <= 1000; stalk++)
        {
            var player = w.Agent(P);
            player.Members[0] = BodyState.BaselineHuman(); // whole again for every stalk
            var pack = Items.Pack(w, P);
            pack.Gear.RemoveAll(g => g.Kind == "wooden_spear");
            var spear = Items.Make("wooden_spear");
            pack.Gear.Add(spear);
            var herd = Animals.Spawn(w, Species.Caribou, tile, 4);
            Fauna.BeginHunt(w, P, herd, spear);
            for (int round = 0; round < 200 && Combat.EncounterOf(w, P) is { } enc; round++)
            {
                var me = Combat.UnitOf(enc, P);
                var acts = Combat.Actions(w, enc, me);
                var target = Combat.NearestEnemy(enc, me);
                double gap = target == null ? 0 : me.Position.DistanceTo(target.Position);
                var act = acts.Contains(CombatAction.Attack) ? CombatAction.Attack
                    : gap <= 10 && acts.Contains(CombatAction.Throw) ? CombatAction.Throw
                    : acts.Contains(CombatAction.Advance) ? CombatAction.Advance : CombatAction.Wait;
                Sim.Step(w, new Fight(P, act, target == null ? null : enc.Units.IndexOf(target)), 1);
            }
            if (w.Tiles.GetValueOrDefault(tile)?.Carcasses is { Count: > 0 })
            {
                output.WriteLine($"a kill on stalk {stalk}");
                return;
            }
            foreach (var id in AnimalsIn(w).Select(h => h.Id).ToList()) Agents.Remove(w, id);
        }
        Assert.Fail("1,000 careful stalks killed no caribou");
    }

    /// Every agent rolls on its own streams: a pack pulling down caribou across the valley, bleeding
    /// and fighting, leaves the player's injuries and body as they were without it. (Shared streams
    /// let any herd's fight move the player's next injury.)
    [Fact]
    [Trait("Category", TestCategories.LongRun)] // two valleys stepped 75 hours each: 6.5 to 8.2 s on CI
    public void AFarFight_LeavesThePlayersRollsAlone()
    {
        (string Rolls, int Mine, int OthersInjuries) Run(bool farFight)
        {
            var w = TestWorlds.New(17);
            var m = Map.Of(w);
            if (farFight)
            {
                var far = Enumerable.Range(0, m.Width / 2).Select(dx => m.Width - 30 - dx).SelectMany(x => Enumerable.Range(10, m.Height - 20).Select(y => new TileId(x, y)))
                    .First(t => m.TerrainAt(t) == Terrain.Plain && m.CaveAt(t) == Cave.None && !m.OnPass(t));
                Animals.Spawn(w, Species.Caribou, far, 3);
                foreach (var wolf in Animals.Spawn(w, Species.Wolf, far, 5).In(w)) TestKit.SetHunger(wolf, 0.9);
            }
            // Seed 17: rock at (211,43), The Pass Proper east of it, so every step rolls for an injury, an eighth going east.
            w.Agent(P).Tile = new TileId(211, 43);
            var events = new List<WorldEvent>();
            for (int i = 0; i < 30 && Body.IsAlive(w.Agent(P).Body); i++)
            {
                events.AddRange(Sim.Step(w, new Travel(P, Direction.East), 60).Events);
                events.AddRange(Sim.Step(w, new Travel(P, Direction.West), 60).Events);
                events.AddRange(Sim.Step(w, new Wait(P), 30).Events);
            }
            var mine = events.OfType<Injured>().Where(e => e.Who == P).Select(e => $"{e.Minute} {e.Region} {e.Type} {e.Amount}");
            // The player's own streams, by exact name ("travel:0" and not "travel:10").
            var streams = w.Rngs.Where(kv => kv.Key == StreamName.Of(kv.Key.Value.Split(':')[0], P)).Select(kv => $"{kv.Key}={kv.Value.State}");
            string body = System.Text.Json.JsonSerializer.Serialize(w.Agent(P).Body);
            return (string.Join("\n", mine.Concat(streams)) + "\n" + body, mine.Count(), events.OfType<Injured>().Count(e => e.Who != P));
        }
        var alone = Run(false);
        var beside = Run(true);
        Assert.True(beside.OthersInjuries > 0, "the far pack never drew blood: nothing tested");
        Assert.True(alone.Mine > 0, "thirty steps onto the pass and never hurt: nothing tested");
        Assert.Equal(alone.Rolls, beside.Rolls);
    }

    // ---- saves ----

    [Fact]
    public void AWorkSessionUnderWay_RoundTripsThroughASave()
    {
        var w = TestWorlds.New(1);
        var animal = AnimalsIn(w).First();
        animal.Doing = new Doing { Work = new WorkSession { Activity = new Gather(animal.Id, 0, ForageFocus.Food), Minutes = 3 }, MinutesLeft = 7 };
        TestKit.Give(animal.Doing.Work!.Got, Resource.Berries, 0.2);
        string json = Save.ToJson(w);
        var back = TestWorlds.Load(json).Agent(animal.Id).Doing!;
        Assert.Equal(new Gather(animal.Id, 0, ForageFocus.Food), back.Activity);
        Assert.Equal(0.2, Items.Have(back.Work!.Got, Resource.Berries));
        Assert.Equal(json, Save.ToJson(TestWorlds.Load(json)));
    }

    [Fact]
    [Trait("Category", TestCategories.Slow)] // a long-run simulation: about 43 s in Release
    public void ThirtyPopulatedDays_StayCheap()
    {
        var w = TestWorlds.New(17);
        long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var events = Sim.Advance(w, 30 * 1440);
        clock.Stop();
        long allocatedMB = (GC.GetAllocatedBytesForCurrentThread() - allocatedBefore) / (1024 * 1024);
        int json = Save.ToJson(w).Length;
        output.WriteLine($"30 days, {AnimalsIn(w).Count()} animals: {clock.Elapsed.TotalSeconds:F1}s, {allocatedMB} MB allocated, {events.OfType<Moved>().Count()} moves, " +
                         $"{events.OfType<EncounterEnded>().Count()} fight sides, {events.OfType<Killed>().Count()} killed; save {json / 1024} KB");
        // Cost is budgeted in bytes allocated, not seconds: the sim is single-threaded, so this thread's
        // allocation is deterministic for a seed and blind to machine load, and it tracks the work done.
        // Re-baselined 2026-11-23 for one agent per animal (#81), Release: herds as agents 4,064 MB in 5.1 s,
        // individuals 4,332 MB in about 10 s (about 110 animals). The ticket's ceiling is 3x the herd baseline,
        // 12,192 MB; the cap below stays tighter. Wall clock flaked at 13-21 s under parallel suites (37 s in Debug
        // alone with individuals); the 120 s limit is only a backstop for a blow-up that does not allocate.
        // These budgets are tripwires, not design limits: 6000 MB is about three times what a populated month
        // allocated when it was set, and the 1 MB save was the phase 1 exit criterion. Crossing one calls for
        // Jack's judgement on whether the cost buys something the player sees (then re-baseline). An agent does
        // not redesign a feature to get back under one: it reports the measurement in its PR.
        // Re-baselined on purpose 2026-11-23 for thirst, water and rest on the planner (#82, whose criteria allow it with
        // the number stated), Release, seed 17: 9,423 MB in about 50 s (main 5,948 MB on the same probe), save 860 KB.
        // Animals now drink and sleep: route searches for water and dens, sensing, and predators up in their hours.
        // Under #81's 3x ceiling (12,192 MB); the cap leaves the usual margin over the measurement.
        // Lowered 2026-11-24 for the pooled route search (#133), Release, seed 17: 5,676 MB in about 25 s (main 8,106 MB
        // on the same probe), the same 39,161 moves.
        // Raised 2026-11-26 (#294) from 6,848 MB on main at ea68c11.
        // Raised 2026-11-30 by Jack (#415), past the old 12,192 MB ceiling: 21,871 MB, Release, seed 17, 80,398 moves. Grazers
        // and omnivores weigh their ground on the sensing tick while grazing (#404, kept on purpose for every species that
        // grazes), which doubled moves and cost from 11,289 MB. Raised only by Jack, to 20% over a fresh measurement.
        // Raised 2026-12-04 by Jack (#750): 26,379 MB, Release, seed 17 (25,863 MB before). Routes keep out of each actor's
        // whole threat reach, so searches widen round threats; interrupts for a threat on the way fell from 198 to 35.
        Assert.True(allocatedMB < 31_700, $"allocated {allocatedMB} MB");
        // The wall-clock backstop rose with the cap (#441, Jack): 52.6 s alone, 133 to 207 s on CI beside the other Slow tests.
        Assert.True(clock.Elapsed.TotalSeconds < 300, $"took {clock.Elapsed.TotalSeconds:F1}s");
        Assert.True(json < 1_000_000, $"save is {json} bytes");
        Assert.DoesNotContain("\"Layers\"", Save.ToJson(w)); // everyone read the ground; no tile stored any
    }

    // ---- wounds mend; the lame stay behind ----

    /// In forest, where a caribou's lichen grows: a lame animal with nothing to eat where it lies is never fed enough to mend.
    static Animals HerdWithALameMember(World w, int members)
    {
        var tile = Quiet(w, Terrain.Forest);
        var id = Animals.Spawn(w, Species.Caribou, tile, members);
        var lame = w.Agent(id).Body;
        foreach (var leg in lame.Regions.Where(r => r.Name.EndsWith("Leg")))
            foreach (var layer in leg.Layers) Body.SetCondition(lame, layer, 0);
        Assert.Equal(0, Body.Speed(lame)); // lame: Fauna.Mobile's line is any speed at all
        Assert.True(Body.IsAlive(lame));
        return id;
    }

    [Fact]
    public void ALameAnimal_StaysBehind_AndTheHerdMovesOn()
    {
        // Review P11: one member that could not walk held a herd of five still for ten days. Each animal
        // walks on its own legs now: the lame one stays, the rest go on together.
        var w = TestWorlds.New(17);
        var herd = HerdWithALameMember(w, 5);
        var tile = w.Agent(herd).Tile;
        // Thirsty, the herd sets out for water.
        foreach (var a in herd.In(w)) a.Body.HydrationMl = 0.3 * Body.MaxHydrationMlOf(a.Body);
        var events = new List<WorldEvent>();
        for (int i = 0; i < 1440 && !events.OfType<Moved>().Any(m => herd.Ids.Skip(1).Contains(m.Who)); i++) events.AddRange(Sim.Advance(w, 1));
        Assert.Contains(events.OfType<Moved>(), m => herd.Ids.Skip(1).Contains(m.Who));
        Assert.Equal(tile, w.Agent(herd[0]).Tile); // it could not follow
    }

    /// A threat sensed beside the way a thirsty caribou planned to water: its next plan keeps a tile off the threat, as its flight
    /// would, rather than walking up beside it, and it still gets to water.
    [Fact]
    public void AThreatBesideItsWay_ItsRouteKeepsOffIt()
    {
        var w = TestWorlds.New(17);
        var dry = Quiet(w, also: t => !Enumerable.Range(-4, 9).Any(dx => Enumerable.Range(-4, 9).Any(dy => Work.HasUnfrozenWater(w, new TileId(t.X + dx, t.Y + dy)))));
        var id = Animals.Spawn(w, Species.Caribou, dry, 1);
        var caribou = w.Agent(id[0]);
        var mind = caribou.Mind;
        caribou.Body.HydrationMl = 0.3 * Body.MaxHydrationMlOf(caribou.Body);
        for (int i = 0; i < 60 && !(mind.Plan is { Stat: Stat.Water } && mind.Route.Count >= 3); i++) Idle(w, 1);
        Assert.True(mind.Plan is { Stat: Stat.Water } && mind.Route.Count >= 3, $"no walk to water: {mind.Plan}");
        var route = mind.Route.ToList();
        var water = TestKit.PlanTarget(caribou);
        var start = caribou.Tile;
        var threat = MapGen.Neighbors(route[1]).First(t => !route.Contains(t) && t != water && MapGen.Manhattan(t, start) >= 3);
        for (int i = 0; i < 120 && TestKit.PlanTarget(caribou) != caribou.Tile; i++)
        {
            TestKit.SeeThreat(w, caribou, threat); // still there each time it looks
            Idle(w, 1);
            Assert.True(MapGen.Manhattan(caribou.Tile, threat) > 1, $"at {caribou.Tile}, beside the threat at {threat}, minute {w.Minute}");
        }
        Assert.Equal(caribou.Tile, TestKit.PlanTarget(caribou)); // and it still got to water
    }

    [Fact]
    public void AnimalWounds_MendAtTheOldRate()
    {
        // Old PreyBehavior: WoundSeverity fell 0.0002 a minute. Here the tissue and the blood do.
        var w = TestWorlds.New(1);
        var tile = Quiet(w);
        var id = Agents.Spawn(w, Species.Caribou, tile);
        var body = w.Agent(id).Members[0];
        Body.SetCondition(body, body.Regions[2].Muscle, 0.6);
        body.BloodPct = 0.8;
        double before = Combat.WoundLevel(body);
        Body.SetCondition(body, body.Regions[3].Bone, 0.99999);
        Sim.Advance(w, 500);
        Assert.Equal(before - 500 * Fauna.MendPctPerMinute, Combat.WoundLevel(body), 9);
        Assert.Equal(0.8 + 500 * Fauna.MendPctPerMinute, body.BloodPct, 9);
        Assert.Equal(1.0, body.Regions[3].Bone.Condition); // mended whole, and no further
    }

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void ALoneLameAnimal_MendsAndWalksAgain()
    {
        var w = TestWorlds.New(17);
        var lone = HerdWithALameMember(w, 1);
        var body = w.Agent(lone).Body;
        var events = Sim.Advance(w, 4 * 1440); // mended by day four; on this seed a wolf takes it on day five
        Assert.True(SpeciesTable.SpeedPct(Species.Caribou, body) > 0.9, $"speed {SpeciesTable.SpeedPct(Species.Caribou, body):F2} of a fresh one after four days");
        Assert.Contains(events.OfType<Moved>(), m => m.Who == lone);
    }

    // ---- every body lives every minute exactly once ----

    /// A tracer: an effect nothing in an ice-age world gives or takes, fading at a fixed rate on each
    /// minute a body's wounds live. How far it has faded counts those minutes.
    /// Lasts 60 minutes at Hyperthermia's fading: longer than any fight's rounds run ahead plus the window.
    const double TracerPct = 0.5;
    static void Trace(BodyState b) => Effects.Add(b, EffectKind.Hyperthermia, TracerPct);
    static int MinutesLived(BodyState b) => (int)Math.Round((TracerPct - Effects.Severity(b, EffectKind.Hyperthermia)) / (0.5 / 60));

    static void AssertEachLivedOnce(IEnumerable<BodyState> bodies, int minutes, string what)
    {
        foreach (var b in bodies.Where(Body.IsAlive)) Assert.True(MinutesLived(b) == minutes, $"{what}: a body lived {MinutesLived(b)} of {minutes} minutes");
    }

    [Fact]
    public void EveryBody_LivesEveryMinuteOnce_InThePlayersHunt()
    {
        // Review P9: a herd with one member in the player's fight was frozen, every member of it.
        var w = TestWorlds.New(1);
        var tile = Quiet(w);
        w.Agent(P).Tile = tile;
        var herd = Animals.Spawn(w, Species.Caribou, tile, 4);
        var enc = Combat.Create(w, [new Fighter(P)], [new Fighter(herd)], tile, 40, Awareness.Engaged, Awareness.Unaware);
        var bodies = herd.In(w).Select(a => a.Body).Append(w.Agent(P).Body).ToList();
        foreach (var b in bodies) Trace(b);
        double held = Held(w, herd), burn = Burn(w, herd);
        for (int i = 0; i < 10; i++) Sim.Step(w, new Fight(P, CombatAction.Wait), 1);
        Assert.Contains(enc, w.Encounters);
        AssertEachLivedOnce(bodies, 10, "player's hunt");
        // The herd lives on beside its animal's fight, every animal burning each minute once; the one in it
        // also pays for the steps it wandered.
        Assert.InRange(Held(w, herd), held - 10 * burn - 0.5, held - 10 * burn + 1e-6);
    }

    [Fact]
    public void AFledFighter_LivesOnItsOwnMind_WhileThePlayerFightsOn()
    {
        // Review P9: an NPC that fled the player's fight was frozen until it ended.
        var w = TestWorlds.New(17);
        var camp = Map.Of(w).Camp;
        var wolves = Agents.Spawn(w, Species.Wolf, camp);
        var enc = Combat.Create(w, [new Fighter(P)], [new Fighter(wolves, 0)], camp, 40, Awareness.Engaged, Awareness.Unaware);
        var npc = Survival.Npc.Spawn(w, camp);
        Combat.Join(w, enc, new Fighter(npc), 0); // it came to help
        Sim.Step(w, new Fight(P, CombatAction.Wait), 1);
        Combat.UnitOf(enc, npc).InField = false; // and ran off the grid
        var b = w.Agent(npc).Body;
        Trace(b);
        double kcal = b.CaloriesKcal;
        for (int i = 0; i < 10; i++) Sim.Step(w, new Fight(P, CombatAction.Wait), 1);
        Assert.Contains(enc, w.Encounters);
        Assert.True(b.CaloriesKcal < kcal, "the fled NPC never burned a calorie");
        AssertEachLivedOnce([b], 10, "fled NPC");
    }

    [Fact]
    public void AnNpcJoiningThePlayersFight_LivesItsJoiningMinuteOnce()
    {
        // Review P8b: the NPC lived its joining minute on the scheduler and again in the player's round.
        var w = TestWorlds.New(17);
        var camp = Map.Of(w).Camp;
        var wolves = Agents.Spawn(w, Species.Wolf, camp);
        var enc = Combat.Create(w, [new Fighter(P)], [new Fighter(wolves, 0)], camp, 40, Awareness.Engaged, Awareness.Unaware);
        var npc = Survival.Npc.Spawn(w, camp);
        Combat.Join(w, enc, new Fighter(npc), 0);
        var bodies = new[] { w.Agent(npc).Body, w.Agent(wolves).Body, w.Agent(P).Body };
        foreach (var b in bodies) Trace(b);
        for (int i = 0; i < 5; i++) Sim.Step(w, new Fight(P, CombatAction.Wait), 1);
        Assert.Contains(enc.Units, u => u.Agent == npc);
        AssertEachLivedOnce(bodies, 5, "NPC joining");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryBody_LivesEveryMinuteOnce_ThroughAPackHunt(bool playerSteps)
    {
        // Review 7: the headless rounds were the next minutes, so a fighter not yet scheduled this
        // minute (the pack that started it, higher ids) skipped one, by id order.
        int hunts = 0;
        for (int seed = 1; seed <= 4; seed++)
        {
            var w = TestWorlds.New(seed);
            var (wolves, caribou, _) = PackAndPrey(w);
            var bodies = wolves.In(w).Concat(caribou.In(w)).Select(a => a.Body).Append(w.Agent(P).Body).ToList();
            foreach (var b in bodies) Trace(b);
            var events = playerSteps ? Sim.Step(w, new Wait(P), 40).Events : Sim.Advance(w, 40);
            if (!events.OfType<EncounterEnded>().Any(f => wolves.Ids.Contains(f.Agent))) continue;
            hunts++;
            AssertEachLivedOnce(bodies, 40, $"seed {seed} pack hunt");
        }
        Assert.True(hunts >= 2, $"only {hunts} hunts");
    }

    [Fact]
    public void EveryBody_LivesEveryMinuteOnce_ThroughAnNpcsOwnFight()
    {
        int fights = 0;
        for (int seed = 1; seed <= 8; seed++)
        {
            var w = TestWorlds.New(seed);
            var tile = Quiet(w);
            var npc = Survival.Npc.Spawn(w, tile);
            var wolf = Agents.Spawn(w, Species.Wolf, tile);
            var bodies = new[] { w.Agent(npc).Body, w.Agent(wolf).Body, w.Agent(P).Body };
            foreach (var b in bodies) Trace(b);
            // The NPC takes the wolf on, as a mind choosing the Hunt activity would: its fight is fought out headless.
            var events = new List<WorldEvent>();
            Sim.Start(w, new Hunt(npc, wolf), 1, events, out var doing);
            w.Agent(npc).Doing = Sim.IsAlive(w.Agent(npc)) ? doing : null;
            events.AddRange(Sim.Advance(w, 30));
            if (!events.OfType<EncounterEnded>().Any(f => f.Agent == npc)) continue;
            fights++;
            // A headless fight lives its rounds ahead of the clock (Combat.RunRounds): those minutes are lived
            // already, and the clock skips them when it gets there.
            foreach (var b in bodies.Where(Body.IsAlive))
                AssertEachLivedOnce([b], 30 + (int)Math.Max(0, b.WoundsLivedThroughMinute - w.Minute), $"seed {seed} NPC fight");
        }
        Assert.True(fights >= 1, "the NPC never fought");
    }

    [Fact]
    public void Advance_LivesThePlayersMinutes_AsWaiting()
    {
        // Review P1: the world ran on and the player stood outside time.
        var w = TestWorlds.New(1);
        var b = w.Agent(P).Body;
        Trace(b);
        double kcal = b.CaloriesKcal, water = b.HydrationMl;
        Sim.Advance(w, 30);
        AssertEachLivedOnce([b], 30, "player");
        Assert.True(b.CaloriesKcal < kcal && b.HydrationMl < water);
    }

    // ---- review 2 ----

    /// A headless fight's rounds are minutes each body lives once: an animal mends in them as it
    /// bleeds in them (Fauna.Tick skips them after), so no lived minute goes unmended.
    [Fact]
    public void AHeadlessFightsRounds_MendAnimalsAsWellAsBleedThem()
    {
        var w = TestWorlds.New(1);
        var tile = Quiet(w);
        Sim.Advance(w, 1); // off minute zero, where the first round's minute is clamped
        var a = Agents.Spawn(w, Species.Caribou, tile);
        var b = Agents.Spawn(w, Species.Caribou, tile);
        var body = w.Agent(a).Body;
        body.BloodPct = 0.8;
        var fight = Combat.Create(w, [new Fighter(a)], [new Fighter(b)], tile, 40, Awareness.Unaware, Awareness.Unaware);
        var events = new List<WorldEvent>();
        Combat.ResolveHeadless(w, fight, events);
        Assert.DoesNotContain(events, e => e is Injured);
        long lived = body.WoundsLivedThroughMinute - (w.Minute - 1);
        Assert.True(lived > 0);
        Assert.Equal(0.8 + lived * Fauna.MendPctPerMinute, body.BloodPct, 9);
    }

    /// A starving pack with a carcass on its tile eats it rather than roaming off for prey (was: a foray ends when it scavenges).
    [Fact]
    public void AStarvingPack_EatsTheCarcassItStandsOn_RatherThanRoaming()
    {
        var w = TestWorlds.New(1);
        var tile = Quiet(w);
        foreach (var id in w.Agents.Values.Where(x => TestKit.IsAnimal(x)).Select(x => x.Id).ToList()) w.Agents.Remove(id);
        var wolves = Animals.Spawn(w, Species.Wolf, tile, 3);
        Combat.LeaveCarcass(w, tile, Species.Caribou, BodyState.Create(SpeciesTable.Of(Species.Caribou).Body, 100, 0.1, 0.4), new Cause(null, "a test"));
        foreach (var wolf in wolves.In(w)) TestKit.SetHunger(wolf, 0.95);
        double before = wolves.In(w).Sum(a => a.Body.CaloriesKcal);
        Sim.Advance(w, 30);
        Assert.All(wolves.In(w), wolf => Assert.Equal(tile, wolf.Tile));
        Assert.True(wolves.In(w).Sum(a => a.Body.CaloriesKcal) > before, "the pack never ate");
    }

    /// A hungry hyena gives a kill a pack holds up to it (HeldKill), so it never plans to that kill: it bounced off the
    /// wolves' tile and planned straight back, every eleven minutes for days (nightly #441, AnimalLongRun seed 42).
    /// It shadows the pack instead: it waits a tile off and never sets foot on the kill.
    [Fact]
    public void AHungryHyena_WaitsBesideAKillAPackHolds()
    {
        var w = TestWorlds.New(1);
        var tile = Quiet(w);
        foreach (var id in w.Agents.Values.Where(x => TestKit.IsAnimal(x)).Select(x => x.Id).ToList()) w.Agents.Remove(id);
        Animals.Spawn(w, Species.Wolf, tile, 3);
        Combat.LeaveCarcass(w, tile, Species.Caribou, BodyState.Create(SpeciesTable.Of(Species.Caribou).Body, 100, 0.1, 0.4), new Cause(null, "a test"));
        var hyena = w.Agent(Agents.Spawn(w, Species.Hyena, Map.Step(Map.Step(tile, Direction.East), Direction.East)));
        TestKit.SetHunger(hyena, 0.8);
        for (int minute = 0; minute < 180; minute++)
        {
            Sim.Advance(w, 1);
            Assert.NotEqual(tile, TestKit.PlanTarget(hyena));
            Assert.NotEqual(tile, hyena.Tile);
        }
        Assert.Equal(1, MapGen.Manhattan(hyena.Tile, tile));
    }

}

/// Months of the populated valley: nothing in it gets stuck, and every pack hunts (#96). Each seed is
/// its own class, so they run side by side; three seeds, because any change to behaviour reshuffles a
/// whole run, and a bug one valley happens to miss another finds.
public static class AnimalLongRun
{
    /// Review 3: a herd that chased meat off its land stood behind a mountain for forty days. No animal
    /// that can walk spends more than two days wanting to move (fleeing, or with a way planned) without
    /// getting more than a tile from where it last made progress, read every minute (NetProgress):
    /// resting and feeding, a pack may lie up at a big kill for a fortnight. Every pack that lives hunts.
    const int Days = 60, MaxDaysStuck = 2, RadiusTiles = 1;

    internal static void Run(int seed, ITestOutputHelper output)
    {
        var w = TestWorlds.New(seed);
        var progress = new NetProgress(RadiusTiles);
        var hunts = new Dictionary<AgentId, int>();
        // A pack is the wolves that started together on their den, named by its first.
        var packOf = w.Agents.Values.Where(a => a.Species == Species.Wolf).GroupBy(a => a.Tile)
            .SelectMany(g => g.Select(a => (a.Id, Pack: g.First().Id))).ToDictionary(x => x.Id, x => x.Pack);
        var packs = packOf.Values.Distinct().ToList();
        for (int minute = 0; minute < Days * 1440; minute++)
        {
            foreach (var f in Sim.Advance(w, 1).OfType<EncounterEnded>().Where(f => packOf.ContainsKey(f.Agent))) hunts[packOf[f.Agent]] = hunts.GetValueOrDefault(packOf[f.Agent]) + 1;
            progress.Sample(w);
        }
        var (worstMinutes, who) = progress.Worst;
        output.WriteLine($"seed {seed}: longest wanting to move within {RadiusTiles} tile {worstMinutes / 1440.0:F2} days ({who}); by why "
            + string.Join(", ", progress.WorstByWhy.Select(kv => $"{kv.Key} {kv.Value / 1440.0:F2}"))
            + $"; hunts {string.Join(", ", packs.Select(p => $"{p} {hunts.GetValueOrDefault(p)}"))}");
        Assert.True(worstMinutes <= MaxDaysStuck * 1440, $"seed {seed}: {who} wanted to move but got no further than {RadiusTiles} tile in {worstMinutes / 1440.0:F2} days");
        Assert.All(packs.Where(p => packOf.Any(x => x.Value == p && w.Agents.ContainsKey(x.Key))),
            p => Assert.True(hunts.GetValueOrDefault(p) > 0, $"seed {seed}: pack {p} lived {Days} days and never hunted"));
    }
}

[Trait("Category", TestCategories.Slow)]
public class AnimalLongRunSeed5Tests(ITestOutputHelper output)
{
    [Fact] public void SixtyDays_NothingStuck_AndPacksHunt() => AnimalLongRun.Run(5, output);
}

[Trait("Category", TestCategories.Slow)]
public class AnimalLongRunSeed17Tests(ITestOutputHelper output)
{
    [Fact] public void SixtyDays_NothingStuck_AndPacksHunt() => AnimalLongRun.Run(17, output);
}

[Trait("Category", TestCategories.Slow)]
public class AnimalLongRunSeed42Tests(ITestOutputHelper output)
{
    [Fact] public void SixtyDays_NothingStuck_AndPacksHunt() => AnimalLongRun.Run(42, output);
}

/// Den-anchored herds (old HerdPopulator's Wolf Den, Bear Cave and Bone Hollow).
public class DenTests
{
    static IEnumerable<Agent> AnimalsIn(World w, Species s) => w.Agents.Values.Where(a => TestKit.IsAnimal(a) && a.Species == s);
    static List<TileId> Sites(World w, string id) => [.. Map.Of(w).Sites.Where(s => s.Value.Id == id).Select(s => s.Key)];

    [Theory]
    [InlineData(17)] // a Wolf Den at (42,53), as the old generator put it
    [InlineData(30)] // three dens
    [InlineData(19)] // a den nine tiles from camp
    public void EveryWolfDen_HasAPackLivingOnIt(int seed)
    {
        var w = TestWorlds.New(seed);
        var dens = Sites(w, "wolf_den");
        Assert.NotEmpty(dens);
        foreach (var den in dens)
        {
            // A pack: three to eight wolves on the den, each knowing all the others.
            var pack = AnimalsIn(w, Species.Wolf).Where(a => (a.Mind).Camp == den).ToList();
            Assert.InRange(pack.Count, 3, 8);
            Assert.All(pack, wolf => Assert.Equal(den, wolf.Tile));
            Assert.All(pack, wolf => Assert.Equal(pack.Count, Combat.Side(w, wolf).Count));
        }
    }

    [Fact]
    public void TheBearCave_HasItsBear()
    {
        var w = TestWorlds.New(53); // the first seed whose valley has a Bear Cave (elite: far east only)
        var cave = Assert.Single(Sites(w, "bear_cave"));
        var bear = Assert.Single(w.Agents.Values, a => TestKit.IsAnimal(a) && a.Mind.Camp == cave);
        Assert.Contains(bear.Species, new[] { Species.Bear, Species.CaveBear });
        Assert.Single(bear.Members);
    }

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void BoneHollow_HasTheMammoths_AndAKilledHerdStaysDead()
    {
        var w = TestWorlds.New(91237);
        var hollow = Sites(w, "bone_hollow")[0];
        var herd = AnimalsIn(w, Species.Mammoth).ToList();
        Assert.All(herd, m => Assert.Equal(hollow, m.Tile));
        Assert.InRange(herd.Count, 8, 12);

        // Hunted out: every one dies of its wounds and leaves the world the way the dead do (Fauna.Tick),
        // and days on nothing has come back to the hollow.
        foreach (var m in herd) TestKit.BleedTo(m.Body);
        Sim.Advance(w, 60);
        Assert.All(herd, m => Assert.False(w.Agents.ContainsKey(m.Id)));
        Sim.Advance(w, 3 * 1440);
        Assert.DoesNotContain(w.Agents.Values, a => a.Species == Species.Mammoth);
        Assert.Empty(AnimalsIn(TestWorlds.New(1), Species.Mammoth)); // and a valley with no Bone Hollow has none at all
    }

    /// old game: den land was any open tile in a square round the den bar the far side, grown by
    /// adjacency alone, so a pack could hold pass stages and land across a ravine or cliff it could
    /// never walk to (bug, fixed). Every animal starts off the whole pass corridor (the rock between the
    /// stages too, which once held herds penned in 3-tile pockets) with ground it can walk to around it.
    [Theory]
    [InlineData(24)] // a wolf den under the mountains: its land took three pass stages
    [InlineData(67)] // land beyond a blocking edge
    [InlineData(80)]
    [InlineData(63)] // six bison penned between two stages
    [InlineData(1)] // megaloceros between stages
    public void EveryAnimal_StartsOffThePass_WithGroundToWalk(int seed)
    {
        var w = TestWorlds.New(seed);
        var m = Map.Of(w);
        // The corridor read off the terrain alone: from the exit back to the Pass Approach, every tile
        // reached through a passage one tile wide. (West of the approach is the valley's own.)
        int Open(TileId t) => MapGen.Neighbors(t).Count(n => m.InBounds(n) && m.TerrainAt(n).IsPassable());
        int approachX = m.PassStageIndex.Single(s => s.Value == 0).Key.X;
        var corridor = new HashSet<TileId> { m.Exit };
        var walk = new Queue<TileId>(corridor);
        while (walk.Count > 0)
            foreach (var n in MapGen.Neighbors(walk.Dequeue()))
                if (m.InBounds(n) && n.X >= approachX && m.TerrainAt(n).IsPassable() && Open(n) <= 2 && corridor.Add(n)) walk.Enqueue(n);
        Assert.True(corridor.Count >= 12, $"corridor of only {corridor.Count} tiles");
        Assert.All(corridor, t => Assert.True(m.OnPass(t), $"{t} is in the corridor but not on the map's pass"));
        foreach (var h in w.Agents.Values.Where(a => TestKit.IsAnimal(a)))
        {
            Assert.Null(m.StageAt(h.Tile));
            Assert.False(m.OnPass(h.Tile), $"{h.Species} {h.Id} starts on the pass at {h.Tile}");
            Assert.DoesNotContain(h.Tile, corridor);
            // Not penned in: at least two more tiles it walks to from where it starts.
            var reached = new HashSet<TileId> { h.Tile };
            var queue = new Queue<TileId>(reached);
            while (queue.Count > 0 && reached.Count < 3)
            {
                var t = queue.Dequeue();
                foreach (var n in MapGen.Neighbors(t))
                    if (m.InBounds(n) && m.TerrainAt(n).IsPassable() && Map.Blocked(m, t, n) == null && reached.Add(n)) queue.Enqueue(n);
            }
            Assert.True(reached.Count >= 3, $"{h.Species} {h.Id} at {h.Tile} is penned in");
        }
    }
}
