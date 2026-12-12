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

    /// Sets the duties, lives the day and the night after it, and returns the view with the day's report.
    public string Day(string json)
    {
        _report = [.. BandWords.Report(W, Band.Day(W, DutiesOf(json)))];
        return View();
    }

    /// Sets the duties and starts the day, to be watched: Watch runs it on.
    public string Dawn(string json)
    {
        if (_dawn != null || _night != null) throw new InvalidOperationException("The day or night under way is not over: watch it to first light");
        _dawn = Band.Dawn(W, DutiesOf(json));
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

    /// A tile the leader clicked: what the band knows of the tile, as the player's tile sheet tells it, then who is there, each
    /// member and, in the band's sight, anyone or anything else, one row apiece with the player's side panels and their mind.
    public string Inspect(int x, int y)
    {
        var t = new TileId(x, y);
        var m = Map.Of(W);
        if (!m.InBounds(t)) throw new ArgumentException($"Tile {x},{y} is off the map");
        bool seen = Sight().Contains(t);
        var members = Band.Members(W);
        var groups = Company.GroupsAt(W, t).Select(g => g.Where(Sim.IsAlive).ToList())
            .Where(g => g.Count > 0 && (seen || members.Contains(g[0].Id))).ToList();
        var ofKind = groups.SelectMany(g => g).Where(a => !Fauna.HasHands(a)).GroupBy(a => a.Species).ToDictionary(k => k.Key, k => k.ToList());
        var actors = groups.SelectMany(g => g.Select(a => Actor(a, g.Count, ofKind))).ToList();
        return JsonSerializer.Serialize(new BandTileDto(x, y, Map.Describe(m, t), Names.Title(m.TerrainAt(t)), SheetOf(t), actors), HostJson.Default.BandTileDto);
    }

    /// One on the tile, by name: a person's own, an animal's species, numbered where more than one of its kind is there, never its
    /// group's words; an animal's group as how many it is one of.
    BandActorDto Actor(Agent a, int groupCount, Dictionary<Species, List<Agent>> ofKind)
    {
        bool member = Band.Members(W).Contains(a.Id);
        string name = Fauna.HasHands(a) ? Names.Person(W, a.Id)
            : ofKind[a.Species] is { Count: > 1 } kind ? $"{Names.Title(a.Species)} {kind.IndexOf(a) + 1}" : Names.Title(a.Species);
        string? group = Fauna.HasHands(a) || groupCount < 2 ? null
            : Names.Group(a.Species) is { Noun: { } noun } ? $"One of {Names.A(noun)} of {groupCount}" : $"One of {groupCount} {Names.Group(a.Species).Plural}";
        var panel = new ViewBuilder(W, 0, a.Id).Panel(name, member ? MindOf(a) : OthersMind(a));
        return new BandActorDto(a.Id.Value, Words.SpeciesIcon(a.Species), name, Names.Cap(LiveView.Doing(a)), group, member, panel);
    }

    /// The tile as the player's sheet tells it, through the eyes of a member who sees it now, else one who has seen it; who is there
    /// is the actor list's, so the sheet's own sightings are left off.
    TileSheetDto? SheetOf(TileId t)
    {
        var living = Band.Members(W).Select(W.Agent).Where(Sim.IsAlive).ToList();
        var by = living.FirstOrDefault(a => a.Tile == t || Survival.Sight.InSight(W, a, t))
            ?? living.Where(a => MapView.Explored(W, a, t)).MaxBy(a => Memory.Of(a).Explored!.At(t)?.SeenMinute ?? long.MinValue);
        if (by == null) return null;
        var sheet = TileSheet.Of(W, by, t);
        return sheet with { Groups = [.. sheet.Groups.Where(g => g.Title != TileSheet.AnimalsGroup)] };
    }

    /// What a member has in mind: the duty and how it stands, what they want, the plan they are on and its steps, and the activity.
    List<string> MindOf(Agent a)
    {
        var mind = a.Mind;
        var lines = new List<string>
        {
            mind.Duty is not { } d ? "Duty: free for the day" : d.Closed is { } why ? $"Duty done: {BandWords.Duty(W, d)}: {why}" : $"Duty: {BandWords.Duty(W, d)}",
        };
        var wants = BandWords.Wants(Priorities.Of(W, a.Id));
        lines.Add(wants.Count > 0 ? Names.Cap(string.Join("; ", wants)) : "Wants nothing pressing");
        if (mind.Plan is { } plan)
            lines.Add($"Plan: {BandWords.Need(plan.Stat)} at {Words.Of(plan.Priority)}, {Ago(W.Minute - plan.StartedMinute)} in, {plan.TimeLimitMinutes} min allowed");
        foreach (var step in mind.Steps.Take(4))
            lines.Add($"  then {Words.Of(step.Verb)} at {BandWords.At(W, step.At)}{(step.WorkMinutes > 0 ? $", {step.WorkMinutes} min" : "")}");
        lines.Add($"Doing: {LiveView.Doing(a)}");
        if (mind.LastDecision is { Serves: { } served }) lines.Add($"Last chose for: {BandWords.Need(served)}");
        return lines;
    }

    /// Someone not of the band, or an animal: what the observer reads of them, then the plan they are on and its steps.
    List<string> OthersMind(Agent a)
    {
        var lines = LiveView.Insides(W, a).Where(l => Fauna.HasHands(a) ? l.StartsWith("Camp") : true).ToList();
        if (a.Mind.Plan is { } plan)
            lines.Add($"Plan: {BandWords.Need(plan.Stat)} at {Words.Of(plan.Priority)}, {Ago(W.Minute - plan.StartedMinute)} in");
        foreach (var step in a.Mind.Steps.Take(4))
            lines.Add($"  then {Words.Of(step.Verb)} at {BandWords.At(W, step.At)}{(step.WorkMinutes > 0 ? $", {step.WorkMinutes} min" : "")}");
        lines.Add($"Doing: {LiveView.Doing(a)}");
        return lines;
    }

    static string Ago(long minutes) => minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60} min";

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
            if (line != null) _log.Add(new ObserverLogDto(e.Tile.X, e.Tile.Y, line, (e as DutyClosed)?.Who.Value));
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
            [.. Recipes.All.Where(r => r.Result.Placed && !r.Result.Camp).Select(r => new BandChoiceDto(r.Id, r.Name))],
            [.. Technologies.All.Select(t => new BandChoiceDto(t.Id, t.Name))],
            _report, Over, Live()), HostJson.Default.BandViewDto);
    }

    MemberDto Member(AgentId id)
    {
        var a = W.Agent(id);
        var wants = Sim.IsAlive(a) ? BandWords.Wants(Priorities.Of(W, id)) : [];
        return new MemberDto(id.Value, Names.Person(W, id), Sim.IsAlive(a), wants, [.. a.Mind.Knows ?? []], a.Tile.X, a.Tile.Y);
    }
}
