using System.Text.Json;

namespace Survival.Web;

/// A band's front end: New, then Day for each day; JSON in and out like GameHost, and apart from it, since a band's world holds no player.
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
        TileId? at = d.X is int x && d.Y is int y ? new TileId(x, y) : null;
        if (at is { } tile && !Map.Of(W).InBounds(tile)) throw new ArgumentOutOfRangeException(nameof(d), at, "Send them to a tile on the map");
        var focus = d.Focus is { } f ? Enum.Parse<ForageFocus>(f, ignoreCase: true) : ForageFocus.General;
        if (d.Recipe != null) Recipes.Get(d.Recipe);
        if (d.Technology != null) Technologies.Get(d.Technology);
        if (kind == DutyKind.Build && d.Recipe == null) throw new ArgumentException("A build duty names what to build");
        if (kind == DutyKind.Research && d.Technology == null) throw new ArgumentException("A research duty names what to study");
        return new Duty(kind, at, focus, d.Recipe, d.Technology);
    }

    bool Over => Band.Members(W).All(m => !Sim.IsAlive(W.Agent(m)));

    public string View()
    {
        var (food, fuel) = Band.Stores(W, Map.Of(W).Camp);
        return JsonSerializer.Serialize(new BandViewDto(
            BandWords.When(W, W.Minute),
            [.. Band.Members(W).Select(Member)],
            Math.Round(food), Math.Round(fuel, 1),
            [.. Band.Grounds(W).Select(g => new GroundDto(g.Tile.X, g.Tile.Y, Names.Of(g.Terrain)))],
            [.. Recipes.All.Where(r => r.Result.Placed).Select(r => new BandChoiceDto(r.Id, r.Name))],
            [.. Technologies.All.Select(t => new BandChoiceDto(t.Id, t.Name))],
            _report, Over, MapView.Band(W, [.. Band.Members(W).Select(W.Agent)])), HostJson.Default.BandViewDto);
    }

    MemberDto Member(AgentId id)
    {
        var a = W.Agent(id);
        string? needs = null;
        if (Sim.IsAlive(a)
            && Priorities.Top(Priorities.OfBody(a.Body, a.Species, a.Mind.FatUsedToKg(a.Body, a.Species), W), Priority.Need) is { } top)
            needs = BandWords.Needs(top.Stat, top.Priority);
        var went = a.Mind.Duty?.At;
        return new MemberDto(id.Value, Names.Person(W, id), Sim.IsAlive(a), needs, [.. a.Mind.Knows ?? []], a.Tile.X, a.Tile.Y, went?.X, went?.Y);
    }
}
