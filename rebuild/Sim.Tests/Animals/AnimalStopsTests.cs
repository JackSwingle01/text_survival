using Survival;

/// An animal's activity runs the minutes it chose until news stops it: a worse priority, a predator in sight,
/// company setting out, something to go for seen at a look. Each world is a strip of plain with nothing growing.
public class AnimalStopsTests
{
    static World Strip(params TileId[] water)
    {
        var w = PlannerTests.Strip(water: water);
        w.Minute = 9 * 60;
        return w;
    }

    static TileId T(int x, int y = 2) => new(x, y);

    static Agent Caribou(World w, TileId at)
    {
        var a = PlannerTests.Animal(w, Species.Caribou, at);
        a.Body.CaloriesKcal = Body.CaloriesCapacityKcal(a.Body);
        return a;
    }

    /// Fed, watered and in its hours, it waits: the same choice for the stint, not chosen again each minute.
    [Fact]
    public void AnIdleAnimal_WaitsOutItsStint()
    {
        var w = Strip();
        var caribou = Caribou(w, T(12));
        Sim.Advance(w, 1);
        var waiting = Assert.IsType<Wait>(caribou.Mind.Choice);
        Sim.Advance(w, 20);
        Assert.Same(waiting, caribou.Mind.Choice);
    }

    /// Its water goes to Need while it waits: the worse priority stops the wait, and it sets out for water.
    [Fact]
    public void AWorsePriority_StopsItsWait()
    {
        var w = Strip(water: T(20));
        var caribou = Caribou(w, T(12));
        Sim.Advance(w, 1);
        Assert.IsType<Wait>(caribou.Mind.Choice);
        caribou.Body.HydrationMl = 0.4 * Body.MaxHydrationMlOf(caribou.Body);
        Sim.Advance(w, 2);
        Assert.Equal(Stat.Water, caribou.Mind.Plan?.Stat);
        Assert.Equal(Priority.Need, caribou.Mind.DecidedPriorities.Water);
    }

    /// A wolf comes into sight of a waiting caribou: the wait stops at its next glance, and it runs.
    [Fact]
    public void APredatorInSight_StopsItsWait()
    {
        var w = Strip();
        var caribou = Caribou(w, T(12));
        Sim.Advance(w, 1);
        var waiting = Assert.IsType<Wait>(caribou.Mind.Choice);
        PlannerTests.Animal(w, Species.Wolf, T(13));
        for (int i = 0; i <= Memories.GlanceMinutes && caribou.Mind.Choice == waiting; i++) Sim.Advance(w, 1);
        Assert.NotSame(waiting, caribou.Mind.Choice);
        Assert.True(Fauna.Fleeing(caribou.Mind), $"it chose {caribou.Mind.Choice}");
    }

    /// A carcass drops within sight of a fed raven at rest: its next glance finds it, and it goes.
    [Fact]
    public void Carrion_SeenAtALook_StopsAWait()
    {
        var w = Strip();
        var raven = PlannerTests.Animal(w, Species.Raven, T(18));
        raven.Body.CaloriesKcal = Body.CaloriesCapacityKcal(raven.Body);
        Sim.Advance(w, 1);
        var waiting = Assert.IsType<Wait>(raven.Mind.Choice);
        Combat.LeaveCarcass(w, T(14), Species.Caribou, SpeciesTable.Average(Species.Caribou), new Cause(null, "a test"));
        for (int i = 0; i <= Memories.GlanceMinutes && raven.Mind.Choice == waiting; i++) Sim.Advance(w, 1);
        Assert.IsType<Travel>(raven.Mind.Choice);
    }

    /// Lying up before dawn with sleep owed, it sleeps until its hours begin, not past them.
    [Fact]
    public void ASleep_EndsWhenItsHoursBegin()
    {
        var w = Strip();
        w.Minute = 0;
        while (Fauna.ActiveNow(w, Species.Caribou) || Fauna.ActivityPct(w, Species.Caribou, w.Minute + 60) < 0.5) w.Minute++; // an hour before its hours
        var caribou = Caribou(w, T(12));
        caribou.Body.SleepDebtMinutes = SleepDebt.WakingDayMinutes(SpeciesTable.Of(Species.Caribou));
        var (sleep, minutes) = Minds.Decide(w, caribou, []);
        Assert.IsType<Sleep>(sleep);
        long woke = w.Minute + minutes;
        Assert.True(Fauna.ActivityPct(w, Species.Caribou, woke) >= 0.5, $"wakes at {woke}, before its hours");
        Assert.True(Fauna.ActivityPct(w, Species.Caribou, woke - 1) < 0.5, $"wakes at {woke}, after its hours began");
    }
}
