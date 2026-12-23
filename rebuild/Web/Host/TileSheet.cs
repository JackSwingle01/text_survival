namespace Survival.Web;

/// A known tile's sheet (TileSheetDto): every fact the player has of it. In sight it reads the present; out of sight
/// only the person's memory and the map, which never changes, so nothing done there since reaches it (clean-room decision 7).
static class TileSheet
{
    public const string AnimalsGroup = "Animals";

    public static TileSheetDto Of(World world, Agent person, TileId t)
    {
        var m = Map.Of(world);
        var memory = Memory.Of(person);
        bool inSight = t == person.Tile || Sight.InSight(world, person, t);
        RememberedGround? seen = inSight ? null : memory.Explored?.At(t) ?? throw new InvalidOperationException($"Tile {t} is out of sight and was never seen");
        long minute = seen?.SeenMinute ?? world.Minute;
        var ground = seen?.Surface ?? SeenSurface.Of(Ground.Within(world, t));
        var mem = memory.Places.GetValueOrDefault(t);
        bool passable = m.TerrainAt(t).IsPassable();
        return new TileSheetDto(t.X, t.Y, Map.PlaceName(m, t) ?? Names.Title(Map.LandformOf(m, t, minute)), seen?.SeenMinute, [
            new("The place", true, Place(m, person, t, minute, ground, passable)),
            new("Here", true, Here(world, person, t, inSight, mem)),
            new(AnimalsGroup, true, Animals(world, person, t)),
            new("Forage", true, Forage(mem, t == person.Tile)),
            new("Ground", false, passable ? GroundOf(m, t, minute, ground) : []),
            new("Shelter from the weather", false, Shelter(m, t)),
        ]);
    }

    static SheetEntryDto One(string icon, string label, string? value = null, long? minute = null) => new(new(icon, label, value, minute), []);

    static List<SheetEntryDto> Place(GeneratedMap m, Agent person, TileId t, long minute, SeenSurface ground, bool passable)
    {
        var entries = new List<SheetEntryDto>();
        if (Map.PlaceName(m, t) is { } name) entries.Add(One("ui/location", "Name", name));
        entries.Add(One("ui/location", "Terrain", Names.Title(Map.LandformOf(m, t, minute))));
        if (m.BesideRiver(t)) entries.Add(One("ui/water", "River", Map.IsFrozen(m, t, minute) ? "Frozen" : "Open"));
        if (passable && Traversal.CannotWalk(person) == null)
        {
            double speed = SpeciesTable.WalkingSpeed(person.Species, Traversal.PaceBody(person)); // unloaded: what is in the pack is not the tile's
            entries.Add(One("ui/clock", "To cross", $"{Trip.AcrossMinutes(m, t, minute, speed, ground.TraversalFactor)} min"));
        }
        return entries;
    }

    /// The things on the tile. In sight, what a look from afar takes in is as it is now; the signs as last noticed (Memories.Look,
    /// every look in sight and every minute underfoot); what only standing on the tile tells (fuel, the fire's work, the
    /// remains' reading, a pile's goods) is as of the last visit, and says when, unless the person stands there.
    static List<SheetEntryDto> Here(World world, Agent person, TileId t, bool inSight, TileMemory? mem)
    {
        bool underfoot = t == person.Tile;
        var glimpse = inSight ? Memories.Glimpse(world, t, knowsPit: underfoot || mem?.Fire != null)
            : mem is { } r ? new Glimpsed(r.Trees, r.Water, r.Fire, r.Shelter, r.Danger.HasFlag(Danger.Den)) : default;
        long? visited = underfoot ? null : mem?.VisitedMinute;
        var entries = new List<SheetEntryDto>();
        if (glimpse.Fire is { } phase)
        {
            var lines = new List<SheetFactDto>();
            if (underfoot && Fire.CurrentPitAt(world, t) is { } pit && Fire.IsActive(pit))
                lines.Add(new("ui/fuel", "Fuel", Names.Hours(Fire.HoursItWillBurn(world, pit))));
            else if (!underfoot && Fire.Burns(phase) && mem?.FireHours is double hours)
                lines.Add(new("ui/fuel", "Fuel", Names.Hours(hours), visited));
            if (underfoot && Fire.PitAt(world, t) is FireId fire && world.Stations.GetValueOrDefault(fire) is { } station)
                lines.AddRange(Stations.Contents(station).Select(Content));
            else if (!underfoot && mem?.Station is { } seen)
                lines.Add(new(Words.ResourceIcon(seen.What), Names.Title(seen.What), Names.Title(seen.Stage), visited));
            entries.Add(new(new(Fire.Burns(phase) ? "fire" : "embers", "Fire pit", Names.Title(phase)), lines));
        }
        if (glimpse.Shelter is { } shelter) entries.Add(One("shelter", "Shelter", shelter));
        IReadOnlyList<string> unfinished = underfoot ? Making.UnfinishedOnPile(world, t) : [];
        foreach (var sign in mem?.Signs ?? [])
            if (SignEntry(sign, mem!, visited, unfinished) is { } entry) entries.Add(entry);
        if (mem?.Rack == true)
            entries.Add(new(new("curing", "Rack", null, visited), underfoot
                ? [.. Stations.RackContentsAt(world, t).Select(Content)]
                : []));
        if (mem?.Cache == true) entries.Add(One("cache", "Cache", null, visited));
        // As last checked, even underfoot: what it holds now is learned by checking it.
        if (mem?.Snare is { } snare) entries.Add(One("trap", Items.GearKinds[snare.Gear].Name, SnareWord(snare), snare.Minute));
        var discovered = Memory.Of(person).Discovered.Where(id => id.Tile == t).Select(id => Pools.Def(world, id)).ToList();
        foreach (var stock in discovered.OfType<StockPool>()) entries.Add(One(Words.PoolIcon(stock), stock.Name));
        foreach (var hotspot in discovered.OfType<SmallGameFind>()) entries.Add(One(Words.PoolIcon(hotspot), hotspot.Name));
        foreach (var den in discovered.OfType<SmallGameDen>()) entries.Add(One(Words.PoolIcon(den), den.Name));
        if (glimpse.Den) entries.Add(One("danger", "Den"));
        if (mem?.Danger.HasFlag(Danger.Hurt) == true) entries.Add(One("ui/blood", "You were hurt here"));
        if (glimpse.Trees) entries.Add(One("forest", "Standing trees"));
        if (glimpse.Water) entries.Add(One("ui/water", "Open water"));
        return entries;
    }

