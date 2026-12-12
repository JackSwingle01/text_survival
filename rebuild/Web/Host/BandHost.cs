using System.Text.Json;

namespace Survival.Web;

/// A band's front end: New, then for each day either Day, lived whole, or Dawn and then Watch until it reaches dusk; JSON in and
/// out like GameHost, and apart from it, since a band's world holds no player.
public sealed class BandHost
{
    World? _world;
    IReadOnlyList<string> _report = [];
    BandDawn? _dawn;
    readonly List<WorldEvent> _events = [];
    readonly List<ObserverLogDto> _log = [];

    World W => _world ?? throw new InvalidOperationException("No band: call New first");

    /// Read access for tests; the page never sees it.
    internal World World => W;

    public string New(int seed)
    {
        _world = Band.Start(seed);
        _report = [];
        _dawn = null;
        _events.Clear();
        _log.Clear();
        return View();
    }

    /// Sets the duties, lives the day and the night after it, and returns the view with the day's report.
    public string Day(string json)
    {
        _report = [.. BandWords.Report(W, Band.Day(W, DutiesOf(json)))];
        return View();
    }

    /// Sets the duties and starts the day, to be watched: Watch runs it on.
    public string Dawn(string json)
    {
        _dawn = Band.Dawn(W, DutiesOf(json));
        _events.Clear();
        _log.Clear();
        _report = [];
        return Watched(false);
    }

    /// The day run on this many minutes, no further than the report: at it, the report is made and the night lived, and
    /// View has it.
    public string Watch(int minutes)
    {
        var dawn = _dawn ?? throw new InvalidOperationException("No day under way: call Dawn first");
        if (minutes < 1) throw new ArgumentOutOfRangeException(nameof(minutes), minutes, "Watch at least a minute");
        var events = Sim.Advance(W, (int)Math.Min(minutes, dawn.ReportMinute - W.Minute));
        _events.AddRange(events);
        Narrate(events);
        if (W.Minute < dawn.ReportMinute) return Watched(false);
        _report = [.. BandWords.Report(W, Band.Dusk(W, dawn, _events))];
        _dawn = null;
        return Watched(true);
    }

    /// The whole valley as it is, for the watched day's map.
    public string TruthMap() => JsonSerializer.Serialize(MapView.Truth(W), HostJson.Default.MapDto);

    string Watched(bool dusk) => JsonSerializer.Serialize(new BandWatchDto(Live(), dusk), HostJson.Default.BandWatchDto);

    ObserverViewDto Live() => new(W.Minute, ViewBuilder.ClockOf(W, Weather.At(W, W.Minute)), LiveView.Actors(W, Person), LiveView.Places(W), [.. _log]);

    /// A member: by name, doing as the map labels it, and as state their duty and how it stands.
    (string Name, string Doing, string? State)? Person(Agent a)
    {
        if (!Band.Members(W).Contains(a.Id)) return null;
        string name = Names.Person(W, a.Id);
        string duty = a.Mind.Duty is not { } d ? "Free for the day."
            : d.Closed is { } why ? $"Done with {BandWords.Duty(W, d)}: {why}." : $"To {BandWords.Duty(W, d)}.";
        return (name, $"{name}: {LiveView.Doing(a)}", duty);
    }

    /// What the band would hear of: what happens where one of them stands or beside it, and each duty as it closes.
    void Narrate(IReadOnlyList<WorldEvent> events)
    {
        var near = Band.Members(W).Select(W.Agent).Where(Sim.IsAlive).Select(a => a.Tile).ToList();
        foreach (var e in events)
        {
            var line = e is DutyClosed c ? new LogDto(c.Minute, $"{Names.Person(W, c.Who)}: {BandWords.Duty(W, W.Agent(c.Who).Mind.Duty!)}: {c.Reason}.", "good", "")
                : Journal.Files(e) && near.Exists(t => Math.Abs(t.X - e.Tile.X) + Math.Abs(t.Y - e.Tile.Y) <= 1) && Narration.Of(W, e) is { } told ? Words.Log(told) : null;
            if (line != null) _log.Add(new ObserverLogDto(e.Tile.X, e.Tile.Y, line));
        }
        if (_log.Count > Observer.LogShown) _log.RemoveRange(0, _log.Count - Observer.LogShown);
    }

    Dictionary<AgentId, Duty> DutiesOf(string json)
    {
        var day = JsonSerializer.Deserialize(json, HostJson.Default.DayDto) ?? throw new JsonException("No duties");
        if (Over) throw new InvalidOperationException("The band is gone");
        if (_dawn != null) throw new InvalidOperationException("A day is under way: watch it to dusk first");
        var duties = new Dictionary<AgentId, Duty>();
        foreach (var d in day.Duties)
        {
            var who = new AgentId(d.Who);
            if (!Band.Members(W).Contains(who)) throw new ArgumentException($"No one in the band is {d.Who}");
            if (!duties.TryAdd(who, DutyOf(d))) throw new ArgumentException($"{Names.Person(W, who)} has two duties");
        }
        return duties;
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
        var pile = Band.Stores(W, Map.Of(W).Camp);
        return JsonSerializer.Serialize(new BandViewDto(
            BandWords.When(W, W.Minute),
            [.. Band.Members(W).Select(Member)],
            Math.Round(pile.FoodKcal), Math.Round(pile.FuelKg, 1), Math.Round(pile.WaterL, 1),
            [.. Band.Grounds(W).Select(g => new GroundDto(g.Tile.X, g.Tile.Y, Names.Of(g.Terrain)))],
            [.. Recipes.All.Where(r => r.Result.Placed).Select(r => new BandChoiceDto(r.Id, r.Name))],
            [.. Technologies.All.Select(t => new BandChoiceDto(t.Id, t.Name))],
            _report, Over, Live()), HostJson.Default.BandViewDto);
    }

    MemberDto Member(AgentId id)
    {
        var a = W.Agent(id);
        string? needs = null;
        if (Sim.IsAlive(a)
            && Priorities.Top(Priorities.OfBody(a.Body, a.Species, a.Mind.FatUsedToKg(a.Body, a.Species), W), Priority.Need) is { } top)
            needs = BandWords.Needs(top.Stat, top.Priority);
        return new MemberDto(id.Value, Names.Person(W, id), Sim.IsAlive(a), needs, [.. a.Mind.Knows ?? []], a.Tile.X, a.Tile.Y);
    }
}
