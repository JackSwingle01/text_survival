using System.Text.Json;

namespace Survival.Web;

/// A band's front end: New, then for each day either Day, lived whole, or Dawn and then Watch through dusk and the night to
/// first light; JSON in and out like GameHost, and apart from it, since a band's world holds no player.
public sealed class BandHost
{
    World? _world;
    IReadOnlyList<string> _report = [];
    BandDawn? _dawn;
    /// From the dusk report to first light: the day as reported, the night still to be lived.
    BandDay? _night;
    long _firstLight;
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
        _night = null;
        _events.Clear();
        _log.Clear();
        return View();
    }

    /// Sets the jobs, lives the day and the night after it, and returns the view with the day's report.
    public string Day(string json)
    {
        _report = [.. BandWords.Report(W, Band.Day(W, JobsOf(json)))];
        return View();
    }

    /// Sets the jobs and starts the day, to be watched: Watch runs it on.
    public string Dawn(string json)
    {
        if (_dawn != null || _night != null) throw new InvalidOperationException("The day or night under way is not over: watch it to first light");
        _dawn = Band.Dawn(W, JobsOf(json));
        _events.Clear();
        _log.Clear();
        _report = [];
        return Watched(false, false);
    }

    /// The day run on this many minutes, no further than the report: at it, the report is made and View has it. After it, the
    /// night is run on the same way, no further than first light, when any deaths in it join the report and the next dawn waits.
    public string Watch(int minutes)
    {
        if (minutes < 1) throw new ArgumentOutOfRangeException(nameof(minutes), minutes, "Watch at least a minute");
        if (_dawn is { } dawn)
        {
            Run(minutes, dawn.ReportMinute);
            if (W.Minute < dawn.ReportMinute) return Watched(false, false);
            _night = Band.Dusk(W, dawn, _events);
            _report = [.. BandWords.Report(W, _night)];
            (_dawn, _firstLight) = (null, Band.FirstLight(W));
            _events.Clear();
            return Watched(true, false);
        }
        var day = _night ?? throw new InvalidOperationException("No day under way: call Dawn first");
        Run(minutes, _firstLight);
        if (W.Minute < _firstLight) return Watched(true, false);
        _report = [.. BandWords.Report(W, Band.Night(W, day, _events))];
        _night = null;
        return Watched(true, true);
    }

    void Run(int minutes, long until)
    {
        var events = Sim.Advance(W, (int)Math.Min(minutes, until - W.Minute));
        _events.AddRange(events);
        Narrate(events);
    }

    /// The valley as the band knows it, for the watched day's map: what any of them has seen, and what they see now.
    public string TruthMap() => JsonSerializer.Serialize(MapView.Band(W, [.. Band.Members(W).Select(W.Agent)]), HostJson.Default.MapDto);

    /// The tiles any living member sees now: only there are animals and marks shown live.
    HashSet<TileId> Sight() => [.. Band.Members(W).Select(W.Agent).Where(Sim.IsAlive).SelectMany(a => Sight(a))];

    IEnumerable<TileId> Sight(Agent a) => Survival.Sight.InView(W, a);

    /// A tile the leader clicked, as its menu: what the band knows of the tile, then who is there, each member and, in the band's
    /// sight, anyone or anything else; a member's mind opens on their job.
    public string Inspect(int x, int y)
    {
        var t = new TileId(x, y);
        if (!Map.Of(W).InBounds(t)) throw new ArgumentException($"Tile {x},{y} is off the map");
        return JsonSerializer.Serialize(Menu(t, Sight()), HostJson.Default.TileMenuDto);
    }

    /// Whom the leader follows, by id: the menu of the tile they stand on now, as Inspect gives it; or why they can be followed no
    /// longer: dead, gone from the world, or, for anyone outside the band, out of the band's sight, where Inspect would not list them.
    public string Follow(int id)
    {
        var who = new AgentId(id);
        var sight = Sight();
        string? lost = !W.Agents.TryGetValue(who, out var a) ? "Gone from the valley."
            : !Sim.IsAlive(a) ? "Dead."
            : !Band.Members(W).Contains(who) && !sight.Contains(a.Tile) ? "Out of the band's sight."
            : null;
        var dto = new FollowDto(id, lost == null ? Menu(a!.Tile, sight) : null, lost);
        return JsonSerializer.Serialize(dto, HostJson.Default.FollowDto);
    }

    TileMenuDto Menu(TileId t, HashSet<TileId> sight)
    {
        bool seen = sight.Contains(t);
        var members = Band.Members(W);
        List<SheetEntryDto> mind(Agent a) => members.Contains(a.Id) ? [JobEntry(a), .. TileMenu.Mind(W, a)] : TileMenu.Mind(W, a);
        return TileMenu.Of(W, t, SheetOf(t), a => seen || members.Contains(a.Id), mind);
    }

    /// The tile as the player's sheet tells it, through the eyes of a member who sees it now, else one who has seen it.
    TileSheetDto? SheetOf(TileId t)
    {
        var living = Band.Members(W).Select(W.Agent).Where(Sim.IsAlive).ToList();
        var by = living.FirstOrDefault(a => a.Tile == t || Survival.Sight.InSight(W, a, t))
            ?? living.Where(a => MapView.Explored(W, a, t)).MaxBy(a => Memory.Of(a).Explored!.At(t)?.SeenMinute ?? long.MinValue);
        return by == null ? null : TileSheet.Of(W, by, t);
    }

    /// The job the leader set, in the report's words beneath it, then, once it is over, why.
    SheetEntryDto JobEntry(Agent a)
    {
        if (a.Mind.Job is not { } d) return new(new("ui/project", "Job", "Free for the day"), []);
        var lines = new List<SheetFactDto> { new("ui/project", Names.Cap(BandWords.Job(W, d))) };
        if (d.Closed is { } why) lines.Add(new("ui/confirm", Names.Cap(why)));
        return new(new("ui/project", "Job", d.Closed == null ? null : "Done"), lines);
    }

    string Watched(bool dusk, bool firstLight) => JsonSerializer.Serialize(new BandWatchDto(Live(), dusk, firstLight), HostJson.Default.BandWatchDto);

    /// The valley live as far as the band sees it: themselves, what moves in their sight, the marks there and at camp, and the sight
    /// itself, for the fog.
    ObserverViewDto Live()
    {
        var sight = Sight();
        var m = Map.Of(W);
        var camp = m.Camp;
        bool seen(int x, int y) => sight.Contains(new TileId(x, y));
        int explored = Band.Members(W).Sum(id => Memory.Of(W.Agent(id)).Explored?.Count ?? 0);
        return new(W.Minute, ViewBuilder.ClockOf(W, Weather.At(W, W.Minute)), [.. LiveView.Actors(W, Person).Where(a => seen(a.X, a.Y))],
            [.. LiveView.Places(W).Where(p => seen(p.X, p.Y) || (p.X == camp.X && p.Y == camp.Y))], [.. _log],
            [.. sight.Select(t => t.Y * m.Width + t.X).Order()], explored);
    }

    /// A member: by name, doing as the map labels it, and as state their job and how it stands.
    (string Name, string Doing, string? State)? Person(Agent a)
    {
        if (!Band.Members(W).Contains(a.Id)) return null;
        string name = Names.Person(W, a.Id);
        string job = a.Mind.Job is not { } d ? "Free for the day."
            : d.Closed is { } why ? $"Done with {BandWords.Job(W, d)}: {why}." : $"To {BandWords.Job(W, d)}.";
        return (name, $"{name}: {LiveView.Doing(a)}", job);
    }

    /// What the band would hear of: what happens where one of them stands or beside it, and each job as it closes.
    void Narrate(IReadOnlyList<WorldEvent> events)
    {
        var near = Band.Members(W).Select(W.Agent).Where(Sim.IsAlive).Select(a => a.Tile).ToList();
        foreach (var e in events)
        {
            var line = e is JobClosed c ? new LogDto(c.Minute, $"{Names.Person(W, c.Who)}: {BandWords.Job(W, W.Agent(c.Who).Mind.Job!)}: {c.Reason}.", "good", "")
                : Journal.Files(e) && near.Exists(t => Math.Abs(t.X - e.Tile.X) + Math.Abs(t.Y - e.Tile.Y) <= 1) && Narration.Of(W, e) is { } told ? Words.Log(told) : null;
            if (line != null) _log.Add(new ObserverLogDto(e.Tile.X, e.Tile.Y, line, (e as JobClosed)?.Who.Value));
        }
        if (_log.Count > Observer.LogShown) _log.RemoveRange(0, _log.Count - Observer.LogShown);
    }

    Dictionary<AgentId, Job> JobsOf(string json)
    {
        var day = JsonSerializer.Deserialize(json, HostJson.Default.DayDto) ?? throw new JsonException("No jobs");
        if (Over) throw new InvalidOperationException("The band is gone");
        if (_dawn != null) throw new InvalidOperationException("A day is under way: watch it to dusk first");
        var jobs = new Dictionary<AgentId, Job>();
        foreach (var d in day.Jobs)
        {
            var who = new AgentId(d.Who);
            if (!Band.Members(W).Contains(who)) throw new ArgumentException($"No one in the band is {d.Who}");
            if (!jobs.TryAdd(who, JobOf(d))) throw new ArgumentException($"{Names.Person(W, who)} has two jobs");
        }
        return jobs;
    }

    Job JobOf(BandJobDto d)
    {
        var kind = Enum.Parse<JobKind>(d.Kind, ignoreCase: true);
        TileId? at = d.X is int x && d.Y is int y ? new TileId(x, y) : null;
        if (at is { } tile && !Map.Of(W).InBounds(tile)) throw new ArgumentOutOfRangeException(nameof(d), at, "Send them to a tile on the map");
        var focus = d.Focus is { } f ? Enum.Parse<ForageFocus>(f, ignoreCase: true) : ForageFocus.General;
        if (d.Recipe != null) Recipes.Get(d.Recipe);
        if (d.Technology != null) Technologies.Get(d.Technology);
        if (kind == JobKind.Build && d.Recipe == null) throw new ArgumentException("A build job names what to build");
        if (kind == JobKind.Research && d.Technology == null) throw new ArgumentException("A research job names what to study");
        return new Job(kind, at, focus, d.Recipe, d.Technology);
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
            [.. AskableJobs.All.Select(j => new AskableJobDto(j.Label, j.Kind.ToString(), j.Focus == ForageFocus.General ? null : j.Focus.ToString(),
                [.. AskableJobs.Choices(j).Select(r => new BandChoiceDto(r.Id, r.Name))]))],
            _report, Over, Live()), HostJson.Default.BandViewDto);
    }

    MemberDto Member(AgentId id)
    {
        var a = W.Agent(id);
        var wants = Sim.IsAlive(a) ? BandWords.Wants(Priorities.Of(W, id)) : [];
        return new MemberDto(id.Value, Names.Person(W, id), Sim.IsAlive(a), wants, [.. a.Mind.Knows ?? []], a.Tile.X, a.Tile.Y,
            ViewBuilder.ClothingHeat(a.Body));
    }
}
