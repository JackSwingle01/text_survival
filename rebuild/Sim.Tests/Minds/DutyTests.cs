using Survival;
using Survival.Tests.Verification;
using static TestKit;

/// A duty is the work the band's leader sets a person for the day: it ranks at Need, under the person's own
/// Critical and Need, and closes with a reason the dusk report reads.
public class DutyTests
{
    /// A person at camp at first light, every need met, with stone to gather two tiles east.
    static (World World, Agent Person, TileId Sticks) Morning()
    {
        var (w, person) = NpcStockTests.Met();
        w.Minute = Weather.MinuteOn(266) - 2 * 60;
        var camp = Map.Of(w).Camp;
        var sticks = new TileId(camp.X + 2, camp.Y);
        w.PoolCache![sticks] = [new ForagePool("scree", 1.0, [new ForageItem(Resource.Stone, 1, 0.3, 0.6)])];
        Memory.Of(person).Places[sticks] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute };
        TestKit.TopUp(person.Body);
        return (w, person, sticks);
    }

    static List<WorldEvent> LiveTheDay(World w, Agent person)
    {
        var log = new List<WorldEvent>();
        long until = w.Minute + 16 * 60;
        while (w.Minute < until && Sim.IsAlive(person)) log.AddRange(Sim.Advance(w, 1));
        return log;
    }

    static string Told(List<WorldEvent> log) => string.Join("; ", log.Select(e => e switch
    {
        DutyClosed c => $"{c.Minute}: closed, {c.Reason}",
        DutyHeld h => $"{h.Minute}: held for {h.Stat} at {h.Priority}",
        Gathered g => $"{g.Minute}: gathered",
        _ => null,
    }).OfType<string>());

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void AForageDuty_BringsWhatItGathersToTheCampPile_AndClosesAtDusk()
    {
        var (w, person, sticks) = Morning();
        var camp = Map.Of(w).Camp;
        double before = Items.Have(Items.PileAt(w, camp), Resource.Stone);
        Band.Assign(w, person.Id, new Duty(DutyKind.Forage, sticks, ForageFocus.Materials));
        var log = LiveTheDay(w, person);
        Assert.True(Items.Have(Items.PileAt(w, camp), Resource.Stone) > before + 2,
            $"stone on the camp pile {Items.Have(Items.PileAt(w, camp), Resource.Stone):0.0} kg, {before:0.0} at dawn; carried {Items.Have(MindOf(person).Pack, Resource.Stone):0.0}, at {person.Tile} (camp {camp}), dark in {Weather.MinutesUntilDark(w, w.Minute)} at {w.Minute}; {Told(log)}");
        var closed = Assert.Single(log.OfType<DutyClosed>());
        Assert.Equal(DutyKind.Forage, closed.Kind);
        Assert.Equal(camp, person.Tile);
    }

    /// The camp with a fire burning and a rack, a piece of raw meat on the pile.
    static (World World, Agent Person) Butchered()
    {
        var (w, person, _) = Morning();
        var camp = Map.Of(w).Camp;
        var fire = new FireState { Tile = camp };
        fire.BurningKg[Resource.BirchFirewood] = 3;
        fire.UnburnedKg[Resource.BirchFirewood] = 20;
        w.Fires[new FireId(w.NextFireId++)] = fire;
        Stations.Build(w, camp);
        Items.AddPiece(Items.PileAt(w, camp), Resource.RawMeat, 0.5);
        return (w, person);
    }

    static string? Working(World w) =>
        w.Stations.Values.Concat(w.Racks.Values.Select(r => r.Work)).SelectMany(s => s.Working).Select(t => t.Recipe).SingleOrDefault();

    [Theory]
    [InlineData(false, "dry_meat")]
    [InlineData(true, "smoke_meat")]
    public void AProcessDuty_PutsTheMeatWhereItKeepsQuickest_ThatThePersonKnows(bool knowsSmoking, string way)
    {
        var (w, person) = Butchered();
        if (knowsSmoking) Technologies.Teach(MindOf(person), "smoking");
        Band.Assign(w, person.Id, new Duty(DutyKind.Process, Map.Of(w).Camp));
        for (int i = 0; i < 30 && Working(w) == null; i++) Sim.Advance(w, 1);
        Assert.Equal(way, Working(w));
    }

    [Fact]
    public void ABuildDuty_LackingWhatNoGatheringGives_ClosesWithWhatIsMissing()
    {
        var (w, person, _) = Morning();
        var camp = Map.Of(w).Camp;
        var refused = Verbs.At(w, person.Id).All.Single(v => v.Activity is Make { Recipe: "mound_fire_pit", Target: null, Prefer: null }).Refused;
        Assert.IsType<MissingCapability>(refused?.Missing);
        Band.Assign(w, person.Id, new Duty(DutyKind.Build, camp, Recipe: "mound_fire_pit"));
        var log = new List<WorldEvent>();
        for (int i = 0; i < 5; i++) log.AddRange(Sim.Advance(w, 1));
        Assert.Equal(refused!.Reason, Assert.Single(log.OfType<DutyClosed>()).Reason);
    }

    /// Branches are gathered a tile from where the lean-to is wanted, brought there and built with, all in the day.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void ABuildDuty_WithoutTheMaterials_GathersThemAndBuilds()
    {
        var (w, person, sticks) = Morning();
        var camp = Map.Of(w).Camp;
        foreach (var inv in new[] { MindOf(person).Pack, Items.PileAt(w, camp) })
            foreach (var r in new[] { Resource.OakBranch, Resource.BirchBranch, Resource.PineBranch }) TestKit.Remove(inv, r);
        var cleared = new TileId(sticks.X, sticks.Y + 1);
        w.PoolCache![cleared] = [new ForagePool("deadfall", 1.0, [new ForageItem(Resource.OakBranch, 1, 1.5, 3.0)])];
        Memory.Of(person).Places[cleared] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute };
        Assert.DoesNotContain(sticks, w.Shelters.Keys);
        Band.Assign(w, person.Id, new Duty(DutyKind.Build, sticks, Recipe: "lean_to"));
        var log = LiveTheDay(w, person);
        Assert.True("built the lean-to" == log.OfType<DutyClosed>().First().Reason, $"{Told(log)}; pack oak {Items.Count(MindOf(person).Pack, Resource.OakBranch)}, at {person.Tile}; " + string.Join(", ", log.Where(e => e is Moved or PickedUp or PutOnPile).Take(40)));
        Assert.Equal("Lean-to", w.Shelters[sticks].Name);
    }

    [Fact]
    public void APersonOnDuty_WhoGrowsThirsty_IsHeldFromIt_AndSaysSo()
    {
        var (w, person, sticks) = Morning();
        Band.Assign(w, person.Id, new Duty(DutyKind.Forage, sticks, ForageFocus.Materials));
        var log = new List<WorldEvent>();
        for (int i = 0; i < 10; i++) log.AddRange(Sim.Advance(w, 1));
        person.Body.HydrationMl = 0.3 * Body.MaxHydrationMlOf(person.Body);
        for (int i = 0; i < 10; i++) log.AddRange(Sim.Advance(w, 1));
        var held = Assert.Single(log.OfType<DutyHeld>());
        Assert.Equal(Stat.Water, held.Stat);
        Assert.Null(MindOf(person).Duty!.Closed);
    }

    [Fact]
    public void APersonAlreadyThirstyAtDawn_IsHeldFromTheDuty_AndSaysSo()
    {
        var (w, person, sticks) = Morning();
        person.Body.HydrationMl = 0.3 * Body.MaxHydrationMlOf(person.Body);
        Band.Assign(w, person.Id, new Duty(DutyKind.Forage, sticks, ForageFocus.Materials));
        var log = new List<WorldEvent>();
        for (int i = 0; i < 5; i++) log.AddRange(Sim.Advance(w, 1));
        Assert.Equal(Stat.Water, Assert.Single(log.OfType<DutyHeld>()).Stat);
    }

    [Fact]
    public void APersonOnDuty_KeepsTheBandsCamp()
    {
        var (w, person, sticks) = Morning();
        var camp = Map.Of(w).Camp;
        MindOf(person).Camp = sticks;
        Band.Assign(w, person.Id, new Duty(DutyKind.Forage, sticks, ForageFocus.Materials));
        Assert.Equal(camp, MindOf(person).Camp);
        for (int i = 0; i < 60; i++) Sim.Advance(w, 1);
        Assert.Equal(camp, MindOf(person).Camp);
    }

    [Fact]
    public void TheDuskReport_SaysWhatKilledAPerson_AndWhere_ByDayOrInTheNight()
    {
        var (w, person, _) = Morning();
        var day = new BandDay(w.Minute, [new PersonDay(person.Id, null, null, "a wolf pack", AtCamp: false)], default, default,
            Night: [new PersonDay(person.Id, null, null, "the cold", AtCamp: true)]);
        var report = BandWords.Report(w, day).ToList();
        Assert.Contains(report, line => line.EndsWith(": died away from camp: a wolf pack."));
        Assert.Contains(report, line => line.StartsWith("  In the night, ") && line.EndsWith(" died at camp: the cold."));
    }

    [Fact]
    public void ADutyClosedBackAtCamp_ThenOutAgain_IsToldAsOutAgain_NotAsNeverBack()
    {
        var (w, person, _) = Morning();
        var duty = new Duty(DutyKind.Forage, Map.Of(w).Camp) with { Closed = BandWords.BackAtDusk };
        var day = new BandDay(w.Minute, [new PersonDay(person.Id, duty, null, null, AtCamp: false)], default, default);
        var line = BandWords.Report(w, day).Single(l => l.Contains(BandWords.BackAtDusk));
        Assert.Contains("out again after dusk", line);
        Assert.DoesNotContain("out of camp at nightfall", line);
    }

    /// A forage duty that names no ground: the person picks the one they know whose forecast gives most for the walk.
    [Fact]
    public void AForageDuty_WithNoGround_GoesToTheKnownGroundThatGivesWhatItIsFor()
    {
        var (w, person, scree) = Morning();
        Band.Assign(w, person.Id, new Duty(DutyKind.Forage, null, ForageFocus.Materials));
        for (int minute = 0; minute < 30 && person.Tile != scree; minute++) Sim.Advance(w, 1);
        Assert.Equal(scree, MindOf(person).Duty!.At);
        Assert.Null(MindOf(person).Duty!.Closed);
        Assert.Equal(scree, person.Tile);
    }

    /// A water duty fills the camp past what a person keeps there for themself: it goes on carrying while the free would stop.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void AWaterDuty_CarriesWaterToCamp_PastWhatThePersonWouldKeepThereUnasked()
    {
        var water = NpcStockTests.SiteWater(ConservationWorlds.Bare(15));
        var camp = new TileId(water.X + 2, water.Y);
        var (w, person) = NpcStockTests.Met(camp);
        w.PoolCache!.Remove(water);
        for (int i = 0; i < Pools.At(w, water).Count; i++) Memory.Of(person).Discovered.Add(new PoolId(water, i));
        Memory.Of(person).Places[water] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Water = true };
        TestKit.Give(Items.PileAt(w, camp), Resource.Water, Npc.WaterStockL);
        TestKit.Give(Items.PileAt(w, camp), Resource.Berries, Npc.FoodStockKcal / Items.Resources[Resource.Berries].KcalPerKg + 5);
        Band.Assign(w, person.Id, new Duty(DutyKind.Water, null));
        MindOf(person).Camp = camp;
        var log = LiveTheDay(w, person);
        Assert.True(Items.Have(Items.PileAt(w, camp), Resource.Water) >= Npc.WaterStockL + 6,
            $"camp holds {Items.Have(Items.PileAt(w, camp), Resource.Water):0.0} L; {Told(log)}");
        Assert.Contains(log, e => e is PutOnPile { Resource: Resource.Water } p && p.Who == person.Id);
    }
}
