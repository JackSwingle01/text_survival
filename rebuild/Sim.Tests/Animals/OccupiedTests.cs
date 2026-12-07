namespace Survival.Tests;

/// Occupied on in play (#468), through Verbs.At and Sim.Step: a pack attending a kill holds it against the player
/// and an NPC, and it clears by the pack leaving, by fire raising its fear, or by dealing with it in an encounter.
public class OccupiedTests
{
    static readonly AgentId P = AgentId.Player;
    const string PackHoldsIt = "a wolf pack occupies it";

    /// The player's own kill at camp at noon, a knife in hand, and a fed wolf pack on it.
    static (World W, LocationFeature Kill, List<AgentId> Pack) AKillWithAPackOnIt()
    {
        var w = TestWorlds.Bare(17);
        var camp = Map.Of(w).Camp;
        while (Weather.MinuteOfDay(w.Minute) != 12 * 60) TestKit.PassMinute(w);
        Items.Pack(w, P).Gear.Add(Items.Make("flint_knife"));
        var c = Carcasses.Create(w, camp, "Caribou", SpeciesTable.NewBody(Species.Caribou, w.Rng("test")), w.Minute, cause: new Cause(P, "the player's wooden spear"));
        var pack = Agents.SpawnGroup(w, Species.Wolf, camp, 3);
        foreach (var id in pack) TestKit.SetHunger(w.Agent(id), 0);
        return (w, new LocationFeature(LocationFeatureKind.Carcass, camp, c.Id), pack);
    }

    static LocationFeatureVerbs MenuOf(World w, AgentId who, LocationFeature t) => Verbs.At(w, who).LocationFeatures.Single(f => f.LocationFeature == t);

    static bool Occupied(World w, AgentId who, LocationFeature t) => Conditions.Of(w, who, t).Any(c => c.Kind == ConditionKind.Occupied);

    static Butcher ButcherOf(AgentId who, LocationFeature kill) => new(who, kill.Index);

    [Fact]
    public void AnAttendedCarcass_IsRefused_ToThePlayer_AndToAnNpc()
    {
        var (w, kill, _) = AKillWithAPackOnIt();
        var menu = MenuOf(w, P, kill);
        Assert.Contains(menu.Conditions, c => c is { Kind: ConditionKind.Occupied, Name: "occupied", Blocking: true, Reason: PackHoldsIt });
        Assert.All(menu.Menu.Where(v => v.Refused?.Never != true), v => Assert.Equal(PackHoldsIt, v.Refused?.Reason)); // eating it raw is never a person's
        var mine = Sim.Step(w, ButcherOf(P, kill), 30);
        Assert.Equal((0, PackHoldsIt), (mine.MinutesElapsed, mine.InterruptedReason));

        var npc = Npc.Spawn(w, kill.Tile);
        Items.Pack(w, npc).Gear.Add(Items.Make("flint_knife"));
        Assert.Contains(MenuOf(w, npc, kill).Conditions, c => c.Kind == ConditionKind.Occupied && c.Blocking);
        var theirs = Sim.Step(w, ButcherOf(npc, kill), 30);
        Assert.Equal((0, PackHoldsIt), (theirs.MinutesElapsed, theirs.InterruptedReason));
    }

    /// A hungry NPC with nothing to eat, standing at a kill a pack occupies, is refused it as the player is and does
    /// something it may do instead: no butchering it would be refused, and no need left stuck.
    [Fact]
    public void AHungryNpc_AtAnOccupiedKill_ChoosesSomethingElse()
    {
        var (w, kill, _) = AKillWithAPackOnIt();
        w.Agents.Remove(P);
        var npc = w.Agent(Npc.Spawn(w, kill.Tile));
        TestKit.ClearResources(((NpcMind)npc.Mind).Pack);
        npc.Body.CaloriesKcal = 0.2 * Body.CaloriesCapacityKcal(npc.Body);
        TestKit.Observe(w, npc);
        Assert.Contains(Verbs.At(w, npc.Id).LocationFeatures.Single(f => f.LocationFeature == kill).Conditions, c => c.Kind == ConditionKind.Occupied);
        var events = new List<WorldEvent>();
        var (chosen, _) = Npc.Decide(w, npc, events);
        Assert.IsNotType<Butcher>(chosen);
        Assert.Null(Sim.Refusal(w, chosen));
        Assert.DoesNotContain(events, e => e is NeedStuck);
    }

