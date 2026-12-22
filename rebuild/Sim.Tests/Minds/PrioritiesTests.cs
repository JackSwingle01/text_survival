namespace Survival.Tests;

/// The player-facing reader of the stat priorities (Priorities.Of): the same priority functions the NPC ranks by, with no
/// hysteresis, read off the person as they are. The UI's alerts show its Critical stats.
public class PrioritiesTests
{
    /// A camp's store is wanted only once below its lower line, and, while a plan sees to it, until it is full.
    [Theory]
    [InlineData(0.6, false, Priority.None)]
    [InlineData(0.4, false, Priority.Want)]
    [InlineData(0.8, true, Priority.Want)]
    [InlineData(1.0, true, Priority.None)]
    public void AStore_IsAWantBelowItsLowerLine_AndSeenToUntilFull(double heldShare, bool seeingTo, Priority wanted)
    {
        Assert.InRange(Priorities.StockWantedPct, 0.41, 0.59);
        Assert.Equal(wanted, Priorities.StockPriority(heldShare * Npc.WaterStockL, Npc.WaterStockL, seeingTo));
    }

    [Fact]
    public void Of_ReadsEachStatsPriority_OffThePersonAsTheyAre()
    {
        var w = TestWorlds.Bare(17);
        var p = w.Agent(AgentId.Player);
        TestKit.Remove(Items.Pack(w, AgentId.Player), Resource.Water);
        var b = p.Body;
        (b.CoreTempF, b.HydrationMl, b.SleepDebtMinutes) = (98.6, 0.95 * Body.MaxHydrationMl, 0);
        var fine = Priorities.Of(w, AgentId.Player);
        Assert.Equal(Priority.None, fine.Warmth);
        Assert.Equal(Priority.None, fine.Rest);

        (b.CoreTempF, b.HydrationMl, b.SleepDebtMinutes) = (Priorities.HypothermiaCoreF - 0.5, 0.4 * Body.MaxHydrationMl, 20 * 60);
        var bad = Priorities.Of(w, AgentId.Player);
        Assert.Equal(Priority.Critical, bad.Warmth);
        Assert.Equal(Priority.Need, bad.Water);
        Assert.Equal(Priority.Need, bad.Rest);
        Assert.Equal(Priority.Critical, bad[Stat.Warmth]);
    }

    [Theory]
    [InlineData(98.6, false, 30.0, 300, false, Priority.None)]
    [InlineData(98.6, false, 20.0, 300, false, Priority.None)]   // tonight's 16 h in: the spare beyond is the fuel store's
    [InlineData(98.6, false, 4.0, 300, false, Priority.Want)]    // tonight's fuel short, with the light to gather it: a stock
    [InlineData(98.6, false, 4.0, 90, false, Priority.Need)]     // less light left than the gathering takes
    [InlineData(98.6, false, 4.0, 0, false, Priority.Need)]      // dark
    [InlineData(98.6, true, 4.0, 300, true, Priority.Need)]      // a plan at Need holds it until tonight is covered
    [InlineData(97.4, false, 30.0, 300, false, Priority.Need)]
    [InlineData(97.6, true, 30.0, 300, false, Priority.Need)]    // seeing to it: held to the satisfied line
    [InlineData(97.6, false, 30.0, 300, false, Priority.None)]
    [InlineData(95.0, false, 30.0, 300, false, Priority.Critical)]
    public void Warmth(double coreF, bool seeing, double fuelHours, double lightLeftMinutes, bool needHeld, Priority priority) =>
        Assert.Equal(priority, Priorities.WarmthPriority(coreF, seeing, fuelHours, tonightHours: 16, lightLeftMinutes, gatheringMinutes: 120, needHeld));

    /// Off the body alone: the light left is the day's loss still to come, a Want while it would carry the body to the Need line.
    [Theory]
    [InlineData(0.15, false, 2.0, Priority.Critical)]
    [InlineData(0.40, false, 2.0, Priority.Need)]
    [InlineData(0.80, true, 2.0, Priority.Need)]
    [InlineData(0.80, false, 2.0, Priority.None)]
    [InlineData(0.55, false, 8.0, Priority.Want)] // the day's loss takes it to the Need line before dark
    [InlineData(0.55, false, 0.0, Priority.None)] // at night there is no day's loss to come
    public void Water(double hydrationPct, bool seeing, double lightLeftHours, Priority priority) =>
        Assert.Equal(priority, Priorities.WaterPriority(hydrationPct, seeing, lightLeftHours));

    /// The pack decides how a need is met, not how urgent it is: hungry, with food and without, the same Need.
    [Fact]
    public void Food_ReadsTheSame_WithAndWithoutFoodInThePack()
    {
        var w = TestWorlds.Bare(17);
        var pack = Items.Pack(w, AgentId.Player);
        var b = w.Agent(AgentId.Player).Body;
        b.CaloriesKcal = 0.2 * Body.CaloriesCapacityKcal(b);
        TestKit.ClearResources(pack);
        var without = Priorities.Of(w, AgentId.Player).Food;
        TestKit.Give(pack, Resource.Berries, 2);
        TestKit.Give(pack, Resource.CookedMeat, 2);
        Assert.Equal(Priority.Need, without);
        Assert.Equal(without, Priorities.Of(w, AgentId.Player).Food);
    }

