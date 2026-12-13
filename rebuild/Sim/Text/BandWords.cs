using System.Globalization;

namespace Survival;

/// The band's words: what a job is called, and the dusk report.
public static class BandWords
{
    /// What a job asks, in the leader's words: "fetch water for the camp", "build a lean-to".
    public static string Job(World world, Goal job) => job.Kind switch
    {
        GoalKind.Store => (job.Store, job.How) switch
        {
            (_, How.Hunting) => "hunt small game",
            (_, How.Snares) => "set snares",
            (StoreKind.Water, _) => "fetch water for the camp",
            (StoreKind.Food or StoreKind.Fuel or StoreKind.Materials or null, _) => $"forage for {StoreName(job.Store)}",
        },
        GoalKind.Make => job.Recipe is { } recipe ? $"build {Names.A(Names.Lower(Recipes.Get(recipe).Name))}" : "work the meat and fish at the fire and racks",
        GoalKind.Explore => "explore new ground",
        GoalKind.Company => $"come along with {Cause.Describe(world, job.By!.Value)}",
        GoalKind.Warmth or GoalKind.Water or GoalKind.Food or GoalKind.Rest or GoalKind.Dirty or GoalKind.Health or GoalKind.Kit or GoalKind.March
            => throw new ArgumentOutOfRangeException(nameof(job), job.Kind, "Not a job anyone is asked"),
    };

    /// How far a job has come against its line: "2 of 5 kg of fuel at camp", "18 of 30 new tiles", "0 of 1 built".
    public static string Progress(Goal job, double done, double of)
    {
        string Number(double x) => Math.Max(0, x).ToString(x == Math.Floor(x) || job.Store == StoreKind.Food ? "0" : "0.0", CultureInfo.InvariantCulture);
        string line = $"{Number(done)} of {Number(of)}";
        return job.Kind switch
        {
            GoalKind.Store when job.How == How.Hunting => $"{line} {(of == 1 ? "kill" : "kills")}",
            GoalKind.Store => $"{line} {StoreUnit(job.Store)} at camp",
            GoalKind.Explore => $"{line} new tiles",
            GoalKind.Make or GoalKind.Company or GoalKind.Warmth or GoalKind.Water or GoalKind.Food or GoalKind.Rest or GoalKind.Dirty or GoalKind.Health
                or GoalKind.Kit or GoalKind.March => $"{line} built",
        };
    }

    static string StoreUnit(StoreKind? store) => store switch
    {
        StoreKind.Water => "L",
        StoreKind.Food => "kcal",
        StoreKind.Fuel or StoreKind.Materials or null => "kg",
    } + $" of {StoreName(store)}";

    static string StoreName(StoreKind? store) => store switch
    {
        StoreKind.Water => "water",
        StoreKind.Food => "food",
        StoreKind.Fuel => "fuel",
        StoreKind.Materials or null => "materials",
    };

    public static string At(World world, TileId t) =>
        t == Map.Of(world).Camp ? "camp" : $"{Names.Lower(Names.TerrainOf(Map.Of(world), t, world.Minute))} {t.X},{t.Y}";

    /// The heading of a day: its number since the band began, the season and its day.
    public static string When(World world, long minute)
    {
        int day = (int)((minute - world.PlayerBeganMinute) / 1440) + 1;
        var season = Weather.SeasonAt(minute);
        long seasonBegan = minute;
        while (seasonBegan > 0 && Weather.SeasonAt(seasonBegan - 1440) == season) seasonBegan -= 1440;
        return $"Day {day}: {Names.Of(season)}, day {(minute - seasonBegan) / 1440 + 1}";
    }

    public static IEnumerable<string> Report(World world, BandDay day)
    {
        yield return $"Dusk. {When(world, day.Began)}.";
        foreach (var p in day.People)
            yield return $"  {Names.Person(world, p.Who)}: {Line(world, p)}";
        yield return $"  Camp pile: food {Kcal(day.Before.FoodKcal)} → {Kcal(day.After.FoodKcal)} kcal, fuel {Kg(day.Before.FuelKg)} → {Kg(day.After.FuelKg)} kg, water {Kg(day.Before.WaterL)} → {Kg(day.After.WaterL)} L";
        foreach (var p in day.Night ?? [])
            yield return $"  In the night, {Names.Person(world, p.Who)} {Died(p)}";
        foreach (var who in day.SleptBadly ?? [])
            yield return $"  In the night, {Names.Person(world, who)} slept badly, alone.";
    }

