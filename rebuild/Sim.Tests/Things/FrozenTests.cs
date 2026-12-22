namespace Survival.Tests;

/// Meat, fish and carcasses freeze in the cold and thaw in the warm, and frozen meat doesn't spoil (#434; spec
/// 2026-11-30-item-effects.md, "Frozen"): a Frozen effect on each piece and carcass, stepped every world minute.
public class FrozenTests
{
    static readonly AgentId P = AgentId.Player;
    static readonly WeatherSample Mild = new(0, WeatherCondition.Cloudy, 5, 0.1, 0, 0.8, WindDirection.North);

    static HeldEffect[] FrozenAt(double level) => [new(EffectKind.Frozen, level, false)];

    static double Frozen(Inventory inv, Resource r) => Assert.Single(Items.PiecesOf(inv, r)).Severity(EffectKind.Frozen);

    static double Spoiling(Inventory inv, Resource r) => Assert.Single(Items.PiecesOf(inv, r)).Severity(EffectKind.Spoiling);

    /// Celsius for a temperature in Fahrenheit.
    static double C(double f) => (f - 32) * 5 / 9;

    [Fact]
    public void AHalfKiloCut_CarriedAtZeroF_FreezesThroughInAboutAnHour()
    {
        var w = MakeTests.Noon(out var pack, C(0));
        Items.AddPiece(pack, Resource.RawMeat, 0.5);
        Sim.Advance(w, 30);
        Assert.InRange(Frozen(pack, Resource.RawMeat), 0.4, 0.6);
        Sim.Advance(w, 40);
        Assert.Equal(1, Frozen(pack, Resource.RawMeat));
    }

    /// Spec story 28: conduction scales with size squared, so a big carcass takes days where a cut takes an hour.
    [Fact]
    public void A300KgCarcass_AtZeroF_TakesDaysToFreezeThrough()
    {
        var w = MakeTests.Noon(out _, C(0));
        var bull = Carcasses.Create(w, Map.Of(w).Camp, "Bull", BodyState.Create(BodyKind.Quadruped, 300, 0.15, 0.6), w.Minute);
        Sim.Advance(w, 24 * 60);
        Assert.InRange(Effects.Severity(bull.Effects, EffectKind.Frozen), 0.05, 0.5);
        Sim.Advance(w, 2 * 24 * 60);
        Assert.True(Effects.Severity(bull.Effects, EffectKind.Frozen) < 1);
        Sim.Advance(w, 7 * 24 * 60);
        Assert.Equal(1, Effects.Severity(bull.Effects, EffectKind.Frozen));
    }

    [Fact]
    public void ASmallCut_FreezesThroughFaster_ThanABigCarcass_InTheSameAir()
    {
        var w = MakeTests.Noon(out _, -10);
        var camp = Map.Of(w).Camp;
        Items.AddPiece(Items.PileAt(w, camp), Resource.RawMeat, 0.2);
        var caribou = Carcasses.Create(w, camp, "Caribou", BodyState.Create(BodyKind.Quadruped, 124, 0.15, 0.6), w.Minute);
        Sim.Advance(w, 2 * 60);
        double cut = Frozen(w.Tiles[camp].Pile!, Resource.RawMeat), carcass = Effects.Severity(caribou.Effects, EffectKind.Frozen);
        Assert.True(carcass > 0 && cut > carcass, $"cut {cut}, carcass {carcass}");
    }

