using System.Globalization;

namespace Survival;

/// The band's words: what a job is called, and the dusk report.
public static class BandWords
{
    public static string Job(World world, Job d) => d.Kind switch
    {
        JobKind.Forage => $"forage for {Names.Of(d.Focus)} at {Where(world, d.At)}",
        JobKind.Trap => $"set snares at {Where(world, d.At)}",
        JobKind.Hunt => $"hunt small game at {Where(world, d.At)}",
        JobKind.Build => $"build {Names.A(Names.Lower(Recipes.Get(d.Recipe!).Name))}",
        JobKind.Process => "work the meat and fish at the fire and racks",
        JobKind.Research => $"study {Names.Lower(Technologies.Get(d.Technology!).Name)}",
        JobKind.Water => "fetch water for the camp",
        JobKind.Explore => "explore new ground",
        JobKind.ComeAlong => $"come along with {Cause.Describe(world, d.AskedBy!.Value)}",
    };

    /// A ground not picked yet is the person's to pick.
    static string Where(World world, TileId? t) => t is { } at ? At(world, at) : "a ground of their choosing";

    public static string At(World world, TileId t) =>
        t == Map.Of(world).Camp ? "camp" : $"{Names.Lower(Names.Of(Map.Of(world).TerrainAt(t)))} {t.X},{t.Y}";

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

    public const string BackAtDusk = "back at camp at dusk";

    static string Line(World world, PersonDay p)
    {
        if (p.DiedOf != null) return Died(p);
        string job = p.Job is { } d ? Job(world, d) : "free for the day";
        string outcome = p.Job?.Closed is { } closed ? $": {closed}" : p.Job != null ? ": still at it when night fell" : "";
        string held = p.HeldFor is { } stat ? $"; turned aside for {Need(Goals.Of(stat))}" : "";
        string away = p.AtCamp ? "" : p.Job?.Closed == BackAtDusk ? "; out again after dusk" : "; out of camp at nightfall";
        return $"{job}{outcome}{Brought(p)}{Found(world, p)}{held}{away}.";
    }

    static string Died(PersonDay p) => $"died {(p.AtCamp ? "at camp" : "away from camp")}: {p.DiedOf}.";

    static string Brought(PersonDay p)
    {
        var what = new List<string>();
        if (p.Brought.FoodKcal >= 1) what.Add($"{Kcal(p.Brought.FoodKcal)} kcal of food");
        if (p.Brought.FuelKg >= 0.05) what.Add($"{Kg(p.Brought.FuelKg)} kg of fuel");
        if (p.Brought.WaterL >= 0.05) what.Add($"{Kg(p.Brought.WaterL)} L of water");
        if (what.Count > 0) return $"; brought {string.Join(" and ", what)}";
        return p.Job?.Kind is JobKind.Forage or JobKind.Hunt or JobKind.Trap or JobKind.Water ? "; brought nothing home" : "";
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
        return p.Job?.Kind == JobKind.Explore ? "; found nothing new" : "";
    }

    static string Animal(Species s) => Names.Lower(Names.Of(s));

    static string And(IEnumerable<string> words)
    {
        var list = words.ToList();
        return list.Count < 2 ? string.Concat(list) : $"{string.Join(", ", list.SkipLast(1))} and {list[^1]}";
    }

    public static string Need(Goal goal) => goal switch
    {
        Goal.Warmth => "warmth",
        Goal.Water => "water",
        Goal.Food => "food",
        Goal.Rest => "sleep",
        Goal.Dirty => "washing",
        Goal.Health => "their hurts",
        Goal.Company => "company",
        Goal.Job => "their job",
        Goal.Kit => "their kit",
    };


    static string Kcal(double kcal) => kcal.ToString("0", CultureInfo.InvariantCulture);
    static string Kg(double kg) => kg.ToString("0.0", CultureInfo.InvariantCulture);
    /// Each stat at Want or above, the most pressing first: "needs food, badly", "needs water", "wants sleep".
    public static IReadOnlyList<string> Wants(StatPriorities priorities) =>
        [.. Enum.GetValues<Stat>().Where(s => priorities[s] >= Priority.Want).OrderByDescending(s => priorities[s]).ThenBy(s => s)
            .Select(s => priorities[s] == Priority.Critical ? $"needs {Need(Goals.Of(s))}, badly" : priorities[s] == Priority.Need ? $"needs {Need(Goals.Of(s))}" : $"wants {Need(Goals.Of(s))}")];
}
