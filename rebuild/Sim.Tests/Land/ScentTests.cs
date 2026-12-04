namespace Survival.Tests;

/// Scent (spec "Scent"): a source's scent level x the animal's sense of smell x the wind sets how many
/// tiles it is smelled from: Scent.FullReachTiles in calm air for a full-strength source to a nose of 1,
/// about twice that straight downwind and half straight upwind. Sight and scent are one sensing
/// function (Senses): what either finds, the animal finds.
public class ScentTests
{
    static readonly TileId Source = new(20, 20);

    /// A nose of the given sense of smell standing dx, dy off the source, blind, in this wind.
    static bool Smells(int dx, int dy, double scentLevel = 1, double smell = 1, WindDirection wind = WindDirection.Calm) =>
        new Senses(new TileId(Source.X + dx, Source.Y + dy), SightBudgetTiles: 0, smell, wind).Smells(Source, scentLevel);

    [Fact]
    public void InCalmAir_AFullScent_ReachesSixTiles_TheSameInEveryDirection()
    {
        Assert.Equal(6, Scent.FullReachTiles);
        foreach (var (dx, dy) in new[] { (6, 0), (-6, 0), (0, 6), (0, -6), (3, 3), (-3, 3) })
            Assert.True(Smells(dx, dy), $"{dx},{dy}");
        foreach (var (dx, dy) in new[] { (7, 0), (-7, 0), (0, 7), (0, -7), (5, 4), (-4, -5) })
            Assert.False(Smells(dx, dy), $"{dx},{dy}");
    }

    /// Reach is a straight line between tile centres: four tiles across and four down is 5.7 tiles, within a full
    /// scent's six though eight steps away.
    [Fact]
    public void AScent_ReachesAsTheCrowFlies_NotStepByStep()
    {
        Assert.True(Smells(4, 4));
        Assert.True(Smells(-4, 4));
        Assert.True(Smells(4, -4));
    }

    /// Blind, an animal sees nothing, the tile it stands on included, as a blind person sees nothing; its nose
    /// still finds what lies there.
    [Fact]
    public void ABlindAnimal_SeesNotEvenItsOwnTile_ButSmellsWhatIsOnIt()
    {
        var w = TestWorlds.Bare(17);
        var at = w.Agent(AgentId.Player).Tile;
        var blind = new Senses(at, SightBudgetTiles: 0, SmellFactor: 1, WindDirection.Calm, Vision: 0);
        Assert.False(blind.Sees(w, at));
        Assert.True(blind.Smells(at, Scent.ScentSourceLevel));
        Assert.True(blind.Finds(w, at, Scent.ScentSourceLevel));
        Assert.False(blind.Finds(w, at, scentLevel: 0));
    }

    /// A north wind comes from the north and carries scent south (North is up, y - 1).
    [Fact]
    public void Downwind_ItReachesTwiceAsFar_AndUpwindHalfAsFar()
    {
        var north = WindDirection.North;
        Assert.True(Smells(0, 12, wind: north));   // south of the source: downwind
        Assert.False(Smells(0, 13, wind: north));
        Assert.True(Smells(0, -3, wind: north));   // north of it: upwind
        Assert.False(Smells(0, -4, wind: north));
        Assert.True(Smells(6, 0, wind: north));    // across the wind: as in calm air
        Assert.False(Smells(7, 0, wind: north));
        Assert.Equal(2, Scent.WindFactor(WindDirection.West, Source, new TileId(30, 20)), 6);
        Assert.Equal(0.5, Scent.WindFactor(WindDirection.West, Source, new TileId(10, 20)), 6);
        Assert.Equal(1, Scent.WindFactor(WindDirection.Calm, Source, new TileId(10, 20)), 6);
    }

    /// Diagonal winds and lines fall between: the factor runs smoothly from x0.5 to x2 with the angle.
    [Fact]
    public void TheWindFactor_RunsWithTheAngle()
    {
        var se = new TileId(25, 25);
        Assert.Equal(2, Scent.WindFactor(WindDirection.Northwest, Source, se), 6);
        double half = Scent.WindFactor(WindDirection.North, Source, se);
        Assert.InRange(half, 1.5, 1.7); // 2^cos 45
        Assert.Equal(1, Scent.WindFactor(WindDirection.North, Source, Source), 6);
    }

