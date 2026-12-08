using Survival;
using Xunit.Abstractions;

/// Small game (#700; spec 2026-12-04-small-game-and-snares, "Testing Decisions"), over seeds, to tune its targets by eye:
/// catch rates (a fresh snare overnight, an hour's hunt at dawn and at midday, with and without a spear), kcal a day by
/// approach (one snare, a line, active hunting, both), and the valley's small-game kills by species and by taker.
/// SMALL_GAME_SEEDS (default 17,23,42), SMALL_GAME_TRIALS (catch trials a seed and cell, 20), SMALL_GAME_DAYS (days an
/// approach lives, 7) and SMALL_GAME_VALLEY_DAYS (days the whole valley lives, 14) change its size. It reports and
/// never gates; it runs only with SMALL_GAME_REPORT set:
/// SMALL_GAME_REPORT=1 dotnet test rebuild/Sim.Tests -c Release --filter SmallGameReport --logger "console;verbosity=detailed"
public class SmallGameReport(ITestOutputHelper output)
{
    static readonly AgentId P = AgentId.Player;
    const int LineLength = 6, HuntWindowMinutes = 120;
    const string Snare = "simple_snare";
    static readonly int[] HuntWindowStarts = [6 * 60, 12 * 60, 17 * 60];

    static int[] Ints(string name, params int[] fallback) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } s ? [.. s.Split(',').Select(int.Parse)] : fallback;

    [Trait("Category", TestCategories.Slow)]
    [ReportFact("SMALL_GAME_REPORT")]
    public void Print()
    {
        var seeds = Ints("SMALL_GAME_SEEDS", 17, 23, 42);
        int trials = Ints("SMALL_GAME_TRIALS", 20)[0], days = Ints("SMALL_GAME_DAYS", 7)[0], valleyDays = Ints("SMALL_GAME_VALLEY_DAYS", 14)[0];
        CatchRates(seeds, trials);
        KcalADay(seeds, days);
        Kills(seeds, valleyDays);
    }

    // ---- the worlds ----

    static World Valley(int seed)
    {
        var w = TestWorlds.Bare(seed);
        w.FixedWeather = new(0, WeatherCondition.Cloudy, 15, 0.1, 0, 0.8, WindDirection.North);
        return w;
    }

    /// The land the ground holds small game on, by density: the richest tile and the median one.
    static (TileId Good, TileId Middling, double GoodDensity, double MiddlingDensity) Ground(World w)
    {
        var m = Map.Of(w);
        var land = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .Select(t => (Tile: t, Ground: SmallGame.GroundAt(w, t))).Where(t => t.Ground != null)
            .OrderBy(t => t.Ground!.Density).ToList();
        var good = land[^1];
        var middling = land[land.Count / 2];
        return (good.Tile, middling.Tile, good.Ground!.Density, middling.Ground!.Density);
    }

    /// Time to the next so-many minutes into the day, the player kept fed and rested.
    static List<WorldEvent> WaitUntil(World w, int minuteOfDay, bool alone = true) => Wait(w, (minuteOfDay - Weather.MinuteOfDay(w.Minute) + 1440) % 1440, alone);

    /// An hour at a time, the player topped up before each. In the bare valley, where herds arrive at midnight, whatever
    /// arrived is sent off first: these tables are the player's alone.
    static List<WorldEvent> Wait(World w, int minutes, bool alone = true)
    {
        List<WorldEvent> events = [];
        for (int left = minutes; left > 0; left -= 60)
        {
            TestKit.TopUp(w.Agent(P).Body);
            if (alone)
                foreach (var id in w.Agents.Keys.Where(id => id != P).ToList()) Agents.Remove(w, id);
            events.AddRange(Sim.Advance(w, Math.Min(60, left)));
        }
        return events;
    }

    static void Arm(World w, bool spear)
    {
        var pack = Items.Pack(w, P);
        pack.Gear.Clear();
        TestKit.ClearResources(pack);
        if (spear) pack.Gear.Add(Items.Make("wooden_spear"));
    }

    static void SetSnare(World w, TileId tile) =>
        w.Snares[new SnareId(w.NextSnareId++)] = new SnareState { Tile = tile, Gear = Items.Make(Snare), SetBy = P };

    static void Clear(World w, TileId tile)
    {
        w.Tiles.GetValueOrDefault(tile)?.SmallGame = null;
        foreach (var id in Snares.At(w, tile).ToList()) w.Snares.Remove(id);
    }

    // ---- catch rates ----

    void CatchRates(int[] seeds, int trials)
    {
        output.WriteLine($"== Catch rates ({seeds.Length} seeds x {trials} trials; a fresh {Snare} set at 18:00 and left till 08:00; hunts of 60 min from the hour) ==");
        var cells = new Dictionary<string, (int Caught, int Tried)>();
        var density = new Dictionary<string, List<double>>();
        void Count(string cell, bool caught)
        {
            var (c, n) = cells.GetValueOrDefault(cell);
            cells[cell] = (c + (caught ? 1 : 0), n + 1);
        }
        foreach (int seed in seeds)
        {
            var w = Valley(seed);
            var (good, middling, goodDensity, middlingDensity) = Ground(w);
            (density.TryGetValue("good", out var g) ? g : density["good"] = []).Add(goodDensity);
            (density.TryGetValue("middling", out var mid) ? mid : density["middling"] = []).Add(middlingDensity);
            foreach (var (name, tile) in new[] { ("good", good), ("middling", middling) })
            {
                for (int trial = 0; trial < trials; trial++)
                {
                    Arm(w, spear: false);
                    WaitUntil(w, 18 * 60);
                    Clear(w, tile);
                    SetSnare(w, tile);
                    Count($"snare overnight, {name} ground", Wait(w, 14 * 60).OfType<SnareCaught>().Any());
                }
                foreach (var (label, start) in new[] { ("dawn", 6 * 60), ("midday", 12 * 60) })
                    foreach (bool spear in new[] { true, false })
                        for (int trial = 0; trial < trials; trial++)
                        {
                            Arm(w, spear);
                            WaitUntil(w, start);
                            Clear(w, tile);
                            w.Agent(P).Tile = tile;
                            Count($"hunt an hour at {label}, {(spear ? "spear" : "empty-handed")}, {name} ground",
                                Sim.Step(w, new HuntSmallGame(P), 60).Events.OfType<SmallGameTaken>().Any());
                        }
            }
        }
        foreach (var (name, list) in density) output.WriteLine($"{name} ground: density {list.Average():F2} (mean over seeds)");
        foreach (var (cell, (caught, tried)) in cells) output.WriteLine($"{cell,-55} {caught,3}/{tried,-3} {caught / (double)tried,5:P0}");
        output.WriteLine("");
    }

    // ---- kcal a day ----

    /// The tiles of a line: the richest ground first, then the nearest land of any density to it, one tile each.
    static List<TileId> Line(World w, TileId centre)
    {
        var m = Map.Of(w);
        return [.. Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .Where(t => SmallGame.GroundAt(w, t) != null)
            .OrderBy(t => Math.Max(Math.Abs(t.X - centre.X), Math.Abs(t.Y - centre.Y))).Take(LineLength)];
    }

    /// The days' meat kcal, a day at a time: snares checked each dawn (a catch collected, a worn one replaced), then hunts
    /// through the windows, each catch followed by another hunt until its window ends. Dusk windows end at dark.
    static double[] Live(int seed, int days, int snares, bool hunt)
    {
        var w = Valley(seed);
        var (good, _, _, _) = Ground(w);
        var tiles = snares > 0 ? Line(w, good).Take(snares).ToList() : [];
        Arm(w, spear: true);
        w.Agent(P).Tile = good;
        WaitUntil(w, 5 * 60);
        foreach (var t in tiles) SetSnare(w, t);
        var kcal = new double[days];
        for (int day = 0; day < days; day++)
        {
            foreach (var id in w.Snares.Keys.ToList()) CheckAndReset(w, id);
            List<WorldEvent> events = [];
            foreach (int start in HuntWindowStarts)
            {
                events.AddRange(WaitUntil(w, start));
                if (!hunt) continue;
                for (long end = w.Minute + HuntWindowMinutes; w.Minute < end;)
                {
                    TestKit.TopUp(w.Agent(P).Body);
                    long before = w.Minute;
                    events.AddRange(Sim.Step(w, new HuntSmallGame(P), (int)(end - w.Minute)).Events);
                    if (w.Minute == before) events.AddRange(Wait(w, 10));
                }
            }
            events.AddRange(WaitUntil(w, 5 * 60));
            kcal[day] = events.OfType<SmallGameTaken>().Where(e => e.Who == P).Sum(e => Carcasses.MeatKcalOf(e.Species))
                + events.OfType<SnareCaught>().Sum(e => Carcasses.MeatKcalOf(e.Species));
        }
        return kcal;
    }

    /// A check as the setter would make it: any catch is theirs, the snare is set again, a worn one is replaced.
    static void CheckAndReset(World w, SnareId id)
    {
        var s = w.Snares[id];
        s.Held = null;
        if (!Items.Works(s.Gear)) w.Snares[id] = new SnareState { Tile = s.Tile, Gear = Items.Make(Snare), SetBy = s.SetBy };
    }

    void KcalADay(int[] seeds, int days)
    {
        output.WriteLine($"== Meat kcal a day by approach ({seeds.Length} seeds, {days} days each, a day's hunting is {HuntWindowStarts.Length} windows of {HuntWindowMinutes} min, with a spear) ==");
        output.WriteLine($"{"approach",-32} {"day 1",7} {"mean",7} {"last day",9}");
        foreach (var (name, snares, hunt) in new[]
        {
            ("one snare", 1, false), ($"a line of {LineLength} snares", LineLength, false),
            ("active hunting", 0, true), ("line and hunting", LineLength, true),
        })
        {
            var runs = seeds.Select(seed => Live(seed, days, snares, hunt)).ToList();
            output.WriteLine($"{name,-32} {runs.Average(r => r[0]),7:F0} {runs.Average(r => r.Average()),7:F0} {runs.Average(r => r[^1]),9:F0}");
        }
        output.WriteLine("");
    }

    // ---- kills ----

    void Kills(int[] seeds, int days)
    {
        output.WriteLine($"== Small-game kills in the whole valley ({seeds.Length} seeds, {days} days; the player hunts a {HuntWindowMinutes}-min window at dawn, midday and dusk; one NPC starts beside them) ==");
        var kills = new SortedDictionary<(Species Species, string Taker), int>();
        var agentMinutes = new SortedDictionary<string, long>();
        foreach (int seed in seeds)
        {
            var w = TestWorlds.New(seed);
            var good = Ground(w).Good;
            w.Agent(P).Tile = good;
            NpcBench.Spawn(w, good, good); // one person on their own mind beside the player: the world has no NPCs otherwise
            Arm(w, spear: true);
            var kinds = new Dictionary<AgentId, string>(); // who each agent was, for a taker removed before its kill is tallied
            // Each stretch is credited to the takers alive as it began: arrivals at midnight count from the next stretch.
            void Run(Func<IEnumerable<WorldEvent>> step)
            {
                var alive = w.Agents.Values.Where(Sim.IsAlive).GroupBy(a => TakerOf(w, a.Id, kinds)).ToDictionary(g => g.Key, g => g.Count());
                foreach (var a in w.Agents.Values) kinds[a.Id] = TakerOf(w, a.Id, kinds);
                long from = w.Minute;
                Tally(w, kills, step(), kinds);
                foreach (var (taker, n) in alive) agentMinutes[taker] = agentMinutes.GetValueOrDefault(taker) + n * (w.Minute - from);
            }
            for (long end = w.Minute + days * 1440L; w.Minute < end;)
            {
                foreach (int start in HuntWindowStarts)
                {
                    Run(() => WaitUntil(w, start, alone: false));
                    for (long windowEnd = w.Minute + HuntWindowMinutes; w.Minute < windowEnd && Sim.IsAlive(w.Agent(P));)
                    {
                        TestKit.TopUp(w.Agent(P).Body);
                        long before = w.Minute;
                        Run(() => Sim.Step(w, new HuntSmallGame(P), (int)(windowEnd - w.Minute)).Events);
                        if (w.Minute == before) Run(() => Wait(w, 10, alone: false));
                    }
                }
                Run(() => WaitUntil(w, 5 * 60, alone: false));
            }
        }
        var takers = kills.Keys.Select(k => k.Taker).Distinct().Order().ToList();
        var species = kills.Keys.Select(k => k.Species).Distinct().Order().ToList();
        output.WriteLine($"{"taken",-14}" + string.Concat(takers.Select(t => $"{t,12}")) + $"{"all",12}");
        foreach (var sp in species)
            output.WriteLine($"{sp,-14}" + string.Concat(takers.Select(t => $"{kills.GetValueOrDefault((sp, t)),12}")) + $"{takers.Sum(t => kills.GetValueOrDefault((sp, t))),12}");
        output.WriteLine($"{"all",-14}" + string.Concat(takers.Select(t => $"{kills.Where(k => k.Key.Taker == t).Sum(k => k.Value),12}")) + $"{kills.Values.Sum(),12}");

        // Kills a taker-week: the counts over the days that kind was alive in the valley, so a flock of ravens and a lone cat compare.
        double TakerDays(string t) => agentMinutes.GetValueOrDefault(t) / 1440.0;
        output.WriteLine("");
        output.WriteLine("== The same, a taker a week (taker-days: each living taker of the kind, summed over the days it lived) ==");
        output.WriteLine($"{"taker-days",-14}" + string.Concat(takers.Select(t => $"{TakerDays(t),12:F1}")));
        output.WriteLine($"{"taken",-14}" + string.Concat(takers.Select(t => $"{t,12}")) + $"{"all",12}");
        foreach (var sp in species)
            output.WriteLine($"{sp,-14}" + string.Concat(takers.Select(t => $"{PerWeek(kills.GetValueOrDefault((sp, t)), TakerDays(t)),12}")) + $"{"",12}");
        output.WriteLine($"{"all",-14}" + string.Concat(takers.Select(t => $"{PerWeek(kills.Where(k => k.Key.Taker == t).Sum(k => k.Value), TakerDays(t)),12}")) + $"{"",12}");
    }

    static string PerWeek(int kills, double takerDays) => takerDays > 0 ? (7 * kills / takerDays).ToString("F2") : "-";

    /// Who a kill is counted under: the player, an NPC person, or an animal's kind. A taker removed from the world since the
    /// last snapshot (it died, or left) keeps the kind it had in it.
    static string TakerOf(World w, AgentId id, Dictionary<AgentId, string> kinds) =>
        id == P ? "player" : w.Agents.TryGetValue(id, out var a) ? (a.Species == Species.Human ? "NPC" : a.Species.ToString()) : kinds.TryGetValue(id, out var was) ? was : "gone";

    /// Counts each small-game kill under who took it: the player, an NPC person, a snare (the player's), or an animal's kind.
    static void Tally(World w, SortedDictionary<(Species, string), int> kills, IEnumerable<WorldEvent> events, Dictionary<AgentId, string> kinds)
    {
        foreach (var e in events)
        {
            (Species Species, string Taker)? kill = e switch
            {
                SmallGameTaken t => (t.Species, TakerOf(w, t.Who, kinds)),
                SnareCaught c => (c.Species, "snare"),
                _ => null,
            };
            if (kill is { } k) kills[k] = kills.GetValueOrDefault(k) + 1;
        }
    }
}
