namespace Survival.Tests;

/// Remedies are items, used the way food is eaten; a dressing goes on one open injury (GLOSSARY, Remedy; #346).
public class RemedyTests
{
    static readonly AgentId P = AgentId.Player;

    static World Cut(out Inventory pack, out Injury cut, double amount = 0.4)
    {
        var w = MakeTests.Noon(out pack);
        var body = w.Agent(P).Body;
        Body.Damage(body, new DamageInfo(amount, DamageType.Sharp, BodyTarget.LeftArm), Rng.ForSystem(1, "remedy"));
        cut = body.Regions.SelectMany(r => r.Injuries).Single();
        Assert.True(cut.IsOpen && cut.BleedingLevel > 0, "a cut bleeds from open skin");
        return w;
    }

    static IReadOnlyList<Verb> Dressings(World w) => [.. Verbs.At(w, P).Pack.Where(v => v.Activity is UseRemedy)];

    [Fact]
    public void Juniper_IsNeverOfferedForAWound_ToTheBleedingAndNauseous()
    {
        var w = Cut(out var pack, out _);
        Effects.Set(w.Agent(P).Body, EffectKind.Nauseous, 0.7);
        TestKit.Give(pack, Resource.JuniperBerry, 0.05);
        var use = Assert.Single(Dressings(w)).Activity as UseRemedy;
        Assert.Equal((Resource.JuniperBerry, null), (use!.Remedy, use.Region));
    }

    [Fact]
    public void AMossBandage_IsOffered_AndCutsTheBleedingItShows()
    {
        var w = Cut(out var pack, out var cut);
        TestKit.GivePieces(pack, Resource.MossBandage, 1);
        TestKit.GivePieces(pack, Resource.Stick, 1); // carried, and no remedy
        TestKit.Give(pack, Resource.PlantFiber, 0.1);
        double before = cut.BleedingLevel;

        var verb = Assert.Single(Dressings(w));
        Assert.Equal(Work.DressMinutes, verb.Minutes);
        Assert.Equal(5, Work.DressMinutes);
        Assert.Null(verb.Refused);
        var shown = verb.Remedy!;
        Assert.Equal(before * 0.4, shown.BleedingLevelAfter, 12); // a moss bandage cuts bleeding by 60%
        Assert.Equal(24, shown.DressedHours);

        var step = Sim.Step(w, verb.Activity, verb.Minutes);
        Assert.Equal((Work.Dressed, 5), (step.InterruptedReason, step.MinutesElapsed));
        Assert.Equal(0, Items.Count(pack, Resource.MossBandage));
        Assert.Equal(shown, Assert.Single(step.Events.OfType<UsedRemedy>()).Effect);
        Assert.Equal(Resource.MossBandage, cut.Dressed?.Remedy);
    }

    static void Give(Inventory pack, Resource remedy)
    {
        if (Items.IsDiscrete(remedy)) TestKit.GivePieces(pack, remedy, 1);
        else TestKit.Give(pack, remedy, Remedies.DressingOf(remedy)!.DoseKg!.Value);
    }

    /// Of a full bleed, the share each stops at once, and the hours it stays on (the ticket's table).
    public static TheoryData<Resource, double, double> Table => new()
    {
        { Resource.FibreWrap, 0.3, 12 },
        { Resource.PolyporePoultice, 0.5, 12 },
        { Resource.MossBandage, 0.6, 24 },
        { Resource.SealedBandage, 0.8, 48 },
        { Resource.SphagnumMoss, 0.3, 6 },
        { Resource.Amadou, 0.4, 0 },
    };

    [Theory]
    [MemberData(nameof(Table))]
    public void WhatTheScreenSaysARemedyWouldDo_IsWhatUsingItDoes(Resource remedy, double stanch, double hours)
    {
        var w = Cut(out var pack, out var cut);
        Give(pack, remedy);
        double before = cut.BleedingLevel;
        var verb = Assert.Single(Dressings(w));
        Assert.Equal((before, before * (1 - stanch), hours), (verb.Remedy!.BleedingLevelBefore, verb.Remedy.BleedingLevelAfter, verb.Remedy.DressedHours));

        // One minute: the use, then the minute's clotting, three times as fast if it is dressed.
        Assert.Null(Sim.Step(w, verb.Activity, 1).InterruptedReason);
        double clot = 0.1 / 60 * (hours > 0 ? 3 : 1);
        Assert.Equal(verb.Remedy.BleedingLevelAfter - clot, cut.BleedingLevel, 12);
        Assert.Equal(hours > 0 ? hours * 60 - 1 : null, cut.Dressed?.MinutesLeft);
        Assert.DoesNotContain(remedy, pack.Pieces.Keys.Concat(pack.Amounts.Keys));
    }

