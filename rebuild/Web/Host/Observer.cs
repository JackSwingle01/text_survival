using System.Text.Json;

namespace Survival.Web;

/// Observer mode (GLOSSARY), development only: a world with no player in it, drawn as it truly is.
/// New, then Advance at whatever rate the page runs; Spawn puts a thing on a tile; Inspect describes
/// a tile as a person standing there would find it. JSON in and out like GameHost, and apart from it:
/// nothing here reads anyone's Memory, and nothing the player's boundary does reads this.
///
/// The player is taken out of the world, so Sim.Advance runs NPCs and animals on their own minds. What
/// looks the player up (Map.Outcome, Verbs.At, ViewBuilder) is never called on this world.
public sealed class Observer
{
    World? _world;
    readonly List<ObserverLogDto> _log = [];

    public const int MaxLog = 200, LogShown = 60;

    /// What the spawn tool can put on a tile: one row per kind, so a herd or an item is a new row. Each
    /// makes its thing on a passable tile; the tile is checked before it is asked.
    sealed record Spawnable(string Id, string Label, Action<World, TileId> Make);

    static readonly Spawnable[] Spawnables =
    [
        new("npc", "Person (NPC)", (w, t) => Npc.Spawn(w, t)),
    ];

    World W => _world ?? throw new InvalidOperationException("No world: call New first");

    /// Read access for tests; the page never sees it.
    internal World World => W;

    /// A new world from this seed with the player taken out: what can be spawned, and the first view.
    public string New(int seed)
    {
        _world = World.New(seed);
        _world.Agents.Remove(AgentId.Player);
        _log.Clear();
        return JsonSerializer.Serialize(new ObserverStartDto([.. Spawnables.Select(s => new SpawnableDto(s.Id, s.Label))], ViewOf(W)),
            HostJson.Default.ObserverStartDto);
    }

    public string View() => JsonSerializer.Serialize(ViewOf(W), HostJson.Default.ObserverViewDto);

    /// The whole valley as it is (MapView.Truth). The page asks for it when the view's minute has moved
    /// past the map it holds, as often as it can afford to redraw.
    public string TruthMap() => JsonSerializer.Serialize(MapView.Truth(W), HostJson.Default.MapDto);

    ObserverViewDto ViewOf(World w) => new(w.Minute, ViewBuilder.ClockOf(w, Weather.At(w, w.Minute)),
        LiveView.Actors(w), LiveView.Places(w), [.. _log.TakeLast(LogShown)]);

    /// Runs the world on for this many minutes with nobody acting for the player (Sim.Advance).
    public string Advance(int minutes)
    {
        var w = W;
        var events = Sim.Advance(w, minutes);
        foreach (var e in events)
            if (Journal.Files(e) && Narration.Of(w, e) is { } line) _log.Add(new ObserverLogDto(e.Tile.X, e.Tile.Y, Words.Log(line)));
        if (_log.Count > MaxLog) _log.RemoveRange(0, _log.Count - MaxLog);
        return View();
    }

    /// Puts one of Spawnables on the tile. Unknown kinds, tiles off the map and ground nothing can
    /// stand on are refused.
    public string Spawn(string kind, int x, int y)
    {
        var w = W;
        var m = Map.Of(w);
        var what = Spawnables.FirstOrDefault(s => s.Id == kind)
            ?? throw new ArgumentException($"Nothing to spawn called '{kind}'; there are {string.Join(", ", Spawnables.Select(s => s.Id))}");
        var t = new TileId(x, y);
        if (!m.InBounds(t)) throw new ArgumentException($"Tile {x},{y} is off the map");
        if (!m.TerrainAt(t).IsPassable()) throw new ArgumentException($"Nothing can stand on {Names.Of(m.TerrainAt(t))} at {x},{y}");
        what.Make(w, t);
        return View();
    }

