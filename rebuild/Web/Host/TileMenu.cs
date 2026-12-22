namespace Survival.Web;

/// A tile clicked on a map, as its menu: the place, the viewer's tile sheet of it, and who is there among those the
/// viewer is shown, each with the player's side panels and their mind. The main game and the band's page build it here alike.
static class TileMenu
{
    public const string Unexplored = "Unexplored";

    /// sheet: the viewer's, none on ground never seen, which then names no place. shown: who on the tile the viewer may list. In
    /// sight the list is who is there, so the sheet's own sightings are left off; out of sight they are the animals as last seen.
    public static TileMenuDto Of(World w, TileId t, TileSheetDto? sheet, Func<Agent, bool> shown, Func<Agent, IReadOnlyList<SheetEntryDto>> mind,
        Func<Agent, OpinionDto?>? opinion = null)
    {
        if (sheet == null) return new TileMenuDto(t.X, t.Y, Unexplored, null, null, []);
        if (sheet.SeenMinute == null) sheet = sheet with { Groups = [.. sheet.Groups.Where(g => g.Title != TileSheet.AnimalsGroup)] };
        var groups = Company.GroupsAt(w, t).Select(g => g.Where(a => Sim.IsAlive(a) && shown(a)).ToList()).Where(g => g.Count > 0).ToList();
        var ofKind = groups.SelectMany(g => g).Where(a => !Fauna.HasHands(a)).GroupBy(a => a.Species).ToDictionary(k => k.Key, k => k.ToList());
        var actors = groups.SelectMany(g => g.Select(a => Actor(w, a, g.Count, ofKind, mind, opinion))).ToList();
        var m = Map.Of(w);
        return new TileMenuDto(t.X, t.Y, Map.Describe(m, t, w.Minute), Names.Cap(Names.TerrainOf(m, t, w.Minute)), sheet, actors);
    }

    /// One on the tile, by name: a person's own, an animal's species, numbered where more than one of its kind is there, never its
    /// group's words; an animal's group as how many it is one of; what it is doing as a look takes it in.
    static TileActorDto Actor(World w, Agent a, int groupCount, Dictionary<Species, List<Agent>> ofKind, Func<Agent, IReadOnlyList<SheetEntryDto>> mind,
        Func<Agent, OpinionDto?>? opinion)
    {
        string name = Fauna.HasHands(a) ? Names.Person(w, a.Id)
            : ofKind[a.Species] is { Count: > 1 } kind ? $"{Names.Title(a.Species)} {kind.IndexOf(a) + 1}" : Names.Title(a.Species);
        string? group = Fauna.HasHands(a) || groupCount < 2 ? null
            : Names.Group(a.Species) is { Noun: { } noun } ? $"One of {Names.A(noun)} of {groupCount}" : $"One of {groupCount} {Names.Group(a.Species).Plural}";
        string doing = Names.Doing(Memories.SightingOf(w, a)) ?? Names.Cap(LiveView.Doing(a));
        var panel = new ViewBuilder(w, 0, a.Id).Panel(name, mind(a));
        return new TileActorDto(a.Id.Value, Words.SpeciesIcon(a.Species), name, doing, group, panel, opinion?.Invoke(a));
    }

