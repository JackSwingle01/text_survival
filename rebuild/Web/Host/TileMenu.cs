namespace Survival.Web;

/// A tile clicked on a map, as its menu: the place, the viewer's tile sheet of it, and who is there among those the
/// viewer is shown, each with the player's side panels and their mind. The main game and the band's page build it here alike.
static class TileMenu
{
    public const string Unexplored = "Unexplored";

    /// sheet: the viewer's, none on ground never seen, which then names no place. shown: who on the tile the viewer may list. In
    /// sight the list is who is there, so the sheet's own sightings are left off; out of sight they are the animals as last seen.
    public static TileMenuDto Of(World w, TileId t, TileSheetDto? sheet, Func<Agent, bool> shown, Func<Agent, IReadOnlyList<string>> mind,
        Func<Agent, OpinionDto?>? opinion = null)
    {
        if (sheet == null) return new TileMenuDto(t.X, t.Y, Unexplored, null, null, []);
        if (sheet.SeenMinute == null) sheet = sheet with { Groups = [.. sheet.Groups.Where(g => g.Title != TileSheet.AnimalsGroup)] };
        var groups = Company.GroupsAt(w, t).Select(g => g.Where(a => Sim.IsAlive(a) && shown(a)).ToList()).Where(g => g.Count > 0).ToList();
        var ofKind = groups.SelectMany(g => g).Where(a => !Fauna.HasHands(a)).GroupBy(a => a.Species).ToDictionary(k => k.Key, k => k.ToList());
        var actors = groups.SelectMany(g => g.Select(a => Actor(w, a, g.Count, ofKind, mind, opinion))).ToList();
        var m = Map.Of(w);
        return new TileMenuDto(t.X, t.Y, Map.Describe(m, t), Names.Title(m.TerrainAt(t)), sheet, actors);
    }

    /// One on the tile, by name: a person's own, an animal's species, numbered where more than one of its kind is there, never its
    /// group's words; an animal's group as how many it is one of; what it is doing as a look takes it in.
    static TileActorDto Actor(World w, Agent a, int groupCount, Dictionary<Species, List<Agent>> ofKind, Func<Agent, IReadOnlyList<string>> mind,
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

    /// What anyone has in mind: a person's wants and camp, an animal's insides as the observer reads them; then the plan they are on
    /// and its steps, the activity, and what they last chose for.
    public static List<string> Mind(World w, Agent a)
    {
        var lines = new List<string>();
        if (Fauna.HasHands(a))
        {
            var wants = BandWords.Wants(Priorities.Of(w, a.Id));
            lines.Add(wants.Count > 0 ? Names.Cap(string.Join("; ", wants)) : "Wants nothing pressing");
            lines.Add(a.Mind.Camp is TileId c ? $"Camp: {c.X},{c.Y}" : "Camp: none");
        }
        else lines.AddRange(LiveView.Insides(w, a));
        var mind = a.Mind;
        if (mind.Plan is { } plan)
            lines.Add($"Plan: {BandWords.Need(plan.Stat)} at {Words.Of(plan.Priority)}, {Ago(w.Minute - plan.StartedMinute)} in, {plan.TimeLimitMinutes} min allowed");
        foreach (var step in mind.Steps.Take(4))
            lines.Add($"  then {Words.Of(step.Verb)} at {BandWords.At(w, step.At)}{(step.WorkMinutes > 0 ? $", {step.WorkMinutes} min" : "")}");
        lines.Add($"Doing: {LiveView.Doing(a)}");
        if (mind.LastDecision is { Serves: { } served }) lines.Add($"Last chose for: {BandWords.Need(served)}");
        return lines;
    }

    static string Ago(long minutes) => minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60} min";
}
