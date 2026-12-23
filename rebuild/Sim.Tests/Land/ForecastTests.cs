using CsCheck;
using Survival.Tests.Verification;
using static Survival.Tests.Verification.ConservationWorlds;

namespace Survival.Tests;

/// The forecasts the NPC planner reads: each moves the right way with what it reads,
/// and agrees with what its own system then does.
public class ForecastTests
{
    static readonly StockPool Bush = new("bush", "Pick berries", StockKind.Harvest, 5, [new StockItem(Resource.Berries, 10_000, 0.01, 168)], RevealAtHours: 0);

    static World At(params PoolDef[] pools)
    {
        var w = Bare(-5);
        TestKit.ClearResources(Items.Pack(w, P)); // the starting pack's tinder and kindling would answer for what a test gives
        if (pools.Length > 0) w.PoolCache = new() { [Camp(w)] = pools };
        return w;
    }

    static Agent Me(World w) => w.Agent(P);

    /// The world minute of this time of day on the first day.
    static long Clock(int minuteOfDay) => ((minuteOfDay - Weather.MinuteOfDay(0)) % 1440 + 1440) % 1440;

    static void Give(World w, params (Resource Resource, double Kg)[] kgs)
    {
        foreach (var (r, kg) in kgs) TestKit.Give(Items.Pack(w, P), r, kg);
    }

    static FireId PitWith(World w, Resource fuel, double burningKg)
    {
        var id = new FireId(w.NextFireId++);
        w.Fires[id] = new FireState { Tile = Camp(w), BurningKg = { [fuel] = burningKg } };
        return id;
    }

    static StartFire Strike(double tinderKg, double kindlingKg) => new(P, ToolType.FireStriker, Resource.BirchBark, tinderKg, kindlingKg);

    static World WithStriker()
    {
        var w = At();
        Items.Pack(w, P).Gear.Add(Items.Make("fire_striker"));
        return w;
    }

    // ---- Fire: warmth ----

    static Inventory Fuel(params (Resource Resource, double Kg)[] kgs)
    {
        var inv = new Inventory();
        foreach (var (r, kg) in kgs) TestKit.Give(inv, r, kg);
        return inv;
    }

    static double FireHours(FireState? pit, Inventory fuel, ToolType? starter) =>
        Fire.Forecast(new FireAsk(pit, PitType.Open, fuel, starter, 0, WindLevel: 0)).Hours;

    [Fact]
    public void WoodWithNoWayToLightIt_IsNoWarmth()
    {
        var oak = Fuel((Resource.OakBranch, 8));
        var oakAndTinder = Fuel((Resource.OakBranch, 8), (Resource.BirchBark, 0.05));
        var oakTinderKindling = Fuel((Resource.OakBranch, 8), (Resource.BirchBark, 0.05), (Resource.Stick, 1));
        Assert.Equal(0, FireHours(null, oak, ToolType.FireStriker));
        Assert.Equal(0, FireHours(null, oakTinderKindling, starter: null));
        double tinderOnly = FireHours(null, oakAndTinder, ToolType.FireStriker);
        double withKindling = FireHours(null, oakTinderKindling, ToolType.FireStriker);
        Assert.True(tinderOnly > 0);
        Assert.True(withKindling > tinderOnly + Fire.FuelHours(Resource.Stick, 1)); // the kindling brings the oak in
        Assert.Equal(Priority.Need, Priorities.WarmthPriority(98.6, false, FireHours(null, oak, ToolType.FireStriker), tonightHours: 12, lightLeftMinutes: 0, gatheringMinutes: 0));
        Assert.Equal(Priority.None, Priorities.WarmthPriority(98.6, false, Fire.FuelHours(Resource.OakBranch, 8) * 3, tonightHours: 2, lightLeftMinutes: 0, gatheringMinutes: 0)); // raw hours would read warm
    }

    [Fact]
    public void ABurningPit_TakesTheWoodItIsHotEnoughFor()
    {
        var w = At();
        var pit = w.Fires[PitWith(w, Resource.BirchBranch, 3)];
        var oak = Fuel((Resource.OakBranch, 4));
        Assert.True(FireHours(pit, oak, starter: null) > (Fire.MinutesItWillBurn(pit, windLevel: 0) / 60.0));
        var embersOnly = new FireState { Tile = Camp(w) };
        Assert.Equal(0, FireHours(embersOnly, oak, starter: null));
    }

    /// The fire forecast's hours are the minutes a fire struck and fed its Next each minute then burns.
    [Fact]
    public void TheFireForecast_AgreesWithTheFireStruckAndFed()
    {
        var ask = new FireAsk(null, PitType.Open, Fuel((Resource.BirchBark, 0.1), (Resource.Stick, 4.7), (Resource.OakBranch, 8)), ToolType.FireStriker, 8, WindLevel: 0);
        var forecast = Fire.Forecast(ask);
        Assert.Equal((int)Math.Round(forecast.Hours * 60), FireForecastTests.Stepped(ask, forecast));
        var burning = new FireState { Tile = default, BurningKg = { [Resource.PineBranch] = 2 } };
        var fed = new FireAsk(burning, PitType.Open, Fuel((Resource.Stick, 2), (Resource.Bone, 3)), null, 8, WindLevel: 0);
        var fedForecast = Fire.Forecast(fed);
        Assert.Equal((int)Math.Round(fedForecast.Hours * 60), FireForecastTests.Stepped(fed with { Pit = Clone(burning) }, fedForecast));
    }

    static FireState Clone(FireState f) => new() { Tile = f.Tile, Pit = f.Pit, BurningKg = new(f.BurningKg), UnburnedKg = new(f.UnburnedKg) };

