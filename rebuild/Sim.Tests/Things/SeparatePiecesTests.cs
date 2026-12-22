using Survival.Tests.Verification;
using static Survival.Tests.Verification.ConservationWorlds;

namespace Survival.Tests;

/// Solids stay apart: every piece or handful keeps its own state, so wet finds never spoil dry ones, and whoever lights a
/// fire uses the driest. documentation/decisions/2026-12-22-solids-stay-in-pieces.md.
public class SeparatePiecesTests
{
    static HeldEffect[] Wet(double level) => Wetness.HeldEffectsOf(new ItemWater(level))!;

    static Inventory DryAndWet(Inventory inv, Resource r = Resource.Tinder)
    {
        Items.AddPiece(inv, r, 0.05, Wet(0.9));
        Items.AddPiece(inv, r, 0.05);
        Items.AddPiece(inv, r, 0.06, Wet(0.5));
        return inv;
    }

    static double[] WetLevels(Inventory inv, Resource r = Resource.Tinder) =>
        [.. Items.PiecesOf(inv, r).Select(p => Math.Round(p.Severity(EffectKind.Wet), 3)).Order()];

    /// The minute dries them a little.
    static void AssertOnlyTheWetAreLeft(Inventory pack) => Assert.Collection(WetLevels(pack), a => Assert.InRange(a, 0.4, 0.5), b => Assert.InRange(b, 0.8, 0.9));

    [Fact]
    public void OnlyWhatPoursOrSpreads_IsOneAmount() =>
        Assert.Equal(new[] { Resource.Honey, Resource.Water, Resource.Tallow, Resource.Beeswax, Resource.PineResin }.Order(),
            Items.Resources.Where(r => !r.Value.Discrete).Select(r => r.Key).Order());

    [Fact]
    public void WetFindsAddedToADryPack_LeaveItsTinderDry_AndASavedPackKeepsThemApart()
    {
        var w = Bare(5);
        var pack = Items.Pack(w, P);
        TestKit.ClearResources(pack);
        DryAndWet(pack);
        Assert.Equal([0, 0.5, 0.9], WetLevels(pack));
        Assert.Equal([0, 0.5, 0.9], WetLevels(Items.Pack(TestWorlds.Load(Save.ToJson(w)), P)));
        Assert.Equal("3 handfuls of tinder: 1 dry; 2 at 50–90% wet", Names.Held(pack, Resource.Tinder));
    }

    [Fact]
    public void AStrike_SpendsTheDriestHandful_AndIsRefusedOnlyWhenNoneIsDryEnough()
    {
        var w = Bare(5);
        var pack = Items.Pack(w, P);
        TestKit.ClearResources(pack);
        pack.Gear.Add(Items.Make("fire_striker"));
        TestKit.GivePieces(pack, Resource.Stick, 6);
        DryAndWet(pack);
        var strike = Verbs.At(w, P).All.Select(v => v.Activity).OfType<StartFire>().First(s => s.Tinder == Resource.Tinder);
        Assert.Null(Sim.Refusal(w, strike));
        Sim.Step(w, strike, 1);
        AssertOnlyTheWetAreLeft(pack);
        w.Fires.Clear(); // whether it caught or not
        Assert.Contains("too wet", Sim.Refusal(w, strike)?.Reason);
    }

    /// Embers take a strike's worth: one handful, the driest, however heavy.
    [Fact]
    public void Embers_TakeTheDriestHandful()
    {
        var w = Bare(5);
        var pack = Items.Pack(w, P);
        TestKit.ClearResources(pack);
        DryAndWet(pack);
        w.Fires[new FireId(w.NextFireId++)] = new FireState
        {
            Tile = w.Agent(P).Tile,
            Pit = PitType.Open,
            HasEmbers = true,
            EmberHoursRemaining = 1,
            EmberDurationHours = 1,
            EmberStartTempF = 600,
        };
        Sim.Step(w, new AddFuel(P, Resource.Tinder, 0.05), 1);
        AssertOnlyTheWetAreLeft(pack);
    }

    /// A handful is loose, whatever it weighs: only wood soaks and dries by its thickness.
    [Fact]
    public void AHandfulOfTinder_DriesAtTheWeathersPace_AndALogSlowerThanAStick()
    {
        Assert.Equal(1, Wetness.PaceFactor(Resource.Tinder, 0.05));
        Assert.Equal(1, Wetness.PaceFactor(Resource.BirchBark, 0.05));
        Assert.True(Wetness.PaceFactor(Resource.PineBranch, 2.5) < Wetness.PaceFactor(Resource.Stick, 0.3));
    }

    [Theory]
    [InlineData(Resource.Tinder, 0.05, new[] { 0.05 })]
    [InlineData(Resource.Tinder, 0.02, new[] { 0.04 })] // less than a handful is raised to one
    [InlineData(Resource.Tinder, 0.2, new[] { 0.0667, 0.0667, 0.0667 })]
    [InlineData(Resource.Tinder, 0.0, new double[0])]
    [InlineData(Resource.Peat, 2.0, new[] { 2.0 })]
    public void AWeight_SplitsIntoTheFewestEvenPieces(Resource r, double kg, double[] pieces) =>
        Assert.Equal(pieces, Items.Split(r, kg).Select(p => Math.Round(p, 4)));

