using Survival.Web;

namespace Survival.Cli;

/// A verb as `verbs` lists it: the heading it is listed under (a location feature, walk, here, pack, make,
/// fight), and the location feature whose menu it is on, if any.
record NumberedVerb(string Group, VerbDto Verb, LocationFeatureDto? Feature = null);

/// Which verb a command names, read off the view alone.
static class VerbChoice
{
    public const string FightGroup = "fight";

    /// Every verb of the view, numbered 1..N in the order the host gave them their ids: each location
    /// feature's menu, the walks, the tile's, the pack's, making, and the fight's moves.
    public static List<NumberedVerb> Numbered(ViewDto v)
    {
        var list = new List<NumberedVerb>();
        foreach (var f in v.LocationFeatures)
        {
            string conditions = f.Conditions.Count > 0 ? $" ({string.Join(", ", f.Conditions.Select(c => c.Name))})" : "";
            list.AddRange(f.Menu.Select(x => new NumberedVerb(f.Name + conditions, x, f)));
        }
        list.AddRange(v.Walk.Select(x => new NumberedVerb("walk", x)));
        list.AddRange(v.Tile.Select(x => new NumberedVerb("here", x)));
        list.AddRange(v.PackVerbs.Select(x => new NumberedVerb("pack", x)));
        list.AddRange(v.Make.Select(x => new NumberedVerb("make", x)));
        if (v.Combat is { } c)
            list.AddRange(c.Actions.Concat(c.Targets.Select(t => t.Turn)).OrderBy(IdNumber).Select(x => new NumberedVerb(FightGroup, x)));
        return list;
    }

    static int IdNumber(VerbDto v) => int.Parse(v.Id[(v.Id.IndexOf('.') + 1)..]);

    /// The one verb with this label, ignoring case. In a fight the fight's moves are matched first, as its
    /// screen offers only them (its Wait and the tile's share a label). None, or several, is an error
    /// naming the near labels or the matches by number.
    public static VerbDto Resolve(IReadOnlyList<NumberedVerb> verbs, string label, bool fighting)
    {
        var matches = Indexed(verbs).Where(x => string.Equals(x.Verb.Verb.Label, label, StringComparison.OrdinalIgnoreCase)).ToList();
        if (fighting && matches.Any(x => x.Verb.Group == FightGroup)) matches = [.. matches.Where(x => x.Verb.Group == FightGroup)];
        if (matches.Count == 1) return matches[0].Verb.Verb;
        if (matches.Count > 1)
            throw new ArgumentException($"'{label}' names {matches.Count} verbs: {string.Join(", ", matches.Select(x => $"{x.N}. {x.Verb.Verb.Label}"))}; give its number");
        var near = Indexed(verbs).Where(x => x.Verb.Verb.Label.Contains(label, StringComparison.OrdinalIgnoreCase)).ToList();
        throw new ArgumentException($"No verb '{label}' here" + (near.Count > 0 ? $"; labels with it: {string.Join(", ", near.Select(x => $"{x.N}. {x.Verb.Verb.Label}"))}" : ""));
    }

    public static VerbDto ByNumber(IReadOnlyList<NumberedVerb> verbs, int n) =>
        n >= 1 && n <= verbs.Count ? verbs[n - 1].Verb : throw new ArgumentException($"No verb {n}: `verbs` lists 1 to {verbs.Count}");

    static IEnumerable<(int N, NumberedVerb Verb)> Indexed(IReadOnlyList<NumberedVerb> verbs) => verbs.Select((v, i) => (i + 1, v));

    /// The offered duration nearest the minutes asked for; the shorter on a tie.
    public static int Nearest(IReadOnlyList<int> durations, int minutes) =>
        durations.OrderBy(d => Math.Abs(d - minutes)).ThenBy(d => d).First();
}