    [Fact]
    public void ABodyWithNoBleedingOpenInjury_IsOfferedNoDressing_AndAClosedBleedIsNeverATarget()
    {
        var w = MakeTests.Noon(out var pack);
        TestKit.GivePieces(pack, Resource.SealedBandage, 1);
        Assert.Empty(Dressings(w));

        var body = w.Agent(P).Body;
        Body.Damage(body, new DamageInfo(3, DamageType.Blunt, BodyTarget.LeftLeg), Rng.ForSystem(1, "remedy"));
        var region = body.Regions.Single(r => r.Name == "Left Leg");
        var inside = Assert.Single(region.Injuries);
        Assert.True(!inside.IsOpen && inside.BleedingLevel > 0, "a club that breaks bone bleeds inside");
        Assert.Empty(Dressings(w));
        var refused = Sim.Refusal(w, new UseRemedy(P, Resource.SealedBandage, "Left Leg", 0));
        Assert.EndsWith("takes no dressing", refused?.Reason);
        Assert.Equal(1, Items.Count(pack, Resource.SealedBandage));
    }

    /// A wound that has stopped bleeding still takes a dressing that stays on, to keep it clean (#348); not one that only stanches.
    [Fact]
    public void AnOpenInjuryThatHasStoppedBleeding_IsOfferedOnlyADressingThatStaysOn_NorLessThanADose_NorOnceDressed()
    {
        var w = Cut(out var pack, out var cut);
        TestKit.Give(pack, Resource.SphagnumMoss, 0.03); // under one 50 g dose
        TestKit.Give(pack, Resource.Amadou, 0.02);
        TestKit.GivePieces(pack, Resource.MossBandage, 1);
        var region = w.Agent(P).Body.Regions.Single(r => r.Name == "Left Arm");
        region.Dress(cut, 0, null);
        Assert.True(cut.IsOpen);
        var offered = Assert.Single(Dressings(w));
        Assert.Equal(Resource.MossBandage, ((UseRemedy)offered.Activity).Remedy);
        Assert.Equal("dressed for 24 h", Names.Remedy(offered.Remedy!));
        Assert.EndsWith("has stopped bleeding", Sim.Refusal(w, new UseRemedy(P, Resource.Amadou, "Left Arm", 0))?.Reason);

        region.Dress(cut, 0, new Dressed(Resource.FibreWrap, 60));
        Assert.Empty(Dressings(w));
    }

    [Fact]
    public void ADressingOnOneInjury_LeavesAnothersBleedingUnchanged()
    {
        var w = Cut(out var pack, out var cut);
        var body = w.Agent(P).Body;
        Body.Damage(body, new DamageInfo(0.4, DamageType.Sharp, BodyTarget.RightLeg), Rng.ForSystem(2, "remedy"));
        var other = body.Regions.Single(r => r.Name == "Right Leg").Injuries.Single();
        TestKit.GivePieces(pack, Resource.MossBandage, 1);
        Assert.Equal(2, Dressings(w).Count);
        double otherBefore = other.BleedingLevel;

        Assert.Null(Sim.Step(w, new UseRemedy(P, Resource.MossBandage, "Left Arm", 0), 1).InterruptedReason);
        Assert.NotNull(cut.Dressed);
        Assert.Null(other.Dressed);
        Assert.Equal(otherBefore - 0.1 / 60, other.BleedingLevel, 12);
    }

    [Fact]
    public void TheWorstBleedingIsOfferedFirst()
    {
        var w = Cut(out var pack, out _, amount: 0.1);
        Body.Damage(w.Agent(P).Body, new DamageInfo(0.6, DamageType.Sharp, BodyTarget.RightLeg), Rng.ForSystem(2, "remedy"));
        TestKit.GivePieces(pack, Resource.MossBandage, 1);
        var offered = Dressings(w).Select(v => ((UseRemedy)v.Activity).Region).ToList();
        Assert.Equal(["Right Leg", "Left Arm"], offered);
    }