    [Fact]
    public void AStrongerScent_AndAKeenerNose_ReachFurther()
    {
        Assert.False(Smells(4, 0, scentLevel: 0.5));
        Assert.True(Smells(3, 0, scentLevel: 0.5));
        Assert.True(Smells(12, 0, smell: 2));
        Assert.False(Smells(13, 0, smell: 2));
        Assert.False(Smells(1, 0, scentLevel: 0));
    }

    [Fact]
    public void WhatIsSeen_IsSensed_ThoughItGivesNoScent()
    {
        var w = TestWorlds.Bare(17);
        var at = w.Agent(AgentId.Player).Tile;
        var senses = new Senses(at, SightBudgetTiles: 11, SmellFactor: 1, WindDirection.Calm);
        var near = new TileId(at.X + 1, at.Y);
        Assert.Equal(Sight.Sees(w, at, near, 11), senses.Finds(w, near, scentLevel: 0));
        Assert.True(senses.Finds(w, at, scentLevel: 0));
        Assert.False(new Senses(at, 0, 1, WindDirection.Calm).Finds(w, near, scentLevel: 0));
    }

    /// A person's scent: their body's, then blood and the food they carry, as root-sum-square (spec "Scent").
    [Fact]
    public void APerson_SmellsOfTheirBase_TheirBlood_AndTheFoodTheyCarry()
    {
        var w = TestWorlds.Bare(17);
        var me = w.Agent(AgentId.Player);
        foreach (var r in Items.KgByResource(Items.Pack(w, me.Id)).Keys.ToList()) Items.Move(Items.Pack(w, me.Id), new Inventory(), r, double.MaxValue);
        Effects.Set(me.Body, EffectKind.Dirty, 0);
        double clean = Scent.Of(w, me);
        Assert.Equal(Scent.OfBody(me.Body.WeightKg, Species.Human), clean, 6);
        Assert.InRange(clean, 0.3, 0.45); // people smell strongly (decision "Scent from body mass")

        Items.AddPiece(Items.Pack(w, me.Id), Resource.CookedMeat, 1);
        Assert.Equal(Math.Sqrt(clean * clean + Math.Pow(Scent.OfFood(Resource.CookedMeat), 2)), Scent.Of(w, me), 6);

        Items.Move(Items.Pack(w, me.Id), new Inventory(), Resource.CookedMeat, 1);
        Effects.Set(me.Body, EffectKind.Dirty, 1);
        Assert.Equal(Math.Sqrt(clean * clean + Scent.DirtyLevel * Scent.DirtyLevel), Scent.Of(w, me), 6);
        Survival.Bleeding.Add(me.Body, 0.5);
        Assert.True(Scent.Of(w, me) >= 0.9, "bleeding is among the strongest");
    }

    /// An animal's scent reads its body as a person's does (decision "One noticing model for every agent"):
    /// bleeding, blood on it and Dirty combine with its body's as root-sum-square, with no cap.
    [Fact]
    public void AnAnimal_SmellsOfItsBlood_AndDirt_AsAPersonDoes()
    {
        var w = Strip(Sky(WindDirection.Calm));
        var caribou = PlannerTests.Animal(w, Species.Caribou, T(20));
        double unhurt = Scent.OfBody(caribou.Body.WeightKg, Species.Caribou);
        Assert.Equal(unhurt, Scent.Of(w, caribou), 6);

        double dirt = Scent.DirtyLevel * 0.5, blood = Scent.BloodyLevel * 0.25;
        Effects.Add(caribou.Body, EffectKind.Dirty, 0.5);
        Assert.Equal(Math.Sqrt(unhurt * unhurt + dirt * dirt), Scent.Of(w, caribou), 6);
        Effects.Add(caribou.Body, EffectKind.Bloody, 0.25);
        Assert.Equal(Math.Sqrt(unhurt * unhurt + dirt * dirt + blood * blood), Scent.Of(w, caribou), 6);
        Survival.Bleeding.Add(caribou.Body, 1);
        Effects.Add(caribou.Body, EffectKind.Bloody, 1);
        double bleeding = Scent.OfBleeding(caribou.Body);
        Assert.True(bleeding > Scent.BleedingLevel, "a caribou outweighs a person, and bleeds faster");
        double soaked = Math.Sqrt(unhurt * unhurt + dirt * dirt + bleeding * bleeding + Scent.BloodyLevel * Scent.BloodyLevel);
        Assert.Equal(soaked, Scent.Of(w, caribou), 6);
        Assert.True(soaked > Scent.FullLevel, "nothing caps a scent");
    }

