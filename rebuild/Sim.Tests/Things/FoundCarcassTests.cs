namespace Survival.Tests;

/// A discovery's carcass died of something: of what could have killed it there, drawn when it is laid.
public class FoundCarcassTests
{
    static readonly AgentId P = AgentId.Player;
    const int Seeds = 24;

    /// The frozen hare a search turns up on the camp tile of the seed's bare world, wolves near or not.
    static Carcass Found(int seed, bool wolves)
    {
        var w = TestWorlds.Bare(seed);
        var camp = Map.Of(w).Camp;
        w.PoolCache = new() { [camp] = [new CarcassFind("Frozen Carcass", Species.Hare, 0.5, 0.01, Frozen: true)] };
        if (wolves) Agents.SpawnGroup(w, Species.Wolf, camp, 2);
        Pools.Search(w, w.Agent(P), 1, []);
        return Assert.Single(w.Tiles[camp].Carcasses!);
    }

    [Fact]
    public void WhereWolvesRange_AFoundCarcass_CanBeAWolfsKill_WoundedByIt_AndPartEaten()
    {
        var found = Enumerable.Range(1, Seeds).Select(s => Found(s, wolves: true)).ToList();
        var kills = found.Where(c => c.EatenBy is [Species.Wolf]).ToList();
        Assert.NotEmpty(kills);
        // Meat to bone, which a wolf leaves: a whole hare's, from one the cold killed.
        static double MeatToBone(Carcass c) => Carcasses.MeatKg(c) / c.Remaining[Resource.Bone];
        var whole = found.First(c => c.Look == DeathLook.Frozen);
        foreach (var c in kills)
        {
            Assert.Equal([new WoundMaker(Species.Wolf)], c.Wounds!);
            Assert.Null(c.Look);
            Assert.True(MeatToBone(c) < 0.7 * MeatToBone(whole), $"meat to bone {MeatToBone(c)}, a whole hare's {MeatToBone(whole)}");
        }
        // The cold and hunger still kill some where wolves range.
        Assert.Contains(found, c => c.EatenBy == null && c.Wounds == null);
    }

    [Fact]
    public void WhereNoPredatorRanges_AFoundCarcass_DiedOfColdOrStarvation_Unwounded_AndUneaten()
    {
        var found = Enumerable.Range(1, Seeds).Select(s => Found(s, wolves: false)).ToList();
        foreach (var c in found)
        {
            Assert.Null(c.Wounds);
            Assert.Null(c.EatenBy);
            Assert.Contains(c.Look, new DeathLook?[] { DeathLook.Frozen, DeathLook.Starved });
            Assert.NotEqual("found dead", c.Cause!.Value.What);
        }
        Assert.Contains(found, c => c.Look == DeathLook.Frozen);
        Assert.Contains(found, c => c.Look == DeathLook.Starved);
    }

    [Fact]
    public void AStarvedCarcass_IsThin()
    {
        var found = Enumerable.Range(1, Seeds).Select(s => Found(s, wolves: false)).ToList();
        var starved = found.First(c => c.Look == DeathLook.Starved);
        var frozen = found.First(c => c.Look == DeathLook.Frozen);
        string Flesh(Carcass c) => $"{c.Remaining[Resource.RawFat]} kg fat, {c.Remaining[Resource.RawMeat]} kg meat";
        Assert.True(starved.Remaining[Resource.RawFat] < frozen.Remaining[Resource.RawFat], $"starved {Flesh(starved)}, frozen {Flesh(frozen)}");
        Assert.True(starved.Remaining[Resource.RawMeat] < 0.7 * frozen.Remaining[Resource.RawMeat], $"starved {Flesh(starved)}, frozen {Flesh(frozen)}");
    }
}