    /// No special case for the torch: its flame frightens the pack past the afraid level, and a frightened pack holds nothing.
    [Fact]
    public void ACarriedTorch_FrightensThePack_AndTheCarcassIsNoLongerOccupied()
    {
        var (w, kill, pack) = AKillWithAPackOnIt();
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = kill.Tile, CarriedBy = P, TorchMinutesLeft = 60 };
        Assert.True(Occupied(w, P, kill), "the flame works only through their fear, which takes a minute to rise");
        Sim.Advance(w, 1);
        Assert.All(pack, id => Assert.Equal(kill.Tile, w.Agent(id).Tile));
        Assert.All(pack, id => Assert.True(Fauna.MindOf(w.Agent(id)).Fear > Fauna.AfraidLevel, $"{id} is not afraid of the torch"));
        Assert.DoesNotContain(MenuOf(w, P, kill).Conditions, c => c.Kind == ConditionKind.Occupied);
        Assert.NotEqual(PackHoldsIt, Sim.Step(w, ButcherOf(P, kill), 1).InterruptedReason);
    }

    /// Out of the torch's reach, the fear it raised fades as any fear does, and the pack holds its kill again.
    [Fact]
    public void ThePacksFireFear_Fades_OnceTheFlameIsGone()
    {
        var (w, kill, pack) = AKillWithAPackOnIt();
        var torch = new FireId(w.NextFireId++);
        w.Fires[torch] = new FireState { Tile = kill.Tile, CarriedBy = P, TorchMinutesLeft = 60 };
        Sim.Advance(w, 1);
        w.Fires.Remove(torch);
        Assert.False(Occupied(w, P, kill));
        Sim.Advance(w, 60);
        Assert.All(pack, id => Assert.True(Fauna.MindOf(w.Agent(id)).Fear <= Fauna.AfraidLevel));
    }

    [Fact]
    public void AFrightened_Fleeing_OrFighting_PackDoesNotOccupy()
    {
        var (w, kill, pack) = AKillWithAPackOnIt();
        var minds = pack.Select(id => Fauna.MindOf(w.Agent(id))).ToList();
        bool Listed() => MenuOf(w, P, kill).Conditions.Any(c => c.Kind == ConditionKind.Occupied);
        Assert.True(Listed());
        foreach (var mind in minds) mind.Fear = 0.9;
        Assert.False(Listed(), "a frightened pack");
        foreach (var mind in minds) mind.Fear = 0;
        foreach (var id in pack) TestKit.SetFleeing(w, w.Agent(id), kill.Tile);
        Assert.False(Listed(), "a fleeing pack");
        foreach (var id in pack) TestKit.SetFleeing(w, w.Agent(id), null);
        var npc = Npc.Spawn(w, kill.Tile);
        Combat.Create(w, [new Fighter(npc)], [.. pack.Select(id => new Fighter(id))], kill.Tile, 8, Awareness.Engaged, Awareness.Engaged);
        Assert.False(Listed(), "a pack in a fight");
        Assert.NotEqual(PackHoldsIt, Sim.Refusal(w, ButcherOf(P, kill))?.Reason);
    }

    [Fact]
    public void ThePackLeaving_ClearsIt()
    {
        var (w, kill, pack) = AKillWithAPackOnIt();
        Assert.Equal(PackHoldsIt, Sim.Refusal(w, ButcherOf(P, kill))?.Reason);
        var away = Map.Step(kill.Tile, Direction.North);
        foreach (var id in pack) w.Agent(id).Tile = away;
        Assert.DoesNotContain(MenuOf(w, P, kill).Conditions, c => c.Kind == ConditionKind.Occupied);
        Assert.Null(Sim.Refusal(w, ButcherOf(P, kill)));
        Assert.True(Sim.Step(w, ButcherOf(P, kill), 5).MinutesElapsed > 0);
    }

    /// The encounter is the way to deal with the occupants: they never bar it, and no living animal is occupied.
    [Fact]
    public void AnEncounterWithTheOccupants_IsNeverRefusedBecauseOfThem()
    {
        var (w, _, pack) = AKillWithAPackOnIt();
        var wolves = MenuOf(w, P, LocationFeatures.OfAgent(w, pack[0]));
        Assert.Empty(wolves.Conditions);
        var hunt = wolves.Menu.Single(v => v.Activity is Hunt);
        Assert.Null(hunt.Refused);
        Assert.Null(Sim.Refusal(w, hunt.Activity));
        var npc = Npc.Spawn(w, wolves.LocationFeature.Tile);
        Assert.Null(Sim.Refusal(w, new Hunt(npc, pack[0])));
    }

    /// Your own pile, fire pit and cache are never occupied against you; someone else's are, and so is your kill.
    [Fact]
    public void YourOwnPileFireAndCache_AreNeverOccupiedAgainstYou_YourKillIs()
    {
        var (w, kill, _) = AKillWithAPackOnIt();
        var camp = kill.Tile;
        var mine = new Cause(P, "made by the player");
        TestKit.Give(Items.PileAt(w, camp, mine), Resource.PineBranch, 2);
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = camp, Cause = mine }; // cold: no flame to frighten them
        Caches.Place(w, camp, CacheKind.RockCleft, mine);
        var made = LocationFeatures.At(w, camp).Where(f => f.Kind is LocationFeatureKind.Pile or LocationFeatureKind.Fire or LocationFeatureKind.Cache).ToList();
        Assert.Equal(3, made.Count);
        var npc = Npc.Spawn(w, camp);
        foreach (var f in made)
        {
            Assert.False(Occupied(w, P, f), $"the player's own {f.Kind}");
            Assert.True(Occupied(w, npc, f), $"someone else's {f.Kind}");
        }
        Assert.True(Occupied(w, P, kill), "a kill is not made: a pack can take it");
    }

    /// A predator is never held off by another: two packs at one kill is a fight, not a condition.
    [Fact]
    public void OnlyPeople_AndAnimalsThatAreNotPredators_AreHeldOff()
    {
        var (w, kill, _) = AKillWithAPackOnIt();
        var strangers = Agents.SpawnGroup(w, Species.Wolf, kill.Tile, 2);
        var bear = Agents.Spawn(w, Species.Bear, kill.Tile);
        var ravens = Agents.SpawnGroup(w, Species.Raven, kill.Tile, 3);
        Assert.False(Occupied(w, strangers[0], kill));
        Assert.False(Occupied(w, bear, kill));
        Assert.True(Occupied(w, ravens[0], kill));
    }
}