    /// Thirst reads the same with 3 L carried and with none.
    [Theory]
    [InlineData(0.30)]
    [InlineData(0.55)]
    [InlineData(0.80)]
    [InlineData(0.95)]
    public void Water_ReadsTheSame_WithAndWithoutWaterInThePack(double hydrationPct)
    {
        var w = TestWorlds.Bare(17);
        var pack = Items.Pack(w, AgentId.Player);
        w.Agent(AgentId.Player).Body.HydrationMl = hydrationPct * Body.MaxHydrationMl;
        TestKit.Remove(pack, Resource.Water);
        var without = Priorities.Of(w, AgentId.Player).Water;
        TestKit.Give(pack, Resource.Water, 3);
        Assert.Equal(without, Priorities.Of(w, AgentId.Player).Water);
    }

    /// One ladder: a player and a fresh NPC (no plan to see to) sharing a body read the same priorities. Warmth is
    /// the NPC's own, the camp's fire forecast, so it is left out; its camp holds its water and food stocks, so water and food are the body's.
    [Theory]
    [InlineData(0.95, 0.9, 2.0)]
    [InlineData(0.55, 0.2, 17.0)]
    [InlineData(0.40, 0.5, 20.0)]
    [InlineData(0.10, 0.0, 40.0)]
    public void APlayerAndAnNpc_WithTheSameBody_ReadTheSamePriorities(double hydrationPct, double kcalPct, double debtHours)
    {
        var w = TestWorlds.Bare(17);
        var player = w.Agent(AgentId.Player);
        var npc = w.Agent(Npc.Spawn(w, player.Tile));
        var b = player.Body;
        (b.HydrationMl, b.CaloriesKcal, b.SleepDebtMinutes, b.FatKg) =
            (hydrationPct * Body.MaxHydrationMl, kcalPct * Body.CaloriesCapacityKcal(b), debtHours * 60, Body.BaselineFatPct * b.WeightKg);
        npc.Members[0] = b;
        (npc.Mind).TargetFatKg = b.FatKg;
        TestKit.Give(Items.PileAt(w, npc.Tile), Resource.Water, Npc.WaterStockL);
        TestKit.Give(Items.PileAt(w, npc.Tile), Resource.Berries, Npc.FoodStockKcal / Items.Resources[Resource.Berries].KcalPerKg + 1);
        Minds.Decide(w, npc, []);
        var decided = (npc.Mind).LastDecision!.Ranked;
        var read = Priorities.Of(w, AgentId.Player);
        foreach (var stat in Enum.GetValues<Stat>().Where(s => s != Stat.Warmth))
            Assert.Equal((stat, read[stat]), (stat, decided.FirstOrDefault(x => x.Goal == Goals.Of(stat)).Priority));
    }

    /// A Want from a waking day of sleep debt (16 h), a Need once tiredness begins (18 h), Critical where a body may
    /// collapse (36 h); seen to, a Need above a waking day and a Want until repaid.
    [Theory]
    [InlineData(15.9, false, Priority.None)]
    [InlineData(16, false, Priority.Want)]
    [InlineData(17.9, false, Priority.Want)]
    [InlineData(18, false, Priority.Need)]
    [InlineData(35.9, false, Priority.Need)]
    [InlineData(36, false, Priority.Critical)]
    [InlineData(4, true, Priority.Want)]
    [InlineData(9, true, Priority.Want)]
    [InlineData(16.1, true, Priority.Need)]
    [InlineData(0, true, Priority.None)]
    public void Rest(double debtHours, bool seeing, Priority priority) =>
        Assert.Equal(priority, Priorities.RestPriority(SpeciesTable.Of(Species.Human), debtHours * 60, seeing));

    /// A 4 h sleeper's waking day (20 h) is longer than its onset (18 h): seeing to rest must still hold Need below the onset.
    [Theory]
    [InlineData(17, true, Priority.Need)]
    [InlineData(15.9, true, Priority.Want)]
    [InlineData(17, false, Priority.None)]
    [InlineData(18, false, Priority.Need)]
    public void Rest_ForAFourHourSleeper_HoldsNeedBelowTheOnsetWhileSeeingTo(double debtHours, bool seeing, Priority priority) =>
        Assert.Equal(priority, Priorities.RestPriority(SpeciesTable.Of(Species.Caribou), debtHours * 60, seeing));