    /// One thing at a station, as standing beside it shows: "Water", "Ready, 4 L".
    static SheetFactDto Content(StationContent c) => new(Words.ResourceIcon(c.What), Names.Title(c.What), $"{Names.Title(c.Stage)}, {Names.Weighed(c.What, c.Kg)}");

    /// A held sign as its trace reads (TileMemory.Signs), with what standing there told of the same thing (its mark, as of
    /// the visit). A fire pit and a shelter are the look from afar's own entries.
    static SheetEntryDto? SignEntry(SeenSign sign, TileMemory mem, long? visited, IReadOnlyList<string> unfinished) => sign.Kind switch
    {
        SignKind.FirePit or SignKind.Shelter => null,
        SignKind.Bedding => One("bed", "Bedding", sign.Name),
        SignKind.Carcass => mem.Carcasses?.Where(c => c.Id == sign.LocationFeature.Index).Select(c => (SeenCarcass?)c).FirstOrDefault() is { } seen
            ? FleshEntry(new("carcass", "Carcass", sign.Name, visited), seen.Read)
            : One("carcass", "Carcass", sign.Name),
        SignKind.Bones => BonesEntry(new("bones", "Bones", sign.Name), sign.MadeMinute!.Value),
        // A body is known by when it died: a dead person's mark keeps no id.
        SignKind.Body => mem.Bodies?.Where(b => b.DiedMinute == sign.MadeMinute).Select(b => (SeenBody?)b).FirstOrDefault() switch
        {
            { Read: null } skeleton => BonesEntry(new("bones", "A body", "Skeleton", visited), skeleton.DiedMinute),
            { } flesh => FleshEntry(new("body", "A body", null, visited), flesh.Read),
            null => One("body", "A body"),
        },
        // Seen from afar, a pile's goods are not known.
        SignKind.Pile => PileEntry(mem.Pile ?? [], visited, unfinished),
        SignKind.Prints => sign.Prints is { } p ? new(new(Words.TrackIcon(p.Maker), "Prints", Names.Title(p.Maker)), [
                new("ui/tracks", "Count", p.Traffic.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new("ui/follow", "Heading", p.Pattern == TrafficPattern.Heading ? Names.Title(p.Heading) : "Mixed"),
                new("ui/clock", "Made", null, sign.MadeMinute),
            ]) : throw new InvalidOperationException($"{sign.LocationFeature}: prints held without their reading"),
        SignKind.Trail => new(new("ui/tracks", Names.Title(sign.Tier!.Value), null), [new("ui/follow", "Heading", Names.Title(sign.LocationFeature.TrailDirection!.Value))]),
        SignKind.Trodden => Aged("ui/tracks", "Trodden ground", sign),
        SignKind.WorkedGround => Aged("ui/foraging", "Worked ground", sign),
        SignKind.Grazed => Aged("ui/foraging", "Grazed ground", sign),
        SignKind.Picked => Aged("ui/foraging", "Picked over", sign),
        // Whose it is is learned only by one who knew them, as their body's is.
        SignKind.Grave => new(new("ui/burial", "Grave"), [new("ui/clock", "Dug", null, sign.MadeMinute)]),
        SignKind.Felled => new(new("forest", "Felled trees"), [new("ui/inspect", "Stumps", sign.Stumps!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))]),
    };

