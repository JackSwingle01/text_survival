namespace Survival.Tests;

/// Every agent acts by choosing from the verbs offered it (Verbs.At): what it is offered and what is refused come from its
/// body, never from which mind decides for it (spec 2026-12-07-one-mind-for-every-agent, "One set of verbs").
public class OneSetOfVerbsTests
{
    static readonly AgentId P = AgentId.Player;

    /// Open grass with forage far from camp and from any animal: nothing else on it to offer a verb.
    static TileId Grass(World w)
    {
        var m = Map.Of(w);
        var taken = w.Agents.Values.Select(a => a.Tile).ToHashSet();
        return Enumerable.Range(3, m.Width - 6).SelectMany(x => Enumerable.Range(3, m.Height - 6).Select(y => new TileId(x, y)))
            .First(t => m.TerrainAt(t) == Terrain.Plain && m.CaveAt(t) == Cave.None && m.SiteAt(t) == null && Pools.At(w, t) is [ForagePool, ..]
                && MapGen.Manhattan(t, m.Camp) > 30 && !taken.Contains(t) && LocationFeatures.At(w, t).All(f => f.Kind == LocationFeatureKind.Pool));
    }

    /// Each thing here by kind, with the labels of the verbs offered on it: the other agent's id left out, as each sees the other.
    static List<string> FeatureVerbs(World w, AgentId who) =>
        [.. Verbs.At(w, who).LocationFeatures.Select(f => $"{f.LocationFeature.Kind}: {string.Join(", ", f.Menu.Select(v => v.Label))}").Order()];

    [Fact]
    public void ACaribouAndAPersonOnGrass_AreOfferedTheSameVerbs_AndThePersonsGrazingIsRefusedByItsBody()
    {
        var w = TestWorlds.New(3);
        var tile = Grass(w);
        w.Agent(P).Tile = tile;
        var caribou = Agents.Spawn(w, Species.Caribou, tile);
        TestKit.SetHunger(w.Agent(caribou), 0.6);

        Assert.Equal(FeatureVerbs(w, caribou), FeatureVerbs(w, P));
        var walks = Verbs.At(w, caribou).Walk.Select(v => v.Label);
        Assert.Equal(walks, Verbs.At(w, P).Walk.Select(v => v.Label));
        // The player alone is not offered Rest (their input sleeps or waits); what a pack offers, a caribou carries none of.
        var personsTile = Verbs.At(w, P).Tile.Select(v => v.Label).Append("Rest").ToHashSet();
        Assert.All(Verbs.At(w, caribou).Tile, v => Assert.Contains(v.Label, personsTile));

        var grazes = Verbs.At(w, caribou).All.Single(v => v.Activity is Eat { From.Kind: LocationFeatureKind.Pool });
        Assert.Null(grazes.Refused);
        var person = Verbs.At(w, P).All.Single(v => v.Activity is Eat { From.Kind: LocationFeatureKind.Pool });
        Assert.Equal("Graze", person.Label);
        Assert.Equal("its gut takes no forage: it grazes nothing", person.Refused?.Reason);
        Assert.True(person.Refused!.Never, "a person can graze at no time, so the page leaves it off");
    }

    [Fact]
    public void AWolfAtACarcass_EatsThroughTheSharedEatVerb()
    {
        var w = TestWorlds.New(3);
        var tile = Grass(w);
        var wolf = w.Agent(Agents.Spawn(w, Species.Wolf, tile));
        TestKit.SetHunger(wolf, 0.8);
        Combat.LeaveCarcass(w, tile, Species.Caribou, SpeciesTable.Average(Species.Caribou), new Cause(null, "a test"));
        double meat = Fauna.MeatHere(w, tile);

        var (chosen, _) = Minds.Decide(w, wolf, []);
        var eat = Assert.IsType<Eat>(chosen);
        Assert.Equal(LocationFeatureKind.Carcass, eat.From?.Kind);
        Assert.Contains(Verbs.At(w, wolf.Id).All, v => v.Activity == eat && v.Allowed);
        Sim.Advance(w, 10);
        Assert.True(Fauna.MeatHere(w, tile) < meat, "the wolf ate nothing off the carcass");

        w.Agent(P).Tile = tile;
        var butcher = Verbs.At(w, P).All.First(v => v.Activity is Eat { From.Kind: LocationFeatureKind.Carcass });
        Assert.Equal("butcher it first: hands eat what they hold", butcher.Refused?.Reason);
    }

    [Fact]
    public void AnAnimalWhoseMouthIsCrippled_IsRefusedEating_ByTheRefusalAPersonGets()
    {
        var w = TestWorlds.New(3);
        var tile = Grass(w);
        w.Agent(P).Tile = tile;
        Items.AddKg(Items.PackOf(w.Agent(P))!, Resource.Berries, 0.5);
        var caribou = w.Agent(Agents.Spawn(w, Species.Caribou, tile));
        TestKit.SetHunger(caribou, 0.6);
        CrippledVerbsTests.KnockedOut(caribou.Body);
        CrippledVerbsTests.KnockedOut(w.Agent(P).Body);

        var grazing = Sim.Refusal(w, TestKit.Graze(w, caribou.Id));
        var eating = Sim.Refusal(w, TestKit.Offered<Eat>(w, P, e => e.From == null));
        foreach (var (who, refused) in new[] { (caribou, grazing), (w.Agent(P), eating) })
        {
            Assert.Equal(Crippled.Refusal(w, who, Crippled.ToEat(who.Species))?.Reason, refused?.Reason);
            Assert.True(refused?.Missing is MissingFaculty, $"{who.Id}: {refused}");
            Assert.Contains("unconscious", refused!.Reason);
        }
    }
}
