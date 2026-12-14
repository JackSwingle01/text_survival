namespace Survival;

/// A job as offered: the goal it asks, its Id the word the page and CLI send back, and the unit of its amount, if it takes one.
public sealed record AskableJob(string Id, string Label, GoalKind Kind, StoreKind? Store = null, How How = How.Any, string? Unit = null, bool Recipe = false);

/// The one list of the jobs a person may be asked, in menu order: the band leader's at dawn, the player's "Would you...?" and
/// the band's CLI all offer these. Each is a goal, its amount the asker's to choose, the default filled in.
public static class AskableJobs
{
    public const double DefaultMaterialsKg = 10, DefaultKills = 1, DefaultNewTiles = 30, DefaultFuelNights = 3;

    public static readonly IReadOnlyList<AskableJob> All =
    [
        new("forage:food", "Forage for food", GoalKind.Store, StoreKind.Food, Unit: "kcal"),
        new("forage:fuel", "Forage for fuel", GoalKind.Store, StoreKind.Fuel, Unit: "kg"),
        new("forage:materials", "Forage for materials", GoalKind.Store, StoreKind.Materials, Unit: "kg"),
        new("trap", "Set snares", GoalKind.Store, StoreKind.Food, How.Snares, "kcal"),
        new("hunt", "Hunt small game", GoalKind.Store, StoreKind.Food, How.Hunting, "kills"),
        new("build", "Build", GoalKind.Make, Recipe: true),
        new("process", "Process food at camp", GoalKind.Make),
        new("water", "Fetch water", GoalKind.Store, StoreKind.Water, Unit: "L"),
        new("explore", "Explore new ground", GoalKind.Explore, Unit: "new tiles"),
    ];

    /// Camp is left out: a person makes camp for its own.
    public static readonly IReadOnlyList<Recipe> Builds = [.. Recipes.All.Where(r => r.Result.Placed && !r.Result.Camp)];

    public static IReadOnlyList<Recipe> Choices(AskableJob job) => job.Recipe ? Builds : [];

    /// A store full for everyone who keeps the camp; null for a job with no amount: a build is made once, the racks fed till empty.
    public static double? DefaultAmount(World world, AskableJob job, TileId camp)
    {
        int mouths = Math.Max(1, world.Agents.Values.Count(a => Sim.IsAlive(a) && Fauna.HasHands(a) && a.Mind.Camp == camp));
        return (job.Kind, job.Store, job.How) switch
        {
            (GoalKind.Store, _, How.Hunting) => DefaultKills,
            (GoalKind.Store, StoreKind.Water, _) => mouths * Npc.WaterStockL,
            (GoalKind.Store, StoreKind.Food, _) => mouths * Npc.FoodStockKcal,
            (GoalKind.Store, StoreKind.Fuel, _) => Math.Round(Fire.KgFor(Resource.PineFirewood, DefaultFuelNights * NightHours(world))),
            (GoalKind.Store, StoreKind.Materials, _) => DefaultMaterialsKg,
            (GoalKind.Explore, _, _) => DefaultNewTiles,
            _ => null,
        };
    }

    static double NightHours(World world)
    {
        long dusk = world.Minute + Weather.MinutesUntilDark(world, world.Minute);
        return Weather.MinutesUntilDaylight(world, dusk) / 60.0;
    }

    public static Goal GoalOf(World world, AskableJob job, TileId camp, double? amount = null, string? recipe = null)
    {
        if (Choices(job).Count > 0 && recipe == null) throw new ArgumentException($"{job.Label} names what it is for", nameof(recipe));
        if (amount is <= 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "Ask for a positive amount");
        double? asked = DefaultAmount(world, job, camp) is { } d ? amount ?? d : null;
        return new Goal(job.Kind, job.Store, recipe, Amount: asked ?? (recipe != null ? 1 : 0), How: job.How, Asked: true);
    }

    public static AskableJob ById(string id) => All.FirstOrDefault(j => j.Id == id) ?? throw new ArgumentException($"No job '{id}'", nameof(id));

    public static AskableJob? Of(Goal goal) => All.FirstOrDefault(j => j.Kind == goal.Kind && j.Store == goal.Store && j.How == goal.How
        && j.Recipe == (goal.Recipe != null));

    /// Each job with its default amount and, where it has one, twice that: "Fetch water: 24 L".
    public static IEnumerable<(string Label, Goal Goal)> Ways(World world, TileId camp) => All.SelectMany(j => Choices(j).Count > 0
        ? Choices(j).Select(r => (Label(j, r, null), GoalOf(world, j, camp, recipe: r.Id)))
        : DefaultAmount(world, j, camp) is { } d
            ? new[] { d, 2 * d }.Select(a => (Label(j, null, a), GoalOf(world, j, camp, a)))
            : [(j.Label, GoalOf(world, j, camp))]);

    public static string Label(AskableJob job, Recipe? choice, double? amount) =>
        choice != null ? $"{job.Label} {Names.A(Names.Lower(choice.Name))}" : amount is { } a ? $"{job.Label}: {Amount(a, job.Unit)}" : job.Label;

    public static string Amount(double amount, string? unit) =>
        unit == "kills" ? (amount == 1 ? "1 kill" : $"{amount:0} kills") : $"{amount:0.#} {unit}".Trim();
}