    [Fact]
    public void FrozenMeat_DoesNotSpoil_AndAnHourAboveFreezing_BarelyChangesIt()
    {
        var cold = MakeTests.Noon(out var coldPack, -10);
        Items.AddPiece(coldPack, Resource.RawMeat, 0.3, FrozenAt(1));
        Sim.Advance(cold, 24 * 60);
        Assert.Equal(0, Spoiling(coldPack, Resource.RawMeat));
        Assert.Equal(1, Frozen(coldPack, Resource.RawMeat));

        var thaw = MakeTests.Noon(out var pack, 5);
        Items.AddPiece(pack, Resource.RawMeat, 0.3, FrozenAt(1));
        var fresh = MakeTests.Noon(out var freshPack, 5);
        Items.AddPiece(freshPack, Resource.RawMeat, 0.3);
        Sim.Advance(thaw, 60);
        Sim.Advance(fresh, 60);
        double thawing = Spoiling(pack, Resource.RawMeat), unfrozen = Spoiling(freshPack, Resource.RawMeat);
        Assert.True(thawing > 0 && thawing < 0.25 * unfrozen, $"thawing {thawing}, never frozen {unfrozen}");
        Assert.InRange(Frozen(pack, Resource.RawMeat), 0.5, 0.99);
    }

    /// #126's criterion: through the same thaw, the pit's insulation keeps its meat frozen longer than a bag hung in the
    /// open.
    [Fact]
    public void OnTheSameDay_MeatInAStonePit_StaysFrozenLonger_ThanMeatInAHungBag()
    {
        var w = MakeTests.Noon(out _, 4);
        var camp = Map.Of(w).Camp;
        var pit = w.Caches[Caches.Place(w, camp, CacheKind.StonePit)].Contents;
        var bag = w.Caches[Caches.Place(w, camp, CacheKind.TreeHung)].Contents;
        Items.AddPiece(pit, Resource.RawMeat, 0.5, FrozenAt(1));
        Items.AddPiece(bag, Resource.RawMeat, 0.5, FrozenAt(1));
        Sim.Advance(w, 3 * 60);
        double inPit = Frozen(pit, Resource.RawMeat), inBag = Frozen(bag, Resource.RawMeat);
        Assert.True(inPit > inBag, $"pit {inPit}, hung bag {inBag}");
        Assert.True(Spoiling(pit, Resource.RawMeat) < Spoiling(bag, Resource.RawMeat));
    }

    // ---- frozen slows, never refuses ----

    [Fact]
    public void EatingAFrozenCut_TakesLonger_CostsTheBodyWarmth_AndIsNotRefused()
    {
        (Verb Eat, double KcalAfterAMinute, int Minutes) Meal(bool frozen)
        {
            World Laid(out Verb eat)
            {
                var w = MakeTests.Noon(out var pack, -10);
                Items.AddPiece(pack, Resource.RawMeat, 0.4, frozen ? FrozenAt(1) : []);
                eat = Verbs.At(w, P).Pack.Single(v => v.Activity is Eat);
                return w;
            }
            var w = Laid(out var eat);
            Sim.Step(w, eat.Activity, 1);
            double kcal = w.Agent(P).Body.CaloriesKcal;
            var whole = Laid(out _);
            var step = Sim.Step(whole, eat.Activity, 4 * 60);
            Assert.Single(step.Events.OfType<Ate>());
            Assert.Equal(0, Items.Have(Items.Pack(whole, P), Resource.RawMeat));
            return (eat, kcal, step.MinutesElapsed);
        }
        var (frozenEat, frozenKcal, frozenMinutes) = Meal(frozen: true);
        var (thawedEat, thawedKcal, thawedMinutes) = Meal(frozen: false);
        Assert.Equal(Work.EatMinutes, thawedEat.Minutes);
        Assert.Equal(thawedEat.Minutes, thawedMinutes);
        Assert.True(frozenEat.Minutes > thawedEat.Minutes, $"{frozenEat.Minutes} against {thawedEat.Minutes}");
        Assert.Equal(frozenEat.Minutes, frozenMinutes);
        Assert.True(frozenKcal < thawedKcal - 20, $"{frozenKcal} against {thawedKcal}");
    }