    static (BodyState Body, Injury Cut) ACut(Resource? dressing)
    {
        var body = BodyState.Create(BodyKind.Human, 68, 0.12, 0.38);
        Body.Damage(body, new DamageInfo(0.6, DamageType.Sharp, BodyTarget.LeftArm), Rng.ForSystem(1, "remedy"));
        var region = body.Regions.Single(r => r.Name == "Left Arm");
        var cut = region.Injuries.Single();
        if (dressing is Resource r) region.Dress(cut, cut.BleedingLevel, new Dressed(r, Remedies.DressingOf(r)!.DressedHours * 60));
        return (body, cut);
    }

    static int MinutesUntil(BodyState body, Func<bool> done, Action? eachMinute = null)
    {
        var rng = Rng.ForSystem(3, "remedy");
        for (int m = 0; m < 7 * 24 * 60; m++)
        {
            if (done()) return m;
            eachMinute?.Invoke();
            Body.TickWounds(body, rng);
        }
        throw new InvalidOperationException("never");
    }

    [Fact]
    public void ADressedInjury_StopsBleedingSooner_AsForecast()
    {
        var (bare, _) = ACut(null);
        var (dressed, _) = ACut(Resource.MossBandage);
        Assert.Equal(Bleeding.Level(bare), Bleeding.Level(dressed));
        double forecastHours = Bleeding.HoursUntilStops(dressed);
        int bareMinutes = MinutesUntil(bare, () => !Bleeding.IsBleeding(bare));
        int dressedMinutes = MinutesUntil(dressed, () => !Bleeding.IsBleeding(dressed));
        Assert.True(dressedMinutes * 2.5 < bareMinutes, $"dressed {dressedMinutes} min, bare {bareMinutes} min");
        Assert.Equal(forecastHours * 60, dressedMinutes, 1.0);
    }

    [Fact]
    public void ADressedInjurys_BleedingForecast_IsWhatTheMinutesDo()
    {
        var (body, _) = ACut(Resource.SphagnumMoss);
        Body.Damage(body, new DamageInfo(9, DamageType.Sharp, BodyTarget.RightLeg), Rng.ForSystem(5, "remedy")); // undressed, longer than the moss lasts
        double forecast = Bleeding.MlPerHourIn(body, 8);
        var rng = Rng.ForSystem(3, "remedy");
        for (int m = 0; m < 8 * 60; m++) Body.TickWounds(body, rng);
        Assert.Equal(forecast, Bleeding.MlPerHour(body), 6);
    }

    [Theory]
    [InlineData(Resource.FibreWrap, false)]
    [InlineData(Resource.PolyporePoultice, false)]
    [InlineData(Resource.MossBandage, false)]
    [InlineData(Resource.SphagnumMoss, false)]
    [InlineData(Resource.SealedBandage, true)]
    public void ADressing_WearsOffAfterItsHours_AWetOneSooner_ExceptTheSealedBandage(Resource remedy, bool staysOn)
    {
        int hours = (int)Remedies.DressingOf(remedy)!.DressedHours;
        var (dry, dryCut) = ACut(remedy);
        Assert.Equal(hours * 60, MinutesUntil(dry, () => dryCut.Dressed == null), 1.0);

        var (wet, wetCut) = ACut(remedy);
        Assert.Equal(hours * 60 * (staysOn ? 1 : 0.5), MinutesUntil(wet, () => wetCut.Dressed == null, () => Effects.Set(wet, EffectKind.Wet, 1)), 1.0);
    }

