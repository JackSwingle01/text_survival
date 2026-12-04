using Survival.Web;

namespace Survival.Cli;

/// A verb as `verbs` lists it: the heading it is listed under (a location feature, walk, here, pack, make,
/// fight), and the location feature whose menu it is on, if any.
record NumberedVerb(string Group, VerbDto Verb, LocationFeatureDto? Feature = null);

/// Which verb a command names, read off the view alone.
static class VerbChoice
{
    public const string FightGroup = "fight", MakeGroup = "make";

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
        list.AddRange(v.Make.Select(x => new NumberedVerb(MakeGroup, x)));
        if (v.Combat is { } c)
            list.AddRange(c.Actions.Concat(c.Targets.Select(t => t.Turn)).OrderBy(IdNumber).Select(x => new NumberedVerb(FightGroup, x)));
        return list;
    }

    static int IdNumber(VerbDto v) => int.Parse(v.Id[(v.Id.IndexOf('.') + 1)..]);

    /// The one verb with this label, ignoring case, or failing that the one whose label holds these words in
    /// this order: a label's amounts drift as the pack and the piles change ("Take 4 L water", then "Take 3.39 L
    /// water"). In a fight the fight's moves are matched first, as its screen offers only them (its Wait and the
    /// tile's share a label). None, or several, is an error naming the near labels or the matches by number.
    public static VerbDto Resolve(IReadOnlyList<NumberedVerb> verbs, string label, bool fighting)
    {
        var matches = Indexed(verbs).Where(x => string.Equals(x.Verb.Verb.Label, label, StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count == 0) matches = [.. Indexed(verbs).Where(x => HoldsInOrder(x.Verb.Verb.Label, label))];
        if (fighting && matches.Any(x => x.Verb.Group == FightGroup)) matches = [.. matches.Where(x => x.Verb.Group == FightGroup)];
        if (matches.Count == 1) return matches[0].Verb.Verb;
        if (matches.Count > 1)
            throw new ArgumentException($"'{label}' names {matches.Count} verbs: {string.Join(", ", matches.Select(x => $"{x.N}. {x.Verb.Verb.Label}"))}; give its number");
        var near = Indexed(verbs).Where(x => x.Verb.Verb.Label.Contains(label, StringComparison.OrdinalIgnoreCase)).ToList();
        throw new ArgumentException($"No verb '{label}' here" + (near.Count > 0 ? $"; labels with it: {string.Join(", ", near.Select(x => $"{x.N}. {x.Verb.Verb.Label}"))}" : ""));
    }

    static bool HoldsInOrder(string label, string words)
    {
        var have = label.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int at = 0;
        foreach (var w in words.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            while (at < have.Length && !string.Equals(have[at].TrimEnd(','), w.TrimEnd(','), StringComparison.OrdinalIgnoreCase)) at++;
            if (at++ == have.Length) return false;
        }
        return true;
    }

    /// The verb numbered n in the last listing (listed), or in this view's numbering when nothing was listed. A verb
    /// taken or used up renumbers the ones after it, so a number names its verb only while this view numbers the same
    /// verb n, and the same way k where k is given: else an error, not another verb.
    public static VerbDto ByNumber(IReadOnlyList<NumberedVerb> verbs, IReadOnlyList<NumberedVerb>? listed, int n, int k = 0)
    {
        if (n < 1 || n > (listed ?? verbs).Count) throw new ArgumentException($"No verb {n}: `verbs` lists 1 to {(listed ?? verbs).Count}");
        var now = n <= verbs.Count ? verbs[n - 1].Verb : null;
        if (listed == null) return now!;
        var then = listed[n - 1].Verb;
        string? Way(VerbDto? v) => k >= 1 && v?.Variants is { } ways && k <= ways.Count ? ways[k - 1].Label : null;
        if (now?.Label == then.Label && Way(now) == Way(then)) return now;
        throw new ArgumentException($"Verb {n} was '{then.Label}{(Way(then) is { } way ? $" {way}" : "")}' when `verbs` listed it, and this view numbers "
            + (now == null ? "fewer verbs" : $"'{now.Label}{(Way(now) is { } w ? $" {w}" : "")}' {n}") + ": run `verbs` again, or name it by its label");
    }

    static IEnumerable<(int N, NumberedVerb Verb)> Indexed(IReadOnlyList<NumberedVerb> verbs) => verbs.Select((v, i) => (i + 1, v));

    /// The offered duration nearest the minutes asked for; the shorter on a tie.
    public static int Nearest(IReadOnlyList<int> durations, int minutes) =>
        durations.OrderBy(d => Math.Abs(d - minutes)).ThenBy(d => d).First();
}