    [Fact]
    public void EachEatChip_CarriesTheTimeOfItsOwnPiece_NotTheDefaultPicks()
    {
        var w = MakeTests.Noon(out var pack, -10);
        Items.AddPiece(pack, Resource.RawMeat, 0.3, FrozenAt(1));
        Items.AddPiece(pack, Resource.RawMeat, 0.5);
        var eat = Verbs.At(w, P).Pack.Single(v => v.Activity is Eat);
        Assert.Equal(2, eat.Variants!.Count);
        foreach (var way in eat.Variants) Assert.Equal(Work.EatMinutesFor(pack, (Eat)way.Activity), way.Minutes);
        Assert.Equal(Work.EatMinutes, eat.Variants.Single(x => x.Label.Contains("0.5 kg")).Minutes);
        Assert.True(eat.Variants.Single(x => x.Label.Contains("0.3 kg")).Minutes > Work.EatMinutes);
    }

    [Fact]
    public void ThePieceAPutOnWouldTake_SetsItsWorkFactor_BeforeItIsOn()
    {
        var cook = Recipes.Get("cook_meat");
        var pack = new Inventory();
        Items.AddPiece(pack, Resource.RawMeat, 0.4, FrozenAt(1));
        double frozen = Stations.WorkFactorIfPut(pack, cook);
        Assert.True(frozen > 1, $"{frozen}");
        var thawed = new Inventory();
        Items.AddPiece(thawed, Resource.RawMeat, 0.4);
        Assert.Equal(1, Stations.WorkFactorIfPut(thawed, cook));
        Assert.Single(Items.PiecesOf(pack, Resource.RawMeat));
    }

    [Fact]
    public void ButcheringIsSlowerByHowFrozenTheCarcassIs()
    {
        var w = MakeTests.Noon(out _, -10);
        var c = Carcasses.Create(w, Map.Of(w).Camp, "Caribou", BodyState.Create(BodyKind.Quadruped, 124, 0.15, 0.6), w.Minute);
        Assert.Equal(1, Carcasses.FrozenTimeFactor(c));
        c.Effects = FrozenAt(0.5);
        double half = Carcasses.FrozenTimeFactor(c);
        c.Effects = FrozenAt(1);
        double through = Carcasses.FrozenTimeFactor(c);
        Assert.True(1 < half && half < through, $"half {half}, through {through}");
    }

    static FireId Pit(World w)
    {
        var id = new FireId(w.NextFireId++);
        var f = new FireState { Tile = Map.Of(w).Camp, Pit = PitType.Open };
        f.BurningKg[Resource.BirchFirewood] = 5;
        w.Fires[id] = f;
        return id;
    }

    [Fact]
    public void CookingAFrozenCut_TakesLonger_AndWhatComesOffIsNotFrozen()
    {
        (World, FireId, long?) PutOn(bool frozen)
        {
            var w = TestWorlds.Bare(17);
            w.FixedWeather = Mild;
            TestKit.ClearResources(Items.Pack(w, P));
            var pit = Pit(w);
            Items.AddPiece(Items.Pack(w, P), Resource.RawMeat, 0.4, frozen ? FrozenAt(1) : []);
            Sim.Advance(w, 1);
            Assert.Equal(1, Sim.Step(w, new PutOn(P, "cook_meat"), 1).MinutesElapsed);
            return (w, pit, Stations.Forecast(w, pit, Stations.At(w, pit).Working.Single()));
        }
        var (fw, fpit, frozenFinish) = PutOn(frozen: true);
        var (_, _, thawedFinish) = PutOn(frozen: false);
        Assert.True(frozenFinish > thawedFinish, $"{frozenFinish} against {thawedFinish}");
        Sim.Advance(fw, (int)(frozenFinish!.Value - fw.Minute));
        var ready = Stations.At(fw, fpit).Ready;
        Assert.Equal(0, Frozen(ready, Resource.CookedMeat));
    }

    // ---- what the player reads ----

    [Fact]
    public void ThePackLine_ReadsPercentFrozen()
    {
        var one = new Inventory();
        Items.AddPiece(one, Resource.RawMeat, 0.3, [new(EffectKind.Spoiling, 0.1, false), new(EffectKind.Frozen, 0.6, false)]);
        Assert.Equal("1 cut of raw meat, 10% spoiled, 60% frozen", Names.Held(one, Resource.RawMeat));
    }