    [Fact]
    public void EveryWeight_SplitsIntoPiecesOfItsKind_LosingNone()
    {
        foreach (var (r, def) in Items.Resources.Where(x => x.Value.Discrete && x.Value.MaxPieceKg >= 2 * x.Value.MinPieceKg))
            for (double kg = def.MinPieceKg; kg < def.MaxPieceKg * 5; kg += def.MinPieceKg / 3)
            {
                var pieces = Items.Split(r, kg);
                Assert.Equal(kg, pieces.Sum(), 9);
                Assert.All(pieces, p => Assert.InRange(p, def.MinPieceKg - 1e-9, def.MaxPieceKg + 1e-9));
            }
    }

    /// Setting out with more than its kit, an NPC leaves the wettest tinder on the pile and keeps the driest.
    [Fact]
    public void AnNpcSettingOut_LeavesItsWettestTinderAtCamp()
    {
        var (w, npc, camp) = NpcKitTests.Alone(NpcKitTests.Sticks);
        var pack = TestKit.MindOf(npc).Pack;
        TestKit.Give(pack, Resource.Water, 1);
        TestKit.Give(pack, Resource.Nuts, 0.1);
        pack.Gear.Add(Items.Make("fire_striker"));
        for (int i = 0; i < 6; i++) Items.AddPiece(pack, Resource.Tinder, 0.05, Wet(0.9));
        for (int i = 0; i < 5; i++) Items.AddPiece(pack, Resource.Tinder, 0.05);
        for (int i = 0; i < 120 && npc.Tile == camp; i++) Sim.Advance(w, 1);
        Assert.NotEqual(camp, npc.Tile);
        Assert.True(Items.Count(pack, Resource.Tinder) == 5, Names.Held(pack, Resource.Tinder));
        Assert.All(WetLevels(pack), wet => Assert.InRange(wet, 0, 0.2));
    }

    /// Handfuls of unlike weight: the soaked ones are the heavier, and still every one of them stays behind.
    [Fact]
    public void AnNpcSettingOut_LeavesItsHeavierWetTinder_NotADryHandful()
    {
        var (w, npc, camp) = NpcKitTests.Alone(NpcKitTests.Sticks);
        var pack = TestKit.MindOf(npc).Pack;
        TestKit.Give(pack, Resource.Water, 1);
        TestKit.Give(pack, Resource.Nuts, 0.1);
        pack.Gear.Add(Items.Make("fire_striker"));
        for (int i = 0; i < 2; i++) Items.AddPiece(pack, Resource.Tinder, 0.08, Wet(0.9));
        for (int i = 0; i < 5; i++) Items.AddPiece(pack, Resource.Tinder, 0.05);
        for (int i = 0; i < 120 && npc.Tile == camp; i++) Sim.Advance(w, 1);
        Assert.NotEqual(camp, npc.Tile);
        Assert.True(Items.Count(pack, Resource.Tinder) == 5, Names.Held(pack, Resource.Tinder));
        Assert.All(WetLevels(pack), wet => Assert.InRange(wet, 0, 0.2));
    }

    /// A deeper cache gives more kilos than its rolls alone, now that its nuts and berries come by the handful.
    [Fact]
    public void ALootScaleAboveOne_AddsToTheKilosOfWhatComesInPieces()
    {
        double MeanKg(double scale) => Enumerable.Range(0, 400).Average(i =>
            Pools.RollLoot([new LootRoll(1, Resource.Nuts, [0.5, 0.5])], Rng.ForSystem(i, "scale"), scale).Items.Sum(x => x.Units * x.KgPerUnit));
        Assert.Equal(0.5, MeanKg(1), 0.05);
        Assert.Equal(0.5 * 2 * 2, MeanKg(2), 0.1);
    }

    /// Moss, amadou and usnea are remedies as they are found, whatever their form: a bleeding NPC knows to look for them.
    [Fact]
    public void ABleedingNpcWithNoDressing_GathersMoss()
    {
        var (w, npc, camp) = NpcKitTests.Alone(NpcKitTests.Sticks);
        w.PoolCache![camp] = [new ForagePool("forage", 1.0, [new(Resource.SphagnumMoss, 60, 0.1, 0.2)])];
        TestKit.Observe(w, npc);
        Body.Damage(npc.Body, new DamageInfo(0.4, DamageType.Sharp, BodyTarget.LeftArm), Rng.ForSystem(1, "npc-cut"));
        var events = new List<WorldEvent>();
        for (int i = 0; i < 240 && !events.Any(e => e is UsedRemedy); i++) events.AddRange(Sim.Advance(w, 1));
        Assert.True(events.Any(e => e is UsedRemedy { Remedy: Resource.SphagnumMoss }), string.Join("\n", events));
    }
}