    /// A piece of tinder goes into the pit whole, so a strike is held to the pit's room as a top-up is.
    [Fact]
    public void AStrike_NeverPutsMoreTinderInThePit_ThanItHasRoomFor()
    {
        var w = WithStriker();
        double max = Fire.MaxFuelKg(PitType.Open);
        var id = new FireId(w.NextFireId++);
        var pit = w.Fires[id] = new FireState { Tile = Camp(w), UnburnedKg = { [Resource.BirchBranch] = max - 0.2 } };
        for (int i = 0; i < 20; i++) Items.AddPiece(Items.Pack(w, P), Resource.Chaga, 0.15);
        // Two pieces are asked for and only one fits: the strike spends one.
        var strike = new StartFire(P, ToolType.FireStriker, Resource.Chaga, 0.3, 0);
        Assert.Null(Sim.Refusal(w, strike));
        StopReason? missed = Fire.DidNotCatch;
        for (int i = 0; i < 10 && missed != null; i++)
        {
            int had = Items.Count(Items.Pack(w, P), Resource.Chaga);
            missed = Fire.Act(w, strike, []);
            Assert.Equal(had - 1, Items.Count(Items.Pack(w, P), Resource.Chaga));
        }
        Assert.Null(missed);
        Assert.True(Fire.TotalKg(pit) <= max + 1e-9, $"the pit holds {Fire.TotalKg(pit)} kg of {max}");
        // With room for less than the lightest piece, the strike is refused before any tinder is spent.
        var full = w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = new TileId(Camp(w).X + 1, Camp(w).Y), UnburnedKg = { [Resource.BirchBranch] = max - 0.05 } };
        Me(w).Tile = full.Tile;
        var refused = Sim.Refusal(w, strike);
        Assert.StartsWith("the fire has no room for a whole ", refused?.Reason);
        var room = Assert.IsType<MissingState>(refused!.Missing);
        Assert.Equal((Lack.FireRoomKg, 0.15), (room.Lack, room.Need));
    }

    // ---- Fire: a piece goes on whole ----

    [Fact]
    public void AddFuel_RefusesAPieceItHasNoRoomFor_WithTheRoomItNeeds()
    {
        var w = At();
        Give(w, (Resource.BirchBranch, 5), (Resource.Stick, 0.1), (Resource.Peat, 1));
        var pit = w.Fires[PitWith(w, Resource.BirchBranch, Fire.MaxFuelKg(PitType.Open) - 0.15)];
        // A log goes on whole or not at all: a nearly full fire refuses it, naming the room a log needs.
        var refused = Sim.Refusal(w, new AddFuel(P, Resource.BirchBranch, 1));
        Assert.Equal("the fire has no room for a whole birch branch", refused?.Reason);
        var room = Assert.IsType<MissingState>(refused!.Missing);
        Assert.Equal((Lack.FireRoomKg, Items.LightestKg(Items.Pack(w, P), Resource.BirchBranch)), (room.Lack, room.Need));
        Assert.Equal(0.15, room.Have!.Value, 6);
        Assert.Equal("the fire has no room for a whole turf of peat", Sim.Refusal(w, new AddFuel(P, Resource.Peat, 1))?.Reason);
        Assert.Null(Sim.Refusal(w, new AddFuel(P, Resource.Stick, 0.1))); // a small stick that fits
        Assert.Equal(Fire.MaxFuelKg(PitType.Open) - 0.15, Fire.TotalKg(pit), 9);
    }

    // ---- Work: darkness ----

    /// The forecast minute is the minute light-needing work stops for the dark: by the clock, a pit burning
    /// out or a torch guttering, whichever comes last.
    [Fact]
    public void TheDarknessForecast_AgreesWithWhenWorkStopsForTheDark()
    {
        Gen.Select(Gen.Int[13 * 60, 28 * 60], Gen.Double[0, 4], Gen.Int[0, 60]).Check(c =>
        {
            var (startMinute, pitKg, torchMinutes) = c;
            var w = At(Bush);
            w.Minute = Clock(startMinute % 1440);
            if (pitKg > 0.05) PitWith(w, Resource.Stick, pitKg);
            if (torchMinutes > 0)
                w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = Camp(w), CarriedBy = P, TorchMinutesLeft = torchMinutes };
            int forecast = Work.MinutesUntilTooDark(w, Me(w));
            if (forecast > 8 * 60) return; // a day's work: the body, not the light, ends it
            var gather = new Gather(P, 0);
            if (forecast == 0)
            {
                Assert.Equal(Work.Dark, Sim.Refusal(w, gather));
                return;
            }
            var r = Sim.Step(w, gather, forecast + 60);
            Assert.Equal((Work.TooDark, forecast), (r.Reason, r.MinutesElapsed));
        }, iter: 40);
    }

    /// The same by the light of a pit some tiles off, whose light falls short before its flame is out, or grows as it catches.
    [Fact]
    public void TheDarknessForecast_ByANeighbouringFire_IsTheMinuteItsLightFallsShort()
    {
        Gen.Select(Gen.Int[1, 4], Gen.Double[0.2, 6], Gen.Bool).Check(c =>
        {
            var (tiles, kg, asked) = c;
            var w = NoticingTests.Plain();
            w.Minute = 15 * 60;
            var me = NoticingTests.Person(w, NoticingTests.East(tiles));
            var pit = w.Fires[PitWith(w, Resource.Stick, kg)];
            pit.Tile = NoticingTests.Centre;
            int forecast = Work.MinutesUntilTooDark(w, me);
            for (int minute = 0; minute < forecast; minute++)
            {
                Assert.False(Work.TooDarkToWork(w, me), $"dark at minute {minute} of {forecast}");
                if (asked) Assert.Equal(forecast - minute, Work.MinutesUntilTooDark(w, me));
                Fire.Tick(pit, default, w.Minute++, [], windLevel: 0);
            }
            Assert.True(Work.TooDarkToWork(w, me), $"still lit at minute {forecast}");
        }, iter: 60);
    }

    // ---- Pools and Work: expected yield ----

    static ForagePool Forage(double density) => new("forage", density, Pools.MixedForest);

    static double Total(IReadOnlyDictionary<Resource, double> kg) => kg.Values.Sum();

    [Fact]
    public void PickedOverGround_ForecastsLessThanFresh()
    {
        var w = At(Forage(1.0));
        var id = new PoolId(Camp(w), 0);
        double fresh = Total(Pools.ExpectedForage(w, id, 60));
        var rng = Rng.ForSystem(1, "picking over");
        for (int m = 0; m < 4 * 60; m++) Pools.Forage(w, id, 1 / 60.0, rng);
        double picked = Total(Pools.ExpectedForage(w, id, 60));
        Assert.True(picked < fresh * 0.9, $"picked over {picked:0.###} kg against fresh {fresh:0.###}");
        Assert.True(Total(Pools.ExpectedForage(w, id, 120)) < 2 * picked); // and it goes on thinning
        Assert.Equal(fresh, Total(Pools.ExpectedForage(w, id, 60, rememberedDensity: 1.0)), 9); // remembered as it was
    }

    /// Over many searches, what Forage finds averages to the forecast, on fresh ground and picked-over.
    [Fact]
    public void TheForageForecast_AgreesWithWhatSearchingFinds()
    {
        Gen.Select(Gen.Double[0.1, 1.5], Gen.Int[0, 300], Gen.Int[30, 180]).Check(c =>
        {
            var (density, pickedMinutes, searchMinutes) = c;
            double forecast = 0, found = 0;
            const int runs = 200;
            var w = At([.. Enumerable.Repeat(Forage(density), runs)]); // a pool a run: one world, untouched ground each time
            for (int run = 0; run < runs; run++)
            {
                var id = new PoolId(Camp(w), run);
                var rng = Rng.ForSystem(run, $"forage {density} {pickedMinutes} {searchMinutes}");
                for (int m = 0; m < pickedMinutes; m++) Pools.Forage(w, id, 1 / 60.0, rng);
                forecast += Total(Pools.ExpectedForage(w, id, searchMinutes));
                for (int m = 0; m < searchMinutes; m++) found += Pools.Forage(w, id, 1 / 60.0, rng).Sum(x => x.Kg);
            }
            Assert.InRange(found, forecast * 0.85, forecast * 1.15);
        }, iter: 8);
    }

    /// A focus turns up 1.5 times its category in a first hour on fresh forest, the rule the same for all four. Within
    /// 5%: the extra finds thin the ground within the hour, so a fuel focus reads about 1.44x.
    [Theory]
    [InlineData(ForageFocus.Fuel), InlineData(ForageFocus.Food), InlineData(ForageFocus.Medicine), InlineData(ForageFocus.Materials)]
    public void AFocusedFirstHour_ForecastsHalfAgainItsCategory(ForageFocus focus)
    {
        var w = At(Forage(1.0));
        var id = new PoolId(Camp(w), 0);
        var general = Work.ExpectedGatherAt(w, Me(w), id, ForageFocus.General, 60, 0, null);
        var focused = Work.ExpectedGatherAt(w, Me(w), id, focus, 60, 0, null);
        var inFocus = general.Keys.Where(r => Work.InFocus(r, focus)).ToList();
        Assert.NotEmpty(inFocus);
        foreach (var r in inFocus)
            Assert.InRange(focused[r] / general[r], Work.InFocusFindsFactor * 0.95, Work.InFocusFindsFactor * 1.05);
    }

    /// On any ground, under any focus, for any search length, the forecast and the mean of searches agree on what is
    /// brought in of the focus's category and of the rest. Each case
    /// searches the same hours in all, and a side is judged only on enough finds that 20% is about four spreads.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void TheGatherForecast_AgreesWithSearching_InFocusAndOff()
    {
        const int SearchMinutes = 480 * 60, JudgedFinds = 400;
        var grounds = Report.HaulGrounds();
        Gen.Select(Gen.Int[0, grounds.Count - 1], Gen.Enum<ForageFocus>(), Gen.Int[20, 90]).Check(c =>
        {
            var (ground, focus, minutes) = c;
            var pool = grounds[ground].Pool;
            double[] forecast = new double[2], gathered = new double[2], finds = new double[2]; // [0] in focus, [1] off it
            var midKg = pool.Items.GroupBy(i => i.Resource).ToDictionary(g => g.Key, g => g.Average(i => (i.MinKg + i.MaxKg) / 2));
            int Side(Resource r) => focus == ForageFocus.General || Work.InFocus(r, focus) ? 0 : 1;
            for (int run = 0; run < SearchMinutes / minutes; run++) // the same hours searched whatever the length, so sparse ground is judged on enough finds
            {
                var w = At(new ForagePool("forage", 1.0, pool.Items));
                w.Minute = Clock(9 * 60 + run * 3);
                foreach (var stream in new[] { "work", "focus", "yield" })
                    w.Rngs[StreamName.Of(stream, P)] = Rng.ForSystem(run, $"{stream} {ground} {focus} {minutes}"); // each run its own rolls
                var g = new Gather(P, 0, focus);
                foreach (var (r, kg) in Work.ExpectedGather(w, Me(w), g, minutes)) { forecast[Side(r)] += kg; finds[Side(r)] += kg / midKg[r]; }
                var before = Items.KgByResource(Items.Pack(w, P));
                Sim.Step(w, g, minutes);
                foreach (var (r, kg) in Items.KgByResource(Items.Pack(w, P))) gathered[Side(r)] += kg - before.GetValueOrDefault(r);
                if (w.Tiles.GetValueOrDefault(Camp(w))?.Pile is { } pile)
                    foreach (var (r, kg) in Items.KgByResource(pile)) gathered[Side(r)] += kg;
            }
            for (int side = 0; side < 2; side++)
                if (finds[side] >= JudgedFinds)
                    Assert.True(gathered[side] >= forecast[side] * 0.8 && gathered[side] <= forecast[side] * 1.2,
                        $"{grounds[ground].Ground} {focus} {minutes} min, {(side == 0 ? "in focus" : "off it")}: {gathered[side]:0.00} kg gathered, {forecast[side]:0.00} forecast");
        }, iter: 6);
    }

    /// On marsh, where ptarmigan and hare both feed, from before dawn into the morning: the kinds' hours change under the hunt.
    [Fact]
    public void TheHuntForecast_AgreesWithWhatHuntingSmallGameTakes()
    {
        var w = Bare(-5);
        var m = Map.Of(w);
        var marsh = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .First(t => m.SiteAt(t) == null && m.CaveAt(t) == Cave.None && m.TerrainAt(t) == Terrain.Marsh);
        Me(w).Tile = marsh;
        var pack = Items.Pack(w, P);
        pack.Gear.Clear();
        TestKit.ClearResources(pack);
        pack.Gear.Add(Items.Make("wooden_spear"));
        double forecast = 0, taken = 0;
        for (int run = 0; run < 100; run++)
        {
            w.Minute = Clock(4 * 60 + run * 3) + run * 1440L;
            TestKit.TopUp(Me(w).Body);
            w.Tiles.GetValueOrDefault(marsh)?.SmallGame = null;
            forecast += SmallGame.HuntForecast(w, Me(w), 120).Kcal;
            taken += Sim.Step(w, new HuntSmallGame(P), 120).Events.OfType<SmallGameTaken>().Sum(e => Carcasses.MeatKcalOf(e.Species));
        }
        Assert.InRange(taken, forecast * 0.8, forecast * 1.2);
    }

    /// A hunt forecast from a tile away says what the same forecast says standing there, in daylight and in the dark.
    [Fact]
    public void TheHuntForecastAway_AgreesWithTheForecastThere()
    {
        var w = Bare(-5);
        var m = Map.Of(w);
        var marsh = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .First(t => m.SiteAt(t) == null && m.CaveAt(t) == Cave.None && m.TerrainAt(t) == Terrain.Marsh);
        var pack = Items.Pack(w, P);
        pack.Gear.Clear();
        TestKit.ClearResources(pack);
        pack.Gear.Add(Items.Make("wooden_spear"));
        foreach (int minuteOfDay in new[] { 5 * 60, 9 * 60, 13 * 60, 23 * 60 })
        {
            w.Minute = Clock(minuteOfDay);
            Me(w).Tile = Camp(w);
            var away = SmallGame.HuntForecastAt(w, Me(w), marsh, 120, 0);
            Me(w).Tile = marsh;
            var there = SmallGame.HuntForecast(w, Me(w), 120);
            Assert.Equal(there.Kcal, away.Kcal, 6);
            Assert.Equal(there.ButcherMinutes, away.ButcherMinutes, 6);
        }
    }

    [Fact]
    public void TheGatherForecast_AgreesWithAnHourOfForaging()
    {
        foreach (var focus in new[] { ForageFocus.General, ForageFocus.Fuel, ForageFocus.Food })
        {
            double forecast = 0, gathered = 0;
            for (int run = 0; run < 60; run++)
            {
                var w = At(Forage(1.0));
                w.Minute = Clock(9 * 60 + run * 7);
                foreach (var stream in new[] { "work", "focus" })
                {
                    var rng = w.Rng(stream, P);
                    for (int draw = 0; draw < run * 5000; draw++) rng.NextDouble(); // each run its own rolls, an hour's worth apart
                }
                var g = new Gather(P, 0, focus);
                forecast += Total(Work.ExpectedGather(w, Me(w), g, 60));
                double before = Items.CarriedKg(Me(w));
                Sim.Step(w, g, 60);
                gathered += Items.CarriedKg(Me(w)) - before + (w.Tiles.GetValueOrDefault(Camp(w))?.Pile is { } s ? Items.WeightKg(s) : 0);
            }
            Assert.InRange(gathered, forecast * 0.8, forecast * 1.2);
        }
    }

    [Fact]
    public void TheGatherForecast_CountsATreeOnlyOnceItComesDown_ItsFirewoodByThePiece_AndAHarvestByItsCycles()
    {
        var w = At(new TreePool("trees", Resource.BirchFirewood, 100), Bush);
        Items.Pack(w, P).Gear.Add(Items.Make("ground_stone_axe"));
        w.Minute = Clock(9 * 60);
        Assert.Empty(Work.ExpectedGather(w, Me(w), new Gather(P, 0), 30)); // it comes down at 40 minutes
        var down = Work.ExpectedGather(w, Me(w), new Gather(P, 0), 45);
        Assert.False(down.ContainsKey(Resource.BirchFirewood)); // down at 40 minutes, too soon after for a piece to be cut
        Assert.True(down[Resource.Stick] > 0);
        var felled = Work.ExpectedGather(w, Me(w), new Gather(P, 0), 120);
        Assert.Equal(Pools.ExpectedChop(w, new PoolId(Camp(w), 0), double.MaxValue), felled); // the whole tree
        Assert.Equal(0.12, Work.ExpectedGather(w, Me(w), new Gather(P, 1), 60)[Resource.Berries], 9); // 12 cycles of 5 minutes
        w.Minute = Clock(22 * 60);
        Assert.Empty(Work.ExpectedGather(w, Me(w), new Gather(P, 1), 60)); // too dark to start
    }

    [Fact]
    public void TheMixedTreeForecast_SharesItsWoodAsChopDrawsIt()
    {
        var w = At(new TreePool("trees", null, 1));
        var id = new PoolId(Camp(w), 0);
        var mixed = Pools.ExpectedChop(w, id, double.MaxValue);
        var got = new SortedDictionary<Resource, double>();
        const int trees = 2000;
        for (int i = 0; i < trees; i++)
            foreach (var (r, kg) in Items.Totals(Pools.Chop(w, id, 1, Rng.ForSystem(i, "felling")).Got)) got[r] = got.GetValueOrDefault(r) + kg / trees;
        Assert.Equal(mixed.Keys, got.Keys);
        foreach (var (r, kg) in mixed) Assert.InRange(got[r], kg * 0.9, kg * 1.1);
    }

    // ---- Trip: a crossing's minutes, kept for the minute ----

    [Fact]
    public void StepMinutes_AgreeWithTheCrossingMade_AndFollowTheLoad()
    {
        var w = Seeded();
        var m = Map.Of(w);
        w.Minute = Clock(10 * 60);
        foreach (var dir in new[] { Direction.North, Direction.East, Direction.South, Direction.West })
        {
            var from = Camp(w);
            var to = Map.Step(from, dir);
            if (Map.Blocked(m, from, to) != null) continue;
            var copy = TestWorlds.Load(Save.ToJson(w));
            int forecast = Trip.StepMinutes(copy, P, from, to);
            var r = Sim.Step(copy, new Travel(P, dir), Verbs.UntilDoneMinutes);
            Assert.Equal((Traversal.Arrived, forecast), (r.Stop, r.MinutesElapsed));
        }
        var east = Map.Step(Camp(w), Direction.East);
        int light = Trip.StepMinutes(w, P, Camp(w), east);
        TestKit.Give(Items.Pack(w, P), Resource.Stone, 20); // slowed, not more than the body can carry
        Assert.True(Trip.StepMinutes(w, P, Camp(w), east) > light); // a load picked up this minute counts
        var loaded = TestWorlds.Load(Save.ToJson(w));
        Assert.Equal(Trip.StepMinutes(w, P, Camp(w), east), Trip.StepMinutes(loaded, P, Camp(loaded), east));
    }

    // ---- Trip.Routes: the one route search ----

    /// Walks the route to the farthest tile within a few steps, one Travel a step, and checks each step's
    /// forecast at the minute it begins, the route's total and its calories against what the walk took.
    static void RouteAgrees(World w, AgentId who, double kcalTolerancePct)
    {
        var routes = Trip.Routes(w, who, maxMinutes: 60);
        var target = routes.Reached.Where(t => routes.RouteTo(t).Count is >= 3 and <= 5)
            .OrderByDescending(t => routes.RouteTo(t).Count).ThenBy(t => t).First();
        double Held() => w.Agent(who).Members.Sum(b => b.CaloriesKcal + b.FatKg * Body.KcalPerKgFat);
        double before = Held();
        Memories.BeforeDeciding(w, w.Agent(who), []); // the look it takes on choosing the walk: what is in sight then does not stop it
        int walked = 0;
        var at = w.Agent(who).Tile;
        foreach (var next in routes.RouteTo(target))
        {
            int forecast = Trip.StepMinutes(w, who, at, next);
            var dir = Enum.GetValues<Direction>().Single(d => Map.Step(at, d) == next);
            var r = Sim.Step(w, new Travel(who, dir), Verbs.UntilDoneMinutes);
            Assert.Equal((Traversal.Arrived, forecast), (r.Stop, r.MinutesElapsed));
            walked += r.MinutesElapsed;
            at = next;
        }
        Assert.Equal(target, w.Agent(who).Tile);
        Assert.Equal(routes.Minutes[target], walked);
        Assert.InRange(before - Held(), routes.Kcal(target)!.Value * (1 - kcalTolerancePct), routes.Kcal(target)!.Value * (1 + kcalTolerancePct));
    }

    /// Settled snow near camp under a dry sky, with every east-west edge near camp trodden hard, where a trail still
    /// pays a little. A crossing goes at each minute's price: snow falling into a trail, or loose snow settling,
    /// changes the ground on the way, so this snow is packed nearly hard and barely settles.
    static World TroddenSnow()
    {
        var w = Bare(-10);
        w.Minute = 1440;
        var camp = Camp(w);
        for (int dx = -8; dx <= 8; dx++)
            for (int dy = -8; dy <= 8; dy++)
                if (new TileId(camp.X + dx, camp.Y + dy) is var t && Map.Of(w).InBounds(t) && Ground.Underfoot(w, t).SnowDepthM < 0.1)
                    TestKit.EditGround(w, t, (g, _) => g.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Snow, ThicknessM = 0.4, CompactionPct = 0.9, FrozenFractionPct = 1 })); // each ground class once
        for (int dx = -6; dx < 6; dx++)
            for (int dy = -6; dy <= 6; dy++)
                w.Trails[new EdgeId(new TileId(camp.X + dx, camp.Y + dy), new TileId(camp.X + dx + 1, camp.Y + dy))] = new EdgeTrodden(0.9, w.Minute);
        return w;
    }

    [Fact]
    public void Routes_OverTroddenEdges_AgreeWithTheWalkMade_ForAPersonAndAnAnimal()
    {
        var person = TroddenSnow();
        Assert.True(Ground.Underfoot(person, Camp(person)).SnowDepthM > 0.2);
        RouteAgrees(person, P, 0.02);
        var w = TroddenSnow();
        var caribou = Agents.Spawn(w, Species.Caribou, Map.Step(Camp(w), Direction.South));
        RouteAgrees(w, caribou, 0.001);
    }

    [Fact]
    public void Routes_ForAPerson_AgreeWithTheWalkMade()
    {
        var w = Bare(-5);
        RouteAgrees(w, P, 0.02);
    }

    [Fact]
    public void Routes_ForAnAnimal_AgreeWithTheWalkMade()
    {
        var w = Bare(-5);
        var lead = Agents.SpawnGroup(w, Species.Caribou, Map.Step(Camp(w), Direction.South), 3)[0];
        RouteAgrees(w, lead, 0.001);
    }

    [Fact]
    public void Routes_ForAPerson_StayOnGroundItHasSeen()
    {
        var w = Bare(-5);
        var explored = Memory.Of(Me(w)).Explored!;
        var routes = Trip.Routes(w, P);
        Assert.Contains(routes.Reached, t => t != Camp(w));
        Assert.All(routes.Reached, t => Assert.True(t == Camp(w) || explored.Contains(t), $"{t} is unexplored"));
    }

    [Fact]
    public void Routes_StopAtTheCutoff()
    {
        var w = Bare(-5);
        var caribou = Agents.Spawn(w, Species.Caribou, Camp(w));
        var routes = Trip.Routes(w, caribou, maxMinutes: 30);
        Assert.All(routes.Reached, t => Assert.InRange(routes.Minutes[t], 0, 30));
        Assert.True(Trip.Routes(w, caribou, maxMinutes: 120).Minutes.Count > routes.Minutes.Count);
    }

    [Fact]
    public void Routes_UntilStopsAtTheFirstTileItAccepts_InMinutesThenTileOrder()
    {
        var w = Bare(-5);
        var caribou = Agents.Spawn(w, Species.Caribou, Camp(w));
        var settled = new List<(int Minutes, TileId Tile)>();
        var routes = Trip.Routes(w, caribou, until: (t, minutes) => { settled.Add((minutes, t)); return settled.Count == 20; });
        Assert.Equal(20, settled.Count);
        Assert.Equal(settled.OrderBy(s => s.Minutes).ThenBy(s => s.Tile), settled);
        Assert.Equal(20, routes.Minutes.Count);
    }

    /// A lake row with land on either side: the shore, a run of water tiles, the far shore.
    static (TileId West, TileId East) AcrossALake(World w)
    {
        var m = Map.Of(w);
        for (int y = 0; y < m.Height; y++)
            for (int x = 0; x + 5 < m.Width; x++)
            {
                var row = Enumerable.Range(x, 6).Select(i => new TileId(i, y)).ToList();
                bool land(TileId t) => m.TerrainAt(t) is not (Terrain.Water or Terrain.DeepWater or Terrain.Mountain);
                if (land(row[0]) && land(row[5]) && row.Skip(1).Take(4).All(t => m.TerrainAt(t) is Terrain.Water or Terrain.DeepWater)) return (row[0], row[5]);
            }
        throw new InvalidOperationException("No lake four tiles wide on this map");
    }

    [Fact]
    public void Routes_AFlyerCrossesALakeInAStraightLine_AndStopsAtTheMountainWall()
    {
        var w = Bare(-5);
        var m = Map.Of(w);
        var (west, east) = AcrossALake(w);
        var raven = Agents.SpawnGroup(w, Species.Raven, west, 3)[0];
        var routes = Trip.Routes(w, raven);
        Assert.Equal(Enumerable.Range(west.X + 1, 5).Select(x => new TileId(x, west.Y)), routes.RouteTo(east));
        Assert.Equal(5 * Traversal.FlightMinutesPerTile(w.Agent(raven))!.Value, routes.Minutes[east]);
        Assert.DoesNotContain(routes.Reached, t => m.TerrainAt(t) == Terrain.Mountain);
        Assert.Contains(routes.Reached, t => MapGen.Neighbors(t).Any(n => m.InBounds(n) && m.TerrainAt(n) == Terrain.Mountain));

        var lead = Agents.SpawnGroup(w, Species.Caribou, west, 3)[0];
        var walking = Trip.Routes(w, lead);
        Assert.True(!walking.Reaches(east) || walking.Minutes[east] > routes.Minutes[east]);
    }

    [Fact]
    public void Routes_OfTwoEqualWays_TakeTheOneThroughTheLowerTile_EveryRun()
    {
        var w = Bare(-5);
        // Flat minutes a tile on the wing: south-then-west and west-then-south cost the same, and south is
        // looked at first, so only the tie-break sends it west.
        var start = Camp(w);
        var corner = new TileId(start.X - 1, start.Y + 1);
        var raven = Agents.SpawnGroup(w, Species.Raven, start, 3)[0];
        var path = Trip.Routes(w, raven).RouteTo(corner);
        Assert.Equal([new TileId(start.X - 1, start.Y), corner], path); // the step along x sorts before the step along y
        var again = TestWorlds.Load(Save.ToJson(w));
        Assert.Equal(path, Trip.Routes(again, raven).RouteTo(corner));
    }

    // ---- Work and Fauna: what an animal's water and rest pay ----

    static double KcalHeld(BodyState b) => b.CaloriesKcal + b.FatKg * Body.KcalPerKgFat + b.MuscleKg * Body.KcalPerKgMuscle;

    /// A hungry wolf on a pile of meat and berries eats what Fauna.StoreAt says: the richest food its diet takes there,
    /// a minute's 0.1 kg torn off a cut of meat, less its burn; the berries stay.
    [Fact]
    public void APile_AgreesWithWhatTheAnimalEatsThere()
    {
        var w = PlannerTests.Strip();
        var tile = new TileId(20, 2);
        var pile = Items.PileAt(w, tile, new Cause(AgentId.Player, "put down by the player"));
        TestKit.GivePieces(pile, Resource.RawMeat, 2);
        TestKit.Give(pile, Resource.Berries, 1);
        var wolf = PlannerTests.Animal(w, Species.Wolf, tile);
        TestKit.SetHunger(wolf, 0.6);
        var source = Assert.NotNull(Fauna.StoreAt(w, wolf, wolf.Mind, tile));
        Assert.Equal(0.1 * Items.Resources[Resource.RawMeat].KcalPerKg, source.KcalPerMinute, 6);
        double kcal = KcalHeld(wolf.Body), burn = Fauna.BurnKcalPerMinute(wolf.Body), meat = Items.Have(pile, Resource.RawMeat);
        Sim.Advance(w, 1);
        Assert.Equal(kcal - burn + source.KcalPerMinute, KcalHeld(wolf.Body), 3);
        Assert.Equal(meat - 0.1, Items.Have(w.Tiles[tile].Pile!, Resource.RawMeat), 9);
        Assert.Equal(1, Items.Have(w.Tiles[tile].Pile!, Resource.Berries), 9);
    }

    /// A hungry bear on meat buried in snow: Fauna.StoreAt's break-in is the cache's, minutes it spends digging
    /// and eating nothing; then the cache lies torn open and a minute pays the forecast's 0.1 kg of meat.
    [Fact]
    public void ACacheWithABreakIn_AgreesWithWhatTheAnimalDoesThere()
    {
        var w = PlannerTests.Strip();
        var tile = new TileId(20, 2);
        TestKit.EditGround(w, tile, (g, _) => g.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Snow, ThicknessM = 0.5, CompactionPct = 0.3, FrozenFractionPct = 1 }));
        var id = Caches.Place(w, tile, CacheKind.BuriedInSnow);
        var cache = w.Caches[id].Contents;
        TestKit.GivePieces(cache, Resource.RawMeat, 4);
        var bear = PlannerTests.Animal(w, Species.Bear, tile);
        TestKit.SetHunger(bear, 0.6);
        var source = Assert.NotNull(Fauna.StoreAt(w, bear, bear.Mind, tile));
        Assert.Equal(0.1 * Items.Resources[Resource.RawMeat].KcalPerKg, source.KcalPerMinute, 6);
        Assert.Equal(5, source.BreakInLeft);
        double meat = Items.Have(cache, Resource.RawMeat);
        for (int i = 0; i < source.BreakInLeft; i++)
        {
            double held = KcalHeld(bear.Body), burn = Fauna.BurnKcalPerMinute(bear.Body);
            Assert.False(w.Caches[id].TornOpen);
            Sim.Advance(w, 1);
            Assert.Equal(held - burn, KcalHeld(bear.Body), 3);
        }
        Assert.True(w.Caches[id].TornOpen);
        Assert.Equal(meat, Items.Have(cache, Resource.RawMeat));
        Assert.Equal(0, Assert.NotNull(Fauna.StoreAt(w, bear, bear.Mind, tile)).BreakInLeft);
        double kcal = KcalHeld(bear.Body), burnNow = Fauna.BurnKcalPerMinute(bear.Body);
        Sim.Advance(w, 1);
        Assert.Equal(kcal - burnNow + source.KcalPerMinute, KcalHeld(bear.Body), 3);
        Assert.Equal(meat - 0.1, Items.Have(cache, Resource.RawMeat), 9);
    }

    /// A hungry wolf at a rack with meat drying and berries on it, no pile: it eats what Fauna.StoreAt says, 0.1 kg of
    /// the meat a minute, less its burn; the piece keeps drying, smaller, and the berries stay.
    [Fact]
    public void AStation_AgreesWithWhatTheAnimalEatsThere()
    {
        var w = PlannerTests.Strip();
        var tile = new TileId(20, 2);
        var work = w.Racks[Stations.Build(w, tile)].Work;
        work.Working.Add(new Transformation { Recipe = "dry_meat", Input = Resource.RawMeat, Put = TestKit.Of(Resource.RawMeat, 1), SetBy = AgentId.Player });
        work.Working.Add(new Transformation { Recipe = "dry_berries", Input = Resource.Berries, Put = TestKit.Of(Resource.Berries, 0.5), SetBy = AgentId.Player });
        var wolf = PlannerTests.Animal(w, Species.Wolf, tile);
        TestKit.SetHunger(wolf, 0.6);
        var source = Assert.NotNull(Fauna.StoreAt(w, wolf, wolf.Mind, tile));
        Assert.Equal(0.1 * Items.Resources[Resource.RawMeat].KcalPerKg, source.KcalPerMinute, 6);
        double kcal = KcalHeld(wolf.Body), burn = Fauna.BurnKcalPerMinute(wolf.Body);
        Sim.Advance(w, 1);
        Assert.Equal(kcal - burn + source.KcalPerMinute, KcalHeld(wolf.Body), 3);
        Assert.Equal([(Resource.RawMeat, 0.9), (Resource.Berries, 0.5)], work.Working.Select(t => (t.Input, Math.Round(t.InputKg, 9))));
        Assert.All(work.Working, t => Assert.True(t.DonePct > 0, "the eaten piece lost its progress"));
    }

    /// A thirsty caribou beside a lake drinks what Fauna.WaterHere says, for nothing, less the minute's loss.
    [Fact]
    public void Water_FromALake_AgreesWithWhatTheAnimalDrinks()
    {
        var w = PlannerTests.Strip(water: [new TileId(10, 2)]);
        var caribou = PlannerTests.Animal(w, Species.Caribou, new TileId(10, 1), hydrationPct: 0.4);
        var water = Assert.IsType<Source>(Fauna.WaterHere(w, caribou));
        Assert.Equal(0, water.KcalPerUnit);
        double before = caribou.Body.HydrationMl;
        Sim.Advance(w, 1);
        Assert.Equal(before - Body.WaterLossMlPerMinute(caribou.Body, sleeping: false) + water.PerMinute, caribou.Body.HydrationMl, 6);
    }

    /// Snow pays water slower, and every ml costs what melting and warming it costs: a wolf, which
    /// does not graze, loses its burn and the snow's kcal and nothing else.
    [Fact]
    public void Water_FromSnow_AgreesWithWhatTheAnimalDrinks_AndWhatItCosts()
    {
        var w = PlannerTests.Strip(sky: new WeatherSample(0, WeatherCondition.LightSnow, -10, 0.1, 0.8, 0.8, WindDirection.North));
        Sim.Advance(w, 1440);
        var wolf = PlannerTests.Animal(w, Species.Wolf, new TileId(20, 1), hydrationPct: 0.4);
        var snow = Assert.IsType<Source>(Fauna.WaterHere(w, wolf));
        Assert.Equal(0.117, snow.KcalPerUnit, 9);
        var lake = PlannerTests.Strip(water: [new TileId(10, 2)]);
        Assert.True(snow.PerMinute < Fauna.WaterHere(lake, PlannerTests.Animal(lake, Species.Wolf, new TileId(10, 1)))!.Value.PerMinute);
        double ml = wolf.Body.HydrationMl, kcal = KcalHeld(wolf.Body), burn = Fauna.BurnKcalPerMinute(wolf.Body);
        Sim.Advance(w, 1);
        Assert.Equal(ml - Body.WaterLossMlPerMinute(wolf.Body, sleeping: false) + snow.PerMinute, wolf.Body.HydrationMl, 6);
        Assert.Equal(kcal - burn - snow.PerMinute * snow.KcalPerUnit, KcalHeld(wolf.Body), 3);
    }

    /// Fourteen hungry caribou on the only half-grazed pasture tile, over its capacity: each takes what Fauna.GrazeHere says,
    /// its full rate x what is left x capacity ÷ load, less its minute's burn.
    [Fact]
    public void Grazing_WithCrowding_AgreesWithWhatTheAnimalEats()
    {
        var w = FoodTests.Pasture();
        var tile = new TileId(20, 1);
        foreach (var t in w.PoolCache!.Keys.Where(t => t != tile).ToList()) w.PoolCache[t] = []; // nowhere better to go
        foreach (var field in Enum.GetValues<Pasture>()) Pools.SetGrazed(w, new PoolId(tile, 0), field, 0.5);
        var herd = Enumerable.Range(0, 14).Select(_ => PlannerTests.Animal(w, Species.Caribou, tile)).ToList();
        foreach (var a in herd) a.Body.CaloriesKcal = 0;
        var row = SpeciesTable.Of(Species.Caribou);
        double load = herd.Sum(a => row.GrazeKcalPerMinute * Math.Pow(a.Body.WeightKg / row.WeightKg, 0.75));
        double capacity = 20 * row.GrazeKcalPerMinute * 0.5;
        Assert.True(load > capacity, $"load {load:F1} under capacity {capacity:F1}");
        var caribou = herd[0];
        var graze = Assert.IsType<Source>(Fauna.GrazeHere(w, caribou));
        Assert.Equal(row.GrazeKcalPerMinute * 0.5 * capacity / load, graze.PerMinute, 9);
        double before = KcalHeld(caribou.Body), burn = Fauna.BurnKcalPerMinute(caribou.Body);
        Sim.Advance(w, 1);
        Assert.Equal(before - burn + graze.PerMinute, KcalHeld(caribou.Body), 1); // but for the minute's regrowth
    }

    /// A tired wolf's minutes asleep each buy what Fauna.RestPerMinute says: at its den in full, elsewhere a lighter sleep.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rest_AgreesWithWhatAMinuteAsleepBuys(bool atItsDen)
    {
        var w = PlannerTests.Strip();
        Sim.Advance(w, 3 * 60); // noon: outside a wolf's hours
        var at = new TileId(20, 1);
        var wolf = w.Agent(Agents.Spawn(w, Species.Wolf, at, atItsDen ? at : new TileId(30, 1)));
        wolf.Body.SleepDebtMinutes = 10 * 60;
        double rest = Fauna.RestPerMinute(wolf, at), before = wolf.Body.SleepDebtMinutes;
        Assert.Equal(SleepDebt.RepayPerMinute(SpeciesTable.Of(Species.Wolf), before) * (atItsDen ? 1 : 0.75), rest, 9);
        Sim.Advance(w, Fauna.StrideMinutes);
        Assert.Equal(before - Fauna.StrideMinutes * rest, wolf.Body.SleepDebtMinutes, 1);
    }

    /// Combat.KillChance and Combat.InjuryChance hold on fresh headless pack hunts the tables were not measured on: each
    /// within three standard deviations of 100 hunts. A pair against a herd of bison, three and six against it, a lone wolf on
    /// caribou, hyenas on megaloceros, a lone hyena on megaloceros, a lone sabre-tooth on caribou.
    [Theory]
    [InlineData(Species.Wolf, 2, Species.Bison, 4)]
    [InlineData(Species.Wolf, 3, Species.Bison, 4)]
    [InlineData(Species.Wolf, 6, Species.Bison, 4)]
    [InlineData(Species.Wolf, 1, Species.Caribou, 1)]
    [InlineData(Species.Hyena, 2, Species.Megaloceros, 3)]
    [InlineData(Species.Hyena, 1, Species.Megaloceros, 2)]
    [InlineData(Species.SaberTooth, 1, Species.Caribou, 3)]
    public void KillAndInjuryChances_AgreeWithHeadlessPackHunts(Species predator, int hunters, Species quarry, int herd)
    {
        var (kill, injury) = KillOdds.Measure(predator, hunters, quarry, herd, trials: 100, firstSeed: 5000);
        Agrees("kill", Combat.KillChance(predator, hunters, quarry, herd), kill);
        Agrees("injury", Combat.InjuryChance(predator, hunters, quarry, herd), injury);

        static void Agrees(string what, double forecast, double measured)
        {
            double tolerance = Math.Max(0.05, 3 * Math.Sqrt(forecast * (1 - forecast) / 100));
            Assert.True(Math.Abs(forecast - measured) <= tolerance, $"{what}: forecast {forecast:F2}, measured {measured:F2} (within {tolerance:F2})");
        }
    }

    // ---- Body: health ----

    static BodyState Bleeding(double severity)
    {
        var b = BodyState.BaselineHuman();
        Survival.Bleeding.Add(b, severity);
        return b;
    }

    [Fact]
    public void TheHealthPriority_RanksHarmByWhereItIsGoing()
    {
        var whole = BodyState.BaselineHuman();
        var scraped = BodyState.BaselineHuman();
        scraped.BloodPct = 0.97;
        Assert.Equal(Priority.None, Priorities.HealthPriority(whole));
        Assert.Equal(Priority.Want, Priorities.HealthPriority(scraped));
        Assert.Equal(Priority.Need, Priorities.HealthPriority(Bleeding(0.05)));
        var deep = Bleeding(0.5);
        Assert.True(deep.BloodPct > 0.99);
        Assert.Equal(Priority.Critical, Priorities.HealthPriority(deep)); // the blood is still full, but not for long
        Assert.True(Body.LowestBloodPct(Bleeding(0.3)) < Body.LowestBloodPct(Bleeding(0.1)));
    }

    /// The blood the bleeding leaves is about the lowest the blood falls, living it out by a fire: healing only lifts it.
    [Fact]
    public void TheBleedingForecast_AgreesWithTheBloodLost()
    {
        Gen.Double[0.02, 0.3].Check(severity =>
        {
            var w = Bare(15);
            var body = Me(w).Body;
            Survival.Bleeding.Add(body, severity);
            double forecast = Body.LowestBloodPct(body), lowest = body.BloodPct;
            while (Survival.Bleeding.Level(body) > 0)
            {
                Sim.Advance(w, 10);
                lowest = Math.Min(lowest, body.BloodPct);
            }
            Assert.InRange(lowest, forecast - 0.01, forecast + 0.03);
        }, iter: 20);
    }

    /// Walking with nothing carried, the first of hunger and thirst comes about when forecast; food and water carried put it off.
    [Theory]
    [InlineData(0.9, 0.6)]
    [InlineData(0.4, 0.9)]
    public void TheProvisionsForecast_AgreesWithWhenHungerOrThirstSetsIn(double caloriesPct, double hydrationPct)
    {
        var w = Bare(-5);
        var body = Me(w).Body;
        body.CaloriesKcal = caloriesPct * Body.CaloriesCapacityKcal(body);
        body.HydrationMl = hydrationPct * Body.MaxHydrationMlOf(body);
        double kcalPerMinute = Traversal.KcalPerMinute(w, Me(w));
        double forecast = Body.MinutesFedAndWatered(body, body.CaloriesKcal, body.HydrationMl, kcalPerMinute);
        Assert.True(Body.MinutesFedAndWatered(body, body.CaloriesKcal + 500, body.HydrationMl + 500, kcalPerMinute) > forecast);
        var walking = new SurvivalContext { AirTempF = 50, ClothingClo = 1, ActivityFactor = Sim.ActivityFactor(w, Camp(w), new Travel(P, Direction.North)) };
        int minutes = 0;
        for (; body.CaloriesPct >= Deprivations.HungerOnsetPct && body.HydrationMl / Body.MaxHydrationMlOf(body) >= Deprivations.ThirstOnsetPct; minutes++)
        {
            body.CoreTempF = Body.BaseCoreTempF; // sweat is no part of the forecast
            Body.Update(body, walking, w.Rng("provisions", P));
        }
        Assert.InRange(minutes, 0.9 * forecast, 1.1 * forecast + 1);
    }

    // ---- refusals name what is missing ----

    [Fact]
    public void ARefusalNamesWhatIsMissing_AndHowMuch()
    {
        var w = WithStriker();
        Give(w, (Resource.Stick, 0.4));
        var tinder = Sim.Refusal(w, Strike(0.05, 0))!;
        Assert.Equal("no birch bark", tinder.Reason);
        var short1 = Assert.IsType<MissingResource>(tinder.Missing);
        Assert.Equal([Resource.BirchBark], short1.AnyOf);
        Assert.Equal(0.05, short1.Kg, 9);
        Give(w, (Resource.BirchBark, 0.05));
        var kindling = Assert.IsType<MissingResource>(Sim.Refusal(w, Strike(0.05, 1))!.Missing);
        Assert.Equal(0.6, kindling.Kg, 9);

        var noTool = At();
        Give(noTool, (Resource.BirchBark, 1));
        Assert.Equal(new MissingTool(ToolType.FireStriker), Sim.Refusal(noTool, Strike(0.05, 0))!.Missing);
    }

    [Fact]
    public void AFireTooCoolForAFuel_NamesTheHeatItNeeds()
    {
        var w = At();
        Give(w, (Resource.OakBranch, 2));
        var pit = w.Fires[PitWith(w, Resource.Tinder, 0.2)];
        var hot = Assert.IsType<MissingState>(Sim.Refusal(w, new AddFuel(P, Resource.OakBranch, 1))!.Missing);
        Assert.Equal((Lack.FireHeatF, Fire.Props[Resource.OakBranch].MinFireTempF, Fire.CatchTemperatureF(pit)), (hot.Lack, hot.Need!.Value, hot.Have!.Value));
    }

    [Fact]
    public void WorkMakeAndTravel_NameWhatTheyLack()
    {
        var w = At(new TreePool("trees", Resource.BirchFirewood, 100));
        w.Minute = Clock(10 * 60);
        Assert.Equal(new MissingTool(ToolType.Axe), Sim.Refusal(w, new Gather(P, 0))!.Missing);
        var stone = Assert.IsType<MissingResource>(Sim.Refusal(w, new Make(P, "crude_edge"))!.Missing);
        Assert.Equal([Resource.Stone], stone.AnyOf);
        Assert.Equal(1, stone.Count); // one stone short, whatever it weighs
        Assert.Equal((Items.Resources[Resource.Stone].MinPieceKg + Items.Resources[Resource.Stone].MaxPieceKg) / 2, stone.Kg, 9);
        Assert.Equal(new MissingResource(Resource.Honey, 1).AnyOf, ((MissingResource)Sim.Refusal(w, new Eat(P, Resource.Honey, 1))!.Missing!).AnyOf);
        var body = Me(w).Body;
        foreach (var leg in body.Regions.Where(r => r.Name.EndsWith("Leg")))
            foreach (var layer in leg.Layers) Body.SetCondition(body, layer, 0);
        var lame = Assert.IsType<MissingFaculty>(Sim.Refusal(w, new Travel(P, Direction.East))!.Missing);
        Assert.Equal(Faculty.Speed, lame.Faculty);
        Assert.Equal([CrippledBy.NoWorkingLimb], lame.Because);
    }

    // ---- Stations: the finish of a transformation ----

    /// The finish the fire's menu shows for the piece on it, and the minute it then finishes, if
    /// within a day. Nobody tends the fire: the forecast assumes everything else stays as it is.
    static (long? Forecast, long? Finished) CookOn(Resource fuel, double burningKg)
    {
        var w = At();
        w.FixedWeather = new(0, WeatherCondition.Cloudy, 5, 0.1, 0, 0.8, WindDirection.North);
        PitWith(w, fuel, burningKg);
        Items.AddPiece(Items.Pack(w, P), Resource.RawMeat, 0.4);
        Sim.Advance(w, 1);
        Sim.Step(w, new PutOn(P, "cook_meat"), 1);
        var forecast = TakeBack(w).Progress!.FinishMinute;
        for (int i = 0; i < 1440; i++)
            if (Sim.Advance(w, 1).OfType<TransformationFinished>().FirstOrDefault() is { } done) return (forecast, done.Minute);
        return (forecast, null);
    }

    static Verb TakeBack(World w) =>
        Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature.Kind == LocationFeatureKind.Fire).Menu.Single(v => v.Activity is TakeBack);

    [Theory]
    [InlineData(Resource.BirchFirewood, 5.0)] // a good fire with fuel to spare
    [InlineData(Resource.BirchFirewood, 0.45)] // weak: slower all the way
    [InlineData(Resource.Stick, 1.0)]
    [InlineData(Resource.Stick, 0.2)] // down to embers, and out on them, before it is done
    [InlineData(Resource.Stick, 0.05)] // a sliver: out before the meat is done
    public void AStationsForecastFinish_AgreesWithWhatThenHappens(Resource fuel, double kg)
    {
        var (forecast, finished) = CookOn(fuel, kg);
        Assert.Equal(finished, forecast);
    }

    [Fact]
    public void AFireWithEnoughFuel_ForecastsAFinish_AWeakOneALaterOne_AndOneThatWillDieFirstNone()
    {
        var (good, _) = CookOn(Resource.BirchFirewood, 5);
        var (dying, _) = CookOn(Resource.Stick, 0.05);
        var (weak, _) = CookOn(Resource.BirchFirewood, 0.45);
        Assert.NotNull(good);
        Assert.Null(dying);
        Assert.True(weak > good, $"weak {weak}, good {good}");
    }

    /// A melt's next litre: the forecast agrees with the minute it then comes, and there is none while the cap waits.
    [Theory]
    [InlineData(Resource.BirchFirewood, 5.0)]
    [InlineData(Resource.BirchFirewood, 0.45)]
    [InlineData(Resource.Stick, 0.05)]
    public void AMeltsForecast_AgreesWithWhatThenHappens_AndIsNone_AtItsCap(Resource fuel, double kg)
    {
        var w = At();
        w.FixedWeather = new(0, WeatherCondition.Cloudy, 5, 0.1, 0, 0.8, WindDirection.North);
        PitWith(w, fuel, kg);
        TestKit.SnowOn(w, w.Agent(P).Tile);
        Sim.Advance(w, 1);
        Assert.Equal(1, Sim.Step(w, new PutOn(P, "melt_snow"), 1).MinutesElapsed);
        var pit = Fire.PitAt(w, w.Agent(P).Tile)!.Value;
        var melt = Recipes.Get("melt_snow");
        for (int litre = 0; litre < melt.Result.CapKg / melt.Result.Kg; litre++)
        {
            var forecast = Stations.Forecast(w, pit, Stations.At(w, pit).Ongoing.Single());
            long? came = null;
            for (int i = 0; i < 1440 && came == null; i++)
                came = Sim.Advance(w, 1).OfType<TransformationFinished>().FirstOrDefault()?.Minute;
            Assert.Equal(came, forecast);
            if (came == null) return;
        }
        Assert.Null(Stations.Forecast(w, pit, Stations.At(w, pit).Ongoing.Single()));
    }

    /// A rack's finish under a fixed sky: the menu's forecast, then the minute it finishes, if within two days. The fire,
    /// if any, burns down untended; its own forecast of its burn is the rack's.
    static (long? Forecast, long? Finished) DryOn(WeatherSample sky, double birchKg)
    {
        var w = At();
        w.FixedWeather = sky;
        if (birchKg > 0) PitWith(w, Resource.BirchFirewood, birchKg);
        var rack = Stations.Build(w, Camp(w));
        Items.AddPiece(Items.Pack(w, P), Resource.RawMeat, 0.5);
        Sim.Advance(w, 1);
        Sim.Step(w, new PutOn(P, "dry_meat", rack), 1);
        var forecast = Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature.Kind == LocationFeatureKind.Rack)
            .Menu.Single(v => v.Activity is TakeBack).Progress!.FinishMinute;
        for (int i = 0; i < 2 * 1440; i++)
            if (Sim.Advance(w, 1).OfType<TransformationFinished>().FirstOrDefault() is { } done) return (forecast, done.Minute);
        return (forecast, null);
    }

    static readonly WeatherSample StillCold = new(0, WeatherCondition.Cloudy, -12, 0, 0, 0.8, WindDirection.North);

    [Theory]
    [InlineData(0.0)] // no fire
    [InlineData(0.4)] // a fire that dies early on
    [InlineData(3.0)] // a fire that burns most of the way
    public void ARacksForecastFinish_AgreesWithWhatThenHappens_WithAndWithoutAFire(double birchKg)
    {
        var (forecast, finished) = DryOn(StillCold, birchKg);
        Assert.NotNull(finished);
        Assert.Equal(finished, forecast);
    }

    [Fact]
    public void ARacksForecast_InFallingSnow_IsNone_AndNothingFinishes()
    {
        var (forecast, finished) = DryOn(new(0, WeatherCondition.HeavySnow, -10, 0.2, 0.6, 1, WindDirection.North), 3);
        Assert.Null(forecast);
        Assert.Null(finished);
    }

    /// A wet hide dries on the rack before it cures, and the forecast counts those hours.
    [Theory]
    [InlineData(0.0)]
    [InlineData(0.25)]
    [InlineData(0.6)]
    public void ARacksForecastFinish_CountsTheHoursAWetHideTakesToDry_AndAgreesWithWhatThenHappens(double wet)
    {
        var w = At();
        w.FixedWeather = StillCold;
        var rack = Stations.Build(w, Camp(w));
        Items.AddPiece(Items.Pack(w, P), Resource.ScrapedHide, 2.4, wet > 0 ? [new(EffectKind.Wet, wet, false)] : []);
        Sim.Advance(w, 1);
        Sim.Step(w, new PutOn(P, "cure_hide", rack), 1);
        var forecast = Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature.Kind == LocationFeatureKind.Rack)
            .Menu.Single(v => v.Activity is TakeBack).Progress!.FinishMinute;
        long? finished = null;
        for (int i = 0; i < 6 * 1440 && finished == null; i++)
            finished = Sim.Advance(w, 1).OfType<TransformationFinished>().FirstOrDefault()?.Minute;
        Assert.NotNull(finished);
        Assert.NotNull(forecast);
        // It dries on the item clock, so the minute it is dry enough is known to within one of its steps.
        Assert.InRange(finished.Value - forecast.Value, 1 - ItemEffects.StepMinutes, ItemEffects.StepMinutes - 1);
    }

    [Fact]
    public void ARacksForecast_ForAWetHide_IsLaterThanForTheSameHideDry()
    {
        long? Forecast(double wet)
        {
            var w = At();
            w.FixedWeather = StillCold;
            var rack = Stations.Build(w, Camp(w));
            Items.AddPiece(Items.Pack(w, P), Resource.ScrapedHide, 2.4, wet > 0 ? [new(EffectKind.Wet, wet, false)] : []);
            Sim.Advance(w, 1);
            Sim.Step(w, new PutOn(P, "cure_hide", rack), 1);
            return Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature.Kind == LocationFeatureKind.Rack)
                .Menu.Single(v => v.Activity is TakeBack).Progress!.FinishMinute;
        }
        Assert.True(Forecast(0.6) > Forecast(0) + 60);
    }
}