    /// What anyone has in mind, as a sheet's entries, one fact to a line: a person's wants and camp, an animal's fear, last meal
    /// and den; then the plan they are on, with when it began, the time it is given and its steps. Never what the row above says,
    /// what they are doing or an animal's group, nor a mind's workings a look could not read, such as a choice's type or a raw priority.
    public static List<SheetEntryDto> Mind(World w, Agent a)
    {
        var entries = new List<SheetEntryDto>();
        var mind = a.Mind;
        if (Fauna.HasHands(a))
        {
            var p = Priorities.Of(w, a.Id);
            var wants = Enum.GetValues<Stat>().Where(s => p[s] >= Priority.Want).OrderByDescending(s => p[s]).ThenBy(s => s).ToList();
            entries.Add(new(new("ui/target", "Wants", wants.Count == 0 ? "Nothing pressing" : null),
                [.. wants.Select(s => new SheetFactDto(NeedIcon(s), Names.Cap(BandWords.Need(s)), HowBadly(p[s])))]));
            entries.Add(One("shelter", "Camp", mind.Camp is not TileId c ? "None" : c == a.Tile ? "Here" : Away(w, a, c)));
        }
        else
        {
            if (Fauna.Fleeing(mind)) entries.Add(One("ui/flee", "Fleeing"));
            entries.Add(One("ui/warning", "Fear", Names.Pct(mind.Fear)));
            if (mind.LastFedMinute > Survival.Mind.Never) entries.Add(new(new("ui/food", "Last fed", null, mind.LastFedMinute), []));
            if (mind.Camp is TileId den) entries.Add(One("danger", "Den", den == a.Tile ? "Here" : Away(w, a, den)));
        }
        if (mind.Plan is { } plan)
            entries.Add(new(new(NeedIcon(plan.Goal), "Plan", $"For {BandWords.For(w, plan.Goal)}"), [
                new("ui/clock", "Time", $"{Names.Hours((w.Minute - plan.StartedMinute) / 60.0)} of {Names.Hours(plan.TimeLimitMinutes / 60.0)}"),
                .. mind.Steps.Take(4).Select(step => StepFact(w, a, step, plan)),
            ]));
        return entries;
    }

    /// A step by its verb; work where it stands by the act it is doing.
    static SheetFactDto StepFact(World w, Agent a, PlanStep step, Plan plan) =>
        step.Verb == StepVerb.Work && a.Mind.Choice is { } act && Activities.Of(act).Save is var save
            ? new(Words.ActivityIcon(save), Names.Cap(Names.Activity(save)), Where(w, a, step.At))
            : new(Words.StepIcon(step.Verb, plan.Goal == Goal.Food && Fauna.IsPredator(a.Species)), Names.Title(step.Verb), Where(w, a, step.At));

    static SheetEntryDto One(string icon, string label, string? value = null) => new(new(icon, label, value), []);

    /// How hard a want presses, in a word.
    static string HowBadly(Priority p) => p switch
    {
        Priority.Critical => "Urgent",
        Priority.Need => "Strong",
        _ => "Mild",
    };

    /// A tile as someone's mind holds it, from where they stand: here, their camp, or its ground and how far off which way.
    static string Where(World w, Agent a, TileId t) => t == a.Tile ? "Here" : t == a.Mind.Camp ? "Camp" : Away(w, a, t);

    static string Away(World w, Agent a, TileId t)
    {
        int tiles = Math.Abs(t.X - a.Tile.X) + Math.Abs(t.Y - a.Tile.Y);
        return $"{Names.Cap(Names.TerrainOf(Map.Of(w), t, w.Minute))}, {tiles} {(tiles == 1 ? "tile" : "tiles")} {Names.Of(Map.HeadingTo(a.Tile, t))}";
    }

    static string NeedIcon(Goal g) => g.Asked ? "ui/project" : g.Kind switch
    {
        GoalKind.Warmth => "ui/temperature",
        GoalKind.Water or GoalKind.Dirty => "ui/water",
        GoalKind.Food => "ui/food",
        GoalKind.Rest => "ui/moon",
        GoalKind.Health => "ui/medicine",
        GoalKind.Company => "ui/company",
        GoalKind.Store => g.Store switch
        {
            StoreKind.Water => "ui/water",
            StoreKind.Food => "ui/food",
            StoreKind.Fuel => "ui/temperature",
            StoreKind.Materials or null => "ui/project",
            _ => throw new ArgumentOutOfRangeException(nameof(g), g.Store, null),
        },
        GoalKind.Upkeep or GoalKind.Kit => "ui/gear",
        GoalKind.March or GoalKind.Make or GoalKind.Explore => "ui/project",
        _ => throw new ArgumentOutOfRangeException(nameof(g), g.Kind, null),
    };

    static string NeedIcon(Stat s) => NeedIcon(Goals.Of(s));
}
