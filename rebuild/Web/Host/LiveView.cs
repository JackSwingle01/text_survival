namespace Survival.Web;

/// The valley as it truly is, for a page that watches it: who is where doing what, and the marks on the ground. Observer mode
/// and the band's watched day draw it on the same map.
public static class LiveView
{
    /// Who is on the map, a herd as one: as a stranger sees them, or for whom person names, by that name, doing and state.
    public static List<ActorDto> Actors(World w, Func<Agent, (string Name, string Doing, string? State)?>? person = null)
    {
        var list = new List<ActorDto>();
        // One actor a herd, its first animal standing for it, with the herd's count.
        foreach (var group in w.Agents.Values.Select(a => a.Tile).Distinct().Order().SelectMany(t => Company.GroupsAt(w, t)))
        {
            var (a, id, count) = (group[0], group[0].Id, group.Count);
            if (!Shown(a)) continue;
            var (name, doing, state) = person?.Invoke(a) ?? (Names.Cap(Cause.Describe(w, id)), Doing(a), Fauna.HasHands(a) ? null : a.Mind.Choice?.GetType().Name);
            var to = a.Crossing is { } c ? Map.Step(c.From, c.Dir) : (TileId?)null;
            list.Add(new ActorDto(id.Value, Fauna.HasHands(a) ? "npc" : "herd", Words.SpeciesIcon(a.Species), name,
                a.Tile.X, a.Tile.Y, count, doing, state,
                Fauna.IsPredator(a.Species), to?.X, to?.Y, a.Crossing is { } cr ? Math.Round(Traversal.CoveredPct(cr), 3) : null));
        }
        return list;
    }

    /// An actor on the map: a living person or animal. A dead person is a body, listed on its tile.
    static bool Shown(Agent a) => Sim.IsAlive(a);

    /// An activity in words: "travel north", "gather", or "deciding" between activities.
    public static string Doing(Agent a) => Sim.ActivityOf(a) switch
    {
        null => "deciding",
        Travel t => $"travel {Names.Of(t.Dir)}",
        var act => string.Concat(act.GetType().Name.Select((ch, i) => i > 0 && char.IsUpper(ch) ? " " + char.ToLowerInvariant(ch) : char.ToLowerInvariant(ch).ToString())),
    };

    /// Fires, stations, shelters, beddings, carcasses, piles, bodies, racks and caches, as they truly are.
    public static List<PlaceMarkDto> Places(World w)
    {
        var marks = new SortedDictionary<TileId, PlaceMarkDto>();
        PlaceMarkDto At(TileId t) => marks.TryGetValue(t, out var p) ? p : new PlaceMarkDto(t.X, t.Y, w.Minute, null, null, null, false, false, false, false);
        foreach (var (_, f) in w.Fires)
            if (f.CarriedBy == null) // a torch goes with its carrier
                marks[f.Tile] = At(f.Tile) with { Fire = Names.Title(Fire.Phase(f)), FireHoursLeft = Fire.IsActive(f) ? Math.Round(Fire.HoursItWillBurn(f), 1) : null };
        foreach (var t in w.Stations.Keys.Select(id => w.Fires[id].Tile).Concat(w.Racks.Values.Select(r => r.Tile)).Distinct())
            if (Stations.MarkAt(w, t) is { } mark) marks[t] = At(t) with { Station = Words.Code(mark) };
        foreach (var (t, s) in w.Shelters) marks[t] = At(t) with { Shelter = s.Name };
        foreach (var t in w.Beddings.Keys) marks[t] = At(t) with { Bedding = Shelters.BeddingOn(w, t)!.Name };
        foreach (var (t, s) in w.Tiles)
        {
            foreach (var c in s.Carcasses ?? [])
                marks[t] = Remains.StageOf(w, t, c) == RemainsStage.Bones ? At(t) with { Bones = true } : At(t) with { Carcass = true };
            if (s.Pile is { } st && !Items.IsEmpty(st)) marks[t] = At(t) with { Pile = true };
        }
        foreach (var a in Nearby.People(w))
            if (!Sim.IsAlive(a)) marks[a.Tile] = At(a.Tile) with { Body = true };
        foreach (var r in w.Racks.Values) marks[r.Tile] = At(r.Tile) with { Rack = true };
        foreach (var c in w.Caches.Values) marks[c.Tile] = At(c.Tile) with { Cache = true };
        return [.. marks.Values];
    }
}