    /// A tile as a person standing on it would find it, and who is there.
    public string Inspect(int x, int y)
    {
        var w = W;
        var m = Map.Of(w);
        var t = new TileId(x, y);
        if (!m.InBounds(t)) throw new ArgumentException($"Tile {x},{y} is off the map");
        var features = LocationFeatures.At(w, t).Select(f => new TileFeatureDto(f.Kind.ToString().ToLowerInvariant(), Verbs.NameOf(w, f),
            f.Kind == LocationFeatureKind.Pool && !w.Agents.Values.Any(a => Fauna.HasHands(a) && Pools.Knows(w, a.Id, new PoolId(t, f.Index))))).ToList();
        var actors = w.Agents.Values.Where(a => a.Tile == t && Sim.IsAlive(a))
            .Select(a => new ActorDetailDto(a.Id.Value, Names.Cap(Cause.Describe(w, a.Id)), LiveView.Doing(a), Insides(a))).ToList();
        var fire = Fire.PitAt(w, t) is FireId id ? ViewBuilder.FireOf(w.Fires[id]) : null;
        return JsonSerializer.Serialize(new TileDto(x, y, Map.Describe(m, t), Names.Title(m.TerrainAt(t)), Map.DiscoveryText(w, t), fire, features, actors),
            HostJson.Default.TileDto);
    }

    /// What is going on inside an actor, in lines: a person's stats by tier and effects; an animal's last choice and hunger.
    List<string> Insides(Agent a)
    {
        var w = W;
        var lines = new List<string>();
        if (!Fauna.HasHands(a))
        {
            var h = a.Mind;
            if (h.Choice is { } chose) lines.Add($"Chose: {chose.GetType().Name}");
            if (Fauna.Fleeing(h)) lines.Add("Running");
            lines.Add($"Herd: {Company.HerdOf(w, a).Count} here");
            lines.Add($"Fear: {Names.Pct(h.Fear)}");
            if (h.LastFedMinute > Mind.Never) lines.Add($"Last fed: {Ago(w.Minute - h.LastFedMinute)} ago");
            if (h.Camp is { } den) lines.Add($"Den: {den.X},{den.Y}");
            // A roam: a food plan walking to a tile that pays nothing there (Needs.Roam).
            if (h.Plan is { Stat: Stat.Food } && h.Steps is [{ Verb: StepVerb.Go, At: var f }, ..]) lines.Add($"Ranging to {f.X},{f.Y}");
            return lines;
        }
        var b = a.Body;
        lines.Add($"Warmth: {PriorityOf(a, Stat.Warmth)}");
        lines.Add($"Body: {b.CoreTempF:0.0}°F");
        lines.Add($"Food: {PriorityOf(a, Stat.Food)}");
        lines.Add($"Calories: {b.CaloriesKcal:0} kcal");
        lines.Add($"Fat: {b.FatKg:0.0} kg");
        lines.Add($"Water: {PriorityOf(a, Stat.Water)}");
        lines.Add($"Hydration: {Names.Pct(b.HydrationPct)}");
        lines.Add($"Rest: {PriorityOf(a, Stat.Rest)}");
        lines.Add($"Rested: {Names.Pct(ViewBuilder.Rested(b))}");
        foreach (var (kind, severity) in Deprivations.Of(b).Where(d => d.Severity > 0.01)) lines.Add($"{Names.Title(kind)} {Names.Pct(severity)}");
        foreach (var e in b.Effects.Where(e => e.Severity > 0.01)) lines.Add($"{Names.Title(e.Kind)} {Names.Pct(e.Severity)}");
        if (Bleeding.Level(b) is var bleeding and > 0.01) lines.Add($"Bleeding {Names.Pct(bleeding)}");
        lines.Add($"Carrying {Items.CarriedKg(a):0.0} kg in pack and clothes, load {Names.Pct(Items.EncumbrancePct(a))}");
        if (!a.Mind.FromInput) lines.Add(a.Mind.Camp is TileId c ? $"Camp: {c.X},{c.Y}" : "Camp: none");
        return lines;
    }

    /// An NPC's as its mind last decided (unranked: none; not yet decided, as after a load: "undecided"); the player's as the page reads them.
    string PriorityOf(Agent a, Stat stat)
    {
        if (a.Mind.FromInput) return Words.Of(Priorities.Of(W, a.Id)[stat]);
        return a.Mind.LastDecision is { } d ? Words.Of(d.Ranked.FirstOrDefault(x => x.Stat == stat).Priority) : "undecided";
    }

    static string Ago(long minutes) => minutes < 60 ? $"{minutes} min" : minutes < 2880 ? $"{minutes / 60} h" : $"{minutes / 1440} d";
}
