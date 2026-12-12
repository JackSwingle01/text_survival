using Survival;
using Survival.Tests.Verification;

/// A technology is the recipes that name it, made only by a person who knows it: learned by study at a rack by a
/// burning fire.
public class TechnologyTests
{
    static readonly AgentId P = AgentId.Player;

    /// The player at camp with a rack and a fire burning, raw meat in the pack.
    static World Camp()
    {
        var w = ConservationWorlds.Bare(5);
        var camp = Map.Of(w).Camp;
        var fire = new FireState { Tile = camp };
        fire.BurningKg[Resource.BirchFirewood] = 3;
        fire.UnburnedKg[Resource.BirchFirewood] = 20;
        w.Fires[new FireId(w.NextFireId++)] = fire;
        Stations.Build(w, camp);
        Items.AddPiece(Items.Pack(w, P), Resource.RawMeat, 0.5);
        return w;
    }

    static Verb? Offered<T>(World w, Func<T, bool> match) where T : Activity =>
        Verbs.At(w, P).All.FirstOrDefault(v => v.Activity is T t && match(t));

    [Fact]
    public void SmokingMeat_IsRefusedToOneWhoDoesNotKnowSmoking_AndOfferedOnceKnown()
    {
        var w = Camp();
        var smoke = Offered<PutOn>(w, p => p.Recipe == "smoke_meat");
        Assert.NotNull(smoke);
        Assert.Equal("you don't know smoking", smoke!.Refused?.Reason);
        Technologies.Teach(w.Agent(P).Mind, "smoking");
        Assert.True(Offered<PutOn>(w, p => p.Recipe == "smoke_meat")!.Allowed);
    }

    [Fact]
    public void StudyingAtARackByAFire_ForItsMinutes_TeachesTheTechnology()
    {
        var w = Camp();
        var study = Offered<Study>(w, s => s.Technology == "smoking");
        Assert.NotNull(study);
        Assert.True(study!.Allowed, study.Refused?.Reason);
        int minutes = Technologies.Get("smoking").StudyMinutes;
        Sim.Step(w, study.Activity, minutes - 1);
        Assert.False(Technologies.Knows(w.Agent(P).Mind, "smoking"));
        Sim.Step(w, study.Activity, 1);
        Assert.True(Technologies.Knows(w.Agent(P).Mind, "smoking"));
        Assert.Null(Offered<Study>(w, s => s.Technology == "smoking"));
    }

    [Fact]
    public void Study_WithNoFireBurning_IsRefused()
    {
        var w = Camp();
        w.Fires.Clear(); // the rack stands, the fire is gone
        var study = Offered<Study>(w, s => s.Technology == "smoking");
        Assert.Equal(Lack.BurningFire, Assert.IsType<MissingState>(study!.Refused?.Missing).Lack);
    }
}
