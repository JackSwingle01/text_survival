namespace Survival;

/// The settling pass, a step of making the world run before the player's game begins: a band sets out from the starting
/// camp for the crossing, whoever stands on the far side has left the world, and the rest live on as any NPC does. The
/// march is the pass's own: the world holds the pass only while it runs, so none of it reaches the player's game or a save.
public sealed class SettlingPass
{
    public const int People = 20, Days = 10;
    public const int SmallestHousehold = 2, LargestHousehold = 4;
    const double HouseholdOpinion = 0.8;
    const int RouteAgeMinutes = 120;
    /// In the pass a marcher stops for nothing, so nobody starts into it with less than this left to get through.
    const int PassEntryReserveMinutes = 9 * 60;

    readonly World world;
    readonly SortedSet<AgentId> band = [];
    (long At, RouteMap Routes)? toExit;

    public int LengthMinutes { get; private set; }
    public int ElapsedMinutes { get; private set; }
    public int Crossed { get; private set; }
    public int Dead { get; private set; }
    public int InValley => band.Count;
    public bool Done => ElapsedMinutes >= LengthMinutes;
    public double DonePct => Done ? 1 : ElapsedMinutes / (double)LengthMinutes;
    /// A pass stopped in its first minute still began on a day.
    public int DaysLong => Math.Max(1, (LengthMinutes + 1439) / 1440);
    public int Day => Math.Min(ElapsedMinutes / 1440 + 1, DaysLong);

    readonly int atCamp;

    SettlingPass(World world, int lengthMinutes, int atCamp) => (this.world, LengthMinutes, this.atCamp) = (world, lengthMinutes, atCamp);

    public static SettlingPass Begin(int seed, int days = Days, int people = People) => Begin(new GameStart(seed), days, people);

    /// The pass begins on the start's season's morning, and the people it chose are at the camp when the player arrives.
    public static SettlingPass Begin(GameStart start, int days = Days, int people = People)
    {
        if (days < 1) throw new ArgumentOutOfRangeException(nameof(days), days, "A settling pass lasts at least a day");
        return Begin(World.New(start.Seed, Weather.StartMinute(start.Season), null), people, days * 1440, start.AtCamp);
    }

    /// The player is taken out of the world until Finish: nothing eats, sees or starves someone who is not there yet.
    public static SettlingPass Begin(World world, int people, int lengthMinutes, int atCamp = GameStart.Companions)
    {
        if (people < 1) throw new ArgumentOutOfRangeException(nameof(people), people, "A band has at least one person");
        if (lengthMinutes < 1) throw new ArgumentOutOfRangeException(nameof(lengthMinutes), lengthMinutes, "A settling pass lasts at least a minute");
        if (world.Settling != null) throw new InvalidOperationException("A settling pass is already under way in this world");
        Agents.Remove(world, AgentId.Player);
        (world.PlayerBeganMinute, world.WeatherCache) = (world.Minute + lengthMinutes, null);
        var pass = new SettlingPass(world, lengthMinutes, atCamp);
        var camp = Map.Of(world).Camp;
        var ids = Enumerable.Range(0, people).Select(_ => Npc.Spawn(world, camp, camp)).ToList();
        for (int i = 0, size = SmallestHousehold; i < ids.Count; i += size, size = size == LargestHousehold ? SmallestHousehold : size + 1)
        {
            var household = ids.Skip(i).Take(size).ToList();
            foreach (var id in household)
                foreach (var other in household.Where(o => o != id)) Opinion.Set(world.Agent(id), world.Agent(other), HouseholdOpinion);
        }
        pass.band.UnionWith(ids);
        world.Settling = pass;
        return pass;
    }

    /// The far side is looked at every minute, so a pass cut into slices ends as the same world as one run through.
    public void Advance(int minutes)
    {
        if (minutes <= 0) throw new ArgumentOutOfRangeException(nameof(minutes), minutes, "Advance needs at least one minute");
        if (world.Settling != this) throw new InvalidOperationException("This settling pass has finished");
        var exit = Map.Of(world).Exit;
        for (int i = 0; i < minutes && !Done; i++)
        {
            Sim.Advance(world, 1);
            ElapsedMinutes++;
            foreach (var id in band.ToList())
            {
                var agent = world.Agent(id);
                if (!Sim.IsAlive(agent))
                {
                    band.Remove(id);
                    Dead++;
                }
                else if (agent.Tile == exit && !Sim.Held(world, id)) Leave(id);
            }
        }
    }

    void Leave(AgentId id)
    {
        Agents.Remove(world, id);
        band.Remove(id);
        Crossed++;
    }

    /// Ends the pass now, as if planned this long: the player arrives now, and after Finish nobody marches.
    public void Stop()
    {
        if (world.Settling != this) throw new InvalidOperationException("This settling pass has finished");
        LengthMinutes = ElapsedMinutes;
        (world.PlayerBeganMinute, world.WeatherCache) = (world.Minute, null);
    }

    /// The player's game begins: they and the people with them arrive at the camp as in any new game.
    public World Finish()
    {
        if (!Done) throw new InvalidOperationException($"The settling pass has {LengthMinutes - ElapsedMinutes} minutes left");
        if (world.Settling != this) throw new InvalidOperationException("This settling pass has finished");
        world.Settling = null;
        world.Agents[AgentId.Player] = World.NewPlayer(world);
        Memories.Glance(world, world.Agents[AgentId.Player]);
        return World.Arrive(world, atCamp);
    }

    public static SettlingPass? MarchOf(World world, AgentId who) => world.Settling is { } pass && pass.band.Contains(who) ? pass : null;

    public bool MayEnterThePass => LengthMinutes - ElapsedMinutes >= PassEntryReserveMinutes;

    /// Over ground nobody need have seen, since the band knows where the crossing is; priced for whoever asked first.
    public RouteMap ToExit(AgentId asker)
    {
        if (toExit is not { } known || world.Minute - known.At > RouteAgeMinutes)
            toExit = known = (world.Minute, Trip.Routes(world, asker, into: Map.Of(world).Exit, anyGround: true));
        return known.Routes;
    }
}