    [Fact]
    public void Food_UnderTheFloorIsNeed_StarvingIsCritical()
    {
        var b = BodyState.BaselineHuman();
        double target = b.FatKg;
        Assert.Equal(Priority.Want, Priorities.FoodPriority(b, Species.Human, target, false));
        b.CaloriesKcal = 0;
        Assert.Equal(Priority.Need, Priorities.FoodPriority(b, Species.Human, target, false)); // stomach empty
        b.CaloriesKcal = 1500;
        b.FatKg = 0.09 * b.WeightKg; // under the 10% floor: weeks of reserve, Need
        Assert.Equal(Priority.Need, Priorities.FoodPriority(b, Species.Human, b.FatKg, false));
        b.MuscleKg = (Priorities.StarvingMuscleOfFreshPct - 0.01) * SpeciesTable.FreshMuscleKg(Species.Human, b); // wasted, but fed today
        Assert.Equal(Priority.Need, Priorities.FoodPriority(b, Species.Human, b.FatKg + 1, false));
        b.CaloriesKcal = 0;
        Assert.True(Priorities.Starving(b, Species.Human));
        Assert.Equal(Priority.Critical, Priorities.FoodPriority(b, Species.Human, b.FatKg, false));
    }

    /// Sated, fat at its target and the stomach fed: food is None, as water is once it lasts the day. Either one short brings back the Want.
    [Fact]
    public void Food_FedAtItsTargetFat_IsNone_AndEitherShortIsAWant()
    {
        var b = BodyState.BaselineHuman();
        double capacity = Body.CaloriesCapacityKcal(b);
        b.CaloriesKcal = Priorities.FedPct * capacity;
        Assert.Equal(Priority.None, Priorities.FoodPriority(b, Species.Human, b.FatKg, false));
        Assert.Equal(Priority.None, Priorities.FoodPriority(b, Species.Human, b.FatKg - 0.5, false)); // over its target
        Assert.Equal(Priority.Want, Priorities.FoodPriority(b, Species.Human, b.FatKg + 0.01, false)); // fat just short
        b.CaloriesKcal = Priorities.FedPct * capacity - 1;
        Assert.Equal(Priority.Want, Priorities.FoodPriority(b, Species.Human, b.FatKg, false)); // the stomach short of fed
    }

    /// A Need met gives way to None, not to a Want held: past the satisfied line and fed, a sated body has nothing to see to.
    [Fact]
    public void Food_ANeedSeenTo_HoldsToTheSatisfiedLine_ThenIsNoneWhenSated()
    {
        var b = BodyState.BaselineHuman();
        b.CaloriesKcal = Body.CaloriesCapacityKcal(b);
        double target = b.FatKg + 0.5 * Priorities.SatisfiedShortfallKcal / Body.KcalPerKgFat;
        Assert.Equal(Priority.Want, Priorities.FoodPriority(b, Species.Human, target, seeingTo: true));
        Assert.Equal(Priority.None, Priorities.FoodPriority(b, Species.Human, b.FatKg, seeingTo: true));
    }

    /// With fat at its target: Need exactly while the hunger pang is felt.
    [Fact]
    public void Food_IsANeed_ExactlyWhenTheHungerPangIsFelt()
    {
        var b = BodyState.BaselineHuman();
        double capacity = Body.CaloriesCapacityKcal(b);
        for (double kcal = capacity; kcal >= 0; kcal -= capacity / 1000)
        {
            b.CaloriesKcal = kcal;
            bool need = Priorities.FoodPriority(b, Species.Human, b.FatKg, seeingTo: false) == Priority.Need;
            Assert.True(need == Deprivations.Has(b, Deprivation.Hungry), $"{kcal:0} kcal: need {need}, pang {Deprivations.Severity(b, Deprivation.Hungry):0.000}");
        }
        b.CaloriesKcal = 0.30 * capacity - 1;
        Assert.Equal(Priority.Need, Priorities.FoodPriority(b, Species.Human, b.FatKg, false));
    }

    /// RoseToNeed spells out every goal; this holds it to Goals, which a new goal is added to.
    [Fact]
    public void AGoalRoseToNeed_ExactlyWhenOneOfGoalsDid()
    {
        var rng = TestKit.TestRng();
        Priority Any() => (Priority)rng.NextInt(4);
        GoalPriorities Drawn() => new(new(Any(), Any(), Any(), Any(), Any(), Any(), Any()), Any(), Any(), Any(), Any(), Any(),
            rng.NextInt(2) == 0 ? null : (rng.NextInt(2) == 0 ? Goal.Water : Goal.Food) with { Asked = true }, Any());
        var calm = new GoalPriorities(default);
        int rose = 0;
        for (int i = 0; i < 4000; i++)
        {
            var (then, now) = (Drawn(), Drawn());
            if (i % 2 == 0) now = calm with { Stats = calm.Stats with { Dirty = Any() }, March = Any() };
            bool expected = now.Goals.Any(g => now[g] >= Priority.Need && now[g] > then[g]);
            Assert.Equal(expected, now.RoseToNeed(then));
            if (expected) rose++;
        }
        Assert.InRange(rose, 1, 3999);
    }
}