    /// A pile by its weight, in four parts that are always there, so the sheet keeps its height as its goods change: its food by
    /// what it would feed, its fuel, its water and the rest; each opens to its goods, the rest to
    /// unfinished work too. Seen from afar, it holds nothing known.
    public static SheetEntryDto PileEntry(IReadOnlyDictionary<Resource, double> pile, long? visited, IReadOnlyList<string> unfinished)
    {
        var parts = pile.Where(p => p.Value > 0).GroupBy(p => PartOf(p.Key)).ToDictionary(g => g.Key, g => g.ToList());
        List<KeyValuePair<Resource, double>> of(PilePart part) => parts.GetValueOrDefault(part) ?? [];
        double kg(PilePart part) => of(part).Sum(p => p.Value);
        SheetEntryDto part(PilePart part, string icon, string label, string value) =>
            new(new(icon, label, value), [.. of(part).Select(p => new SheetFactDto(icon, Names.Title(p.Key), Names.InLiters(p.Key) ? Names.Liters(p.Value) : Names.Kg(p.Value)))]);
        List<SheetFactDto> projects = [.. unfinished.Select(work => new SheetFactDto("ui/project", Names.Cap(work)))];
        if (pile.Count == 0) return new(new("cache", "Pile"), projects);
        double kcal = of(PilePart.Food).Sum(p => p.Value * Items.Resources[p.Key].KcalPerKg);
        var other = part(PilePart.Other, "ui/materials", "Other", Names.Kg(kg(PilePart.Other)));
        return new(new("cache", "Pile", Names.Kg(pile.Values.Sum()), visited), [], Parts: [
            part(PilePart.Food, "ui/food", "Food", $"{kcal.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture)} kcal"),
            part(PilePart.Fuel, "ui/fuel", "Fuel", Names.Kg(kg(PilePart.Fuel))),
            part(PilePart.Water, "ui/water", "Water", Names.Liters(kg(PilePart.Water))),
            other with { Lines = [.. other.Lines, .. projects] },
        ]);
    }

    enum PilePart { Food, Fuel, Water, Other }

    static PilePart PartOf(Resource r) =>
        r == Resource.Water ? PilePart.Water
        : Items.Resources[r].Category == ResourceCategory.Food ? PilePart.Food
        : Fire.IsFuel(r) ? PilePart.Fuel
        : PilePart.Other;

    static SheetEntryDto Aged(string icon, string label, SeenSign sign) => new(new(icon, label), [new("ui/clock", "Last", null, sign.MadeMinute)]);

    /// Remains with flesh on them, from the reading alone (RemainsReading holds no cause, so none reaches the page): each wound
    /// by its maker, or none, the condition, then who has eaten from it.
    static SheetEntryDto FleshEntry(SheetFactDto head, RemainsReading? read)
    {
        var lines = new List<SheetFactDto>();
        if (read is null) return new(head, lines);
        foreach (var (label, value) in read.Wounds.Select(Names.Wound)) lines.Add(new("ui/blood", label, value));
        if (read.Wounds.Count == 0) lines.Add(new("ui/blood", "No wounds"));
        if (read.Look is { } look) lines.Add(new("ui/vitality", "Condition", Names.Title(look)));
        foreach (var eater in read.EatenBy) lines.Add(new("ui/food", "Eaten by", Names.Title(eater)));
        return new(head, lines);
    }

    /// Bones show only that they are bones and how old.
    static SheetEntryDto BonesEntry(SheetFactDto head, long diedMinute) => new(head, [new("ui/clock", "Died", null, diedMinute)]);

    static List<SheetEntryDto> Animals(World world, Agent person, TileId t)
    {
        return [.. Memories.Seen(world, person).Where(s => s.Value.Tile == t).Select(s =>
        {
            var name = MapView.PersonSeen(world, s.Key, s.Value);
            return new SheetEntryDto(new(Words.SpeciesIcon(s.Value.Species), name ?? Names.Title(s.Value.Species)), [.. SightingLines(s.Value, herd: name == null)],
                OpinionOfYou(world, person, s.Key, t));
        })];
    }