    [Theory]
    [InlineData("fibre_wrap", Resource.FibreWrap, false)]
    [InlineData("polypore_poultice", Resource.PolyporePoultice, false)]
    [InlineData("moss_bandage", Resource.MossBandage, true)]
    [InlineData("sealed_bandage", Resource.SealedBandage, true)]
    public void EachRecipe_MakesItsRemedyFromItsMakings(string recipe, Resource remedy, bool cutting)
    {
        var r = Recipes.Get(recipe);
        Assert.Equal(MakeCategory.Medicine, r.Category);
        Assert.Equal(cutting ? [Capability.Cutting] : [], r.Tools);
        var w = MakeTests.Noon(out var pack);
        foreach (var m in r.Materials) TestKit.GiveFor(pack, m.AnyOf[0], m);
        if (cutting)
        {
            Assert.Equal("you need something for cutting", Sim.Refusal(w, new Make(P, recipe))?.Reason);
            pack.Gear.Add(Items.Make("flint_knife"));
        }
        var made = Making.Complete(MakeTests.BegunIn(w, recipe), w.Agent(P), r, null, []);
        Assert.Equal(Making.MadeIt, made);
        Assert.Equal(1, Items.Count(pack, remedy));
        Assert.DoesNotContain(pack.Amounts.Keys, k => k is Resource.PlantFiber or Resource.SphagnumMoss or Resource.PineResin);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFullBleedFromAnOpenWound_IsSurvivedWithASealedBandage_AndNotWithout(bool bandaged)
    {
        var w = MakeTests.Noon(out var pack, tempC: 20);
        var body = w.Agent(P).Body;
        Body.Damage(body, new DamageInfo(0.4, DamageType.Sharp, BodyTarget.LeftArm), Rng.ForSystem(1, "remedy"));
        var cut = body.Regions.Single(r => r.Name == "Left Arm").Injuries.Single();
        cut.Bleed(1); // as from severed vessels
        Assert.True(cut.IsOpen);
        Assert.Equal(1, Bleeding.Level(body));
        TestKit.GivePieces(pack, Resource.SealedBandage, bandaged ? 1 : 0);
        if (bandaged) Sim.Step(w, Assert.Single(Dressings(w)).Activity, Work.DressMinutes);
        for (int m = 0; m < 4 * 60 && Body.IsAlive(body); m++) Sim.Step(w, new Wait(P), 1);
        Assert.Equal(bandaged, Body.IsAlive(body));
        if (bandaged) Assert.False(Bleeding.IsBleeding(body));
    }

    [Fact]
    public void TheBodyScreen_ShowsADressedInjury_WithItsHoursLeft()
    {
        var (body, _) = ACut(Resource.MossBandage);
        Assert.EndsWith(", bleeding, dressed with a moss bandage, 24 h left", Assert.Single(Names.Injuries(body)));
        Effects.Set(body, EffectKind.Wet, 1);
        Assert.EndsWith(", dressed with a moss bandage, 12 h left", Assert.Single(Names.Injuries(body)));
    }

    [Fact]
    public void ASave_HoldsRemedies_AndADressing()
    {
        var w = SaveFixtureTests.SampleWorld();
        var body = w.Agent(P).Body;
        var pack = Items.Pack(w, P);
        TestKit.GivePieces(pack, Resource.SealedBandage, 2);
        Body.Damage(body, new DamageInfo(0.4, DamageType.Sharp, BodyTarget.RightArm), Rng.ForSystem(1, "remedy"));
        var region = body.Regions.Single(r => r.Name == "Right Arm");
        Assert.Null(Sim.Step(w, new UseRemedy(P, Resource.SealedBandage, "Right Arm", region.Injuries.Count - 1), 1).InterruptedReason);
        var dressing = region.Injuries[^1].Dressed;
        Assert.NotNull(dressing);

        var loaded = TestWorlds.Load(Save.ToJson(w), w.GeneratedMap);
        Assert.Equal(dressing, loaded.Agent(P).Body.Regions.Single(r => r.Name == "Right Arm").Injuries[^1].Dressed);
        Assert.Equal(Items.Count(pack, Resource.SealedBandage), Items.Count(Items.Pack(loaded, P), Resource.SealedBandage));
    }

    static World Infected(out Inventory pack, out Injury cut, double infection)
    {
        var w = Cut(out pack, out cut);
        w.Agent(P).Body.Regions.Single(r => r.Name == "Left Arm").Dress(cut, 0, null, infectionLevel: infection);
        return w;
    }

    /// The infection each takes off at once, and the hours it stays on (the ticket's table).
    public static TheoryData<Resource, double, double> Cleansers => new()
    {
        { Resource.UsneaPoultice, 0.4, 12 },
        { Resource.ResinSeal, 0.3, 48 },
        { Resource.Usnea, 0.15, 0 },
        { Resource.PineResin, 0.1, 0 },
    };

    [Theory]
    [MemberData(nameof(Cleansers))]
    public void WhatTheScreenSaysACleanserWouldDo_IsWhatUsingItDoes(Resource remedy, double cleanse, double hours)
    {
        var w = Infected(out var pack, out var cut, infection: 0.6);
        Give(pack, remedy);
        var verb = Assert.Single(Dressings(w));
        Assert.Equal(Work.DressMinutes, verb.Minutes);
        var shown = verb.Remedy!;
        Assert.Equal((0.6, 0.6 - cleanse, hours), (shown.InfectionLevelBefore, shown.InfectionLevelAfter, shown.DressedHours));

        var step = Sim.Step(w, verb.Activity, verb.Minutes);
        Assert.Equal(Work.Dressed, step.InterruptedReason);
        Assert.Equal(shown, Assert.Single(step.Events.OfType<UsedRemedy>()).Effect);
        Assert.Equal(0.6 - cleanse, cut.InfectionLevel, 2); // and the minutes since, festering or fading
        Assert.Equal(hours > 0 ? remedy : null, cut.Dressed?.Remedy);
        Assert.DoesNotContain(remedy, pack.Pieces.Keys.Concat(pack.Amounts.Keys));
    }

    [Fact]
    public void AnUninfectedDressedWound_IsOfferedNoCleanser_AndTheMostInfectedIsOfferedFirst()
    {
        var w = Cut(out var pack, out var cut);
        var body = w.Agent(P).Body;
        body.Regions.Single(r => r.Name == "Left Arm").Dress(cut, cut.BleedingLevel, new Dressed(Resource.MossBandage, 60));
        TestKit.Give(pack, Resource.Usnea, 0.05);
        Assert.Empty(Dressings(w));
        Assert.EndsWith("is not infected", Sim.Refusal(w, new UseRemedy(P, Resource.Usnea, "Left Arm", 0))?.Reason);

        Body.Damage(body, new DamageInfo(0.6, DamageType.Sharp, BodyTarget.RightLeg), Rng.ForSystem(2, "remedy"));
        var leg = body.Regions.Single(r => r.Name == "Right Leg");
        leg.Dress(leg.Injuries.Single(), 0, null, infectionLevel: 0.2);
        body.Regions.Single(r => r.Name == "Left Arm").Dress(cut, 0, cut.Dressed, infectionLevel: 0.5);
        Assert.Equal(["Left Arm", "Right Leg"], Dressings(w).Select(v => ((UseRemedy)v.Activity).Region));
    }

    [Fact]
    public void ACleanser_BringsAFesteringWoundBelowTheThreshold_AndItHealsAgain()
    {
        var w = Infected(out var pack, out var cut, infection: 0.6);
        TestKit.GivePieces(pack, Resource.UsneaPoultice, 1);
        double skin = cut.Damage["Skin"];
        for (int m = 0; m < 60; m++) Sim.Step(w, new Wait(P), 1);
        Assert.Equal(skin, cut.Damage["Skin"]);
        Sim.Step(w, Assert.Single(Dressings(w)).Activity, Work.DressMinutes);
        Assert.False(cut.Festers);
        for (int m = 0; m < 60; m++) Sim.Step(w, new Wait(P), 1);
        var arm = w.Agent(P).Body.Regions.Single(r => r.Name == "Left Arm");
        Assert.True(!arm.Injuries.Contains(cut) || cut.Damage["Skin"] < skin, "it heals again");
    }

    [Theory]
    [InlineData("usnea_poultice", Resource.UsneaPoultice, Resource.Usnea)]
    [InlineData("resin_seal", Resource.ResinSeal, Resource.PineResin)]
    public void EachCleanserRecipe_MakesItsRemedy_FromItsMedicineAndAPieceOfRawFat(string recipe, Resource remedy, Resource medicine)
    {
        var r = Recipes.Get(recipe);
        Assert.Equal(MakeCategory.Medicine, r.Category);
        Assert.Empty(r.Tools);
        Assert.Equal([medicine, Resource.RawFat], r.Materials.Select(m => m.AnyOf[0]));
        var w = MakeTests.Noon(out var pack);
        foreach (var m in r.Materials) TestKit.GiveFor(pack, m.AnyOf[0], m);
        Assert.Equal(Making.MadeIt, Making.Complete(MakeTests.BegunIn(w, recipe), w.Agent(P), r, null, []));
        Assert.Equal(1, Items.Count(pack, remedy));
        Assert.Equal(0, Items.Count(pack, Resource.RawFat));
        Assert.DoesNotContain(medicine, pack.Amounts.Keys);
    }

    [Fact]
    public void TheBodyScreen_ShowsAnInjurysInfection()
    {
        var (body, cut) = ACut(Resource.MossBandage);
        var arm = body.Regions.Single(r => r.Name == "Left Arm");
        arm.Dress(cut, cut.BleedingLevel, cut.Dressed, infectionLevel: 0.25);
        Assert.EndsWith(", bleeding, infected 25%, dressed with a moss bandage, 24 h left", Assert.Single(Names.Injuries(body)));
        arm.Dress(cut, cut.BleedingLevel, cut.Dressed, infectionLevel: 0.55);
        Assert.Contains(", festering 55%,", Assert.Single(Names.Injuries(body)));
    }

    [Fact]
    public void ASave_HoldsAnInjurysInfection()
    {
        var w = Infected(out _, out _, infection: 0.35);
        var loaded = TestWorlds.Load(Save.ToJson(w), w.GeneratedMap);
        Assert.Equal(0.35, loaded.Agent(P).Body.Regions.Single(r => r.Name == "Left Arm").Injuries.Single().InfectionLevel);
    }

    /// decisions/2026-11-21-no-effect-needs-a-missing-treatment.md: no remedy clears an effect yet, so no floor loads.
    [Fact]
    public void AnEffectFloorNoRemedyClears_DoesNotLoad_AndTheShippedTablePasses()
    {
        Content.Parse(Content.EmbeddedFiles());
        var files = Content.EmbeddedFiles();
        const string from = "\"Dazed\": { \"severityPerHour\": -0.15, \"treatmentAboveSeverity\": null,";
        Assert.Contains(from, files["effects.json"]);
        files["effects.json"] = files["effects.json"].Replace(from, "\"Dazed\": { \"severityPerHour\": -0.15, \"treatmentAboveSeverity\": 0,");
        Assert.Contains("Dazed: a treatment floor, and no remedy clears Dazed", Assert.Throws<InvalidDataException>(() => Content.Parse(files)).Message);
        // Chaga tea lowers a fever, so a floor on Fever loads.
        var cleared = Content.EmbeddedFiles();
        const string fever = "\"Fever\": { \"severityPerHour\": 0, \"treatmentAboveSeverity\": null,";
        Assert.Contains(fever, cleared["effects.json"]);
        Content.Parse(new Dictionary<string, string>(cleared) { ["effects.json"] = cleared["effects.json"].Replace(fever, "\"Fever\": { \"severityPerHour\": 0, \"treatmentAboveSeverity\": 0.5,") });
    }

    [Theory]
    [InlineData("\"stanchLevel\": 0.6,", "\"stanchLevel\": 1.6,", "MossBandage dressing stanchLevel 1.6")]
    [InlineData("\"stanchLevel\": 0.6,", "\"stanchLevel\": 0.6, \"doseKg\": 0.1,", "MossBandage: a continuous dressing, and only one, states its doseKg")]
    [InlineData("\"dressedHours\": 6, \"doseKg\": 0.05 }", "\"dressedHours\": 6 }", "SphagnumMoss: a continuous dressing, and only one, states its doseKg")]
    [InlineData("\"PlantFiber\": { \"category\": \"Material\", \"form\": \"Continuous\" }",
        "\"PlantFiber\": { \"category\": \"Material\", \"form\": \"Continuous\", \"dressing\": { \"stanchLevel\": 0.1, \"dressedHours\": 1, \"doseKg\": 0.05 } }",
        "PlantFiber is not medicine and is a dressing")]
    public void ABrokenDressingRow_DoesNotLoad(string from, string to, string why)
    {
        var files = Content.EmbeddedFiles();
        int at = files["items.json"].IndexOf(from, StringComparison.Ordinal);
        Assert.True(at >= 0, $"no '{from}' to edit");
        files["items.json"] = files["items.json"][..at] + to + files["items.json"][(at + from.Length)..];
        Assert.Contains(why, Assert.Throws<InvalidDataException>(() => Content.Parse(files)).Message);
    }
}
