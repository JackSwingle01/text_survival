namespace Survival;

public sealed record AskableJob(string Label, JobKind Kind, ForageFocus Focus = ForageFocus.General);

/// The one list of the jobs a person may be asked, in menu order: the band leader's at dawn, the player's "Would you...?" and
/// the band's CLI all offer these, each at ground of the person's own choosing.
public static class AskableJobs
{
    public static readonly IReadOnlyList<AskableJob> All =
    [
        new("Forage for food", JobKind.Forage, ForageFocus.Food),
        new("Forage for fuel", JobKind.Forage, ForageFocus.Fuel),
        new("Forage for materials", JobKind.Forage, ForageFocus.Materials),
        new("Set snares", JobKind.Trap),
        new("Hunt small game", JobKind.Hunt),
        new("Build", JobKind.Build),
        new("Process food at camp", JobKind.Process),
        new("Fetch water", JobKind.Water),
        new("Explore new ground", JobKind.Explore),
    ];

    /// Camp is left out: a person makes camp for its own.
    public static readonly IReadOnlyList<Recipe> Builds = [.. Recipes.All.Where(r => r.Result.Placed && !r.Result.Camp)];

    public static IReadOnlyList<Recipe> Choices(AskableJob job) => job.Kind == JobKind.Build ? Builds : [];

    public static IEnumerable<(string Label, Job Job)> Ways() => All.SelectMany(j => Choices(j).Count == 0
        ? [(j.Label, new Job(j.Kind, null, j.Focus))]
        : Choices(j).Select(r => (Label(j, r), new Job(j.Kind, null, j.Focus, r.Id))));

    public static string Label(AskableJob job, Recipe? choice) => choice == null ? job.Label : $"{job.Label} {Names.A(Names.Lower(choice.Name))}";
}