    /// A person standing with the player now: what they think of the player, and what moved it, the latest first.
    public static OpinionDto? OpinionOfYou(World world, Agent person, AgentId id, TileId t)
    {
        if (t != person.Tile || id == person.Id || !world.Agents.TryGetValue(id, out var them)) return null;
        bool withYou = them.Tile == person.Tile && Sim.InTheWorld(world, them);
        if (!withYou || them.Species != Species.Human) return null;
        var pronoun = them.Body.Sex == Sex.Female ? ("her", "her") : ("his", "him");
        double value = Math.Round(Opinion.Of(them, person), 2);
        return new(value == 0 ? 0 : value, [.. Opinion.CausesOf(them, person).Reverse().Select(c => Cause(c, pronoun))]);
    }

    /// What the player did, as the one who saw it took it; time together is never kept as a cause.
    static SheetFactDto Cause(OpinionCauseSeen c, (string Their, string Them) p)
    {
        var (icon, line) = c.What switch
        {
            OpinionCause.Attacked => ("ui/spear", $"You fought {p.Them}"),
            OpinionCause.FoughtTogether => ("ui/spear", $"You fought beside {p.Them}"),
            OpinionCause.FedTheFire => ("ui/fuel", $"You fed the fire at {p.Their} camp"),
            OpinionCause.GaveToThePile => ("ui/give", $"You added to {p.Their} pile"),
            OpinionCause.TookFromThePile => ("ui/storage", $"You took from {p.Their} pile"),
            OpinionCause.GaveWhatINeeded => ("ui/give", $"You gave {p.Them} what was needed"),
            OpinionCause.GaveMe => ("ui/give", $"You gave {p.Them} something"),
            OpinionCause.TimeTogether => throw new ArgumentOutOfRangeException(nameof(c), c.What, "time together is never kept as a cause"),
        };
        return new(icon, line, null, c.Minute);
    }

    /// A herd's count; what it or a person was doing, and when.
    static IEnumerable<SheetFactDto> SightingLines(Sighting s, bool herd)
    {
        if (herd) yield return new("ui/beasts", "Count", s.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (Names.Doing(s) is { } doing && Words.ActivityIcon(s) is { } icon) yield return new(icon, "Activity", doing);
        yield return new("ui/inspect", "Seen", null, s.Minute);
    }

    static string SnareWord(SnareSeen seen) => seen.Found switch
    {
        SnareFound.Set => "Set",
        SnareFound.Empty => "Empty",
        SnareFound.Catch => "Took a catch",
        SnareFound.Broken => $"Broken by {Names.A(Names.Of(seen.By ?? throw new ArgumentException("a broken snare is remembered with its breaker", nameof(seen))))}",
    };

    static List<SheetEntryDto> Forage(TileMemory? mem, bool underfoot)
    {
        var entries = new List<SheetEntryDto>();
        if (mem is not { } r) return entries;
        if (r.Foraged && r.ForageDensity is double density)
            entries.Add(One("ui/foraging", "Forage", Names.Cap(Pools.QualityWord(density)), underfoot ? null : r.VisitedMinute));
        // As last hunted, underfoot too: standing here does not renew it.
        if (r.SmallGame is { } game) entries.Add(One("ui/spear", "Small game", Names.Cap(Pools.QualityWord(game.Density)), game.Minute));
        if (r.SearchedHours > 0) entries.Add(One("ui/inspect", "Searched", Names.Hours(r.SearchedHours)));
        return entries;
    }

    /// Only what is there, and the footing always.
    static List<SheetEntryDto> GroundOf(GeneratedMap m, TileId t, long minute, SeenSurface g)
    {
        var entries = new List<SheetEntryDto>();
        if (Cm(g.SnowDepthM) > 0) entries.Add(One("ui/precipitation", "Snow", $"{Cm(g.SnowDepthM)} cm"));
        if (g.Top is { } top) entries.Add(One(top == SurfaceKind.Ice ? "ice" : "ui/tracks", "Surface", Names.Title(top)));
        if (Cm(g.WaterDepthM) > 0) entries.Add(One("ui/water", "Standing water", $"{Cm(g.WaterDepthM)} cm"));
        entries.Add(One("ui/follow", "Footing", Names.Title(Traversal.FootingOf(m, t, minute, g))));
        return entries;
    }

    static int Cm(double m) => (int)Math.Round(m * 100);

    /// The tile's own: a shelter on it is its own entry under Here.
    static List<SheetEntryDto> Shelter(GeneratedMap m, TileId t)
    {
        double wind = Map.WindFactor(m, t);
        return [
            wind > 1 ? One("ui/wind", "Exposed", $"+{Names.Pct(wind - 1)} wind") : One("ui/wind", "Wind cut", Names.Pct(1 - wind)),
            One("ui/shelter", "Overhead cover", Names.Pct(Map.OverheadCover(m, t))),
        ];
    }
}