    static string Line(World world, PersonDay p)
    {
        if (p.DiedOf != null) return Died(p);
        string job = p.Job is { } d ? Job(world, d) : "free for the day";
        string outcome = p.Met ? ": done" : p.Job is { } held && p.Progress is var (done, of) ? $": {Progress(held, done, of)}" : "";
        string away = p.AtCamp ? "" : "; out of camp at nightfall";
        return $"{job}{outcome}{Brought(p)}{Found(world, p)}{away}.";
    }

    static string Died(PersonDay p) => $"died {(p.AtCamp ? "at camp" : "away from camp")}: {p.DiedOf}.";

    static string Brought(PersonDay p)
    {
        var what = new List<string>();
        if (p.Brought.FoodKcal >= 1) what.Add($"{Kcal(p.Brought.FoodKcal)} kcal of food");
        if (p.Brought.FuelKg >= 0.05) what.Add($"{Kg(p.Brought.FuelKg)} kg of fuel");
        if (p.Brought.WaterL >= 0.05) what.Add($"{Kg(p.Brought.WaterL)} L of water");
        if (what.Count > 0) return $"; brought {string.Join(" and ", what)}";
        return p.Job?.Kind == GoalKind.Store ? "; brought nothing home" : "";
    }

    static string Found(World world, PersonDay p)
    {
        var what = new List<string>();
        if (p.Found is { } f)
        {
            if (f.Grounds.Count > 0) what.Add($"new ground at {And(f.Grounds.Select(g => At(world, g.Tile)))}");
            if (f.Water is TileId water) what.Add($"water at {water.X},{water.Y}");
            if (f.Herds.Count > 0) what.Add($"herds of {And(f.Herds.Select(Animal))}");
            var sign = f.Hunters.Select(Animal).Concat(f.Den ? ["a den"] : []).ToList();
            if (sign.Count > 0) what.Add($"sign of {And(sign)}");
        }
        if (what.Count > 0) return $"; found {string.Join(", ", what)}";
        return p.Job?.Kind == GoalKind.Explore ? "; found nothing new" : "";
    }

    static string Animal(Species s) => Names.Lower(Names.Of(s));

    static string And(IEnumerable<string> words)
    {
        var list = words.ToList();
        return list.Count < 2 ? string.Concat(list) : $"{string.Join(", ", list.SkipLast(1))} and {list[^1]}";
    }

    /// What a plan is for: "water", "the camp's food", "fetch water for the camp".
    public static string For(World world, Goal goal) => goal.Asked ? Job(world, goal) : Goals.StatOf(goal) is Stat stat ? Need(stat) : goal.Kind switch
    {
        GoalKind.Store => $"the camp's {StoreName(goal.Store)}",
        GoalKind.Kit => "their kit",
        GoalKind.March => "the march",
        GoalKind.Make or GoalKind.Explore or GoalKind.Warmth or GoalKind.Water or GoalKind.Food or GoalKind.Rest or GoalKind.Dirty or GoalKind.Health
            or GoalKind.Company => throw new ArgumentOutOfRangeException(nameof(goal), goal.Kind, "A stat's, or only asked"),
    };

    public static string Need(Stat stat) => stat switch
    {
        Stat.Warmth => "warmth",
        Stat.Water => "water",
        Stat.Food => "food",
        Stat.Rest => "sleep",
        Stat.Dirty => "washing",
        Stat.Health => "their hurts",
        Stat.Company => "company",
    };


    static string Kcal(double kcal) => kcal.ToString("0", CultureInfo.InvariantCulture);
    static string Kg(double kg) => kg.ToString("0.0", CultureInfo.InvariantCulture);
    /// Each stat at Want or above, the most pressing first: "needs food, badly", "needs water", "wants sleep".
    public static IReadOnlyList<string> Wants(StatPriorities priorities) =>
        [.. Enum.GetValues<Stat>().Where(s => priorities[s] >= Priority.Want).OrderByDescending(s => priorities[s]).ThenBy(s => s)
            .Select(s => priorities[s] == Priority.Critical ? $"needs {Need(s)}, badly" : priorities[s] == Priority.Need ? $"needs {Need(s)}" : $"wants {Need(s)}")];
}