    /// Each species' unhurt body at its weightKg: 0.46 x (kg / 400)^0.375 x baseScent (a 400 kg moose's 0.46,
    /// Mech 1966, R), uncapped.
    [Theory]
    [InlineData(Species.Raven, 0.016)]
    [InlineData(Species.Hare, 0.05)]
    [InlineData(Species.Fox, 0.19)]
    [InlineData(Species.SaberTooth, 0.21)]
    [InlineData(Species.Wolf, 0.24)]
    [InlineData(Species.Caribou, 0.28)]
    [InlineData(Species.Human, 0.36)]
    [InlineData(Species.Bear, 0.46)]
    [InlineData(Species.Hyena, 0.51)]
    [InlineData(Species.Megaloceros, 0.52)]
    [InlineData(Species.CaveBear, 0.55)]
    [InlineData(Species.Bison, 0.70)]
    [InlineData(Species.Mammoth, 1.19)]
    public void EachSpecies_UnhurtBody_SmellsAsItsMassAndBaseScent(Species species, double expected)
    {
        Assert.InRange(Scent.OfBody(SpeciesTable.Of(species).WeightKg, species), expected - 0.01, expected + 0.01);
    }

    [Fact]
    public void AHeavierBody_SmellsFarther_AndPeopleFarOutSmellAHare()
    {
        Assert.True(Scent.OfBody(80, Species.Wolf) > Scent.OfBody(45, Species.Wolf));
        Assert.True(Scent.OfBody(40, Species.Wolf) < Scent.OfBody(45, Species.Wolf), "a starving wolf a little less");
        double Unhurt(Species s) => Scent.OfBody(SpeciesTable.Of(s).WeightKg, s);
        Assert.True(Unhurt(Species.Mammoth) > Unhurt(Species.Bison) && Unhurt(Species.Bison) > Unhurt(Species.SaberTooth));
        Assert.True(Unhurt(Species.Human) >= 5 * Unhurt(Species.Hare));
    }