    [Fact]
    public void TheCarcassLine_ShowsHowFrozenItIs()
    {
        var w = MakeTests.Noon(out _, -15);
        Carcasses.Create(w, Map.Of(w).Camp, "Hare", BodyState.Create(BodyKind.Quadruped, 2.06, 0.1, 0.5), w.Minute);
        Sim.Advance(w, 30);
        var line = Verbs.At(w, P).LocationFeatures.Single(f => f.LocationFeature.Kind == LocationFeatureKind.Carcass);
        Assert.Contains(line.Conditions, c => c.Name.EndsWith("% frozen") && !c.Blocking);
    }

    // ---- frozen goes where the meat goes ----

    [Fact]
    public void MeatCutFromAFrozenCarcass_StartsAsFrozenAsTheCarcass_AndSoDoesTheHide_ButNotTheBone()
    {
        var w = MakeTests.Noon(out _, -10);
        var hare = Carcasses.Create(w, Map.Of(w).Camp, "Hare", BodyState.Create(BodyKind.Quadruped, 2.06, 0.1, 0.5), w.Minute);
        hare.Effects = FrozenAt(0.7);
        Carcasses.Cut(hare, 1e6, hasCuttingTool: true, handsImpaired: false, ButcherMode.Careful);
        var ready = Carcasses.TakeReady(hare);
        Assert.All(Items.PiecesOf(ready, Resource.RawMeat), p => Assert.Equal(0.7, p.Severity(EffectKind.Frozen)));
        Assert.All(Items.PiecesOf(ready, Resource.Hide), p => Assert.Equal(0.7, p.Severity(EffectKind.Frozen)));
        Assert.All(Items.PiecesOf(ready, Resource.Bone), p => Assert.Equal(0, p.Severity(EffectKind.Frozen)));
    }

    /// Cut but not yet taken, a carcass's meat is the carcass's weight: it freezes as a thing of that weight would.
    [Fact]
    public void ACutCarcasssWaitingMeat_FreezesAsAPieceOfItsWeight()
    {
        var w = MakeTests.Noon(out _, -10);
        var camp = Map.Of(w).Camp;
        var hare = Carcasses.Create(w, camp, "Hare", BodyState.Create(BodyKind.Quadruped, 2.06, 0.1, 0.5), w.Minute);
        Carcasses.Cut(hare, 1e6, hasCuttingTool: true, handsImpaired: false, ButcherMode.Careful);
        double kg = Carcasses.TotalRemainingKg(hare) + hare.Pending.Values.Sum();
        Assert.True(kg > 0.5, $"{kg} kg waiting");
        double airF = ItemEffects.StandingAir(w, camp).HeatedAirF;
        Sim.Advance(w, 20);
        double insulation = Shelters.CoverNow(w, camp, stationary: true).InsulationLevel;
        Assert.Equal(CarcassRot.FrozenPerHour(airF, kg, insulation) * 20 / 60, Carcasses.Frozen(hare), 3);
    }

    [Fact]
    public void ASavedAndLoadedFrozenPiece_AndCarcass_KeepTheirFrozen()
    {
        var w = MakeTests.Noon(out var pack);
        Items.AddPiece(pack, Resource.RawMeat, 0.3, FrozenAt(0.45));
        var c = Carcasses.Create(w, Map.Of(w).Camp, "Hare", BodyState.Create(BodyKind.Quadruped, 2.06, 0.1, 0.5), w.Minute);
        c.Effects = FrozenAt(0.8);
        var loaded = TestWorlds.Load(Save.ToJson(w));
        Assert.Equal(Items.PiecesOf(pack, Resource.RawMeat), Items.PiecesOf(Items.Pack(loaded, P), Resource.RawMeat));
        Assert.Equal(c.Effects, Assert.Single(loaded.Tiles[Map.Of(loaded).Camp].Carcasses!).Effects);
    }
}
