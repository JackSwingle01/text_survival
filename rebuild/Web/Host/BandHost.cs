using System.Text.Json;

namespace Survival.Web;

/// GLOSSARY: Band. The player leads from outside, setting each person a duty at dawn and reading the dusk report.
/// New, then Day for each day; JSON in and out like GameHost, and apart from it, since a band's world holds no player.
public sealed class BandHost
{
    World? _world;
    IReadOnlyList<string> _report = [];

    World W => _world ?? throw new InvalidOperationException("No band: call New first");

    /// Read access for tests; the page never sees it.
    internal World World => W;

    public string New(int seed)
    {
        _world = Band.Start(seed);
        _report = [];
        return View();
    }

    /// Sets the duties, lives the day and the night after it, and returns the view with the day's report.
    public string Day(string json)
    {
        var day = JsonSerializer.Deserialize(json, HostJson.Default.DayDto) ?? throw new JsonException("No duties");
        if (Over) throw new InvalidOperationException("The band is gone");
        var duties = new Dictionary<AgentId, Duty>();
        foreach (var d in day.Duties)
        {
            var who = new AgentId(d.Who);
            if (!Band.Members(W).Contains(who)) throw new ArgumentException($"No one in the band is {d.Who}");
            if (!duties.TryAdd(who, DutyOf(d))) throw new ArgumentException($"{Names.Person(W, who)} has two duties");
        }
        _report = [.. BandWords.Report(W, Band.Day(W, duties))];
        return View();
    }

    Duty DutyOf(DutyDto d)
    {
        var kind = Enum.Parse<DutyKind>(d.Kind, ignoreCase: true);
        var at = d.X is int x && d.Y is int y ? new TileId(x, y) : Map.Of(W).Camp;
        if (!Map.Of(W).InBounds(at)) throw new ArgumentOutOfRangeException(nameof(d), at, "Send them to a tile on the map");
        var focus = d.Focus is { } f ? Enum.Parse<ForageFocus>(f, ignoreCase: true) : ForageFocus.General;
        if (d.Recipe != null) Recipes.Get(d.Recipe);
        if (d.Technology != null) Technologies.Get(d.Technology);
        if (kind == DutyKind.Build && d.Recipe == null) throw new ArgumentException("A build duty names what to build");
        if (kind == DutyKind.Research && d.Technology == null) throw new ArgumentException("A research duty names what to study");
        return new Duty(kind, at, focus, d.Recipe, d.Technology);
    }

    bool Over => Band.Members(W).All(m => !Sim.IsAlive(W.Agent(m)));

    public string View() => JsonSerializer.Serialize(new BandViewDto(
        BandWords.When(W, W.Minute),
        [.. Band.Members(W).Select(Member)],
        [.. Band.Grounds(W).Select(g => new GroundDto(g.Tile.X, g.Tile.Y, Names.Of(g.Terrain)))],
        [.. Recipes.All.Where(r => r.Result.Placed).Select(r => r.Id)],
        [.. Technologies.All.Select(t => t.Id)],
        _report, Over), HostJson.Default.BandViewDto);

    MemberDto Member(AgentId id)
    {
        var a = W.Agent(id);
        string? needs = null;
        if (Sim.IsAlive(a)
            && Priorities.Top(Priorities.OfBody(a.Body, a.Species, a.Mind.FatUsedToKg(a.Body, a.Species), W), Priority.Need) is { } top)
            needs = BandWords.Needs(top.Stat, top.Priority);
        return new MemberDto(id.Value, Names.Person(W, id), Sim.IsAlive(a), needs, [.. a.Mind.Knows ?? []]);
    }
}