    /// A herd's scent is its members' amounts added (GLOSSARY "Herd"): N identical caribou on a tile read √N x one.
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(10)]
    public void NCaribouOnATile_Read_RootN_TimesOne(int n)
    {
        var w = Strip(Sky(WindDirection.Calm));
        var herd = Enumerable.Range(0, n).Select(_ => PlannerTests.Animal(w, Species.Caribou, T(20))).ToList();
        foreach (var c in herd)
            (c.Body.StructuralKg, c.Body.FatKg, c.Body.MuscleKg) = (herd[0].Body.StructuralKg, herd[0].Body.FatKg, herd[0].Body.MuscleKg);
        Assert.All(herd, c => Assert.Equal(Scent.Of(w, herd[0]), Scent.Of(w, c), 9));
        Assert.Equal(Math.Sqrt(n) * Scent.Of(w, herd[0]), Scent.OfHerd(w, T(20), Species.Caribou), 9);
    }

    /// Species on one tile are herds of their own: nine megaloceros add nothing to the caribou with them.
    [Fact]
    public void MixedSpeciesOnATile_DoNotAddIntoEachOther()
    {
        var w = Strip(Sky(WindDirection.Calm));
        var caribou = PlannerTests.Animal(w, Species.Caribou, T(20));
        var deer = Enumerable.Range(0, 9).Select(_ => PlannerTests.Animal(w, Species.Megaloceros, T(20))).ToList();
        Assert.Equal(Scent.Of(w, caribou), Scent.OfHerd(w, T(20), Species.Caribou), 9);
        Assert.Equal(Math.Sqrt(deer.Sum(d => Math.Pow(Scent.Of(w, d), 2))), Scent.OfHerd(w, T(20), Species.Megaloceros), 9);
    }

    /// The dead are not of the herd: a carcass smells by its own scent.
    [Fact]
    public void ADeadMember_AddsNothingToItsHerd()
    {
        var w = Strip(Sky(WindDirection.Calm));
        var live = PlannerTests.Animal(w, Species.Caribou, T(20));
        var dead = PlannerTests.Animal(w, Species.Caribou, T(20));
        dead.Body.BloodPct = 0;
        Assert.False(Sim.IsAlive(dead));
        Assert.Equal(Scent.Of(w, live), Scent.OfHerd(w, T(20), Species.Caribou), 9);
    }

    /// Blood given off goes with the bleed rate, and level with its square root: a person of the baseline weight bleeding
    /// at 0.5 reads Scent.BleedingLevel, at a quarter of that rate half of it.
    [Theory]
    [InlineData(0.5, 0.9)]
    [InlineData(0.125, 0.45)]
    [InlineData(0, 0)]
    public void ABaselinePerson_SmellsOfBlood_AsTheSquareRootOfTheirBleedRate(double severity, double expected)
    {
        var body = BodyState.Create(BodyKind.Human, Body.BaselineWeightKg, Body.BaselineFatPct, Body.BaselineMusclePct);
        Survival.Bleeding.Add(body, severity);
        Assert.Equal(expected, Scent.OfBleeding(body), 6);
    }

    /// The same bleed in a bison pumps out more blood than in a hare (rate goes with weight), so it smells farther.
    [Fact]
    public void ABison_BleedingAsAHareDoes_SmellsFarther()
    {
        var w = Strip(Sky(WindDirection.Calm));
        var hare = PlannerTests.Animal(w, Species.Hare, T(20));
        var bison = PlannerTests.Animal(w, Species.Bison, T(30));
        Survival.Bleeding.Add(hare.Body, 0.5);
        Survival.Bleeding.Add(bison.Body, 0.5);
        Assert.True(Scent.OfBleeding(bison.Body) > Scent.OfBleeding(hare.Body));
        Assert.True(Scent.OfBleeding(hare.Body) < Scent.BleedingLevel, "a hare's nick is less than a person's");
    }

    /// A bleed that has clotted shut gives off no blood: the animal smells of its body alone.
    [Fact]
    public void ABleedThatHasStopped_AddsNoBloodScent()
    {
        var w = Strip(Sky(WindDirection.Calm));
        var caribou = PlannerTests.Animal(w, Species.Caribou, T(20));
        Survival.Bleeding.Add(caribou.Body, 0.1);
        Assert.True(Scent.Of(w, caribou) > Scent.OfBody(caribou.Body.WeightKg, Species.Caribou));
        Survival.Bleeding.Clot(caribou.Body, 60);
        Assert.Equal(0, Survival.Bleeding.MlPerHour(caribou.Body));
        Assert.Equal(0, Scent.OfBleeding(caribou.Body));
        Assert.Equal(Scent.OfBody(caribou.Body.WeightKg, Species.Caribou), Scent.Of(w, caribou), 6);
    }

    /// The spec's order: meat and fish strong, dried meat less, berries low, nuts and roots near nothing.
    [Fact]
    public void Foods_SmellInTheSpecsOrder()
    {
        double Of(Resource r) => Scent.OfFood(r);
        Assert.True(Of(Resource.RawMeat) >= 0.5 && Of(Resource.CookedMeat) >= 0.5 && Of(Resource.RawFish) >= 0.5 && Of(Resource.CookedFish) >= 0.5);
        Assert.True(Of(Resource.DriedMeat) < Of(Resource.CookedMeat) && Of(Resource.DriedMeat) > Of(Resource.Berries));
        Assert.True(Of(Resource.Berries) > Of(Resource.Nuts) && Of(Resource.Nuts) <= 0.05 && Of(Resource.Roots) <= 0.05);
        Assert.Equal(0, Of(Resource.Stone));
    }

    // ---- through the world (seam 1) ----

    /// 22:00 (world minute 0 is 09:00): on the pack's stalking clock, a wolf's active dusk long gone.
    const long Night = 13 * 60;

    /// The strip's middle row, the person a test is about in the middle of it.
    static TileId T(int x) => new(x, 2);

    /// A fresh wind of about 13 mph from the west, so scent carries east; or calm air.
    static WeatherSample Sky(WindDirection from, WeatherCondition condition = WeatherCondition.Clear, double tempC = -5) =>
        new(0, condition, tempC, from == WindDirection.Calm ? 0 : 0.3, 0, 0.2, from == WindDirection.Calm ? WindDirection.North : from);

    /// PlannerTests.Strip's corridor, three rows of this ground between mountains, nothing growing; taller, a field.
    static World Strip(WeatherSample sky, Terrain ground = Terrain.Plain, int height = 5)
    {
        int width = PlannerTests.Width;
        var terrain = new Terrain[width, height];
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++) terrain[x, y] = y == 0 || y == height - 1 ? Terrain.Mountain : ground;
        var map = new GeneratedMap(width, height, terrain, new Cave[width, height], new int?[width, height], [], [], new(0, 0),
            new() { [new(width - 1, 0)] = 5 });
        var w = new World { Seed = 1, GeneratedMap = map, FixedWeather = sky, PoolCache = [] };
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++) w.PoolCache[new TileId(x, y)] = [];
        w.Minute = Night;
        return w;
    }

    static Agent StarvingPack(World w, TileId at)
    {
        var pack = Agents.SpawnGroup(w, Species.Wolf, at, 3);
        foreach (var wolf in pack)
        {
            CombatTests.Normalize(w, wolf);
            TestKit.SetHunger(w.Agent(wolf), 0.85);
        }
        return w.Agent(pack[0]);
    }

    static Agent Bleeding(World w, TileId at)
    {
        var person = w.Agent(Npc.Spawn(w, at));
        Survival.Bleeding.Add(person.Body, 0.5);
        return person;
    }

    /// Fourteen tiles off, past a wolf's eleven of sight: downwind of a bleeding person it smells them (6 x 0.97 x 2.5 x 2 = 29
    /// tiles) and heads for them; upwind it smells them only 7.5 tiles off, and does not.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStarvingPack_DownwindOfABleedingPerson_BeyondItsSight_ComesForThem_AndUpwindDoesNot(bool downwind)
    {
        var w = Strip(Sky(WindDirection.West));
        var person = Bleeding(w, T(20));
        var pack = StarvingPack(w, T(downwind ? 34 : 6));
        Assert.False(Senses.Now(w, pack).Sees(w, person.Tile));
        var (activity, _) = Fauna.Decide(w, pack);
        var toward = downwind ? Direction.West : Direction.East;
        Assert.Equal(downwind, activity is Travel t && t.Dir == toward);
        Assert.Equal(downwind, Senses.Now(w, pack).Finds(w, person.Tile, Scent.Of(w, person)));
    }

    /// In calm air the same bleeding person is smelled fourteen tiles off from either side (15 tiles).
    [Theory]
    [InlineData(34)]
    [InlineData(6)]
    public void InCalmAir_APackSmellsTheSameDistance_EitherSide(int packAt)
    {
        var w = Strip(Sky(WindDirection.Calm));
        Assert.Equal(WindDirection.Calm, Weather.At(w, w.Minute).WindDirection);
        var person = Bleeding(w, T(20));
        var pack = StarvingPack(w, T(packAt));
        var (activity, _) = Fauna.Decide(w, pack);
        Assert.True(activity is Travel t && t.Dir == (packAt > 20 ? Direction.West : Direction.East), $"it chose {activity}");
    }

    /// Fourteen tiles downwind (an east wind carries scent west), past a wolf's sight: an unhurt caribou (0.28) reaches it
    /// 8.4 tiles (6 x 0.28 x 2.5 x 2), so the pack does not know of it; the same caribou bleeding at 0.5 (its 110 kg bleed
    /// faster than a person: 0.9 x √((110/68)^0.75) = 1.08 of blood, √(0.28² + 1.08²) = 1.11) reaches it 33 tiles, and the
    /// pack comes for it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStarvingPack_DownwindOfABleedingCaribou_BeyondItsSight_ComesForIt_AndNotForItUnhurt(bool bleeding)
    {
        var w = Strip(Sky(WindDirection.East));
        var caribou = PlannerTests.Animal(w, Species.Caribou, T(20));
        if (bleeding) Survival.Bleeding.Add(caribou.Body, 0.5);
        var pack = StarvingPack(w, T(6));
        Assert.False(Senses.Now(w, pack).Sees(w, caribou.Tile));
        Assert.Equal(bleeding, Senses.Now(w, pack).Finds(w, caribou.Tile, Scent.Of(w, caribou)));
        var (activity, _) = Fauna.Decide(w, pack);
        Assert.Equal(bleeding, activity is Travel t && t.Dir == Direction.East);
    }

    /// Thirty-three tiles downwind, past the reach of a full scent (6 x 1 x 2.5 x 2 = 30 tiles): a caribou bleeding at 1 and
    /// soaked in blood (√(0.28² + 1.52² + 0.8²) = 1.74) reaches a wolf 52 tiles, so the pack's scan goes as far as the strongest
    /// scent in the world and the pack has it. Unhurt, it is not sensed.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStarvingPack_SmellsASoakedCaribou_PastAFullScentsReach(bool soaked)
    {
        var w = Strip(Sky(WindDirection.East));
        var caribou = PlannerTests.Animal(w, Species.Caribou, T(35));
        if (soaked)
        {
            Survival.Bleeding.Add(caribou.Body, 1);
            Effects.Add(caribou.Body, EffectKind.Bloody, 1);
        }
        var pack = StarvingPack(w, T(2));
        Assert.True(Scent.ReachTiles(Scent.FullLevel, SpeciesTable.Of(Species.Wolf).SmellFactor, 2) < 33);
        Fauna.Decide(w, pack);
        Assert.Equal(soaked, ((HerdMind)pack.Mind).Sightings?.Exists(s => s.Quarry == Species.Caribou && s.Tile == T(35)) == true);
    }

    /// A caribou eight tiles across and seven down (10.6 tiles in a straight line, 15 steps) is in a wolf's eleven
    /// tiles of sight on open ground in calm air, so the pack's scan for quarry reaches it and the pack has it.
    [Fact]
    public void APack_HasAQuarryHerdInStraightLineSight_ThoughManySteps_Away()
    {
        var w = Strip(Sky(WindDirection.Calm), height: 21);
        var pack = StarvingPack(w, new TileId(10, 2));
        var at = new TileId(18, 9);
        var caribou = PlannerTests.Animal(w, Species.Caribou, at);
        var senses = Senses.Now(w, pack);
        Assert.True(MapGen.Manhattan(pack.Tile, at) > Math.Ceiling(senses.AnimalScanTiles(w)), "within a scan measured in steps");
        Assert.False(senses.Smells(at, Scent.OfHerd(w, at, Species.Caribou)));
        Assert.True(senses.Sees(w, at));
        Fauna.Decide(w, pack);
        Assert.True(((HerdMind)pack.Mind).Sightings?.Exists(s => s.Quarry == Species.Caribou && s.Tile == at) == true);
    }

    /// Sensed again, the bleeding caribou past its unhurt reach is still one sighting, not one more each time.
    [Fact]
    public void ABleedingCaribou_SensedAgain_IsOneSighting()
    {
        var w = Strip(Sky(WindDirection.East));
        var caribou = PlannerTests.Animal(w, Species.Caribou, T(20));
        Survival.Bleeding.Add(caribou.Body, 0.5);
        var pack = StarvingPack(w, T(6));
        for (int i = 0; i < 3; i++, w.Minute += 5) Fauna.Decide(w, pack);
        var mind = (HerdMind)pack.Mind;
        Assert.Equal(1, mind.Sightings!.Count(s => s.Quarry == Species.Caribou && s.Tile == T(20)));
    }

    /// Fourteen tiles downwind: a person with a kilo of cooked meat reaches a wolf (6 x 0.6 x 2.5 x 2 = 18 tiles), one
    /// carrying nothing only 3 tiles.
    [Fact]
    public void APersonCarryingCookedMeat_IsSmelledFromFurther_ThanOneCarryingNothing()
    {
        var w = Strip(Sky(WindDirection.West));
        var person = w.Agent(Npc.Spawn(w, T(20)));
        var pack = StarvingPack(w, T(34));
        var pack0 = Items.PackOf(person)!;
        foreach (var r in Items.KgByResource(pack0).Keys.ToList()) Items.Move(pack0, new Inventory(), r, double.MaxValue);
        Assert.False(Senses.Now(w, pack).Finds(w, person.Tile, Scent.Of(w, person)));
        Items.AddPiece(pack0, Resource.CookedMeat, 1);
        Assert.True(Senses.Now(w, pack).Finds(w, person.Tile, Scent.Of(w, person)));
    }

    /// In a whiteout among trees a caribou cannot see the next tile (11 x 0.1 = 1.1 tiles of budget, the half of its own
    /// forest tile a ray crosses to leave it costs 2), so it has only its nose: a person upwind it smells 6.4 tiles off
    /// (6 x 0.36 x 1.5 x 2), one downwind only 1.6 (x 0.5). With nothing to eat anywhere it has no plan holding it, so it
    /// gives way from a threat it senses beside it (Fauna.GiveWay), from either side.
    [Theory]
    [InlineData(true, 3, true)]
    [InlineData(false, 2, false)]
    [InlineData(false, 1, true)]
    [InlineData(true, 1, true)]
    public void Caribou_SmellAPersonApproachingFromUpwind_FartherThanFromDownwind(bool fromUpwind, int tiles, bool senses)
    {
        var w = Strip(Sky(WindDirection.West, WeatherCondition.Whiteout, -15), Terrain.Forest);
        w.Minute = Night + 5 * 60; // 03:00, on its sensing clock
        var caribou = PlannerTests.Animal(w, Species.Caribou, T(20));
        TestKit.SetHunger(caribou, 0.85); // hungry enough to weigh food it cannot find
        var person = w.Agent(Npc.Spawn(w, T(fromUpwind ? 20 - tiles : 20 + tiles)));
        Assert.False(Senses.Now(w, caribou).Sees(w, T(21)));
        var (activity, _) = Fauna.Decide(w, caribou);
        Assert.Equal(senses, ((HerdMind)caribou.Mind).Sightings?.Exists(s => s.Who == person.Id) == true);
        if (tiles == 1) Assert.True(activity is Travel, $"it chose {activity} with a person beside it");
    }

    /// Fourteen tiles downwind (an east wind carries scent west), past a wolf's sight: one unhurt caribou (0.28) reaches it
    /// 8.4 tiles (6 x 0.28 x 2.5 x 2), so the pack does not know of it; a herd of ten (√10 x 0.28 = 0.89) reaches it 27
    /// tiles, and the pack has every one of them and comes for it.
    [Theory]
    [InlineData(10)]
    [InlineData(1)]
    public void AStarvingPack_DownwindOfAHerdOfTen_BeyondOnesReach_ComesForIt_AndNotForOne(int n)
    {
        var w = Strip(Sky(WindDirection.East));
        for (int i = 0; i < n; i++) PlannerTests.Animal(w, Species.Caribou, T(20));
        var pack = StarvingPack(w, T(6));
        Assert.False(Senses.Now(w, pack).Sees(w, T(20)));
        var (activity, _) = Fauna.Decide(w, pack);
        bool herd = n > 1;
        var sighting = ((HerdMind)pack.Mind).Sightings?.Find(s => s.Quarry == Species.Caribou && s.Tile == T(20));
        Assert.Equal(herd ? n : null, sighting?.Count);
        Assert.Equal(herd, activity is Travel t && t.Dir == Direction.East);
    }

    /// In the whiteout below, a caribou smells one person upwind 6.5 tiles off (6 x 0.36 x 1.5 x 2); two on one tile
    /// (√2 x 0.36 = 0.51) 9.2 tiles. Eight tiles upwind, it has two and not one.
    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void TwoPeopleOnATile_AreSmelledFarther_ThanOne(int people, bool senses)
    {
        var w = Strip(Sky(WindDirection.West, WeatherCondition.Whiteout, -15), Terrain.Forest);
        w.Minute = Night + 5 * 60;
        var caribou = PlannerTests.Animal(w, Species.Caribou, T(20));
        TestKit.SetHunger(caribou, 0.85);
        var ids = Enumerable.Range(0, people).Select(_ => Npc.Spawn(w, T(12))).ToList();
        Fauna.Decide(w, caribou);
        Assert.All(ids, id => Assert.Equal(senses, ((HerdMind)caribou.Mind).Sightings?.Exists(s => s.Who == id) == true));
    }
}
